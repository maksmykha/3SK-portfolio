using Xunit;
using _3SK.ANALYSIS;

namespace TESTS._3SK.ANALYSIS;

//  test code for the class FeatureTemplate
[Collection("Analysis")]
public class FeatureTemplateTests
{
    // test if all entires of the analysis queue are consistent

    // helper to remove code duplication

    // test BuildResult
    public static TheoryData<FeatureTemplate, Dictionary<IAudioFeature.Enum, double[]>> BuildResultData => new()
    {
        // test data
        
        // empty edge case
        {
            new FeatureTemplate()
            {
                TemporaryResults = []

            },
            []
        },

        // if no feature was configured in the template
        {
            new FeatureTemplate()
            {
                TemporaryResults = new Dictionary<IAudioFeature.Enum, FeatureResult>
                {
                    {IAudioFeature.Enum.RawAudioData, new FeatureResult()
                    {
                        ResultOfFeature = IAudioFeature.Enum.RawAudioData,
                        
                        CreatedWithParameters = new RawAudioMetaDataParameters()
                        {
                            SampleRate = 44100 // typical 44.1 kHz
                        },
                        
                        ResultValues = [42.67]
                    }},
                }

            },
            []
        },
        
        // four example feature results
        {
            new FeatureTemplate()
            {
                TemporaryResults = new Dictionary<IAudioFeature.Enum, FeatureResult>
                {
                    {IAudioFeature.Enum.RawAudioData, new FeatureResult()
                    {
                        ResultOfFeature = IAudioFeature.Enum.RawAudioData,
                        
                        CreatedWithParameters = new RawAudioMetaDataParameters()
                        {
                            SampleRate = 44100 // typical 44.1 kHz
                        },
                        
                        ResultValues = [420.69]
                    }},
                    {IAudioFeature.Enum.ShortTimeFourierTransform, new FeatureResult()
                    {
                        ResultOfFeature = IAudioFeature.Enum.ShortTimeFourierTransform,
                        
                        CreatedWithParameters = new ShortTimeFourierTransform.Parameter()
                        {
                            TemporalResolution = 1,
                            FrequencyResolution = 1,
                        },
                        
                        ResultValues = [1.0]
                    }},
                    {IAudioFeature.Enum.DiscreteWaveletTransform, new FeatureResult()
                    {
                        ResultOfFeature = IAudioFeature.Enum.DiscreteWaveletTransform,
                        
                        CreatedWithParameters = new DiscreteWaveletTransform.Parameter()
                        {
                            SegmentResolution = 1,
                            AveragedSegmentsCount = 1
                        },
                        
                        ResultValues = [2.0]
                    }},
                    {IAudioFeature.Enum.DominantPitchDetection, new FeatureResult()
                    {
                        ResultOfFeature = IAudioFeature.Enum.DominantPitchDetection,
                        
                        CreatedWithParameters = new DominantPitchDetection.Parameter()
                        {
                            NumberOfDominantPitches = 1
                        },
                        
                        ResultValues = [5.0]
                    }},
                    {IAudioFeature.Enum.AmplitudeProfileDiscretization, new FeatureResult()
                    {
                        ResultOfFeature = IAudioFeature.Enum.AmplitudeProfileDiscretization,
                        
                        CreatedWithParameters = new AmplitudeProfileDiscretization.Parameter()
                        {
                            TemporalResolution = 1
                        },
                        
                        ResultValues = [3.14158]
                    }},
                }

            },
            new Dictionary<IAudioFeature.Enum, double[]>
            {
                {IAudioFeature.Enum.ShortTimeFourierTransform, [1.0]},
                {IAudioFeature.Enum.DiscreteWaveletTransform, [2.0]},
                {IAudioFeature.Enum.DominantPitchDetection, [5.0]},
                {IAudioFeature.Enum.AmplitudeProfileDiscretization, [3.14158]},
            }
        },
    };


    [Theory]
    [MemberData(nameof(BuildResultData))]
    public void TestBuildResult(FeatureTemplate tmpResultTemplate, 
                                Dictionary<IAudioFeature.Enum, double[]> expectedResultDict)
    {
        // run build result
        tmpResultTemplate.BuildResult();

        // checks

        Assert.False(tmpResultTemplate.Result.ContainsKey(IAudioFeature.Enum.RawAudioData));

        Assert.Empty(tmpResultTemplate.TemporaryResults);

        Assert.Equal(expectedResultDict, tmpResultTemplate.Result);
    }
}