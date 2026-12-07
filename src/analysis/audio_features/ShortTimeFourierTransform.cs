using System.Numerics;
namespace _3SK.ANALYSIS;


public class ShortTimeFourierTransform : IAudioFeature
{
    public static FeatureResult Analyze(FeatureResult input, IFeatureParameter parameter)
    {
        if(input.ResultOfFeature != GetInput()) 
        {
            throw new ArgumentException($"The provided input is from {input.ResultOfFeature} and not from {GetInput()} as required");
        }

        if(parameter.GetType() != typeof(Parameter)) 
        {
            throw new ArgumentException($"The provided parameter are of type {parameter.GetType()} and not {typeof(Parameter)} as required");
        }

        var stubResult = new double[parameter.GetResultDimension()];
        var rng = new Random(5);
        stubResult = [.. stubResult.Select(_ => rng.NextDouble())];

        // build the result
        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.ShortTimeFourierTransform,

            CreatedWithParameters = parameter,

            ResultValues = stubResult,
        };
    }

    public static IAudioFeature.Enum GetIdentity() => IAudioFeature.Enum.ShortTimeFourierTransform;

    public static IAudioFeature.Enum GetInput() => IAudioFeature.Enum.RawAudioData;

    public class Parameter : IFeatureParameter
    {
        // parameters this feature needs can be defined here and like this:

        // specifies the amount of parts the sample will be divided into
        public required uint TemporalResolution
        {
            get;
            // this checks for a valid value of the TemporalResolution parameter
            init
            {
                ArgumentOutOfRangeException.ThrowIfZero(value);
                field = value;
            }
        }

        // specifies the amount of frequency intervals the fft results for each part will be grouped into
        public required uint FrequencyResolution
        {
            get;
            // this checks for a valid value of the FrequencyResolution parameter
            init
            {
                ArgumentOutOfRangeException.ThrowIfZero(value);
                field = value;
            }
        }

        public IAudioFeature.Enum GetFeature() => GetIdentity();

        public uint GetResultDimension()
        {
            return TemporalResolution * FrequencyResolution;
        }
    }
}