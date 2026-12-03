using _3SK.ANALYSIS;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

//  test code for the class ShortTimeFourierTransform
[Collection("Analysis")]
public class AmplitudeProfileDiscretizationTests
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
            1, // temporal resolution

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
            1, // temporal resolution

            // sample rate
            44100, // typical 44.1 kHz

            // input values
            [0.0],

            // expected result
            [0.0]
        )
        {
            TestDisplayName = "zero input"
        },

        // zero case - high resolution
        new(
            137, // temporal resolution

            // sample rate
            44100, // typical 44.1 kHz

            // input values
            [0.0],

            // expected result
            new double[137]
        )
        {
            TestDisplayName = "zero input - high resolution"
        },

        // length 1 value case
        new(
            1, // temporal resolution

            // sample rate
            44100, // typical 44.1 kHz

            // input values
            [7.0],

            // expected result
            [7.0]
        )
        {
            TestDisplayName = "length 1 value"
        },

        // length 2 res 1
        new(
            1, // temporal resolution

            // sample rate
            44100, // typical 44.1 kHz

            // input values
            [7.0,2.0],

            // expected result
            [(7+2)/2.0]
        )
        {
            TestDisplayName = "length 2 res 1"
        },

        // length 1 res 2
        new(
            2, // temporal resolution

            // sample rate
            44100, // typical 44.1 kHz

            // input values
            [42],

            // expected result
            [42,0]
        )
        {
            TestDisplayName = "length 1 res 2"
        },

        // length 5 res 3
        new(
            3, // temporal resolution

            // sample rate
            44100, // typical 44.1 kHz

            // input values
            [1,2,3,4,5],

            // expected result
            [(1+2)/2.0, (3+4)/2.0, 5/2.0]
        )
        {
            TestDisplayName = "length 5 res 3"
        },

        // length 9 res 3
        new(
            3, // temporal resolution

            // sample rate
            44100, // typical 44.1 kHz

            // input values
            [1,2,3,4,5,6,7,8,9],

            // expected result
            [(1+2+3)/3.0, (4+5+6)/3.0, (7+8+9)/3.0]
        )
        {
            TestDisplayName = "length 9 res 3"
        },

        // length 10 res 3
        new(
            3, // temporal resolution

            // sample rate
            44100, // typical 44.1 kHz

            // input values
            [1,2,3,4,5,6,7,8,9,10],

            // expected result
            [(1+2+3+4)/3.0, (5+6+7)/3.0, (8+9+10)/3.0]
        )
        {
            TestDisplayName = "length 9 res 3"
        },
    ];

    [Theory]
    [MemberData(nameof(AnalyzeTestData))]
    public void TestDPDAnalyze(uint     temporalResolution,
                               uint     sampleRate, 
                               double[] inputSamples, 
                               double[] expectedResultValues)
    {
        var inputParams = new AmplitudeProfileDiscretization.Parameter()
        {
            TemporalResolution = temporalResolution,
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

        var result = AmplitudeProfileDiscretization.Analyze(input, inputParams);

        // check result

        Assert.Equal(IAudioFeature.Enum.AmplitudeProfileDiscretization, result.ResultOfFeature);

        Assert.Equal(inputParams, result.CreatedWithParameters);

        Assert.Equal(inputParams.GetResultDimension(), (uint)result.ResultValues.Length);

        Assert.Equal(expectedResultValues, result.ResultValues);
    }
    
}