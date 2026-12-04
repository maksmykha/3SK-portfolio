using _3SK.ANALYSIS;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

//  test code for the class ShortTimeFourierTransform
[Collection("Analysis")]
public class DiscreteWaveletTransformTests
{
    public static readonly TheoryDataRow<uint, uint, uint, double[], double[]>[] AnalyzeTestData =
    [
        // test data

        // empty case
        new(
            1, // segment resolution
            1, // averaged segments count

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
            1, // segment resolution
            1, // averaged segments count

            // sample rate
            44100, // typical 44.1 kHz

            // input values
            [],

            // expected result
            [0.0]
        )
        {
            TestDisplayName = "zero input "
        },
    ];

    [Theory]
    [MemberData(nameof(AnalyzeTestData))]
    public void TestDPDAnalyze(uint     segmentResolution, 
                               uint     averagedSegmentsCount,
                               uint     sampleRate, 
                               double[] inputSamples, 
                               double[] expectedResultValues)
    {
        var inputParams = new DiscreteWaveletTransform.Parameter()
        {
            SegmentResolution = segmentResolution,

            AveragedSegmentsCount = averagedSegmentsCount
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

        var result = DiscreteWaveletTransform.Analyze(input, inputParams);

        // check result

        Assert.Equal(IAudioFeature.Enum.DiscreteWaveletTransform, result.ResultOfFeature);

        Assert.Equal(inputParams, result.CreatedWithParameters);

        Assert.Equal(inputParams.GetResultDimension(), (uint)result.ResultValues.Length);

        Assert.Equal(expectedResultValues, result.ResultValues);
    }
    
}