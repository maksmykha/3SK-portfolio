namespace _3SK.ANALYSIS;

// defines methods that all audio features must implement
// also provides utilities for the use of audio feature analysis for the generic case
public interface IAudioFeature
{
    // every feature must specify its input
    public static abstract IAudioFeature.Enum GetInput();

    // every feature must specify its identity
    public static abstract IAudioFeature.Enum GetIdentity();

    // every feature must provide a static method to execute it
    public static abstract FeatureResult Analyze(FeatureResult input, IFeatureParameter parameter);

    // enum to specify a feature
    public enum Enum
    {
        RawAudioData,

        ShortTimeFourierTransform,
        DiscreteWaveletTransform,
        AmplitudeProfileDiscretization,

        DominantPitchDetection,
        NumericTransientAssessment,
        SampleDuration,
    }

    public static Func<FeatureResult, IFeatureParameter, FeatureResult> GetImplementationOf(Enum feature) =>
        GetDefinitionOf(feature).Analyze;

    public static Enum GetInputOf(Enum feature) => GetDefinitionOf(feature).Input;

    internal static (Enum Input, Func<FeatureResult, IFeatureParameter, FeatureResult> Analyze) GetDefinitionOf(Enum feature) => feature switch
    {
        Enum.ShortTimeFourierTransform => Describe<ShortTimeFourierTransform>(),
        Enum.DiscreteWaveletTransform => Describe<DiscreteWaveletTransform>(),
        Enum.AmplitudeProfileDiscretization => Describe<AmplitudeProfileDiscretization>(),
        Enum.DominantPitchDetection => Describe<DominantPitchDetection>(),
        Enum.NumericTransientAssessment => Describe<NumericTransientAssessment>(),
        Enum.SampleDuration => Describe<SampleDuration>(),
        _ => throw new ArgumentOutOfRangeException(nameof(feature))
    };

    private static (Enum Input, Func<FeatureResult, IFeatureParameter, FeatureResult> Analyze) Describe<T>()
        where T : IAudioFeature => (T.GetInput(), T.Analyze);
}
