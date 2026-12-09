using System.Collections.ObjectModel;

namespace _3SK.ANALYSIS;

public class FeatureTemplate
{
    // Alle Analysen verwenden dieselbe Reihenfolge und dieselben Parameter.
    public static IReadOnlyList<(IAudioFeature.Enum Feature, IFeatureParameter Parameter)> AnalysisQueue { get; } =
        Array.AsReadOnly<(IAudioFeature.Enum, IFeatureParameter)>([
            (IAudioFeature.Enum.ShortTimeFourierTransform,
                new ShortTimeFourierTransform.Parameter { TemporalResolution = 16, FrequencyResolution = 32 }),
            (IAudioFeature.Enum.DiscreteWaveletTransform,
                new DiscreteWaveletTransform.Parameter { SegmentResolution = 8, AveragedSegmentsCount = 1 }),
            (IAudioFeature.Enum.AmplitudeProfileDiscretization,
                new AmplitudeProfileDiscretization.Parameter { TemporalResolution = 64 }),
            (IAudioFeature.Enum.DominantPitchDetection,
                new DominantPitchDetection.Parameter { NumberOfDominantPitches = 7 }),
            (IAudioFeature.Enum.NumericTransientAssessment,
                new NumericTransientAssessment.Parameter { ApproximationDegree = 8 })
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
