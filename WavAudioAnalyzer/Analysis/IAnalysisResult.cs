namespace WavAudioAnalyzer.Analysis;

public interface IAnalysisResult
{
    string ToDisplayText();
    float[] ToVector();
}

public enum AnalysisMethod
{
    VolumeProfile,
    ShortTimeFourierTransform,
    DiscreteWaveletTransform,
    DominantPitchDetection
}

public sealed record VolumeProfileParameters(int SamplingRate, bool Normalize, bool Derivative = false);
public sealed record StftParameters(int TimeResolution, int FrequencyResolution);
public sealed record WaveletParameters(int FrequencyLowerBound = 20, int FrequencyUpperBound = 20_000);
public sealed record PitchParameters(int PitchCount);

public sealed record VolumeProfileResult(float[] Values, bool IsNormalized, bool IsDerivative) : IAnalysisResult
{
    public float[] ToVector() => Values;

    public string ToDisplayText() =>
        string.Join(Environment.NewLine, Values.Select((value, index) =>
            $"{index + 1,4}: {value,10:F4}{(IsNormalized ? string.Empty : " dB")}"));
}

public sealed record StftResult(
    int TimeResolution,
    int FrequencyResolution,
    float[] Values,
    (double LowerHz, double UpperHz)[,] FrequencyRangesHz) : IAnalysisResult
{
    public float[] ToVector() => Values;

    public string ToDisplayText()
    {
        var lines = new List<string>();
        for (var time = 0; time < TimeResolution; time++)
        {
            lines.Add($"Zeitabschnitt {time + 1}:");
            for (var frequency = 0; frequency < FrequencyResolution; frequency++)
            {
                var (lowerHz, upperHz) = FrequencyRangesHz[time, frequency];
                lines.Add($"  {lowerHz:F0} Hz bis {upperHz:F0} Hz: " +
                          $"{Values[time * FrequencyResolution + frequency]:F6}");
            }
        }

        return string.Join(Environment.NewLine, lines);
    }
}

public sealed record WaveletResult(int FrameCount, float[] BandFrequencies, float[] Values) : IAnalysisResult
{
    public float[] ToVector() => Values;

    public string ToDisplayText()
    {
        var lines = new List<string>();
        for (var frame = 0; frame < FrameCount; frame++)
        {
            lines.Add($"Zeitabschnitt {frame + 1}:");
            for (var band = 0; band < BandFrequencies.Length; band++)
            {
                lines.Add($"  {BandFrequencies[band],8:F1} Hz: " +
                          $"{Values[frame * BandFrequencies.Length + band]:F6}");
            }
        }

        return string.Join(Environment.NewLine, lines);
    }
}

public sealed record PitchResult(float[] FrequenciesHz) : IAnalysisResult
{
    public float[] ToVector() => FrequenciesHz;

    public string ToDisplayText() =>
        string.Join(Environment.NewLine, FrequenciesHz.Select((frequency, index) =>
            $"{index + 1,4}: {frequency,10:F2} Hz"));
}
