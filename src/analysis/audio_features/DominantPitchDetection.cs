using System.Numerics;
namespace _3SK.ANALYSIS;

public class DominantPitchDetection : IAudioFeature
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
        var rng = new Random(3);
        stubResult = [.. stubResult.Select(_ => rng.NextDouble())];

        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.DominantPitchDetection,

            CreatedWithParameters = parameter,

            ResultValues = stubResult,
        };
    }

    public static IAudioFeature.Enum GetIdentity() => IAudioFeature.Enum.DominantPitchDetection;

    public static IAudioFeature.Enum GetInput() => IAudioFeature.Enum.RawAudioData;

    public class Parameter : IFeatureParameter
    {
        public required uint NumberOfDominantPitches 
        {
            get;
            // this checks for a valid value of the NumberOfDominantPitches parameter
            init
            {
                ArgumentOutOfRangeException.ThrowIfZero(value);
                field = value;
            }
        }

        public IAudioFeature.Enum GetFeature() => GetIdentity();

        public uint GetResultDimension() => NumberOfDominantPitches;
    }
}