using _3SK.ANALYSIS;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

[Collection("Analysis")]
[Trait("UserStory", "SimilarityVisualization")]
public class DominantPitchDetectionTests
{
    public static readonly TheoryDataRow<uint, uint, double[], double[]>[] AnalyzeTestData =
    [
        new(
            3,
            44100,
            [],
            [0.0, 0.0, 0.0]
        )
        {
            TestDisplayName = "empty input"
        },
        new(
            3,
            44100,
            [0.0],
            [0.0, 0.0, 0.0]
        )
        {
            TestDisplayName = "silent input"
        },

        new(
            2,
            2000,
            [5, 7, 5, 3],
            [500, 0]
        )
        {
            TestDisplayName = "excludes DC and Nyquist, then zero-fills"
        },

        new(
            2,
            128,
            [2, 8, 2, -4],
            [32, 0]
        )
        {
            TestDisplayName = "returns the strongest available positive frequency"
        },

        new(
            3,
            8000,
            [2, 8, 2, -4],
            [2000, 0, 0]
        )
        {
            TestDisplayName = "zero-fills when fewer pitches are available"
        },
    ];

    [Theory]
    [MemberData(nameof(AnalyzeTestData))]
    public void TestDPDAnalyze(uint     numberOfDominantPitches,
                               uint     sampleRate,
                               double[] inputSamples,
                               double[] expectedResultValues)
    {
        var inputParams = new DominantPitchDetection.Parameter
        {
            NumberOfDominantPitches = numberOfDominantPitches
        };

        var input = CreateInput(inputSamples, sampleRate);

        AssertAnalyzesTo(input, inputParams, expectedResultValues);
    }

    [Fact]
    public void RanksPositiveFrequencyBinsByMagnitudeAndExcludesDc()
    {
        var samples = Enumerable.Range(0, 8)
            .Select(sampleIndex =>
                5.0
                + Math.Cos(2.0 * Math.PI * sampleIndex / 8)
                + 3.0 * Math.Cos(4.0 * Math.PI * sampleIndex / 8)
                + 2.0 * Math.Cos(6.0 * Math.PI * sampleIndex / 8))
            .ToArray();

        AssertAnalyzesTo(samples, 800, 3, [200, 300, 100]);
    }

    [Fact]
    public void EqualMagnitudeBinsAreOrderedByLowerFrequencyFirst()
    {
        AssertAnalyzesTo([1, 0, 0, 0, 0, 0, 0, 0], 800, 3, [100, 200, 300]);
    }

    [Fact]
    public void ExcludesNyquistFrequency()
    {
        AssertAnalyzesTo([1, -1, 1, -1], 800, 2, [0, 0]);
    }

    [Fact]
    public void OddLengthInputIncludesItsHighestPositiveFrequencyBin()
    {
        AssertAnalyzesTo([1, 0, 0, 0, 0], 1000, 2, [200, 400]);
    }

    [Fact]
    public void RejectsZeroPitchCount()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new DominantPitchDetection.Parameter
            {
                NumberOfDominantPitches = 0
            });
    }

    [Fact]
    public void RejectsZeroSampleRate()
    {
        var parameter = new DominantPitchDetection.Parameter
        {
            NumberOfDominantPitches = 1
        };

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DominantPitchDetection.Analyze(CreateInput([1], 0), parameter));
    }

    [Fact]
    public void RejectsNonRawAudioMetadata()
    {
        var input = new FeatureResult
        {
            ResultOfFeature = IAudioFeature.Enum.RawAudioData,
            CreatedWithParameters = new RawAudioMetadataWithIncompatibleType(),
            ResultValues = []
        };
        var parameter = new DominantPitchDetection.Parameter
        {
            NumberOfDominantPitches = 1
        };

        Assert.Throws<ArgumentException>(() => DominantPitchDetection.Analyze(input, parameter));
    }

    [Fact]
    public void RejectsResultDimensionsTooLargeForArray()
    {
        var input = CreateInput([], 44100);
        var parameter = new DominantPitchDetection.Parameter
        {
            NumberOfDominantPitches = uint.MaxValue
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => DominantPitchDetection.Analyze(input, parameter));
    }

    private static void AssertAnalyzesTo(
        double[] samples,
        uint sampleRate,
        uint numberOfDominantPitches,
        double[] expected)
    {
        var parameter = new DominantPitchDetection.Parameter
        {
            NumberOfDominantPitches = numberOfDominantPitches
        };

        AssertAnalyzesTo(CreateInput(samples, sampleRate), parameter, expected);
    }

    private static void AssertAnalyzesTo(
        FeatureResult input,
        DominantPitchDetection.Parameter parameter,
        double[] expected)
    {
        var result = DominantPitchDetection.Analyze(input, parameter);
        Assert.Equal(IAudioFeature.Enum.DominantPitchDetection, result.ResultOfFeature);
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

    private sealed class RawAudioMetadataWithIncompatibleType : IFeatureParameter
    {
        public IAudioFeature.Enum GetFeature() => IAudioFeature.Enum.RawAudioData;

        public uint GetResultDimension() => 0;
    }
}
