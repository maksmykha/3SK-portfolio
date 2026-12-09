using _3SK.DATA_CONTROL;
using Xunit;

namespace TESTS._3SK.DATA_CONTROL;

public class FeatureScalingTests
{
    // Gleiche Tonhöhen-Schritte (Oktaven) ergeben gleiche Abstände, egal ob tief oder hoch
    [Fact]
    public void PitchesAreComparedInOctaves()
    {
        var low = FeatureScaling.Prepare(new Dictionary<string, double[]> { ["DominantPitchDetection"] = [40, 80] });
        var high = FeatureScaling.Prepare(new Dictionary<string, double[]> { ["DominantPitchDetection"] = [1000, 2000] });

        var lowStep = low["DominantPitchDetection"][1] - low["DominantPitchDetection"][0];
        var highStep = high["DominantPitchDetection"][1] - high["DominantPitchDetection"][0];
        Assert.Equal(1.0, lowStep, 10);
        Assert.Equal(1.0, highStep, 10);
    }

    [Fact]
    public void MissingPitchAndZeroLengthStayFinite()
    {
        var prepared = FeatureScaling.Prepare(new Dictionary<string, double[]>
        {
            ["DominantPitchDetection"] = [0],
            ["SampleDuration"] = [0],
            ["DiscreteWaveletTransform"] = [0],
        });

        Assert.All(prepared.Values.SelectMany(values => values), value => Assert.True(double.IsFinite(value)));
    }

    [Fact]
    public void UnknownFeaturesAreLeftUnchanged()
    {
        double[] values = [-3, 5];

        var prepared = FeatureScaling.Prepare(new Dictionary<string, double[]> { ["Something"] = values });

        Assert.Equal(values, prepared["Something"]);
    }

    // Ein Feature mit vielen Werten zählt bei gleichem Gewicht nicht mehr als eines mit einem Wert
    [Fact]
    public void WeightsAreDividedByTheSquareRootOfTheFeatureLength()
    {
        IReadOnlyDictionary<string, double[]>[] results =
        [
            new Dictionary<string, double[]> { ["A"] = [1, 2, 3, 4], ["B"] = [1] }
        ];

        var weights = FeatureScaling.Weights(results, new Dictionary<string, double> { ["B"] = 3 });

        Assert.Equal(0.5, weights["A"], 10);
        Assert.Equal(3.0, weights["B"], 10);
    }
}
