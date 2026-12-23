using _3SK.ANALYSIS;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

[Collection("Analysis")]
[Trait("UserStory", "SimilarityVisualization")]
public class DiscreteWaveletTransformTests
{
    [Fact]
    public void EmptyAndZeroSignalsProduceZeroValues()
    {
        AssertAnalyzesTo([], 160, 2, 2, new double[6]);
        AssertAnalyzesTo(new double[8], 160, 3, 2, new double[14]);
    }

    [Fact]
    public void ResolutionTwoProducesCoarseThenChronologicalDetailCells()
    {
        AssertAnalyzesTo(
            [1, 2, 3, 4, 5, 6, 7, 8],
            160,
            2,
            1,
            [202, 1, 1]);
    }

    [Fact]
    public void ResolutionThreeProducesCoarseToFineCells()
    {
        AssertAnalyzesTo(
            [1, 2, 3, 4, 5, 6, 7, 8],
            160,
            3,
            1,
            [194, 4, 4, 0.5, 0.5, 0.5, 0.5]);
    }

    [Fact]
    public void CorrespondingCellsAreAveragedAcrossSnippets()
    {
        var samples = new double[16];
        samples[0] = 1;
        samples[15] = 2;

        AssertAnalyzesTo(samples, 160, 2, 1, [1.25, 0.25, 1]);
    }

    [Fact]
    public void UnevenSnippetGroupsGiveRemainderToEarlierGroups()
    {
        var samples = new double[24];
        samples[0] = 1;
        samples[8] = 2;
        samples[16] = 3;

        AssertAnalyzesTo(samples, 160, 1, 2, [2.5, 9]);
    }

    [Fact]
    public void EmptySnippetGroupsAreZeroFilled()
    {
        var samples = new double[8];
        samples[0] = 2;

        AssertAnalyzesTo(samples, 160, 1, 3, [4, 0, 0]);
    }

    [Fact]
    public void RoundedFrameBoundariesAndPartialFinalFrameAreHandled()
    {
        var samples = new double[12];
        samples[5] = 1;
        samples[11] = 2;

        AssertAnalyzesTo(samples, 111, 1, 3, [1, 0, 4]);
    }

    [Fact]
    public void PartialFrameIsZeroPaddedToTheSnippetLength()
    {
        AssertAnalyzesTo(
            [1, 2, 3, 4, 5],
            160,
            2,
            1,
            [41.5, 1, 12.5]);
    }

    [Fact]
    public void UnmatchedHaarValueIsZeroPaddedAndPaddingDetailIsIgnored()
    {
        AssertAnalyzesTo(
            [1, 2, 3, 4, 5],
            100,
            2,
            1,
            [41.5, 0.5, 0.5]);
    }

    [Fact]
    public void NonDivisibleDetailCoefficientsGiveRemainderToEarlierCells()
    {
        AssertAnalyzesTo(
            [1, 0, 2, 0, 3, 0, 4, 0, 5, 0],
            200,
            2,
            1,
            [27.5, 7, 20.5]);
    }

    [Theory]
    [InlineData(1u, 1u, 1u)]
    [InlineData(2u, 1u, 3u)]
    [InlineData(3u, 2u, 14u)]
    public void ResultDimensionUsesAllWaveletCells(
        uint segmentResolution,
        uint averagedSegmentsCount,
        uint expectedDimension)
    {
        var parameter = new DiscreteWaveletTransform.Parameter
        {
            SegmentResolution = segmentResolution,
            AveragedSegmentsCount = averagedSegmentsCount
        };

        Assert.Equal(expectedDimension, parameter.GetResultDimension());
    }

    [Fact]
    public void RejectsResultDimensionsOutsideSupportedRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            var tooManyCells = new DiscreteWaveletTransform.Parameter
            {
                SegmentResolution = 33,
                AveragedSegmentsCount = 1
            };
        });

        var tooLargeForArray = new DiscreteWaveletTransform.Parameter
        {
            SegmentResolution = 1,
            AveragedSegmentsCount = uint.MaxValue
        };

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DiscreteWaveletTransform.Analyze(CreateInput([], 160), tooLargeForArray));
    }

    [Fact]
    public void RejectsZeroResolutions()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new DiscreteWaveletTransform.Parameter
            {
                SegmentResolution = 0,
                AveragedSegmentsCount = 1
            });

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new DiscreteWaveletTransform.Parameter
            {
                SegmentResolution = 1,
                AveragedSegmentsCount = 0
            });
    }

    [Fact]
    public void RejectsZeroSampleRate()
    {
        var parameter = new DiscreteWaveletTransform.Parameter
        {
            SegmentResolution = 1,
            AveragedSegmentsCount = 1
        };

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DiscreteWaveletTransform.Analyze(CreateInput([1], 0), parameter));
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
        var parameter = new DiscreteWaveletTransform.Parameter
        {
            SegmentResolution = 1,
            AveragedSegmentsCount = 1
        };

        Assert.Throws<ArgumentException>(() => DiscreteWaveletTransform.Analyze(input, parameter));
    }

    private static void AssertAnalyzesTo(
        double[] samples,
        uint sampleRate,
        uint segmentResolution,
        uint averagedSegmentsCount,
        double[] expected)
    {
        var parameter = new DiscreteWaveletTransform.Parameter
        {
            SegmentResolution = segmentResolution,
            AveragedSegmentsCount = averagedSegmentsCount
        };

        var result = DiscreteWaveletTransform.Analyze(CreateInput(samples, sampleRate), parameter);

        Assert.Equal(IAudioFeature.Enum.DiscreteWaveletTransform, result.ResultOfFeature);
        Assert.Same(parameter, result.CreatedWithParameters);
        Assert.Equal(expected.Length, result.ResultValues.Length);
        Assert.Equal(parameter.GetResultDimension(), (uint)result.ResultValues.Length);

        for (int i = 0; i < expected.Length; i++)
            Assert.Equal(expected[i], result.ResultValues[i], precision: 8);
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
