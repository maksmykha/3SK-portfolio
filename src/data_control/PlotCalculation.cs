namespace _3SK.DATA_CONTROL;

/// <summary>
/// Berechnungen für RequestPlotUpdate (siehe Softwarearchitektur, "Speicherverwaltung zu UI").
/// Arbeitet immer auf einer Kopie, die gespeicherten Analyseergebnisse bleiben unverändert.
///
/// Ein Analyseergebnis ist hier ein Dictionary Feature-Name → Werte. Das entspricht dem Result
/// des FeatureTemplates der Analyse, mit dem Enum-Wert des Verfahrens als String.
/// </summary>
public static class PlotCalculation
{
    /// <summary>
    /// Legt die Ergebnisse aller Samples als Matrix ab: eine Zeile pro Sample, die Features nach Namen
    /// sortiert hintereinander. Fehlt ein Feature oder ist es kürzer als bei anderen Samples, wird mit 0 aufgefüllt.
    /// </summary>
    /// <param name="featureWeights">Wichtung pro Feature-Name. Fehlende Features haben die Wichtung 1.</param>
    public static (double[][] Rows, double[] ColumnWeights) BuildFeatureMatrix(
        IReadOnlyList<IReadOnlyDictionary<string, double[]>> results,
        IReadOnlyDictionary<string, double>? featureWeights = null)
    {
        var featureLengths = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var result in results)
        {
            foreach (var (feature, values) in result)
            {
                featureLengths[feature] = Math.Max(featureLengths.GetValueOrDefault(feature), values.Length);
            }
        }

        var columnCount = featureLengths.Values.Sum();
        var columnWeights = new double[columnCount];
        var column = 0;
        foreach (var (feature, length) in featureLengths)
        {
            Array.Fill(columnWeights, featureWeights?.GetValueOrDefault(feature, 1.0) ?? 1.0, column, length);
            column += length;
        }

        var rows = new double[results.Count][];
        for (var i = 0; i < results.Count; i++)
        {
            rows[i] = new double[columnCount];
            column = 0;
            foreach (var (feature, length) in featureLengths)
            {
                if (results[i].TryGetValue(feature, out var values))
                {
                    Array.Copy(values, 0, rows[i], column, values.Length);
                }
                column += length;
            }
        }

        return (rows, columnWeights);
    }

    /// <summary>Bringt jede Spalte auf Mittelwert 0 und Varianz 1. Konstante Spalten werden zu 0.</summary>
    public static void Standardize(double[][] rows)
    {
        if (rows.Length == 0)
        {
            return;
        }

        for (var c = 0; c < rows[0].Length; c++)
        {
            var mean = rows.Average(row => row[c]);
            var standardDeviation = Math.Sqrt(rows.Average(row => (row[c] - mean) * (row[c] - mean)));

            foreach (var row in rows)
            {
                row[c] = standardDeviation < 1e-12 ? 0.0 : (row[c] - mean) / standardDeviation;
            }
        }
    }

    /// <summary>Multipliziert jede Spalte mit ihrer Wichtung.</summary>
    public static void ApplyWeights(double[][] rows, double[] columnWeights)
    {
        foreach (var row in rows)
        {
            for (var c = 0; c < row.Length; c++)
            {
                row[c] *= columnWeights[c];
            }
        }
    }

    /// <summary>
    /// Für jedes Sample die k nächsten anderen Samples (euklidischer Abstand), aufsteigend sortiert.
    /// Statt einer vollen Distanzmatrix werden nur die Nachbarn behalten, damit der Speicherbedarf
    /// bei vielen Samples nicht quadratisch wächst.
    /// </summary>
    public static (int Index, double Distance)[][] NearestNeighbours(double[][] rows, int k)
    {
        var n = rows.Length;
        k = Math.Clamp(k, 0, Math.Max(0, n - 1));
        var result = new (int Index, double Distance)[n][];

        Parallel.For(0, n, i =>
        {
            result[i] = Enumerable.Range(0, n)
                .Where(j => j != i)
                .Select(j => (Index: j, Distance: EuclideanDistance(rows[i], rows[j])))
                .OrderBy(neighbour => neighbour.Distance)
                .Take(k)
                .ToArray();
        });

        return result;
    }

    /// <summary>
    /// Platzhalter bis UMAP angebunden ist: verwendet die ersten beiden Spalten als 2D-Koordinaten.
    /// </summary>
    public static (double x, double y)[] ReduceTo2D(double[][] rows) =>
        rows.Select(row => (row.Length > 0 ? row[0] : 0.0, row.Length > 1 ? row[1] : 0.0)).ToArray();

    public static double EuclideanDistance(double[] a, double[] b)
    {
        var sum = 0.0;
        for (var i = 0; i < a.Length; i++)
        {
            sum += (a[i] - b[i]) * (a[i] - b[i]);
        }
        return Math.Sqrt(sum);
    }
}
