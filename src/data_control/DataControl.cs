using System.Threading.Channels;
using _3SK.CONTRACTS;
using System.Security.Cryptography;

namespace _3SK.DATA_CONTROL;

/*
    Grober Grundriss der Speicherverwaltung (siehe KomponentenKommunikation.md).

    Alle Nachrichten werden nacheinander von genau einem Thread verarbeitet.
    Dadurch braucht der Zustand dieser Klasse keine Locks.

    Noch offen:
    - Channels zur Analyse (Aufträge hin, Ergebnisse zurück), sobald die Contracts dafür feststehen
    - Rescan des Sample-Ordners (inkl. Duplikaterkennung)
    - Plot-Berechnung (standardisieren, wichten, UMAP, nächste Nachbarn)
*/
public class DataControl(ChannelReader<IUI2DataControl> ui2datacontrol,
                         ChannelWriter<IDataControl2UI>  datacontrol2ui,
                         ChannelWriter<AnalyseFileRequest>? toAnalysis = null,
                         string? dataDirectory = null) // Ordner für settings.json und die 3SK-Dateien, ohne Angabe %APPDATA%/3SK
{
    // DefaultDataDirectory ist der Ordner, in dem 3SK seine Daten speichert, wenn kein anderer angegeben wird.
    public static readonly string DefaultDataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "3SK");

    // Ordner, in dem settings.json und die 3SK-Dateien liegen. Wird beim Start aus dataDirectory oder DefaultDataDirectory gesetzt.
    private readonly string dataFolder = dataDirectory ?? DefaultDataDirectory;

    // Version der Analyse. Ändert sie sich, werden gespeicherte Ergebnisse verworfen und alle Samples neu analysiert.
    // TODO: Mit dem Analyse-Team klären, woher die Version kommt (z. B. Versionsnummer oder Hash der AnalysisQueue im FeatureTemplate)
    public const string CurrentAnalysisVersion = "1";

    // Globale Einstellungen (zuletzt gewählter Ordner, UIState)
    private Settings settings = new() { SettingsFile = Settings.FileIn(dataDirectory ?? DefaultDataDirectory) };

    // 3SK-Datei des aktuell gewählten Sample-Ordners. Solange keiner gewählt ist, wird nichts gespeichert.
    private PersistentData persistentData = new();

    private readonly Dictionary<string, AnalyseFileRequest> _sentRequests = new();

    // Letzte Plot-Anfrage der UI. Ändern sich die Daten, wird der Plot mit ihrer Wichtung neu berechnet.
    private RequestPlotUpdate? lastPlotRequest;

    // Haben sich seit dem letzten Plot Samples oder Analyseergebnisse geändert?
    private bool plotDataChanged;


    // Läuft, bis die UI ihren Sender mit Complete() schließt oder abgebrochen wird.
    // Speichert beim Beenden und schließt danach den Sender zur UI.
    public async Task Run(CancellationToken cancellationToken = default)
    {
        settings = Settings.LoadOrCreate(dataFolder);

        try
        {
            // Zuletzt gewählten Ordner mit seiner 3SK-Datei wieder öffnen
            if (settings.LastSampleRoot is { } lastSampleRoot)
            {
                await OpenSampleRoot(lastSampleRoot, cancellationToken);
            }

            await ReactToCommunicationFromUI(cancellationToken);
        }
        finally
        {
            persistentData.Save();
            settings.Save();
            datacontrol2ui.TryComplete();
        }
    }

    // Abstand, in dem der Sample-Root zusätzlich zu UpdateSampleRoot geprüft wird
    private static readonly TimeSpan RescanInterval = TimeSpan.FromMinutes(5);

    // Verarbeitet die Nachrichten der UI nacheinander, bis die UI ihren Sender schließt.
    // Kommt länger keine Nachricht, wird zwischendurch der Sample-Root neu geprüft.
    // Beides passiert im selben Thread, deshalb braucht der Zustand keine Locks.
    public async Task ReactToCommunicationFromUI(CancellationToken cancellationToken)
    {
        var nextRescan = DateTime.UtcNow + RescanInterval;

        while (true)
        {
            // Auf die nächste Nachricht warten, aber höchstens bis der nächste Rescan fällig ist
            using var waitCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var timeUntilRescan = nextRescan - DateTime.UtcNow;
            waitCancellation.CancelAfter(timeUntilRescan > TimeSpan.Zero ? timeUntilRescan : TimeSpan.Zero);

            bool channelIsOpen;
            try
            {
                channelIsOpen = await ui2datacontrol.WaitToReadAsync(waitCancellation.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Rescan ist fällig
                if (persistentData.SampleRoot is { } sampleRoot)
                {
                    await RescanSampleRoot(sampleRoot, cancellationToken);
                }

                nextRescan = DateTime.UtcNow + RescanInterval;
                await SendPlotUpdateIfDataChanged(cancellationToken);
                continue;
            }

            if (!channelIsOpen)
            {
                // Die UI hat ihren Sender mit Complete() geschlossen
                return;
            }

            while (ui2datacontrol.TryRead(out var message))
            {
                await HandleMessageFromUI(message, cancellationToken);
            }

            // Erst wenn alle wartenden Nachrichten abgearbeitet sind, damit bei vielen Änderungen nur einmal gerechnet wird
            await SendPlotUpdateIfDataChanged(cancellationToken);
        }
    }

    private async Task HandleMessageFromUI(IUI2DataControl message, CancellationToken cancellationToken)
    {
        switch (message)
        {
            case UpdateSampleRoot updateSampleRootMsg:
                await OpenSampleRoot(
                    updateSampleRootMsg.SampleRootPath, cancellationToken);
                break;

            case RebaseSampleRoot rebaseSampleRootMsg:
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

                // TODO: settings.UIState mitschicken, sobald SendUIState einen UIState enthält
                Send(new SendUIState());

                break;

            case RequestPlotUpdate requestPlotUpdateMsg:

                lastPlotRequest = requestPlotUpdateMsg;

                // Wartet schon die nächste Plot-Anfrage (z. B. beim Ziehen eines Wichtungsreglers),
                // wird nur die neueste berechnet, damit UMAP nicht für veraltete Wichtungen läuft.
                if (ui2datacontrol.TryPeek(out var nextMessage) && nextMessage is RequestPlotUpdate)
                {
                    break;
                }

                await SendPlotUpdate(requestPlotUpdateMsg, cancellationToken);

                break;
        }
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
            _sentRequests.Clear();
            plotDataChanged = true;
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

        // Pfade der Samples vom alten auf den neuen Ordner umschreiben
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

        // Neuen Ordner öffnen, damit direkt damit weitergearbeitet wird
        persistentData = library;
        _sentRequests.Clear();
        plotDataChanged = true;
        settings.LastSampleRoot = newSampleRoot;
        settings.Save();

        await RescanSampleRoot(newSampleRoot, cancellationToken);
    }

    
    // Gleicht den Sample-Root mit den bekannten Samples ab: neue und geänderte Dateien werden eingetragen,
    // gelöschte entfernt.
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

        foreach (var path in Directory.EnumerateFiles(
            sampleRoot.Path, "*.wav", enumerationOptions))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var file = new FileInfo(path);
            existingFiles.Add(file.FullName);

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
                plotDataChanged = true;

                Console.WriteLine($"Neues oder geändertes Sample: {file.FullName}");
            }

            // Hash nur berechnen, wenn noch keiner vorhanden ist
            if (known.ContentHash is null)
            {
                known.ContentHash = await TryComputeContentHashAsync(
                    file.FullName, cancellationToken);

                if (known.ContentHash is not null)
                {
                    plotDataChanged = true;
                }
            }
        }

        // Gelöschte Dateien entfernen
        foreach (var path in persistentData.Samples.Keys
            .Where(path => !existingFiles.Contains(path)).ToList())
        {
            persistentData.Samples.Remove(path);
            _sentRequests.Remove(path);

            plotDataChanged = true;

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
        }

        // Identische Samples anhand ihres Inhalts erkennen
        var duplicates = persistentData.Samples
            .Where(sample => sample.Value.ContentHash is not null)
            .GroupBy(sample => sample.Value.ContentHash)
            .Where(group => group.Count() > 1);

        foreach (var group in duplicates)
        {
            var paths = group.Select(sample => sample.Key);

            Console.WriteLine($"Identische Samples: {string.Join(", ", paths)}");
        }

        // Nur Samples ohne vorhandenes Analyseergebnis zur Analyse schicken
        await SendMissingAnalysisRequests(cancellationToken);

        // Nach jedem Scan speichern, damit bei einem Absturz nicht alles verloren ist
        persistentData.Save();
    }




    // Versendet Analyseaufträge nur für Inhalte, zu denen noch kein Ergebnis vorliegt
    // und für die noch kein gültiger Auftrag verschickt wurde.
    private async Task SendMissingAnalysisRequests(
        CancellationToken cancellationToken)
    {
        if (toAnalysis is null)
        {
            return;
        }

        var pendingHashes = new HashSet<string>();

        // Bereits verschickte Aufträge prüfen
        foreach (var (path, request) in _sentRequests.ToArray())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!persistentData.Samples.TryGetValue(path, out var sample)
                || sample.ContentHash is null
                || sample.Length != request.Length
                || sample.LastWriteTimeUtc != request.LastWriteTimeUtc)
            {
                // Der Auftrag gehört zu einer gelöschten oder geänderten Datei
                _sentRequests.Remove(path);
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

            // Vorhandenes Analyseergebnis wiederverwenden
            if (persistentData.AnalysisResults.ContainsKey(hash))
            {
                continue;
            }

            // Identische Inhalte nicht mehrfach zur Analyse schicken
            if (pendingHashes.Contains(hash))
            {
                continue;
            }

            var request = new AnalyseFileRequest(
                Guid.NewGuid(),
                path,
                sample.Length,
                sample.LastWriteTimeUtc);

            await toAnalysis.WriteAsync(request, cancellationToken);

            _sentRequests[path] = request;
            pendingHashes.Add(hash);

            Console.WriteLine($"Analyseauftrag versendet: {path}");
        }
}









    // Speichert das Analyseergebnis einer Datei. Wird aufgerufen, sobald die Analyse ein Ergebnis zurückschickt.
    // Das Ergebnis gilt für alle Dateien mit demselben Inhalt.
    // TODO: Aus der Empfangsschleife aufrufen, sobald es die Antwort-Nachricht der Analyse gibt
    public void StoreAnalysisResult(string fullPath, IReadOnlyDictionary<string, double[]> result)
    {
        if (!persistentData.Samples.TryGetValue(fullPath, out var sample) || sample.ContentHash is null)
        {
            Console.WriteLine($"Ergebnis für unbekannte Datei ignoriert: {fullPath}");
            return;
        }

        // Kopie, damit spätere Änderungen beim Absender die gespeicherten Daten nicht verändern
        persistentData.AnalysisResults[sample.ContentHash] =
            result.ToDictionary(feature => feature.Key, feature => feature.Value.ToArray());
        plotDataChanged = true;
    }

    // Schickt der UI von sich aus neue Plot-Daten, wenn sich seit dem letzten Plot etwas geändert hat.
    // Verwendet Wichtung und Nachbaranzahl der letzten Plot-Anfrage. Hat die UI noch nie angefragt, passiert nichts.
    private async Task SendPlotUpdateIfDataChanged(CancellationToken cancellationToken)
    {
        if (plotDataChanged && lastPlotRequest is not null)
        {
            await SendPlotUpdate(lastPlotRequest, cancellationToken);
        }
    }

    private async Task SendPlotUpdate(RequestPlotUpdate request, CancellationToken cancellationToken)
    {
        // Ein Punkt pro Inhalt: Bei Duplikaten wird die Datei mit dem alphabetisch kleinsten Pfad gezeigt
        var samples = persistentData.Samples
            .Where(sample => sample.Value.ContentHash is { } hash && persistentData.AnalysisResults.ContainsKey(hash))
            .GroupBy(sample => sample.Value.ContentHash!)
            .Select(group => (
                File: new FileIdentifier { FullPath = group.Min(sample => sample.Key)! },
                Result: (IReadOnlyDictionary<string, double[]>)persistentData.AnalysisResults[group.Key]))
            .OrderBy(sample => sample.File)
            .ToArray();

        // Übernimmt die von der UI gewählten Wichtungen
        var (rows, columnWeights) = PlotCalculation.BuildFeatureMatrix(
            samples.Select(sample => sample.Result).ToArray(),
            request.Weights.FeatureWeights);

        // Standardisiert die Features und wendet die Wichtungen an    
        PlotCalculation.Standardize(rows);
        PlotCalculation.ApplyWeights(rows, columnWeights);

        // 2D-Koordinaten und Nachbarsuche sind unabhängig voneinander und laufen parallel.
        var nearestNeighboursCount = (int)Math.Min(
            request.NearestNeighboursCount, int.MaxValue);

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
            // if writing did not work, trying again or something else can be handled here
            Console.WriteLine($"Nachricht an die UI konnte nicht gesendet werden: {message.GetType().Name}");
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
