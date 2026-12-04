using _3SK.ANALYSIS;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

//  test code for the class ShortTimeFourierTransform
[Collection("Analysis")]
public class DominantPitchDetectionTests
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

    public static readonly TheoryDataRow<uint, uint, double[], double[]>[] AnalyzeTestData =
    [
        // test data

        // empty case
        new(
            1, // number of dominant pitches

            // sample rate
            44100, // typical 44.1 kHz

            // input values
            [],

            // expected result
            [0.0]
        )
        {
            TestDisplayName = "empty input"
        },

        // zero case
        new(
            1, // number of dominant pitches

            // sample rate
            44100, // typical 44.1 kHz

            // input values
            [0.0],

            // expected result
            [0.0]
        )
        {
            TestDisplayName = "zero value"
        },

        new(
            1, // number of dominant pitches

            // sample rate
            44100, // typical 44.1 kHz

            // input values
            [7.0],

            // expected result
            [44100]
        )
        {
            TestDisplayName = "one value one pitch"
        },

        new(
            2, // number of dominant pitches

            // sample rate
            500*4, // typical 44.1 kHz

            // input values
            // f(x) = 5 + 2*sin(x)
            [5,7,5,3],

            // expected result
            [500,1000]
        )
        {
            TestDisplayName = "one value one pitch"
        },

        new(
            2, // number of dominant pitches

            // sample rate
            32*4, // typical 44.1 kHz

            // input values
            // f(x) = 2 + 6*sin(x)
            [2,8,2,-4],

            // expected result
            [64,32]
        )
        {
            TestDisplayName = "one value one pitch"
        },

        new(
            3, // number of dominant pitches

            // sample rate
            2000*4, // typical 44.1 kHz

            // input values
            // f(x) = 2 + 6*sin(x)
            [2,8,2,-4],

            // expected result
            [4000,2000,0]
        )
        {
            TestDisplayName = "one value one pitch"
        },
    ];

    [Theory]
    [MemberData(nameof(AnalyzeTestData))]
    public void TestDPDAnalyze(uint     numberOfDominantPitches, 
                               uint     sampleRate, 
                               double[] inputSamples, 
                               double[] expectedResultValues)
    {
        var inputParams = new DominantPitchDetection.Parameter()
        {
            NumberOfDominantPitches = numberOfDominantPitches
        };

        var input = new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.RawAudioData,
            CreatedWithParameters = new RawAudioMetaDataParameters()
            {
                SampleRate = sampleRate
            },
            ResultValues = inputSamples
        };

        // run feature

        var result = ShortTimeFourierTransform.Analyze(input, inputParams);

        // check result

        Assert.Equal(IAudioFeature.Enum.ShortTimeFourierTransform, result.ResultOfFeature);

        Assert.Equal(inputParams, result.CreatedWithParameters);

        Assert.Equal(inputParams.GetResultDimension(), (uint)result.ResultValues.Length);

        Assert.Equal(expectedResultValues, result.ResultValues);
    }
    
}