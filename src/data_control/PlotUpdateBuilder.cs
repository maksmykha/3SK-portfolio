using _3SK.CONTRACTS;

namespace _3SK.DATA_CONTROL;

// Baut aus der Bibliothek und einer Plot-Anfrage der UI die Nachricht UpdatePlotVariables.
// Die eigentlichen Rechenschritte stehen in PlotCalculation.
internal static class PlotUpdateBuilder
{
    public static async Task<UpdatePlotVariables> BuildAsync(PersistentData library, RequestPlotUpdate request,
                                                             uint minimumNeighbours, CancellationToken cancellationToken)
    {
        // Ein Punkt pro Inhalt: Bei Duplikaten wird die Datei mit dem alphabetisch kleinsten Pfad gezeigt.
        // Längere Samples als die Grenze der UI fehlen auf der Map; Samples mit unbekannter Länge bleiben drauf.
        var maxSeconds = request.MaxSampleLengthSeconds ?? double.PositiveInfinity;
        var samples = library.Samples
            .Where(sample => sample.Value.ContentHash is { } hash && library.AnalysisResults.ContainsKey(hash))
            .Where(sample => sample.Value.DurationSeconds is not { } seconds || seconds <= maxSeconds)
            .GroupBy(sample => sample.Value.ContentHash!)
            .Select(group => (
                File: new FileIdentifier { FullPath = group.Min(sample => sample.Key)! },
                Result: (IReadOnlyDictionary<string, double[]>)library.AnalysisResults[group.Key]))
            .OrderBy(sample => sample.File)
            .ToArray();

        // Die Wichtungen der UI gelten pro Feature, BuildFeatureMatrix verteilt sie auf die Matrix-Spalten
        // Werte aufbereiten (z. B. Hz in Oktaven) und jedes Feature unabhängig von seiner Länge gleich gewichten, siehe FeatureScaling
        var prepared = samples.Select(sample => FeatureScaling.Prepare(sample.Result)).ToArray();
        var (rows, columnWeights) = PlotCalculation.BuildFeatureMatrix(
            prepared,
            FeatureScaling.Weights(prepared, request.Weights.FeatureWeights));

        // Erst standardisieren, dann wichten: Sonst würden Features mit großem Wertebereich die Abstände
        // dominieren, und die Wichtung der UI hätte kaum Einfluss
        PlotCalculation.Standardize(rows);
        PlotCalculation.ApplyWeights(rows, columnWeights);

        // NearestNeighboursCount ist uint und kann größer als int.MaxValue sein. Es werden mindestens
        // minimumNeighbours Nachbarn geschickt, damit die UI die Anzahl ohne neue Karte ändern kann
        // (eine neue Karte würde UMAP neu würfeln). Die UI zeichnet davon nur so viele, wie eingestellt sind.
        var nearestNeighboursCount = (int)Math.Min(
            Math.Max(request.NearestNeighboursCount, minimumNeighbours), int.MaxValue);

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

        return new UpdatePlotVariables(scatterPlotData, sortedDistancesPerSample);
    }
}
