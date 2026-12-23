using _3SK.ANALYSIS;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

[Collection("Analysis")]
[Trait("UserStory", "SimilarityVisualization")]
public class SampleDurationTests
{
    private static FeatureResult Raw(int sampleCount, uint sampleRate) => new()
    {
        ResultOfFeature = IAudioFeature.Enum.RawAudioData,
        CreatedWithParameters = new RawAudioMetaDataParameters { SampleRate = sampleRate },
        ResultValues = new double[sampleCount]
    };

    [Theory]
    [InlineData(44100, 44100u, 1.0)]
    [InlineData(22050, 44100u, 0.5)]
    [InlineData(96000, 48000u, 2.0)]
    [InlineData(0, 44100u, 0.0)]
    public void LengthIsSampleCountDividedBySampleRate(int sampleCount, uint sampleRate, double expectedSeconds)
    {
        var parameter = new SampleDuration.Parameter();

        var result = SampleDuration.Analyze(Raw(sampleCount, sampleRate), parameter);

        Assert.Equal(IAudioFeature.Enum.SampleDuration, result.ResultOfFeature);
        Assert.Same(parameter, result.CreatedWithParameters);
        Assert.Equal([expectedSeconds], result.ResultValues);
    }

    [Fact]
    public void RejectsZeroSampleRate() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => SampleDuration.Analyze(Raw(10, 0), new SampleDuration.Parameter()));

    [Fact]
    public void RejectsOtherParameterTypes() =>
        Assert.Throws<ArgumentException>(() => SampleDuration.Analyze(Raw(10, 44100),
            new DominantPitchDetection.Parameter { NumberOfDominantPitches = 1 }));
}
