using _3SK.ANALYSIS;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

[Collection("Analysis")]
[Trait("UserStory", "SimilarityVisualization")]
public class AmplitudeProfileDiscretizationTests
{
    public static readonly TheoryDataRow<uint, uint, double[], double[]>[] AnalyzeTestData =
    [
        new(
            1,
            44100,
            [],
            [0.0]
        )
        {
            TestDisplayName = "empty input"
        },
        new(
            1,
            44100,
            [0.0],
            [0.0]
        )
        {
            TestDisplayName = "zero input"
        },
        new(
            137,
            44100,
            [0.0],
            new double[137]
        )
        {
            TestDisplayName = "zero input - high resolution"
        },
        new(
            1,
            44100,
            [7.0],
            [7.0]
        )
        {
            TestDisplayName = "length 1 value"
        },
        new(
            1,
            44100,
            [7.0, 2.0],
            [(7+2)/2.0]
        )
        {
            TestDisplayName = "length 2 res 1"
        },
        new(
            2,
            44100,
            [42],
            [42,0]
        )
        {
            TestDisplayName = "length 1 res 2"
        },
        new(
            3,
            44100,
            [1,2,3,4,5],
            [(1+2)/2.0, (3+4)/2.0, 5.0]
        )
        {
            TestDisplayName = "length 5 res 3"
        },
        new(
            3,
            44100,
            [1,2,3,4,5,6,7,8,9],
            [(1+2+3)/3.0, (4+5+6)/3.0, (7+8+9)/3.0]
        )
        {
            TestDisplayName = "length 9 res 3"
        },
        new(
            3,
            44100,
            [1,2,3,4,5,6,7,8,9,10],
            [(1+2+3+4)/4.0, (5+6+7)/3.0, (8+9+10)/3.0]
        )
        {
            TestDisplayName = "length 10 res 3"
        },
    ];

    [Theory]
    [MemberData(nameof(AnalyzeTestData))]
    public void AnalyzeReturnsExpectedProfile(
        uint temporalResolution,
        uint sampleRate,
        double[] inputSamples,
        double[] expectedResultValues)
    {
        AssertAnalyzesTo(inputSamples, sampleRate, temporalResolution, expectedResultValues);
    }

    [Fact]
    public void UsesMeanAbsoluteSampleValue()
    {
        AssertAnalyzesTo([-2, 4, -6, 8], 44100, 2, [3, 7]);
    }

    [Fact]
    public void SampleRateDoesNotAffectTheProfile()
    {
        AssertAnalyzesTo([-1, 3, 7], 0, 2, [2, 7]);
    }

    [Fact]
    public void RejectsZeroTemporalResolution()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new AmplitudeProfileDiscretization.Parameter
            {
                TemporalResolution = 0
            });
    }

    [Fact]
    public void RejectsResultDimensionsTooLargeForArray()
    {
        var input = CreateInput([], 44100);
        var parameter = new AmplitudeProfileDiscretization.Parameter
        {
            TemporalResolution = uint.MaxValue
        };

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AmplitudeProfileDiscretization.Analyze(input, parameter));
    }

    private static void AssertAnalyzesTo(
        double[] samples,
        uint sampleRate,
        uint temporalResolution,
        double[] expected)
    {
        var parameter = new AmplitudeProfileDiscretization.Parameter
        {
            TemporalResolution = temporalResolution
        };

        var result = AmplitudeProfileDiscretization.Analyze(CreateInput(samples, sampleRate), parameter);
        Assert.Equal(IAudioFeature.Enum.AmplitudeProfileDiscretization, result.ResultOfFeature);
        Assert.Same(parameter, result.CreatedWithParameters);
        Assert.Equal(parameter.GetResultDimension(), (uint)result.ResultValues.Length);
        Assert.Equal(expected.Length, result.ResultValues.Length);
        for(int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], result.ResultValues[i], precision: 8);
        }
    }

    private static FeatureResult CreateInput(double[] samples, uint sampleRate)
    {
        return new FeatureResult
        {
            ResultOfFeature = IAudioFeature.Enum.RawAudioData,
            CreatedWithParameters = new RawAudioMetaDataParameters { SampleRate = sampleRate },
            ResultValues = samples
        };
    }
}