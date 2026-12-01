namespace _3SK.ANALYSIS;

public class AmplitudeProfileDiscretization : IAudioFeature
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
        
        throw new NotImplementedException();

        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.AmplitudeProfileDiscretization,

            CreatedWithParameters = parameter,

            ResultValues = /*calculated result values*/[],
        };
    }

    public static IAudioFeature.Enum GetIdentity() => IAudioFeature.Enum.AmplitudeProfileDiscretization;

    public static IAudioFeature.Enum GetInput() => IAudioFeature.Enum.RawAudioData;

    public class Parameter : IFeatureParameter
    {
        // parameters this feature needs can be defined here and like this:

        public required int DummyParamAPD {get; init;}

        public IAudioFeature.Enum GetFeature() => GetIdentity();


        public uint GetResultDimension()
        {
            throw new NotImplementedException();
        }
    }
}