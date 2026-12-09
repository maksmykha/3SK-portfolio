using Xunit;
using _3SK.ANALYSIS;

namespace TESTS._3SK.ANALYSIS;

public sealed class FeatureTemplateTests
{
    [Fact]
    public void ConfiguredFeaturesHaveMatchingParametersAndAvailableInputs()
    {
        var available = new HashSet<IAudioFeature.Enum> { IAudioFeature.Enum.RawAudioData };
        foreach (var (feature, parameter) in FeatureTemplate.AnalysisQueue)
        {
            Assert.Contains(IAudioFeature.GetInputOf(feature), available);
            Assert.True(available.Add(feature));
            Assert.Equal(feature, parameter.GetFeature());
            Assert.InRange(parameter.GetResultDimension(), 1u, (uint)Array.MaxLength);
        }
    }
}
