using System.Diagnostics;
using _3SK.ANALYSIS;
using _3SK.CONTRACTS;

namespace _3SK.DATA_CONTROL;

public partial class DataControl
{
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

    private async Task OpenSampleRoot(FolderPath sampleRoot, CancellationToken cancellationToken)
    {
        if (!sampleRoot.Exists)
        {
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
            analysisBatchTimer = null;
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
            await OpenSampleRoot(newSampleRoot, cancellationToken);
            return;
        }

        // Ohne alte Bibliothek wird der Zielordner normal geöffnet, damit Pfad und Inhalt der UI übereinstimmen.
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

        // Die UI kann den Zielordner anschließend als eigene Bibliothek öffnen.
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
        analysisBatchTimer = null;
        MarkDataChanged();
        settings.LastSampleRoot = newSampleRoot;
        settings.Save();

        await RescanSampleRoot(newSampleRoot, cancellationToken);
    }

    // Der Scan erkennt geänderte Dateien zuerst an Größe und Änderungszeit. Nur fehlende
    // Metadaten werden nachgelesen, damit ein periodischer Scan nicht alle WAV-Dateien öffnen muss.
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
        var phaseTimer = Stopwatch.StartNew();

        var longMp3sSeen = new HashSet<string>();
        foreach (var path in SampleFileScanner.EnumerateSamplePaths(sampleRoot.Path))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var file = new FileInfo(path);
            // Zu lange MP3s (meist ganze Songs oder Loops) zählen wie nicht vorhanden;
            // schon aufgenommene fallen unten heraus
            if (Mp3AudioReader.IsMp3(path))
            {
                var tooLong = LongMp3Filter.IsTooLong(persistentData, file, out var newEntry);
                libraryChanged |= newEntry;
                if (tooLong)
                {
                    longMp3sSeen.Add(file.FullName);
                    continue;
                }
            }

            existingFiles.Add(file.FullName);

            progress.SendIfActive(LoadingPhase.Scanning, existingFiles.Count, 0);

            if (persistentData.RecordFile(file, out var known))
            {
                MarkDataChanged();

                Console.WriteLine($"Neues oder geändertes Sample: {file.FullName}");
            }

            // Fehlende Werte werden nach einem Lesefehler erneut versucht. Ältere Bibliotheken
            // können bereits einen Hash haben, obwohl die Dauer noch fehlt.
            if (known.ContentHash is null || known.DurationSeconds is null)
            {
                filesToHash.Add((file.FullName, known));
            }
        }

        Console.WriteLine($"[Laufzeit] Dateisuche ({existingFiles.Count} Sample-Dateien): {phaseTimer.Elapsed.TotalMilliseconds:F1} ms");
        if (filesToHash.Count > 0)
        {
            progress.SendIfActive(LoadingPhase.Hashing, 0, filesToHash.Count, force: true);
        }

        phaseTimer.Restart();
        Action<int>? reportHashingProgress = progress.IsActive
            ? completed => Send(new SendLoadingProgress(LoadingPhase.Hashing, completed, filesToHash.Count))
            : null;
        if (await SampleFileScanner.FillMissingDetailsAsync(filesToHash, reportHashingProgress, cancellationToken))
        {
            MarkDataChanged();
        }

        if (filesToHash.Count > 0)
        {
            Console.WriteLine($"[Laufzeit] Hashing und Dauer ({filesToHash.Count} Dateien geprüft): {phaseTimer.Elapsed.TotalMilliseconds:F1} ms");
        }

        // Gelöschte lange MP3s nicht ewig mitschleppen
        foreach (var path in persistentData.LongMp3s.Keys.Where(path => !longMp3sSeen.Contains(path)).ToList())
        {
            persistentData.LongMp3s.Remove(path);
            libraryChanged = true;
        }

        foreach (var path in persistentData.RemoveSamplesNotIn(existingFiles))
        {
            analysisRequests.Forget(path);

            MarkDataChanged();

            Console.WriteLine($"Sample entfernt: {path}");
        }

        // Den Dateityp-Filter bietet die UI nur an, wenn es beides gibt
        var hasMp3 = persistentData.Samples.Keys.Any(Mp3AudioReader.IsMp3);
        var mixed = hasMp3 && persistentData.Samples.Keys.Any(path => !Mp3AudioReader.IsMp3(path));
        if (mixed != hasWavAndMp3)
        {
            hasWavAndMp3 = mixed;
            Send(new SendMixedSampleTypes(mixed));
        }

        if (persistentData.RemoveUnusedResults())
        {
            libraryChanged = true;
        }

        foreach (var group in DuplicateFiles.FindGroups(persistentData.Samples))
        {
            Console.WriteLine($"Identische Samples: {string.Join(", ", group)}");
        }

        phaseTimer.Restart();
        analysisRequests.ScheduleMissing(persistentData.Samples, persistentData.AnalysisResults, cancellationToken);
        if (analysisRequests.HasPending)
        {
            analysisBatchTimer ??= phaseTimer;
        }
        else
        {
            ReportCompletedAnalysisBatch();
        }

        SaveLibraryIfChanged();
    }
}
