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
            // parameter
            new ShortTimeFourierTransform.Parameter()
            {
                TemporalResolution = 1, FrequencyResolution = 1
            },

            // input
            new FeatureResult()
            {
                ResultOfFeature = IAudioFeature.Enum.RawAudioData,
                CreatedWithParameters = new RawAudioMetaDataParameters()
                {
                    SampleRate = 44100 // typical 44.1 kHz
                },
                ResultValues = []
            },

            // expected result
            [0.0]
        },

        // empty case - high resolutions
        {
            // parameter
            new ShortTimeFourierTransform.Parameter()
            {
                TemporalResolution = 100, FrequencyResolution = 100
            },

            // input
            new FeatureResult()
            {
                ResultOfFeature = IAudioFeature.Enum.RawAudioData,
                CreatedWithParameters = new RawAudioMetaDataParameters()
                {
                    SampleRate = 44100 // typical 44.1 kHz
                },
                ResultValues = []
            },

            // expected result
            new double[100*100]
        },

        // length 1 zero case
        {
            // parameter
            new ShortTimeFourierTransform.Parameter()
            {
                TemporalResolution = 1, FrequencyResolution = 1
            },

            // input
            new FeatureResult()
            {
                ResultOfFeature = IAudioFeature.Enum.RawAudioData,
                CreatedWithParameters = new RawAudioMetaDataParameters()
                {
                    SampleRate = 44100 // typical 44.1 kHz
                },
                ResultValues = [0.0]
            },

            // expected result
            [0.0]
        },

        // length 1 zero case  - high resolutions
        {
            // parameter
            new ShortTimeFourierTransform.Parameter()
            {
                TemporalResolution = 64, FrequencyResolution = 1234
            },

            // input
            new FeatureResult()
            {
                ResultOfFeature = IAudioFeature.Enum.RawAudioData,
                CreatedWithParameters = new RawAudioMetaDataParameters()
                {
                    SampleRate = 44100 // typical 44.1 kHz
                },
                ResultValues = [0.0]
            },

            // expected result
            new double[64*1234]
        },

        // length 1 value case - normal sample rate
        {
            // parameter
            new ShortTimeFourierTransform.Parameter()
            {
                TemporalResolution = 1, FrequencyResolution = 1
            },

            // input
            new FeatureResult()
            {
                ResultOfFeature = IAudioFeature.Enum.RawAudioData,
                CreatedWithParameters = new RawAudioMetaDataParameters()
                {
                    SampleRate = 44100 // typical 44.1 kHz
                },
                ResultValues = [4.0]
            },

            // expected result
            [0.0] // only not 4.0 because frequencies below 20Hz are ignored
        },

        // length 1 value case - sample rate 20 to get value as deepest frequency
        {
            // parameter
            new ShortTimeFourierTransform.Parameter()
            {
                TemporalResolution = 1, FrequencyResolution = 1
            },

            // input
            new FeatureResult()
            {
                ResultOfFeature = IAudioFeature.Enum.RawAudioData,
                CreatedWithParameters = new RawAudioMetaDataParameters()
                {
                    SampleRate = 20
                },
                ResultValues = [4.0]
            },

            // expected result
            [4.0]
        },

        // length 4 sin case - sample rate 20 to get values as deepest frequencies
        {
            // parameter
            new ShortTimeFourierTransform.Parameter()
            {
                TemporalResolution = 1, FrequencyResolution = 4
            },

            // input
            new FeatureResult()
            {
                ResultOfFeature = IAudioFeature.Enum.RawAudioData,
                CreatedWithParameters = new RawAudioMetaDataParameters()
                {
                    SampleRate = 20
                },
                ResultValues = [0.0,3.0,0.0,-3.0]
            },

            // expected result
            [0.0,0.0,3.0,0.0]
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