using _3SK.ANALYSIS;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

//  test code for the class ShortTimeFourierTransform
[Collection("Analysis")]
public class ShortTimeFourierTransformTests
{

    public static readonly TheoryData<ShortTimeFourierTransform.Parameter, double[], double[]> AnalyzeTestData = new()
    {
        // test data

        // empty case
        {
            new()
            {
                TemporalResolution = 1,
                FrequencyResolution = 1
            },

            [],

            [0.0]
        },

        // length 1 zero case
        {
            new()
            {
                TemporalResolution = 1,
                FrequencyResolution = 1
            },

            [0.0],

            [0.0]
        },

        // length 1 value case
        {
            new()
            {
                TemporalResolution = 1,
                FrequencyResolution = 1
            },

            [4.0],

            [0.0] // not 4.0 because frequencies below 20Hz are ignored
        },

    };

    [Theory]
    [MemberData(nameof(AnalyzeTestData))]
    public void TestSTFTAnalyze(ShortTimeFourierTransform.Parameter inputParams, double[] inputValues, double[] expectedResultValues)
    {
        // build input
    
        var raw_data = new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.RawAudioData,

            CreatedWithParameters = new DummyFeatureParameters(),

            ResultValues = inputValues
        };

        // run feature

        var result = ShortTimeFourierTransform.Analyze(raw_data, inputParams);

        // check result

        Assert.Equal(IAudioFeature.Enum.ShortTimeFourierTransform, result.ResultOfFeature);

        Assert.Equal(inputParams, result.CreatedWithParameters);

        Assert.Equal(inputParams.GetResultDimension(), (uint)result.ResultValues.Length);

        Assert.Equal(expectedResultValues, result.ResultValues);
    }
    
}