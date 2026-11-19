namespace _3SK.ANALYSIS;

// stores the result of an audio fetures analysis during the analysis of an audio file
public class FeatureResult
{
    public required IAudioFeature.Enum ResultOfFeature {get; init;}

    public required IFeatureParameter CreatedWithParameters {get; init;}

    public required double[] ResultValues {get; init;}
}
