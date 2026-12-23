using System.Collections.ObjectModel;

namespace _3SK.ANALYSIS;

// Die gemeinsame Konfiguration legt Reihenfolge, Abhängigkeiten und Dimensionen der Merkmale fest.
// Jede Datei hat ein eigenes Template für temporäre Ergebnisse. BuildResult gibt die Rohdaten frei
// und behält die Vektoren für die Bibliothek. Bei inkompatiblen Änderungen ist die Analyseversion zu erhöhen.
public class FeatureTemplate
{
    public static IReadOnlyList<(IAudioFeature.Enum Feature, IFeatureParameter Parameter)> AnalysisQueue { get; } =
        Array.AsReadOnly<(IAudioFeature.Enum, IFeatureParameter)>([
            (IAudioFeature.Enum.ShortTimeFourierTransform,
                new ShortTimeFourierTransform.Parameter { TemporalResolution = 16, FrequencyResolution = 32 }),
            (IAudioFeature.Enum.DiscreteWaveletTransform,
                new DiscreteWaveletTransform.Parameter { SegmentResolution = 8, AveragedSegmentsCount = 1 }),
            (IAudioFeature.Enum.AmplitudeProfileDiscretization,
                new AmplitudeProfileDiscretization.Parameter { TemporalResolution = 64 }),
            // Gemessen auf 1200 Samples (Anteil der 10 nächsten Nachbarn derselben Art): 1 Tonhöhe trennt besser als 3 oder 7,
            // weitere Einträge sind meist nur Obertöne oder Nachbarfrequenzen derselben Spitze
            (IAudioFeature.Enum.DominantPitchDetection,
                new DominantPitchDetection.Parameter { NumberOfDominantPitches = 1 }),
            // 4 statt 8 Koeffizienten: Die höheren beschreiben nur noch Details, die AmplitudeProfileDiscretization schon enthält,
            // und haben die Nachbarschaften in der Messung verschlechtert (mit 8: 68,6 %, mit 4: 70,0 % gleiche Art)
            (IAudioFeature.Enum.NumericTransientAssessment,
                new NumericTransientAssessment.Parameter { ApproximationDegree = 4 }),
            (IAudioFeature.Enum.SampleDuration,
                new SampleDuration.Parameter())
        ]);

    private readonly Dictionary<IAudioFeature.Enum, FeatureResult> temporaryResults = [];
    private readonly Dictionary<IAudioFeature.Enum, double[]> results = [];

    public IReadOnlyDictionary<IAudioFeature.Enum, double[]> Result { get; }

    public FeatureTemplate()
    {
        Result = new ReadOnlyDictionary<IAudioFeature.Enum, double[]>(results);
    }

    internal void AddResult(IAudioFeature.Enum feature, FeatureResult result) => temporaryResults.Add(feature, result);

    internal FeatureResult GetInput(IAudioFeature.Enum feature, IAudioFeature.Enum input) =>
        temporaryResults.TryGetValue(input, out var result)
            ? result
            : throw new InvalidOperationException($"The feature {feature} requires {input}, which has not been calculated yet.");

    internal void BuildResult()
    {
        temporaryResults.Remove(IAudioFeature.Enum.RawAudioData);
        foreach (var (feature, result) in temporaryResults)
        {
            results.Add(feature, result.ResultValues);
        }

        temporaryResults.Clear();
    }
}
