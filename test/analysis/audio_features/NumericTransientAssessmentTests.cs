using _3SK.ANALYSIS;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

[Collection("Analysis")]
[Trait("UserStory", "SimilarityVisualization")]
public class NumericTransientAssessmentTests
{
    [Fact]
    public void FitsLinearProfileAndReturnsConstantFirstCoefficients()
    {
        AssertAnalyzesTo(
            [2, 3.5, 5, 6.5, 8],
            2,
            [5, 3]);
    }

    [Fact]
    public void FitsQuadraticProfile()
    {
        AssertAnalyzesTo(
            [2, 0.75, 1, 2.75, 6],
            3,
            [1, 2, 3]);
    }

    [Fact]
    public void UsesLeastSquaresAcrossAllProfilePoints()
    {
        AssertAnalyzesTo([1, 0, 3], 2, [4.0 / 3.0, 1]);
    }

    [Fact]
    public void ReducesFitOrderAndZeroFillsUnusedCoefficients()
    {
        AssertAnalyzesTo([1, 5], 4, [3, 2, 0, 0]);
    }

    [Fact]
    public void EmptyAndSinglePointProfilesPreserveRequestedCoefficientCount()
    {
        AssertAnalyzesTo([], 3, [0, 0, 0]);
        AssertAnalyzesTo([7], 3, [7, 0, 0]);
    }

    [Fact]
    public void ConstantProfileHasOnlyAConstantCoefficient()
    {
        AssertAnalyzesTo([4, 4, 4, 4], 3, [4, 0, 0]);
    }

    [Fact]
    public void RejectsZeroApproximationDegree()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new NumericTransientAssessment.Parameter
            {
                ApproximationDegree = 0
            });
    }

    [Fact]
    public void RejectsResultDimensionsTooLargeForArray()
    {
        var input = CreateInput([]);
        var parameter = new NumericTransientAssessment.Parameter
        {
            ApproximationDegree = int.MaxValue
        };

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NumericTransientAssessment.Analyze(input, parameter));
    }

    [Fact]
    public void ParameterDimensionEqualsRequestedCoefficientCount()
    {
        var parameter = new NumericTransientAssessment.Parameter
        {
            ApproximationDegree = 3
        };

        Assert.Equal(3u, parameter.GetResultDimension());
    }

    private static void AssertAnalyzesTo(
        double[] amplitudeProfile,
        uint approximationDegree,
        double[] expectedCoefficients)
    {
        var parameter = new NumericTransientAssessment.Parameter
        {
            ApproximationDegree = approximationDegree
        };
        var result = NumericTransientAssessment.Analyze(CreateInput(amplitudeProfile), parameter);

        Assert.Equal(IAudioFeature.Enum.NumericTransientAssessment, result.ResultOfFeature);
        Assert.Same(parameter, result.CreatedWithParameters);
        Assert.Equal(approximationDegree, (uint)result.ResultValues.Length);
        Assert.Equal(expectedCoefficients.Length, result.ResultValues.Length);
        for(int i = 0; i < expectedCoefficients.Length; i++)
        {
            Assert.Equal(expectedCoefficients[i], result.ResultValues[i], precision: 8);
        }
    }

    private static FeatureResult CreateInput(double[] amplitudeProfile)
    {
        uint temporalResolution = (uint)Math.Max(amplitudeProfile.Length, 1);
        return new FeatureResult
        {
            ResultOfFeature = IAudioFeature.Enum.AmplitudeProfileDiscretization,
            CreatedWithParameters = new AmplitudeProfileDiscretization.Parameter
            {
                TemporalResolution = temporalResolution
            },
            ResultValues = amplitudeProfile
        };
    }
}
