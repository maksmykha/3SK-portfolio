using _3SK.ANALYSIS;
using Xunit;

[assembly: CaptureConsole]

namespace TESTS._3SK.ANALYSIS;

//  test code for the class ShortTimeFourierTransform
[Collection("Analysis")]
public class ShortTimeFourierTransformTests
{

    [Fact]
    public void TryOut()
    {
        var my_params = new ShortTimeFourierTransform.Parameter()
        {
            TemporalResolution = 1,

            FrequencyResolution = 21,
        };

        var raw_data = new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.RawAudioData,

            CreatedWithParameters = new DummyFeatureParameters(),

            ResultValues = new double[21]
        };

        Console.WriteLine($"raw data:");
        foreach (var d in raw_data.ResultValues) Console.Write($"{d},");
        System.Console.WriteLine();

        var result = ShortTimeFourierTransform.Analyze(raw_data, my_params);

        Console.WriteLine($"result:");
        foreach (var d in result.ResultValues) Console.Write($"{d},");
        System.Console.WriteLine();
    }
    
}