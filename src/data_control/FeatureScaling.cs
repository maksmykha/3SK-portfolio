using _3SK.ANALYSIS;

namespace _3SK.DATA_CONTROL;

// Bereitet die Analyse-Ergebnisse für den Abstandsvergleich (Nachbarn und Karte) auf. Die Analyse liefert physikalische
// Werte (Beträge, Energien, Hz, Sekunden); wie ähnlich zwei Sounds klingen, hängt aber eher an Verhältnissen als an
// Differenzen: 40 Hz zu 80 Hz ist für das Ohr derselbe Schritt wie 1000 Hz zu 2000 Hz.
//
// Gemessen auf 1200 Samples (Anteil der 10 nächsten Nachbarn mit derselben Art, am Namen erkannt; Zufall: 25 %):
// alte Analyse 64,7 %, neue Analyse ohne Aufbereitung 60,6 %, mit Aufbereitung und Gewichten 70,8 %.
public static class FeatureScaling
{
    private static readonly Dictionary<string, (Func<double, double> Transform, double Weight)> Scaling = new()
    {
        // Wurzel dämpft laute Frequenzbänder, ohne leise Bänder so stark aufzublähen wie ein Logarithmus
        [nameof(IAudioFeature.Enum.ShortTimeFourierTransform)] = (value => Math.Sqrt(Math.Abs(value)), 2),
        // Wavelet-Energien liegen über viele Größenordnungen, erst logarithmisch werden sie vergleichbar
        [nameof(IAudioFeature.Enum.DiscreteWaveletTransform)] = (value => Math.Log(1e-6 + Math.Abs(value)), 1),
        [nameof(IAudioFeature.Enum.AmplitudeProfileDiscretization)] = (value => value, 1),
        // Oktaven statt Hz; unter 20 Hz (auch 0 = keine Tonhöhe gefunden) zählt alles als 20 Hz
        [nameof(IAudioFeature.Enum.DominantPitchDetection)] = (value => Math.Log2(Math.Max(value, 20)), 2),
        // Der Verlauf steckt größtenteils schon in AmplitudeProfileDiscretization, deshalb halbes Gewicht
        [nameof(IAudioFeature.Enum.NumericTransientAssessment)] = (value => value, 0.5),
        // Verhältnis statt Differenz: 0,1 s zu 0,2 s ist ein so großer Unterschied wie 2 s zu 4 s
        [nameof(IAudioFeature.Enum.SampleDuration)] = (value => Math.Log(Math.Max(value, 0.001)), 1.5),
    };

    // Ergebnisse eines Samples mit aufbereiteten Werten. Unbekannte Features bleiben unverändert.
    public static IReadOnlyDictionary<string, double[]> Prepare(IReadOnlyDictionary<string, double[]> result) =>
        result.ToDictionary(
            feature => feature.Key,
            feature => Scaling.TryGetValue(feature.Key, out var scaling)
                ? Array.ConvertAll(feature.Value, value => scaling.Transform(value))
                : feature.Value);

    // Gewicht pro Feature für PlotCalculation.BuildFeatureMatrix: Gewicht aus der UI mal Grundgewicht, geteilt durch die
    // Wurzel der Spaltenanzahl. Nach dem Standardisieren trägt so jedes Feature bei Gewicht 1 gleich viel zum Abstand bei,
    // egal ob es 1 Wert (Länge) oder 512 Werte (STFT) liefert. Vorher bestimmte praktisch nur die STFT die Karte.
    public static Dictionary<string, double> Weights(
        IReadOnlyList<IReadOnlyDictionary<string, double[]>> results,
        IReadOnlyDictionary<string, double>? uiWeights)
    {
        var lengths = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var result in results)
        {
            foreach (var (feature, values) in result)
            {
                lengths[feature] = Math.Max(lengths.GetValueOrDefault(feature), values.Length);
            }
        }

        return lengths.ToDictionary(
            entry => entry.Key,
            entry => (uiWeights?.GetValueOrDefault(entry.Key, 1.0) ?? 1.0)
                     * (Scaling.TryGetValue(entry.Key, out var scaling) ? scaling.Weight : 1.0)
                     / Math.Sqrt(Math.Max(1, entry.Value)),
            StringComparer.Ordinal);
    }
}
