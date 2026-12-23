using System.Diagnostics;
using _3SK.ANALYSIS;
using _3SK.CONTRACTS;

namespace _3SK.DATA_CONTROL;

// Baut aus der Bibliothek und einer Plot-Anfrage der UI die Nachricht UpdatePlotVariables.
// Die eigentlichen Rechenschritte stehen in PlotCalculation.
internal static class PlotUpdateBuilder
{
    public static async Task<UpdatePlotVariables> BuildAsync(PersistentData library, RequestPlotUpdate request,
                                                             uint minimumNeighbours, CancellationToken cancellationToken)
    {
        var total = Stopwatch.StartNew();
        // Ein Punkt pro Inhalt: Bei Duplikaten wird die Datei mit dem alphabetisch kleinsten Pfad gezeigt.
        // Längere Samples als die Grenze der UI fehlen auf der Map; Samples mit unbekannter Länge bleiben drauf.
        var maxSeconds = request.MaxSampleLengthSeconds ?? double.PositiveInfinity;
        // Der Dateityp-Filter gilt nur, wenn es WAVs und MP3s gibt; nur dann zeigt ihn die UI auch an. Sonst
        // würde eine Wahl aus einem anderen Ordner (z. B. WAV aus) hier die ganze Karte leeren, weil DataControl
        // nach einem Ordnerwechsel mit der letzten Anfrage neu rechnet.
        var filterTypes = HasWavAndMp3(library);
        var samples = library.Samples
            .Where(sample => sample.Value.ContentHash is { } hash && library.AnalysisResults.ContainsKey(hash))
            .Where(sample => sample.Value.DurationSeconds is not { } seconds || seconds <= maxSeconds)
            // Ausgeblendete Dateitypen (WAV/MP3) fehlen auf der Karte und bei den Nachbarn
            .Where(sample => !filterTypes || (Mp3AudioReader.IsMp3(sample.Key) ? request.ShowMp3 : request.ShowWav))
            .GroupBy(sample => sample.Value.ContentHash!)
            .Select(group => (
                File: new FileIdentifier { FullPath = group.Min(sample => sample.Key)! },
                Result: (IReadOnlyDictionary<string, double[]>)library.AnalysisResults[group.Key]))
            .OrderBy(sample => sample.File)
            .ToArray();

        // Die Gewichtung gilt je Merkmal. FeatureScaling bereitet die Werte auf und berücksichtigt
        // bei der Verteilung des Gewichts, wie viele Spalten ein Merkmal belegt.
        var prepared = samples.Select(sample => FeatureScaling.Prepare(sample.Result)).ToArray();
        var (rows, columnWeights) = PlotCalculation.BuildFeatureMatrix(
            prepared,
            FeatureScaling.Weights(prepared, request.Weights.FeatureWeights));

        // Erst standardisieren, dann wichten: Sonst würden Features mit großem Wertebereich die Abstände
        // dominieren, und die Wichtung der UI hätte kaum Einfluss
        PlotCalculation.Standardize(rows);
        PlotCalculation.ApplyWeights(rows, columnWeights);

        // Ein Vorrat an Nachbarn erlaubt Änderungen der Anzeige ohne erneute UMAP-Berechnung.
        // Vor dem Cast an die von der Nachbarsuche unterstützte int-Obergrenze anpassen.
        var nearestNeighboursCount = (int)Math.Min(
            Math.Max(request.NearestNeighboursCount, minimumNeighbours), int.MaxValue);
        var preparationTime = total.Elapsed;

        // 2D-Koordinaten und Nachbarsuche sind unabhängig voneinander und laufen parallel
        var coordinatesTask = Task.Run(
            () => Measure(() => PlotCalculation.ReduceTo2D(rows, cancellationToken)),
            cancellationToken);

        var neighboursTask = Task.Run(
            () => Measure(() => PlotCalculation.NearestNeighbours(rows, nearestNeighboursCount, cancellationToken)),
            cancellationToken);

        await Task.WhenAll(coordinatesTask, neighboursTask);
        var (coordinates, umapTime) = coordinatesTask.Result;
        var (neighbours, neighbourTime) = neighboursTask.Result;

        var scatterPlotData = new Dictionary<FileIdentifier, (double x, double y)>();
        var sortedDistancesPerSample = new Dictionary<FileIdentifier, (FileIdentifier, double)[]>();
        for (var i = 0; i < samples.Length; i++)
        {
            scatterPlotData[samples[i].File] = coordinates[i];
            sortedDistancesPerSample[samples[i].File] = neighbours[i]
                .Select(neighbour => (samples[neighbour.Index].File, neighbour.Distance))
                .ToArray();
        }

        Console.WriteLine($"[Laufzeit] Karte ({samples.Length} Punkte): Vorbereitung {preparationTime.TotalMilliseconds:F1} ms, "
            + $"UMAP {umapTime.TotalMilliseconds:F1} ms, Nachbarsuche {neighbourTime.TotalMilliseconds:F1} ms, "
            + $"gesamt {total.Elapsed.TotalMilliseconds:F1} ms");

        return new UpdatePlotVariables(scatterPlotData, sortedDistancesPerSample);
    }

    public static bool HasWavAndMp3(PersistentData library) =>
        library.Samples.Keys.Any(Mp3AudioReader.IsMp3) && library.Samples.Keys.Any(path => !Mp3AudioReader.IsMp3(path));

    private static (T Result, TimeSpan Elapsed) Measure<T>(Func<T> calculate)
    {
        var timer = Stopwatch.StartNew();
        var result = calculate();
        return (result, timer.Elapsed);
    }
}
