using System.Threading.Channels;
using _3SK.CONTRACTS;
using _3SK.UI;
using System.Security.Cryptography;

namespace _3SK.DATA_CONTROL;

/*
    Speicherverwaltung, Design siehe 3SK-docu/Milestone3/KomponentenKommunikation.md und Softwaredesign.md.

    Alle Nachrichten werden nacheinander von genau einem Thread verarbeitet.
    Dadurch braucht der Zustand dieser Klasse keine Locks.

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
    // 3: STFT und Dominant Pitch Detection rechnen mit Zero-Padding auf Zweierpotenzen (schneller, feineres Frequenzraster)
    public const string CurrentAnalysisVersion = "3";

    // Globale Einstellungen (zuletzt gewählter Ordner, UIState)
    private Settings settings = new() { SettingsFile = Settings.FileIn(dataDirectory ?? DefaultDataDirectory) };

    // 3SK-Datei des aktuell gewählten Sample-Ordners. Solange keiner gewählt ist, wird nichts gespeichert.
    private PersistentData persistentData = new();

    // Verschickte, noch unbeantwortete Analyseaufträge pro Dateipfad. Verhindert, dass bei jedem Scan
    // dieselbe Datei erneut angefordert wird, solange die Analyse noch läuft.
    private readonly Dictionary<string, AnalyseFileRequest> _sentRequests = new();

    // Aufträge, deren Ergebnis noch gebraucht wird (wartend oder unterwegs). Solange es welche gibt, wird kein Plot
    // geschickt: Die Karte soll nicht bei jedem einzelnen Ergebnis neu berechnet werden (UMAP über alle Samples),
    // sondern einmal, wenn alles fertig ist. Fehlgeschlagene Aufträge bleiben in _sentRequests, aber nicht hier.
    private readonly HashSet<Guid> _openRequestIds = new();

    private bool AnalysesPending => _openRequestIds.Count > 0;

    // Aufträge, die noch nicht an die Analyse verschickt wurden. Im Channel zur Analyse liegen höchstens
    // MaxRequestsInFlight Aufträge, der Rest wartet hier. Wechselt der Nutzer den Ordner, wird diese Warteschlange
    // verworfen, und die Worker arbeiten höchstens noch MaxRequestsInFlight veraltete Aufträge ab, statt zuerst
    // den ganzen alten Ordner. Siehe KomponentenKommunikation.md.
    private readonly Queue<AnalyseFileRequest> _queuedRequests = new();
    private const int MaxRequestsInFlight = 64;

    // So viele Nachbarn pro Sample gehen immer an die UI, das ist das Standard-Maximum ihres Eingabefelds
    private const uint PrecomputedNeighbours = 100;

    // Verschickte Aufträge, deren Antwort noch aussteht, auch veraltete, deren Antwort später ignoriert wird.
    // Jeder Worker beantwortet jeden Auftrag genau einmal (Erfolg oder Fehler).
    private int _requestsInFlight;

    // Läuft ein Ladevorgang oder eine vom Nutzer angeforderte Plot-Berechnung?
    // Dann bekommt die UI Fortschrittsmeldungen und sperrt die Bedienung, bis Finished kommt.
    private bool _userLoadActive;

    // Während des Ladevorgangs beantwortete Aufträge, für die Anzeige "x von y analysiert"
    private int _loadCompleted;

    private LoadingPhase _lastProgressPhase;
    private long _lastProgressSentAt;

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

        if (AnalysesPending && Environment.TickCount64 - _lastLibrarySaveAt < (long)LibrarySaveInterval.TotalMilliseconds)
        {
            return;
        }

        persistentData.Save();
        libraryChanged = false;
        _lastLibrarySaveAt = Environment.TickCount64;
    }


    // Vergisst den Auftrag für eine Datei, z. B. weil sie gelöscht oder geändert wurde. Eine spätere Antwort
    // darauf wird ignoriert, und auf das Ergebnis wird nicht mehr gewartet.
    private void ForgetRequest(string path)
    {
        if (_sentRequests.Remove(path, out var request))
        {
            _openRequestIds.Remove(request.RequestId);
        }
    }

    // Beim Wechsel zu einer anderen Bibliothek: Kein Auftrag der alten wird mehr gebraucht
    private void ForgetAllRequests()
    {
        _sentRequests.Clear();
        _openRequestIds.Clear();
        _queuedRequests.Clear();
    }

    // Verschickt wartende Aufträge, bis MaxRequestsInFlight unterwegs sind
    private void SendQueuedAnalysisRequests()
    {
        while (toAnalysis is not null
               && _requestsInFlight < MaxRequestsInFlight
               && _queuedRequests.TryPeek(out var request))
        {
            // Inzwischen verworfen (Datei gelöscht, geändert oder Ordner gewechselt): nicht mehr verschicken
            if (!_openRequestIds.Contains(request.RequestId))
            {
                _queuedRequests.Dequeue();
                continue;
            }

            // Der Channel ist unbounded (Program.cs), TryWrite scheitert also nur, wenn er geschlossen ist
            if (!toAnalysis.TryWrite(request))
            {
                break;
            }

            _queuedRequests.Dequeue();
            _requestsInFlight++;
            Console.WriteLine($"Analyseauftrag versendet: {request.FullPath}");
        }
    }

    // Beginnt einen vom Nutzer ausgelösten Ladevorgang. Beendet wird er in ReportLoadingProgress,
    // sobald keine Analyse mehr offen ist.
    private void BeginUserLoad()
    {
        _userLoadActive = true;
        _loadCompleted = 0;
        SendProgress(LoadingPhase.Scanning, 0, 0, force: true);
    }

    // Meldet der UI den Stand der Analyse. Ist nichts mehr offen, ist der Ladevorgang beendet. Wird aufgerufen,
    // nachdem ein eventuell fälliger Plot verschickt wurde, damit die UI erst danach wieder freigegeben wird.
    private void ReportLoadingProgress()
    {
        if (!_userLoadActive)
        {
            return;
        }

        if (AnalysesPending)
        {
            SendProgress(LoadingPhase.Analysing, _loadCompleted, _loadCompleted + _openRequestIds.Count);
            return;
        }

        _userLoadActive = false;
        SendProgress(LoadingPhase.Finished, _loadCompleted, _loadCompleted, force: true);
    }

    // Höchstens alle 100 ms eine Meldung pro Phase, damit die UI bei tausenden Dateien nicht mit Nachrichten
    // überschwemmt wird. Phasenwechsel und Abschluss (force) werden immer gemeldet.
    private void SendProgress(LoadingPhase phase, int completed, int total, bool force = false)
    {
        var now = Environment.TickCount64;
        if (!force && phase == _lastProgressPhase && now - _lastProgressSentAt < 100)
        {
            return;
        }

        _lastProgressPhase = phase;
        _lastProgressSentAt = now;
        Send(new SendLoadingProgress(phase, completed, total));
    }

    // Berechnet einen noch ausstehenden Plot und meldet anschließend den Stand des Ladevorgangs.
    // Am Ende jedes Durchlaufs, wenn alle wartenden Nachrichten abgearbeitet sind.
    private async Task FinishPendingWork(CancellationToken cancellationToken)
    {
        await KeepRunningOnError("Plot-Update", () => SendPlotUpdateIfDataChanged(cancellationToken), cancellationToken);
        ReportLoadingProgress();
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
                BeginUserLoad();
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
            SendQueuedAnalysisRequests();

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
        // Jede Antwort, auch eine veraltete, macht im Channel Platz für den nächsten Auftrag
        _requestsInFlight = Math.Max(0, _requestsInFlight - 1);

        var requestId = response switch
        {
            AnalyseFileSucceeded succeeded => succeeded.RequestId,
            AnalyseFileFailed failed => failed.RequestId,
            _ => Guid.Empty,
        };

        // Nur Antworten auf noch gebrauchte Aufträge zählen für den Fortschritt
        if (_openRequestIds.Remove(requestId) && _userLoadActive)
        {
            _loadCompleted++;
        }

        switch (response)
        {
            case AnalyseFileSucceeded succeeded:
                StoreAnalysisResult(succeeded.FullPath, succeeded.Result, succeeded.RequestId);
                break;

            case AnalyseFileFailed failed:
                // Der Auftrag bleibt in _sentRequests, damit die Datei nicht bei jedem Scan erneut angefordert wird.
                // Erst wenn sie sich ändert, verwirft SendMissingAnalysisRequests den Auftrag und fordert neu an.
                Console.WriteLine($"Analyse fehlgeschlagen: {failed.FullPath} ({failed.Error})");
                break;
        }
    }

    private async Task HandleMessageFromUI(IUI2DataControl message, CancellationToken cancellationToken)
    {
        switch (message)
        {
            case UpdateSampleRoot updateSampleRootMsg:
                // Auch wenn der Ordner nicht existiert, bekommt die UI am Ende Finished (ReportLoadingProgress)
                BeginUserLoad();
                await OpenSampleRoot(
                    updateSampleRootMsg.SampleRootPath, cancellationToken);
                break;

            case RebaseSampleRoot rebaseSampleRootMsg:
                BeginUserLoad();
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

                if (!_userLoadActive)
                {
                    _userLoadActive = true;
                    _loadCompleted = 0;
                }

                // Laufen noch Analysen, wird erst gerechnet, wenn alle fertig sind (SendPlotUpdateIfDataChanged).
                if (AnalysesPending)
                {
                    plotDataChanged = true;
                    break;
                }

                await SendPlotUpdate(requestPlotUpdateMsg, cancellationToken);

                break;

            case RequestDuplicates:

                Send(new SendDuplicates(FindDuplicateGroups()));

                break;

            case DeleteDuplicate deleteDuplicateMsg:

                var error = DeleteDuplicateFile(deleteDuplicateMsg.Sample.FullPath);
                Send(new SendDuplicates(FindDuplicateGroups(), error));

                break;
        }
    }

    // Duplikaterkennung (Feature 3): Gruppen von Samples mit demselben Inhalts-Hash, also inhaltlich identische
    // Dateien, egal wie sie heißen. Nur Gruppen mit mindestens zwei Dateien, sortiert für eine stabile Anzeige.
    private List<IReadOnlyList<FileIdentifier>> FindDuplicateGroups() =>
        persistentData.Samples
            .Where(sample => sample.Value.ContentHash is not null)
            .GroupBy(sample => sample.Value.ContentHash)
            .Where(group => group.Count() > 1)
            .Select(group => (IReadOnlyList<FileIdentifier>)group
                .Select(sample => new FileIdentifier { FullPath = sample.Key })
                .Order()
                .ToList())
            .OrderBy(group => group[0])
            .ToList();

    // Löscht eine doppelte Datei endgültig von der Festplatte. Gibt bei Erfolg null zurück, sonst den Grund.
    // Gelöscht wird nur eine bekannte Datei aus dem Sample-Ordner, und nur wenn eine andere Kopie mit demselben
    // Inhalt noch auf der Festplatte liegt. So kann über diese Nachricht nie das letzte Exemplar eines Samples
    // oder eine beliebige andere Datei verloren gehen.
    private string? DeleteDuplicateFile(string fullPath)
    {
        if (!persistentData.Samples.TryGetValue(fullPath, out var sample) || sample.ContentHash is not { } hash)
        {
            return $"Unbekanntes Sample, nicht gelöscht: {fullPath}";
        }

        var otherCopyExists = persistentData.Samples.Any(other =>
            other.Key != fullPath && other.Value.ContentHash == hash && File.Exists(other.Key));
        if (!otherCopyExists)
        {
            return $"Keine weitere Kopie vorhanden, nicht gelöscht: {fullPath}";
        }

        try
        {
            File.Delete(fullPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return $"Datei konnte nicht gelöscht werden: {fullPath} ({exception.Message})";
        }

        // Sofort austragen, damit die aktualisierte Liste stimmt. Der Rescan beim Verlassen des
        // Duplikat-Bildschirms gleicht danach den ganzen Ordner ab.
        persistentData.Samples.Remove(fullPath);
        ForgetRequest(fullPath);
        MarkDataChanged();
        Console.WriteLine($"Duplikat gelöscht: {fullPath}");
        return null;
    }

    // Wechselt zu einem Sample-Ordner: lädt dessen 3SK-Datei (oder legt eine neue an) und scannt den Ordner.
    private async Task OpenSampleRoot(FolderPath sampleRoot, CancellationToken cancellationToken)
    {
        if (!sampleRoot.Exists)
        {
            Console.WriteLine($"Sample-Ordner nicht gefunden: {sampleRoot}");
            return;
        }

        var file3SK = PersistentData.FileFor(dataFolder, sampleRoot);
        if (persistentData.File3SK != file3SK)
        {
            // Bisherigen Ordner speichern, bevor zum neuen gewechselt wird
            persistentData.Save();
            persistentData = PersistentData.LoadOrCreate(file3SK);
            persistentData.DiscardResultsIfAnalysisChanged(CurrentAnalysisVersion);
            ForgetAllRequests();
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

        // Die alte Bibliothek gibt es weder als Datei noch ist sie gerade geöffnet (ungespeichert): nichts umzuziehen
        if (!File.Exists(oldFile) && persistentData.File3SK != oldFile)
        {
            Console.WriteLine($"Keine 3SK-Datei für {oldSampleRoot} gefunden");
            return;
        }

        // Ist der alte Ordner gerade geöffnet, zuerst speichern, damit nichts verloren geht
        if (persistentData.File3SK == oldFile)
        {
            persistentData.Save();
        }

        var library = PersistentData.LoadOrCreate(oldFile);
        library.DiscardResultsIfAnalysisChanged(CurrentAnalysisVersion);

        // Pfade der Samples vom alten auf den neuen Ordner umschreiben. Verglichen wird mit angehängtem Trennzeichen,
        // damit z. B. "D:\Samples2\Kick.wav" nicht als Datei in "D:\Samples" erkannt wird.
        var oldPrefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(oldSampleRoot.Path));
        var newPrefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(newSampleRoot.Path));
        var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        library.Samples = library.Samples.ToDictionary(
            sample => sample.Key.StartsWith(oldPrefix + Path.DirectorySeparatorChar, comparison)
                ? newPrefix + sample.Key[oldPrefix.Length..]
                : sample.Key,
            sample => sample.Value);

        // Hat der neue Ordner schon eine 3SK-Datei, bleiben deren Analyseergebnisse zusätzlich erhalten
        var newFile = PersistentData.FileFor(dataFolder, newSampleRoot);
        var existingLibrary = PersistentData.LoadOrCreate(newFile);
        existingLibrary.DiscardResultsIfAnalysisChanged(CurrentAnalysisVersion);
        foreach (var (hash, result) in existingLibrary.AnalysisResults)
        {
            library.AnalysisResults.TryAdd(hash, result);
        }

        library.SampleRoot = newSampleRoot;
        library.File3SK = newFile;
        library.Save();
        File.Delete(oldFile);
        Console.WriteLine($"3SK-Datei von {oldSampleRoot} auf {newSampleRoot} übertragen");

        // Wie OpenSampleRoot, aber ohne erneutes Laden: library ist schon die Bibliothek des neuen Ordners
        persistentData = library;
        ForgetAllRequests();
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

        var enumerationOptions = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            MatchCasing = MatchCasing.CaseInsensitive,
        };

        var existingFiles = new HashSet<string>();
        var filesToHash = new List<(string Path, SampleRecord Sample)>();

        foreach (var path in Directory.EnumerateFiles(
            sampleRoot.Path, "*.wav", enumerationOptions))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var file = new FileInfo(path);
            existingFiles.Add(file.FullName);

            if (_userLoadActive)
            {
                SendProgress(LoadingPhase.Scanning, existingFiles.Count, 0);
            }

            if (!persistentData.Samples.TryGetValue(file.FullName, out var known)
                || known.Length != file.Length
                || known.LastWriteTimeUtc != file.LastWriteTimeUtc)
            {
                known = new SampleRecord
                {
                    Length = file.Length,
                    LastWriteTimeUtc = file.LastWriteTimeUtc,
                };

                persistentData.Samples[file.FullName] = known;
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

        // Hashen ist durch das Lesen der Dateien begrenzt, mehrere Dateien gleichzeitig sind deutlich schneller,
        // vor allem beim ersten Scan eines großen Ordners. Jede Aufgabe schreibt nur in ihren eigenen
        // SampleRecord, der restliche Zustand wird erst nach dem Warten wieder angefasst, daher keine Locks.
        // Fortschritt: höchstens etwa 100 Meldungen. Send ist thread-sicher (Channel mit mehreren Schreibern),
        // _userLoadActive wird während des Wartens nur gelesen.
        var hashed = 0;
        var reportEvery = Math.Max(1, filesToHash.Count / 100);
        if (_userLoadActive && filesToHash.Count > 0)
        {
            SendProgress(LoadingPhase.Hashing, 0, filesToHash.Count, force: true);
        }

        await Parallel.ForEachAsync(filesToHash, cancellationToken, async (file, token) =>
        {
            file.Sample.ContentHash ??= await TryComputeContentHashAsync(file.Path, token);
            file.Sample.DurationSeconds ??= TryReadDurationSeconds(file.Path);

            var done = Interlocked.Increment(ref hashed);
            if (_userLoadActive && done % reportEvery == 0)
            {
                Send(new SendLoadingProgress(LoadingPhase.Hashing, done, filesToHash.Count));
            }
        });

        if (filesToHash.Any(file => file.Sample.ContentHash is not null || file.Sample.DurationSeconds is not null))
        {
            MarkDataChanged();
        }

        // Gelöschte Dateien entfernen
        foreach (var path in persistentData.Samples.Keys
            .Where(path => !existingFiles.Contains(path)).ToList())
        {
            persistentData.Samples.Remove(path);
            ForgetRequest(path);

            MarkDataChanged();

            Console.WriteLine($"Sample entfernt: {path}");
        }

        // Ergebnisse entfernen, zu denen es keine Datei mehr gibt
        var usedHashes = persistentData.Samples.Values
            .Select(sample => sample.ContentHash)
            .ToHashSet();

        foreach (var hash in persistentData.AnalysisResults.Keys
            .Where(hash => !usedHashes.Contains(hash)).ToList())
        {
            persistentData.AnalysisResults.Remove(hash);
            libraryChanged = true;
        }

        foreach (var group in FindDuplicateGroups())
        {
            Console.WriteLine($"Identische Samples: {string.Join(", ", group)}");
        }

        SendMissingAnalysisRequests(cancellationToken);

        SaveLibraryIfChanged();
    }




    // Erstellt Analyseaufträge nur für Inhalte, zu denen noch kein Ergebnis vorliegt
    // und für die noch kein gültiger Auftrag existiert. Verschickt werden sie über SendQueuedAnalysisRequests.
    private void SendMissingAnalysisRequests(
        CancellationToken cancellationToken)
    {
        if (toAnalysis is null)
        {
            return;
        }

        var pendingHashes = new HashSet<string>();

        // Aufträge zu gelöschten oder seitdem geänderten Dateien vergessen, die Antwort wäre veraltet.
        // Die übrigen sind noch unterwegs, für ihre Inhalte wird nichts neu angefordert.
        foreach (var (path, request) in _sentRequests.ToArray())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!persistentData.Samples.TryGetValue(path, out var sample)
                || sample.ContentHash is null
                || sample.Length != request.Length
                || sample.LastWriteTimeUtc != request.LastWriteTimeUtc)
            {
                ForgetRequest(path);
                continue;
            }

            pendingHashes.Add(sample.ContentHash);
        }

        foreach (var (path, sample) in persistentData.Samples)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (sample.ContentHash is not { } hash)
            {
                continue;
            }

            // Schon analysiert, oder derselbe Inhalt (Duplikat) ist bereits in Arbeit
            if (persistentData.AnalysisResults.ContainsKey(hash))
            {
                continue;
            }

            if (pendingHashes.Contains(hash))
            {
                continue;
            }

            var request = new AnalyseFileRequest(
                Guid.NewGuid(),
                path,
                sample.Length,
                sample.LastWriteTimeUtc);

            _queuedRequests.Enqueue(request);
            _openRequestIds.Add(request.RequestId);
            _sentRequests[path] = request;
            pendingHashes.Add(hash);
        }

        SendQueuedAnalysisRequests();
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
            if (!_sentRequests.TryGetValue(fullPath, out var request) || request.RequestId != id)
            {
                Console.WriteLine($"Veraltetes Analyseergebnis ignoriert: {fullPath}");
                return;
            }

            ForgetRequest(fullPath);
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
        if (plotDataChanged && lastPlotRequest is not null && !AnalysesPending)
        {
            await SendPlotUpdate(lastPlotRequest, cancellationToken);
        }
    }

    private async Task SendPlotUpdate(RequestPlotUpdate request, CancellationToken cancellationToken)
    {
        if (_userLoadActive)
        {
            SendProgress(LoadingPhase.Plotting, 0, 0, force: true);
        }

        // Ein Punkt pro Inhalt: Bei Duplikaten wird die Datei mit dem alphabetisch kleinsten Pfad gezeigt.
        // Längere Samples als die Grenze der UI fehlen auf der Map; Samples mit unbekannter Länge bleiben drauf.
        var maxSeconds = request.MaxSampleLengthSeconds ?? double.PositiveInfinity;
        var samples = persistentData.Samples
            .Where(sample => sample.Value.ContentHash is { } hash && persistentData.AnalysisResults.ContainsKey(hash))
            .Where(sample => sample.Value.DurationSeconds is not { } seconds || seconds <= maxSeconds)
            .GroupBy(sample => sample.Value.ContentHash!)
            .Select(group => (
                File: new FileIdentifier { FullPath = group.Min(sample => sample.Key)! },
                Result: (IReadOnlyDictionary<string, double[]>)persistentData.AnalysisResults[group.Key]))
            .OrderBy(sample => sample.File)
            .ToArray();

        // Die Wichtungen der UI gelten pro Feature, BuildFeatureMatrix verteilt sie auf die Matrix-Spalten
        var (rows, columnWeights) = PlotCalculation.BuildFeatureMatrix(
            samples.Select(sample => sample.Result).ToArray(),
            request.Weights.FeatureWeights);

        // Erst standardisieren, dann wichten: Sonst würden Features mit großem Wertebereich die Abstände
        // dominieren, und die Wichtung der UI hätte kaum Einfluss
        PlotCalculation.Standardize(rows);
        PlotCalculation.ApplyWeights(rows, columnWeights);

        // NearestNeighboursCount ist uint und kann größer als int.MaxValue sein. Es werden mindestens
        // PrecomputedNeighbours Nachbarn geschickt, damit die UI die Anzahl ohne neue Karte ändern kann
        // (eine neue Karte würde UMAP neu würfeln). Die UI zeichnet davon nur so viele, wie eingestellt sind.
        var nearestNeighboursCount = (int)Math.Min(
            Math.Max(request.NearestNeighboursCount, PrecomputedNeighbours), int.MaxValue);

        // 2D-Koordinaten und Nachbarsuche sind unabhängig voneinander und laufen parallel
        var coordinatesTask = Task.Run(
            () => PlotCalculation.ReduceTo2D(rows, cancellationToken),
            cancellationToken);

        var neighboursTask = Task.Run(
            () => PlotCalculation.NearestNeighbours(
                rows, nearestNeighboursCount, cancellationToken),
            cancellationToken);

        await Task.WhenAll(coordinatesTask, neighboursTask);

        var scatterPlotData = new Dictionary<FileIdentifier, (double x, double y)>();
        var sortedDistancesPerSample = new Dictionary<FileIdentifier, (FileIdentifier, double)[]>();
        for (var i = 0; i < samples.Length; i++)
        {
            scatterPlotData[samples[i].File] = coordinatesTask.Result[i];
            sortedDistancesPerSample[samples[i].File] = neighboursTask.Result[i]
                .Select(neighbour => (samples[neighbour.Index].File, neighbour.Distance))
                .ToArray();
        }

        Send(new UpdatePlotVariables(scatterPlotData, sortedDistancesPerSample));
        plotDataChanged = false;
    }

    private void Send(IDataControl2UI message)
    {
        if (!datacontrol2ui.TryWrite(message))
        {
            // Der Channel ist unbounded (Program.cs), TryWrite scheitert also nur, wenn er geschlossen ist,
            // d. h. die UI beendet sich gerade. Erneut versuchen bringt dann nichts.
            Console.WriteLine($"Nachricht an die UI konnte nicht gesendet werden: {message.GetType().Name}");
        }
    }


    // SHA256 des Dateiinhalts als Hex-String (Standard FIPS 180-4: https://doi.org/10.6028/NIST.FIPS.180-4).
    // null, wenn die Datei gerade nicht lesbar ist (z. B. noch von einem anderen Programm geöffnet),
    // dann wird es beim nächsten Scan erneut versucht.
    // Liest nur den WAV-Header. Bei Dateien ohne gültigen Header (z. B. umbenannte MP3s) null.
    private static double? TryReadDurationSeconds(string path)
    {
        try
        {
            return _3SK.ANALYSIS.WavFileReader.ReadDuration(path).TotalSeconds;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or InvalidDataException)
        {
            return null;
        }
    }

    private static async Task<string?> TryComputeContentHashAsync(
        string path, CancellationToken cancellationToken)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var hash = await SHA256.HashDataAsync(stream, cancellationToken);
            return Convert.ToHexString(hash);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Datei konnte nicht gelesen werden: {path} ({exception.Message})");
            return null;
        }
    }
}
