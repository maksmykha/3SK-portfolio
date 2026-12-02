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

        var (_, columnWeights) = PlotCalculation.BuildFeatureMatrix(results, new Dictionary<string, double> { ["B"] = 3 });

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

        var neighbours = PlotCalculation.NearestNeighbours(rows, k: 1);

        Assert.Equal([(1, 1.0)], neighbours[0]);
        Assert.Equal([(0, 1.0)], neighbours[1]);
        Assert.Equal([(1, 9.0)], neighbours[2]);
    }

    [Fact]
    public void NearestNeighboursCountIsClampedToNumberOfOtherSamples()
    {
        double[][] rows = [[0], [1]];

        var neighbours = PlotCalculation.NearestNeighbours(rows, k: 10);

        Assert.Single(neighbours[0]);
        Assert.Single(neighbours[1]);
    }
}
