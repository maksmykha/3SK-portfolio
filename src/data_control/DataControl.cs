using System.Threading.Channels;
using _3SK.CONTRACTS;
using _3SK.UI;

namespace _3SK.DATA_CONTROL;

/*
    Speicherverwaltung, Design siehe 3SK-docu/Milestone3/Softwaredesign.md.

    Eine Nachrichtenschleife verarbeitet UI-Nachrichten und Analyseantworten nacheinander.
    Sie besitzt den Zustand dieser Klasse und synchronisiert dessen Änderungen.

    Noch offen:
    - SamplesMetaData an die UI melden
*/
public class DataControl(ChannelReader<IUI2DataControl> ui2datacontrol,
                         ChannelWriter<IDataControl2UI>  datacontrol2ui,
                         ChannelWriter<AnalyseFileRequest>? toAnalysis = null,
                         string? dataDirectory = null, // Ordner für settings.json und die 3SK-Dateien, ohne Angabe %APPDATA%/3SK
                         ChannelReader<IAnalysis2DataControl>? fromAnalysis = null)
{
    public static readonly string DefaultDataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "3SK");

    private readonly string dataFolder = dataDirectory ?? DefaultDataDirectory;

    // Version der Analyse. Ändert sie sich, werden gespeicherte Ergebnisse verworfen und alle Samples neu analysiert.
    // TODO: Mit dem Analyse-Team klären, woher die Version kommt (z. B. Versionsnummer oder Hash der AnalysisQueue im FeatureTemplate)
    // 4: Analyseverfahren und Feature-Dimensionen aus analysis_draft.
    // 5: Tonhöhe blockweise und nur noch eine, Länge als neues Feature, NTA nicht mehr in der Analyse
    // 6: NTA wieder in der Analyse, mit 4 Koeffizienten
    public const string CurrentAnalysisVersion = "6";

    // Globale Einstellungen (zuletzt gewählter Ordner, UIState)
    private Settings settings = new() { SettingsFile = Settings.FileIn(dataDirectory ?? DefaultDataDirectory) };

    // 3SK-Datei des aktuell gewählten Sample-Ordners. Solange keiner gewählt ist, wird nichts gespeichert.
    private PersistentData persistentData = new();

    private readonly AnalysisRequestQueue analysisRequests = new(toAnalysis);

    // So viele Nachbarn pro Sample gehen immer an die UI, das ist das Standard-Maximum ihres Eingabefelds.
    private const uint PrecomputedNeighbours = 100;

    // Fortschritt eines vom Nutzer ausgelösten Ladevorgangs oder einer angeforderten Plot-Berechnung
    private readonly LoadingProgress progress = new(datacontrol2ui);

    // Letzte Plot-Anfrage der UI. Ändern sich die Daten, wird der Plot mit ihrer Wichtung neu berechnet.
    private RequestPlotUpdate? lastPlotRequest;

    // Haben sich seit dem letzten Plot Samples oder Analyseergebnisse geändert?
    private bool plotDataChanged;

    // Hat sich die geöffnete 3SK-Datei seit dem letzten Speichern geändert?
    private bool libraryChanged;

    private void MarkDataChanged()
    {
        plotDataChanged = true;
        libraryChanged = true;
    }

    // Schreibt die 3SK-Datei nur, wenn sich etwas geändert hat. Sonst würde der Rescan alle 5 Minuten
    // eine unveränderte, bei großen Bibliotheken mehrere MB große Datei neu schreiben.
    // Während Analysen laufen, höchstens alle LibrarySaveInterval: Bei Tausenden Samples ist die Datei
    // zig MB groß, sie nach jedem Ergebnis neu zu schreiben blockiert DataControl und erzeugt viel Garbage
    // (lässt auch die UI ruckeln). Bei einem Absturz gehen so höchstens die Ergebnisse dieses Intervalls verloren.
    private static readonly TimeSpan LibrarySaveInterval = TimeSpan.FromSeconds(15);
    private long _lastLibrarySaveAt = Environment.TickCount64;

    private void SaveLibraryIfChanged()
    {
        if (!libraryChanged)
        {
            return;
        }

        if (analysisRequests.HasPending && Environment.TickCount64 - _lastLibrarySaveAt < (long)LibrarySaveInterval.TotalMilliseconds)
        {
            return;
        }

        persistentData.Save();
        libraryChanged = false;
        _lastLibrarySaveAt = Environment.TickCount64;
    }

    // Berechnet einen noch ausstehenden Plot und meldet anschließend den Stand des Ladevorgangs.
    // Am Ende jedes Durchlaufs, wenn alle wartenden Nachrichten abgearbeitet sind. Der Stand wird erst
    // nach dem Plot gemeldet, damit die UI erst danach wieder freigegeben wird.
    private async Task FinishPendingWork(CancellationToken cancellationToken)
    {
        await KeepRunningOnError("Plot-Update", () => SendPlotUpdateIfDataChanged(cancellationToken), cancellationToken);
        progress.Report(analysisRequests.OpenCount);
    }

    // Läuft, bis die UI ihren Sender mit Complete() schließt oder abgebrochen wird.
    // Speichert beim Beenden und schließt danach den Sender zur UI.
    public async Task Run(CancellationToken cancellationToken = default)
    {
        settings = Settings.LoadOrCreate(dataFolder);

        try
        {
            if (settings.LastSampleRoot is { } lastSampleRoot)
            {
                progress.Begin();
                await KeepRunningOnError("Öffnen des letzten Sample-Ordners", () => OpenSampleRoot(lastSampleRoot, cancellationToken), cancellationToken);
                await FinishPendingWork(cancellationToken);
            }

            await ReactToCommunicationFromUI(cancellationToken);
        }
        finally
        {
            persistentData.Save();
            settings.Save();
            datacontrol2ui.TryComplete();
            toAnalysis?.TryComplete();
        }
    }

    // Findet Änderungen, über die die UI nichts weiß, z. B. im Explorer kopierte oder gelöschte Samples.
    // Ein Scan vergleicht nur Größe und Änderungszeit und hasht nur geänderte Dateien, ist also auch
    // bei großen Ordnern billig. Deshalb darf das Intervall kurz sein.
    private static readonly TimeSpan RescanInterval = TimeSpan.FromMinutes(5);

    // Verarbeitet die Nachrichten der UI und die Antworten der Analyse nacheinander, bis die UI ihren Sender schließt.
    // Kommt länger keine Nachricht, wird zwischendurch der Sample-Root neu geprüft.
    // Alles passiert im selben Thread, deshalb braucht der Zustand keine Locks.
    public async Task ReactToCommunicationFromUI(CancellationToken cancellationToken)
    {
        var nextRescan = DateTime.UtcNow + RescanInterval;
        var analysisIsOpen = fromAnalysis is not null;

        while (true)
        {
            // Auf die nächste Nachricht von UI oder Analyse warten, aber höchstens bis der nächste Rescan fällig ist
            using var waitCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var timeUntilRescan = nextRescan - DateTime.UtcNow;
            // CancelAfter wirft bei negativer Zeit, war der Rescan schon fällig, also sofort abbrechen
            waitCancellation.CancelAfter(timeUntilRescan > TimeSpan.Zero ? timeUntilRescan : TimeSpan.Zero);

            var uiWait = ui2datacontrol.WaitToReadAsync(waitCancellation.Token).AsTask();
            // Ohne (offene) Analyse ein Task, der nie fertig wird, damit nur auf die UI gewartet wird
            var analysisWait = analysisIsOpen
                ? fromAnalysis!.WaitToReadAsync(waitCancellation.Token).AsTask()
                : new TaskCompletionSource<bool>().Task;

            await Task.WhenAny(uiWait, analysisWait);

            // Das andere, noch laufende Warten beenden, sonst bliebe es bis zum nächsten Timeout hängen
            waitCancellation.Cancel();
            cancellationToken.ThrowIfCancellationRequested();

            if (uiWait.IsCompletedSuccessfully && !uiWait.Result)
            {
                // Die UI hat ihren Sender mit Complete() geschlossen
                return;
            }

            if (analysisIsOpen && analysisWait.IsCompletedSuccessfully && !analysisWait.Result)
            {
                // Alle Worker sind beendet, ab jetzt nur noch auf die UI warten
                analysisIsOpen = false;
            }

            if (!uiWait.IsCompletedSuccessfully && !analysisWait.IsCompletedSuccessfully)
            {
                // Keine Nachricht, nur unser Timeout: Rescan ist fällig
                if (persistentData.SampleRoot is { } sampleRoot)
                {
                    await KeepRunningOnError("Rescan", () => RescanSampleRoot(sampleRoot, cancellationToken), cancellationToken);
                }

                nextRescan = DateTime.UtcNow + RescanInterval;
            }

            while (fromAnalysis is not null && fromAnalysis.TryRead(out var response))
            {
                HandleMessageFromAnalysis(response);
            }

            // Für jede Antwort ist im Channel wieder Platz für einen wartenden Auftrag
            analysisRequests.Dispatch();

            // Neue Ergebnisse sofort speichern, damit sie bei einem Absturz nicht verloren gehen.
            // Ergebnisse, die gleichzeitig ankommen, werden dabei zusammen in einem Schreibvorgang gespeichert.
            SaveLibraryIfChanged();

            while (ui2datacontrol.TryRead(out var message))
            {
                await KeepRunningOnError(message.GetType().Name, () => HandleMessageFromUI(message, cancellationToken), cancellationToken);
            }

            // Erst wenn alle wartenden Nachrichten abgearbeitet sind, damit bei vielen Änderungen nur einmal gerechnet wird
            await FinishPendingWork(cancellationToken);
        }
    }

    // Ein Fehler bei einer einzelnen Nachricht (z. B. eine Exception aus UMAP) soll nicht die ganze
    // Speicherverwaltung beenden: Run() läuft per Task.Run, die Exception würde dort unbemerkt verschwinden
    // und die UI bekäme nie wieder eine Antwort. Ein Abbruch von außen beendet die Schleife weiterhin.
    private static async Task KeepRunningOnError(string what, Func<Task> action, CancellationToken cancellationToken)
    {
        try
        {
            await action();
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            Console.WriteLine($"Fehler bei {what}, DataControl läuft weiter: {exception}");
        }
    }

    private void HandleMessageFromAnalysis(IAnalysis2DataControl response)
    {
        var requestId = response switch
        {
            AnalyseFileSucceeded succeeded => succeeded.RequestId,
            AnalyseFileFailed failed => failed.RequestId,
            _ => Guid.Empty,
        };

        // Nur Antworten auf noch gebrauchte Aufträge zählen für den Fortschritt
        if (analysisRequests.RegisterResponse(requestId))
        {
            progress.CountResponse();
        }

        switch (response)
        {
            case AnalyseFileSucceeded succeeded:
                StoreAnalysisResult(succeeded.FullPath, succeeded.Result, succeeded.RequestId);
                break;

            case AnalyseFileFailed failed:
                // Die Auftragsverwaltung fordert fehlgeschlagene Dateien erst nach einer Änderung erneut an.
                Console.WriteLine($"Analyse fehlgeschlagen: {failed.FullPath} ({failed.Error})");
                break;
        }
    }

    private async Task HandleMessageFromUI(IUI2DataControl message, CancellationToken cancellationToken)
    {
        switch (message)
        {
            case UpdateSampleRoot updateSampleRootMsg:
                // Auch wenn der Ordner nicht existiert, bekommt die UI am Ende Finished (LoadingProgress.Report)
                progress.Begin();
                await OpenSampleRoot(
                    updateSampleRootMsg.SampleRootPath, cancellationToken);
                break;

            case RebaseSampleRoot rebaseSampleRootMsg:
                progress.Begin();
                await RebaseLibrary(
                    rebaseSampleRootMsg.OldSampleRoot, rebaseSampleRootMsg.NewSampleRoot, cancellationToken);
                break;

            case RequestSampleRescan:
                await RescanSampleRoot(
                    persistentData.SampleRoot, cancellationToken);
                break;

            case RequestSampleRoot:

                Send(new SendSampleRoot(settings.LastSampleRoot ?? new FolderPath()));

                break;

            case SaveUIState saveUIStateMsg:

                settings.UIState = saveUIStateMsg.UIState;
                settings.Save();

                break;

            case RequestUIState:

                // Beim ersten Start gibt es noch keinen gespeicherten UIState, dann bekommt die UI die Standardwerte
                Send(new SendUIState(settings.UIState ?? new UIState()));

                break;

            case RequestPlotUpdate requestPlotUpdateMsg:

                lastPlotRequest = requestPlotUpdateMsg;

                // Direkt aufeinanderfolgende Plot-Anfragen werden zusammengefasst.
                if (ui2datacontrol.TryPeek(out var nextMessage) && nextMessage is RequestPlotUpdate)
                {
                    break;
                }

                progress.BeginSilentlyIfInactive();

                // Laufen noch Analysen, wird erst gerechnet, wenn alle fertig sind (SendPlotUpdateIfDataChanged).
                if (analysisRequests.HasPending)
                {
                    plotDataChanged = true;
                    break;
                }

                await SendPlotUpdate(requestPlotUpdateMsg, cancellationToken);

                break;

            case RequestDuplicates:

                Send(new SendDuplicates(DuplicateFiles.FindGroups(persistentData.Samples)));

                break;

            case DeleteDuplicate deleteDuplicateMsg:

                var error = DeleteDuplicateFile(deleteDuplicateMsg.Sample.FullPath);
                Send(new SendDuplicates(DuplicateFiles.FindGroups(persistentData.Samples), error));

                break;
        }
    }

    // Löscht eine doppelte Datei (siehe DuplicateFiles.TryDelete). Gibt bei Erfolg null zurück, sonst den Grund.
    private string? DeleteDuplicateFile(string fullPath)
    {
        if (DuplicateFiles.TryDelete(persistentData.Samples, fullPath) is { } error)
        {
            return error;
        }

        // Sofort austragen, damit die aktualisierte Liste stimmt. Der Rescan beim Verlassen des
        // Duplikat-Bildschirms gleicht danach den ganzen Ordner ab.
        persistentData.Samples.Remove(fullPath);
        analysisRequests.Forget(fullPath);
        MarkDataChanged();
        Console.WriteLine($"Duplikat gelöscht: {fullPath}");
        return null;
    }

    // Wechselt zu einem Sample-Ordner: lädt dessen 3SK-Datei (oder legt eine neue an) und scannt den Ordner.
    private async Task OpenSampleRoot(FolderPath sampleRoot, CancellationToken cancellationToken)
    {
        if (!sampleRoot.Exists)
        {
            // Die UI fragt dann nach, ob der Ordner verschoben wurde
            Console.WriteLine($"Sample-Ordner nicht gefunden: {sampleRoot}");
            var hasLibrary = File.Exists(PersistentData.FileFor(dataFolder, sampleRoot));
            Send(new SampleRootNotFound(sampleRoot, hasLibrary));
            return;
        }

        var file3SK = PersistentData.FileFor(dataFolder, sampleRoot);
        if (persistentData.File3SK != file3SK)
        {
            // Bisherigen Ordner speichern, bevor zum neuen gewechselt wird
            persistentData.Save();
            persistentData = PersistentData.LoadOrCreate(file3SK);
            persistentData.DiscardResultsIfAnalysisChanged(CurrentAnalysisVersion);
            analysisRequests.Clear();
            MarkDataChanged();
        }

        settings.LastSampleRoot = sampleRoot;
        settings.Save();

        await RescanSampleRoot(sampleRoot, cancellationToken);
    }

    // Ein Sample-Ordner wurde verschoben oder umbenannt: Die 3SK-Datei des alten Ordners wird auf den
    // neuen Ordner umgeschrieben, damit die Analyseergebnisse erhalten bleiben. Danach ist der neue Ordner geöffnet.
    private async Task RebaseLibrary(FolderPath oldSampleRoot, FolderPath newSampleRoot, CancellationToken cancellationToken)
    {
        if (!newSampleRoot.Exists)
        {
            Console.WriteLine($"Neuer Sample-Ordner nicht gefunden: {newSampleRoot}");
            return;
        }

        var oldFile = PersistentData.FileFor(dataFolder, oldSampleRoot);
        if (oldFile == PersistentData.FileFor(dataFolder, newSampleRoot))
        {
            // Alter und neuer Ordner sind derselbe: nichts umzuschreiben
            await OpenSampleRoot(newSampleRoot, cancellationToken);
            return;
        }

        // Die alte Bibliothek gibt es weder als Datei noch ist sie gerade geöffnet (ungespeichert): nichts umzuziehen.
        // Die UI zeigt aber schon den neuen Ordner an, deshalb wird er normal geöffnet.
        if (!File.Exists(oldFile) && persistentData.File3SK != oldFile)
        {
            Console.WriteLine($"Keine 3SK-Datei für {oldSampleRoot} gefunden, {newSampleRoot} wird neu geöffnet");
            await OpenSampleRoot(newSampleRoot, cancellationToken);
            return;
        }

        // Ist der alte Ordner gerade geöffnet, zuerst speichern, damit nichts verloren geht
        if (persistentData.File3SK == oldFile)
        {
            persistentData.Save();
        }

        var library = LibraryRebase.LoadMoved(dataFolder, oldSampleRoot, newSampleRoot, CurrentAnalysisVersion);

        // Falscher Ordner gewählt: nichts umziehen, die alte Bibliothek bleibt erhalten.
        // Die UI fragt nach, ob der Ordner stattdessen normal geöffnet werden soll.
        if (!LibraryRebase.MatchesNewFolder(library))
        {
            Console.WriteLine($"{newSampleRoot} enthält nicht die Samples von {oldSampleRoot}, nicht umgezogen");
            Send(new RebaseFolderMismatch(oldSampleRoot, newSampleRoot));
            return;
        }

        LibraryRebase.Complete(library, dataFolder, oldSampleRoot, newSampleRoot, CurrentAnalysisVersion);

        // Wie OpenSampleRoot, aber ohne erneutes Laden: library ist schon die Bibliothek des neuen Ordners
        persistentData = library;
        analysisRequests.Clear();
        MarkDataChanged();
        settings.LastSampleRoot = newSampleRoot;
        settings.Save();

        await RescanSampleRoot(newSampleRoot, cancellationToken);
    }

    // Gleicht den Sample-Root mit den bekannten Samples ab: neue und geänderte Dateien werden eingetragen
    // und gehasht, gelöschte und ihre nicht mehr benötigten Ergebnisse entfernt. Danach werden fehlende
    // Analysen angefordert und die 3SK-Datei gespeichert.
    private async Task RescanSampleRoot(
        FolderPath? sampleRoot, CancellationToken cancellationToken)
    {
        if (sampleRoot is null || !sampleRoot.Exists)
        {
            Console.WriteLine($"Sample-Ordner nicht gefunden: {sampleRoot}");
            return;
        }

        persistentData.SampleRoot = sampleRoot;

        var existingFiles = new HashSet<string>();
        var filesToHash = new List<(string Path, SampleRecord Sample)>();

        foreach (var path in SampleFileScanner.EnumerateWavePaths(sampleRoot.Path))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var file = new FileInfo(path);
            existingFiles.Add(file.FullName);

            progress.SendIfActive(LoadingPhase.Scanning, existingFiles.Count, 0);

            if (persistentData.RecordFile(file, out var known))
            {
                MarkDataChanged();

                Console.WriteLine($"Neues oder geändertes Sample: {file.FullName}");
            }

            // Hashen liest die ganze Datei, deshalb nur, wenn noch keiner da ist: bei neuen oder geänderten
            // Dateien (known wurde oben neu angelegt) oder wenn die Datei beim letzten Mal nicht lesbar war.
            // Die Länge fehlt außerdem in Bibliotheken, die vor dem Längenfilter gespeichert wurden.
            if (known.ContentHash is null || known.DurationSeconds is null)
            {
                filesToHash.Add((file.FullName, known));
            }
        }

        if (filesToHash.Count > 0)
        {
            progress.SendIfActive(LoadingPhase.Hashing, 0, filesToHash.Count, force: true);
        }

        Action<int>? reportHashingProgress = progress.IsActive
            ? completed => Send(new SendLoadingProgress(LoadingPhase.Hashing, completed, filesToHash.Count))
            : null;
        if (await SampleFileScanner.FillMissingDetailsAsync(filesToHash, reportHashingProgress, cancellationToken))
        {
            MarkDataChanged();
        }

        // Gelöschte Dateien entfernen
        foreach (var path in persistentData.RemoveSamplesNotIn(existingFiles))
        {
            analysisRequests.Forget(path);

            MarkDataChanged();

            Console.WriteLine($"Sample entfernt: {path}");
        }

        // Ergebnisse entfernen, zu denen es keine Datei mehr gibt
        if (persistentData.RemoveUnusedResults())
        {
            libraryChanged = true;
        }

        foreach (var group in DuplicateFiles.FindGroups(persistentData.Samples))
        {
            Console.WriteLine($"Identische Samples: {string.Join(", ", group)}");
        }

        analysisRequests.ScheduleMissing(persistentData.Samples, persistentData.AnalysisResults, cancellationToken);

        SaveLibraryIfChanged();
    }

    // Speichert das Analyseergebnis einer Datei. Wird aufgerufen, sobald die Analyse ein Ergebnis zurückschickt.
    // Das Ergebnis gilt für alle Dateien mit demselben Inhalt.
    // requestId: Id des AnalyseFileRequest, auf den die Analyse antwortet. Wurde die Datei geändert, während
    // sie analysiert wurde, gibt es für sie inzwischen keinen oder einen neueren Auftrag. Das Ergebnis gehört
    // dann zum alten Inhalt und darf nicht unter dem Hash des neuen gespeichert werden.
    // Ohne requestId (nur in Tests) wird nicht geprüft.
    public void StoreAnalysisResult(string fullPath, IReadOnlyDictionary<string, double[]> result, Guid? requestId = null)
    {
        if (requestId is { } id)
        {
            if (!analysisRequests.TryAcceptResult(fullPath, id))
            {
                Console.WriteLine($"Veraltetes Analyseergebnis ignoriert: {fullPath}");
                return;
            }
        }

        if (!persistentData.Samples.TryGetValue(fullPath, out var sample) || sample.ContentHash is null)
        {
            Console.WriteLine($"Ergebnis für unbekannte Datei ignoriert: {fullPath}");
            return;
        }

        // Kopie, damit spätere Änderungen beim Absender die gespeicherten Daten nicht verändern
        persistentData.AnalysisResults[sample.ContentHash] =
            result.ToDictionary(feature => feature.Key, feature => feature.Value.ToArray());
        MarkDataChanged();
    }

    // Schickt der UI von sich aus neue Plot-Daten, wenn sich seit dem letzten Plot etwas geändert hat.
    // Verwendet Wichtung und Nachbaranzahl der letzten Plot-Anfrage. Hat die UI noch nie angefragt, passiert nichts.
    // Solange noch Analysen laufen, wird gewartet: Die Karte wird einmal am Ende berechnet, nicht nach jedem Ergebnis.
    private async Task SendPlotUpdateIfDataChanged(CancellationToken cancellationToken)
    {
        if (plotDataChanged && lastPlotRequest is not null && !analysisRequests.HasPending)
        {
            await SendPlotUpdate(lastPlotRequest, cancellationToken);
        }
    }

    private async Task SendPlotUpdate(RequestPlotUpdate request, CancellationToken cancellationToken)
    {
        progress.SendIfActive(LoadingPhase.Plotting, 0, 0, force: true);
        Send(await PlotUpdateBuilder.BuildAsync(persistentData, request, PrecomputedNeighbours, cancellationToken));
        plotDataChanged = false;
    }

    private void Send(IDataControl2UI message) => datacontrol2ui.SendToUI(message);
}
