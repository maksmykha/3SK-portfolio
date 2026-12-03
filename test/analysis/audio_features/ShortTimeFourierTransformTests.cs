using _3SK.ANALYSIS;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

//  test code for the class ShortTimeFourierTransform
[Collection("Analysis")]
public class ShortTimeFourierTransformTests
{
    public static double[] FourierEvaluationHelper(double[] coefficients)
    {
        var result = new double[coefficients.Length];

        for (int i = 0; i < coefficients.Length; i++)
        {
            double angle = 2.0 * Math.PI * i / coefficients.Length;
            double value = coefficients[0];

            for (int coefficientIndex = 1; coefficientIndex < coefficients.Length; coefficientIndex++)
            {
                int harmonic = (coefficientIndex + 1) / 2;
                double termAngle = harmonic * angle;

                value += coefficientIndex % 2 == 1
                    ? coefficients[coefficientIndex] * Math.Cos(termAngle)
                    : coefficients[coefficientIndex] * Math.Sin(termAngle);
            }

            result[i] = value;
        }

        return result;
    }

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

        // length 1 value case - ignore to high inaudible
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
                ResultValues = [4.0] // given the sample rate this as length of 1/44100 sec
            },

            // expected result
            [0.0] // 0.0 because frequencies above AudioKnowledge.MaxAudibleHz are ignored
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
                    SampleRate = (uint)AudioKnowledge.MinAudibleHz - 1
                },
                ResultValues = [4.0]
            },

            // expected result
            [0.0] // 0.0 because frequencies below AudioKnowledge.MinAudibleHz are ignored
        },

        // length 1 const freq binning one bin case low audible edge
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
                    SampleRate = (uint)AudioKnowledge.MinAudibleHz
                },
                ResultValues = [4.0] // given the sample rate this as length of ~1/20 sec -> deepest audible frequency
            },

            // expected result
            [4.0/MelScaleHandler.HzSizeOfMelBin(0,1)]
        },

        // length 1 const freq binning one bin case high audible edge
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
                    SampleRate = (uint)AudioKnowledge.MaxAudibleHz
                },
                ResultValues = [4.0] // given the sample rate this as length of ~1/20000 sec -> highest audible frequency
            },

            // expected result
            [4.0/MelScaleHandler.HzSizeOfMelBin(0,1)]
        },

        // length 1 const freq binning one bin case mid audible spectrum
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
                    // makes constant component to be of a frequency in the middle of whats audible 
                    SampleRate = (uint)MelScaleHandler.MelToHz((MelScaleHandler.MaxAudibleMel-MelScaleHandler.MinAudibleMel)/2)
                },
                ResultValues = [4.0] // given the sample rate this as length of ~1/3053 sec -> in the perceived middle of audible frequencies
            },

            // expected result
            [4.0/MelScaleHandler.HzSizeOfMelBin(0,1)]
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
            [5.0/MelScaleHandler.HzSizeOfMelBin(0,1)]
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
            [20.0/MelScaleHandler.HzSizeOfMelBin(0,1)]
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
            // the highest freq in this test is cos2 which at this sample rate corresponds to ~60hz or ~92 mel
            [20.0/MelScaleHandler.HzSizeOfMelBin(0,2), 0.0]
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
                    (17 + 3)/MelScaleHandler.HzSizeOfMelBin(0,42), // 17 const + 0 cos(x) + 3 sin(x)
                    2/MelScaleHandler.HzSizeOfMelBin(1,42)         // 2 cos(2x)
                ];
                Array.Copy(firtTwoFrequencyBins, expectedFrequencyBins, 0);
                return expectedFrequencyBins;
            }).Invoke()
            
        },

        // freq binning to catch coefficients in 8 different bins

        // the goal of this test case is to create a signal of 8 overlayed cosine waves
        // they should differ in frequency exactly so that they each end up in one of the 8 frequency bins
        // the spectrum in Hz for each of the eight bins are as follows:
        // bin 0:    ~20hz to   ~396Hz
        // bin 1:   ~396hz to   ~967Hz
        // bin 2:   ~967hz to  ~1837Hz
        // bin 3:  ~1837hz to  ~3161Hz
        // bin 4:  ~3161hz to  ~5175Hz
        // bin 5:  ~5175hz to  ~8239Hz
        // bin 6:  ~8239hz to ~12903Hz
        // bin 7: ~12903hz to ~20000Hz
        // the sample rate and length must be chosen first
        // to allow for a frequency of 15000Hz for the 7th bin, the sample array has to have a length of 30000
        // setting the sample rate to 30000 gives the whole sample a duration of 1 second
        // this means cos(n*x) will oscillate at n Hz
        // to get split into the bins the function is defined like this:
        // f(x) = cos(100*x) + cos(600*x) + cos(1500*x) + cos(2500*x) + cos(4000*x) + cos(7000*x) + cos(11000*x) + cos(15000*x)
        {
            // parameter
            new ShortTimeFourierTransform.Parameter()
            {
                TemporalResolution = 1, FrequencyResolution = 8
            },

            // input
            new FeatureResult()
            {
                ResultOfFeature = IAudioFeature.Enum.RawAudioData,
                CreatedWithParameters = new RawAudioMetaDataParameters()
                {
                    SampleRate = 30000
                },
                ResultValues = new Func<double[]>(() =>
                {
                    var coeffs = new double[30000];

                    coeffs[  100] = 1.0; 
                    coeffs[  600] = 1.0; 
                    coeffs[ 1500] = 1.0; 
                    coeffs[ 2500] = 1.0; 
                    coeffs[ 4000] = 1.0; 
                    coeffs[ 7000] = 1.0; 
                    coeffs[11000] = 1.0; 
                    coeffs[15000] = 1.0;

                    return FourierEvaluationHelper(coeffs);
                }).Invoke()
            },

            // expected result

            [1.0/MelScaleHandler.HzSizeOfMelBin(0,8),
             1.0/MelScaleHandler.HzSizeOfMelBin(1,8),
             1.0/MelScaleHandler.HzSizeOfMelBin(2,8),
             1.0/MelScaleHandler.HzSizeOfMelBin(3,8),
             1.0/MelScaleHandler.HzSizeOfMelBin(4,8),
             1.0/MelScaleHandler.HzSizeOfMelBin(5,8),
             1.0/MelScaleHandler.HzSizeOfMelBin(6,8),
             1.0/MelScaleHandler.HzSizeOfMelBin(7,8)]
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