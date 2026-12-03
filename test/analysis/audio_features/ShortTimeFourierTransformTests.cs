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

        // length 1 value case - ignore to low inaudible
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
            [0.0] // only not 4.0 because frequencies below AudioKnowledge.MinAudibleHz are ignored
        },

        // length 1 value case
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
                    SampleRate = (uint)AudioKnowledge.MinAudibleHz // makes constant component deepest audible frequency
                },
                ResultValues = [4.0]
            },

            // expected result
            [4.0]
        },

        // length 3 cos freq binning one bin case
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
                    SampleRate = (uint)AudioKnowledge.MinAudibleHz*3 // makes constant component deepest audible frequency
                },
                // f(x) = 5*cos(x) for 0°,120°,240°
                ResultValues = [5,-2.5,-2.5]
            },

            // expected result
            // 0 const + 5 cos + 0 sin 
            [5.0/(AudioKnowledge.MaxAudibleHz - AudioKnowledge.MinAudibleHz)]
        },

        // length 4 const + sin freq binning 1 bin case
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
                    SampleRate = (uint)AudioKnowledge.MinAudibleHz*4 // makes constant component deepest audible frequency
                },
                // f(x) = 17 + 3*sin(x) for 0°,90°,180°,270°
                ResultValues = [17,20,17,14]
            },

            // expected result
            // 17 const + 0 cos + 3 sin
            [20.0/(AudioKnowledge.MaxAudibleHz - AudioKnowledge.MinAudibleHz)]
        },

        // length 4 const + sin freq binning 2 bin case
        {
            // parameter
            new ShortTimeFourierTransform.Parameter()
            {
                TemporalResolution = 1, FrequencyResolution = 2
            },

            // input
            new FeatureResult()
            {
                ResultOfFeature = IAudioFeature.Enum.RawAudioData,
                CreatedWithParameters = new RawAudioMetaDataParameters()
                {
                    SampleRate = (uint)AudioKnowledge.MinAudibleHz*4 // makes constant component deepest audible frequency
                },
                // f(x) = 17 + 3*sin(x) for 0°,90°,180°,270°
                ResultValues = [17,20,17,14]
            },

            // expected result

            // 17 const + 0 cos + 3 sin + 0 cos2
            // everything is in the first bin here
            // this is beacause the whole audible mel spectrum is divided into those two bins
            // the audible mel spectrum goes from ~31 to ~3817 mel
            // the highest freq in this test is cos2 which which corresponds to ~92 mel
            [20.0/(AudioKnowledge.MaxAudibleHz - AudioKnowledge.MinAudibleHz), 0.0]
        },

        // length 4 const + sin freq binning 42 bin case

        // the goal of this test case is to have the cos(2*x) frequency in the second bin
        // for this the size of the first bin must be less mel than cos(2*x) in mel
        // the sample rate is 20*4 = 80 Hz to make the length 4 array have duration 1/20 seconds
        // this means the c_0 component of the fft result has frequency 20Hz -> barely audible
        // c_1 and c_2 therefore have 40hz and c_3 (cos(2*x)) has 60Hz
        // 60Hz in is ~92.6 mel
        // the size of the audible mel spectrum divided by 42 is ~90.1 mel
        // if we divide the frequency spectrum in 42 bins, c_3 must thus go to 2nd bin
        {
            // parameter
            new ShortTimeFourierTransform.Parameter()
            {
                TemporalResolution = 1, FrequencyResolution = 42
            },

            // input
            new FeatureResult()
            {
                ResultOfFeature = IAudioFeature.Enum.RawAudioData,
                CreatedWithParameters = new RawAudioMetaDataParameters()
                {
                    SampleRate = (uint)AudioKnowledge.MinAudibleHz*4 // makes constant component deepest audible frequency
                },
                // f(x) = 17 + 3*sin(x) + 2*cos(2x) for 0°,90°,180°,270°
                ResultValues = [17 + 0 + 2,
                                17 + 3 - 2,
                                17 + 0 + 2,
                                17 - 3 - 2]
            },

            // expected result

            // this creates and immediately executes a method
            // the method returns the double array that is the expected result
            // the expected result is almost all zeros
            // using this way the first to entries can be defined in an extra array
            // then the extra arry is copied to the expected results
            new Func<double[]>(() => {
                double[] expectedFrequencyBins = new double[42];
                double[] firtTwoFrequencyBins = [
                    (17 + 3)/(MelScaleHandler.SizeAudibleMelSpectrum/42), // 17 const + 0 cos(x) + 3 sin(x)
                    2/(MelScaleHandler.SizeAudibleMelSpectrum/42)         // 2 cos(2x)
                ];
                Array.Copy(firtTwoFrequencyBins, expectedFrequencyBins, 0);
                return expectedFrequencyBins;
            }).Invoke()
            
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