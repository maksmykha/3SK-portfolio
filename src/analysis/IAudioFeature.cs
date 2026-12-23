namespace _3SK.ANALYSIS;

// FileAnalysis löst die Kennung eines Verfahrens hier in seine Eingabeabhängigkeit und eine Funktionsreferenz auf.
// `static abstract` verlangt die Methoden am Typ. Über `where T : IAudioFeature` kann `Describe<T>`
// sie aufrufen, ohne pro Sample eine Instanz des Verfahrens zu erzeugen.
// https://learn.microsoft.com/dotnet/csharp/language-reference/keywords/interface
public interface IAudioFeature
{
    public static abstract IAudioFeature.Enum GetInput();

    public static abstract IAudioFeature.Enum GetIdentity();

    public static abstract FeatureResult Analyze(FeatureResult input, IFeatureParameter parameter);

    // RawAudioData steht als Eingabe im Template. Es wird hier keinem Analyseverfahren zugeordnet.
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
