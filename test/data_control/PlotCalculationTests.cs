
using _3SK.DATA_CONTROL;
using Xunit;

namespace TESTS._3SK.DATACONTROL;

public sealed class PlotCalculationTests
{
    [Fact]
    public void FeatureMatrixSortsFeaturesAndFillsMissingValuesWithZero()
    {
        IReadOnlyDictionary<string, double[]>[] results =
        [
            new Dictionary<string, double[]> { ["B"] = [1, 2], ["A"] = [7] },
            new Dictionary<string, double[]> { ["B"] = [5] },
        ];

        var (rows, columnWeights) = PlotCalculation.BuildFeatureMatrix(results);

        // Spalten: A, B[0], B[1]
        Assert.Equal([7, 1, 2], rows[0]);
        Assert.Equal([0, 5, 0], rows[1]);
        Assert.Equal([1, 1, 1], columnWeights);
    }

    [Fact]
    public void FeatureWeightsApplyToAllColumnsOfTheirFeature()
    {
        IReadOnlyDictionary<string, double[]>[] results =
        [
            new Dictionary<string, double[]> { ["A"] = [1], ["B"] = [1, 2] },
        ];

        var (_, columnWeights) = PlotCalculation.BuildFeatureMatrix(
            results, new Dictionary<string, double> { ["B"] = 3 });

        Assert.Equal([1, 3, 3], columnWeights);
    }

    [Fact]
    public void StandardizeGivesMeanZeroAndVarianceOne()
    {
        double[][] rows = [[1, 5], [2, 5], [3, 5]];

        PlotCalculation.Standardize(rows);

        Assert.Equal(0, rows.Average(row => row[0]), 12);
        Assert.Equal(1, rows.Average(row => row[0] * row[0]), 12);

        // Konstante Spalte wird zu 0 statt durch 0 zu teilen
        Assert.All(rows, row => Assert.Equal(0, row[1]));
    }

    [Fact]
    public void NearestNeighboursAreSortedAndLimitedToK()
    {
        // 0 und 1 liegen dicht beieinander, 2 weit weg
        double[][] rows = [[0, 0], [1, 0], [10, 0]];

        var neighbours = PlotCalculation.NearestNeighbours(
            rows, k: 1, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal([(1, 1.0)], neighbours[0]);
        Assert.Equal([(0, 1.0)], neighbours[1]);
        Assert.Equal([(1, 9.0)], neighbours[2]);
    }

    [Fact]
    public void NearestNeighboursCountIsClampedToNumberOfOtherSamples()
    {
        double[][] rows = [[0], [1]];

        var neighbours = PlotCalculation.NearestNeighbours(
            rows, k: 10, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Single(neighbours[0]);
        Assert.Single(neighbours[1]);
    }

    [Fact]
    [Trait("UserStory", "SimilarityVisualization")]
    public void ReduceTo2DReturnsValidCoordinatesForEverySample()
    {
        double[][] rows =
        [
            [0.2, 0.8, 0.4, 0.1, 0.6],
            [0.3, 0.7, 0.4, 0.2, 0.6],
            [0.8, 0.1, 0.9, 0.5, 0.2],
            [0.9, 0.3, 0.1, 0.8, 0.9],
        ];

        var coordinates = PlotCalculation.ReduceTo2D(
            rows, cancellationToken: TestContext.Current.CancellationToken);

        // Für jedes Sample muss eine gültige Koordinate vorliegen
        Assert.Equal(rows.Length, coordinates.Length);

        Assert.All(coordinates, point =>
        {
            Assert.True(double.IsFinite(point.x));
            Assert.True(double.IsFinite(point.y));
        });
    }

    [Fact]
    public void ReduceTo2DReturnsEmptyArrayForEmptyLibrary()
    {
        double[][] rows = [];

        var coordinates = PlotCalculation.ReduceTo2D(
            rows, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(coordinates);
    }

    [Fact]
    public void ReduceTo2DPlacesSingleSampleAtOrigin()
    {
        double[][] rows = [[0.2, 0.5, 0.8]];

        var coordinates = PlotCalculation.ReduceTo2D(
            rows, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Single(coordinates);
        Assert.Equal((0.0, 0.0), coordinates[0]);
    }

    [Fact]
    [Trait("UserStory", "SimilarityVisualization")]
    public void ReduceTo2DPreservesDistanceBetweenTwoSamples()
    {
        double[][] rows = [[0, 0, 0], [3, 4, 0]];

        var coordinates = PlotCalculation.ReduceTo2D(
            rows, cancellationToken: TestContext.Current.CancellationToken);

        // Bei zwei Samples wird der euklidische Abstand verwendet
        Assert.Equal([(0.0, 0.0), (5.0, 0.0)], coordinates);
    }

    [Fact]
    public void ReduceTo2DPlacesSamplesWithoutFeaturesAtOrigin()
    {
        double[][] rows = [[], [], []];

        var coordinates = PlotCalculation.ReduceTo2D(
            rows, cancellationToken: TestContext.Current.CancellationToken);

        // Ohne Features können die Samples nicht unterschieden werden
        Assert.Equal(rows.Length, coordinates.Length);
        Assert.All(coordinates, point => Assert.Equal((0.0, 0.0), point));
    }

    [Fact]
    public void ReduceTo2DDoesNotModifyFeatureMatrix()
    {
        double[][] rows =
        [
            [0.2, 0.8, 0.4],
            [0.3, 0.7, 0.5],
            [0.8, 0.1, 0.9],
            [0.9, 0.3, 0.1],
        ];

        var originalRows = rows.Select(row => row.ToArray()).ToArray();

        PlotCalculation.ReduceTo2D(
            rows, cancellationToken: TestContext.Current.CancellationToken);

        // Die Nachbarberechnung verwendet dieselbe Feature-Matrix
        for (var i = 0; i < rows.Length; i++)
        {
            Assert.Equal(originalRows[i], rows[i]);
        }
    }

    [Fact]
    public void ReduceTo2DThrowsWhenCancellationIsRequested()
    {
        double[][] rows =
        [
            [0.2, 0.5, 0.8],
            [0.4, 0.3, 0.7],
            [0.9, 0.1, 0.2],
        ];

        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        // Eine bereits abgebrochene Berechnung darf nicht gestartet werden
        Assert.Throws<OperationCanceledException>(() =>
        {
            PlotCalculation.ReduceTo2D(rows, cancellationSource.Token);
        });
    }

    [Fact]
    public void NearestNeighboursThrowsWhenCancellationIsRequested()
    {
        double[][] rows = [[0.2, 0.5], [0.4, 0.3]];

        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
        {
            PlotCalculation.NearestNeighbours(
                rows, k: 1, cancellationToken: cancellationSource.Token);
        });
    }


    [Fact]
    public void ApplyWeightsMultipliesFeatureValuesByTheirWeights()
    {
        double[][] rows = [[1, 2, 3], [4, 5, 6]];
        double[] columnWeights = [2, 0.5, 0];

        PlotCalculation.ApplyWeights(rows, columnWeights);

        Assert.Equal([2, 1, 0], rows[0]);
        Assert.Equal([8, 2.5, 0], rows[1]);
    }

    [Fact]
    public void NearestNeighboursKeepsClosestCandidates()
    {
        double[][] rows = [[0], [10], [3], [8], [1], [2]];

        var neighbours = PlotCalculation.NearestNeighbours(
            rows, k: 3, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(
            [(4, 1.0), (5, 2.0), (2, 3.0)],
            neighbours[0]);
    }

    [Fact]
    public void NearestNeighboursReturnsEmptyListsForZeroK()
    {
        double[][] rows = [[0], [1], [2]];

        var neighbours = PlotCalculation.NearestNeighbours(
            rows, k: 0, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(rows.Length, neighbours.Length);
        Assert.All(neighbours, row => Assert.Empty(row));
    }

    [Fact]
    public void NearestNeighboursOrdersEqualDistancesByIndex()
    {
        double[][] rows = [[0], [-1], [1], [2]];

        var neighbours = PlotCalculation.NearestNeighbours(
            rows, k: 2, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(
            [(1, 1.0), (2, 1.0)],
            neighbours[0]);
    }

    // Dieselben Daten müssen dieselbe Karte ergeben. Sonst ordnet jede automatische Neuberechnung
    // (z. B. nach einem Rescan) die Samples neu an, während der Nutzer gerade zoomt.
    [Fact]
    [Trait("UserStory", "SimilarityVisualization")]
    public void ReduceTo2DIsReproducibleForTheSameData()
    {
        var random = new Random(7);
        var rows = Enumerable.Range(0, 60)
            .Select(_ => Enumerable.Range(0, 8).Select(_ => random.NextDouble()).ToArray())
            .ToArray();

        var cancellationToken = TestContext.Current.CancellationToken;
        var first = PlotCalculation.ReduceTo2D(rows, cancellationToken);
        var second = PlotCalculation.ReduceTo2D(rows, cancellationToken);

        Assert.Equal(first, second);
    }
}
