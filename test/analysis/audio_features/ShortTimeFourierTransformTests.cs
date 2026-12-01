using _3SK.ANALYSIS;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

//  test code for the class ShortTimeFourierTransform
[Collection("Analysis")]
public class ShortTimeFourierTransformTests
{

    public static readonly TheoryData<ShortTimeFourierTransform.Parameter, FeatureResult, double[]> AnalyzeTestData = new()
    {
        // test data

        // empty case
        {
            new ShortTimeFourierTransform.Parameter()
            {
                TemporalResolution = 1,
                FrequencyResolution = 1
            },

            new FeatureResult()
            {
                ResultOfFeature = IAudioFeature.Enum.RawAudioData,

                CreatedWithParameters = new RawAudioMetaDataParameters()
                {
                    SampleRate = 44100 // typical 44.1 kHz
                },

                ResultValues = []
            },

            [0.0]
        },

        // empty case - high resolutions
        {
            new ShortTimeFourierTransform.Parameter()
            {
                TemporalResolution = 100,
                FrequencyResolution = 100
            },

            new FeatureResult()
            {
                ResultOfFeature = IAudioFeature.Enum.RawAudioData,

                CreatedWithParameters = new RawAudioMetaDataParameters()
                {
                    SampleRate = 44100 // typical 44.1 kHz
                },

                ResultValues = []
            },

            new double[100*100]
        },

        // length 1 zero case
        {
            new()
            {
                TemporalResolution = 1,
                FrequencyResolution = 1
            },

            new FeatureResult()
            {
                ResultOfFeature = IAudioFeature.Enum.RawAudioData,

                CreatedWithParameters = new RawAudioMetaDataParameters()
                {
                    SampleRate = 44100 // typical 44.1 kHz
                },

                ResultValues = [0.0]
            },

            [0.0]
        },

        // length 1 value case
        {
            new()
            {
                TemporalResolution = 1,
                FrequencyResolution = 1
            },

            new FeatureResult()
            {
                ResultOfFeature = IAudioFeature.Enum.RawAudioData,

                CreatedWithParameters = new RawAudioMetaDataParameters()
                {
                    SampleRate = 44100 // typical 44.1 kHz
                },

                ResultValues = [4.0]
            },

            [0.0] // only not 4.0 because frequencies below 20Hz are ignored
        },

        // length 1 value case low sample rate to get value over midpass filter
        {
            new()
            {
                TemporalResolution = 1,
                FrequencyResolution = 1
            },

            new FeatureResult()
            {
                ResultOfFeature = IAudioFeature.Enum.RawAudioData,

                CreatedWithParameters = new RawAudioMetaDataParameters()
                {
                    SampleRate = 20 // typical 44.1 kHz
                },

                ResultValues = [4.0]
            },

            [4.0] // only not 4.0 because frequencies below 20Hz are ignored
        },

    };

    [Theory]
    [MemberData(nameof(AnalyzeTestData))]
    public void TestSTFTAnalyze(ShortTimeFourierTransform.Parameter inputParams, FeatureResult input, double[] expectedResultValues)
    {
        // run feature

        var result = ShortTimeFourierTransform.Analyze(input, inputParams);

        // check result

        Assert.Equal(IAudioFeature.Enum.ShortTimeFourierTransform, result.ResultOfFeature);

        Assert.Equal(inputParams, result.CreatedWithParameters);

        Assert.Equal(inputParams.GetResultDimension(), (uint)result.ResultValues.Length);

        Assert.Equal(expectedResultValues, result.ResultValues);
    }
    
}