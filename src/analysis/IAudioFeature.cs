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
    }

    // returns the 'Analyze' method of the feature specified by the enum
    public static Func<FeatureResult, IFeatureParameter, FeatureResult> GetImplementationOf(IAudioFeature.Enum enum_value) => enum_value switch
    {

        Enum.ShortTimeFourierTransform       => ShortTimeFourierTransform.Analyze,
        Enum.DiscreteWaveletTransform        => DiscreteWaveletTransform.Analyze,
        Enum.AmplitudeProfileDiscretization  => AmplitudeProfileDiscretization.Analyze,

        Enum.DominantPitchDetection          => DominantPitchDetection.Analyze,
        Enum.NumericTransientAssessment      => NumericTransientAssessment.Analyze,

        _ => throw new ArgumentOutOfRangeException(nameof(enum_value))
    };

    // returns the feature (that returns the result (the feature (specified by the enum) requires))
    // identifies which feature result is needed in order for the specified feature to work
    public static IAudioFeature.Enum GetInputOf(IAudioFeature.Enum enum_value) => enum_value switch
    {

        Enum.ShortTimeFourierTransform       => ShortTimeFourierTransform.GetInput(),
        Enum.DiscreteWaveletTransform        => DiscreteWaveletTransform.GetInput(),
        Enum.AmplitudeProfileDiscretization  => AmplitudeProfileDiscretization.GetInput(),

        Enum.DominantPitchDetection          => DominantPitchDetection.GetInput(),
        Enum.NumericTransientAssessment      => NumericTransientAssessment.GetInput(),

        _ => throw new ArgumentOutOfRangeException(nameof(enum_value))
    };
}