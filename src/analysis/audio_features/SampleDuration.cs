namespace _3SK.ANALYSIS;

// Dauer des analysierten Ausschnitts in Sekunden. Sie unterscheidet etwa einen kurzen Kick
// von einer ausklingenden 808 mit ähnlichem Spektrum. Der Längenfilter der Karte nutzt separat
// die vollständige Dauer aus dem WAV-Header bzw. den MP3-Frame-Köpfen.
public class SampleDuration : IAudioFeature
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

        if(input.CreatedWithParameters is not RawAudioMetaDataParameters audioMetadata)
        {
            throw new ArgumentException($"The provided input metadata are of type {input.CreatedWithParameters.GetType()} and not {typeof(RawAudioMetaDataParameters)} as required");
        }

        ArgumentOutOfRangeException.ThrowIfZero(audioMetadata.SampleRate);

        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.SampleDuration,

            CreatedWithParameters = parameter,

            ResultValues = [input.ResultValues.Length / (double)audioMetadata.SampleRate],
        };
    }

    public static IAudioFeature.Enum GetIdentity() => IAudioFeature.Enum.SampleDuration;

    public static IAudioFeature.Enum GetInput() => IAudioFeature.Enum.RawAudioData;

    public class Parameter : IFeatureParameter
    {
        public IAudioFeature.Enum GetFeature() => GetIdentity();

        public uint GetResultDimension() => 1;
    }
}
