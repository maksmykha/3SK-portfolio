using UMAP;
using System.Threading;
namespace _3SK.DATA_CONTROL;

// Berechnungen für RequestPlotUpdate (siehe Softwarearchitektur, "Speicherverwaltung zu UI").
// Arbeitet immer auf einer Kopie, die gespeicherten Analyseergebnisse bleiben unverändert.
//
// Ein Analyseergebnis ist hier ein Dictionary Feature-Name → Werte. Das entspricht dem Result
// des FeatureTemplates der Analyse, mit dem Enum-Wert des Verfahrens als String.
public static class PlotCalculation
{
    // Legt die Ergebnisse aller Samples als Matrix ab: eine Zeile pro Sample, die Features nach Namen
    // sortiert hintereinander. Fehlt ein Feature oder ist es kürzer als bei anderen Samples, wird mit 0 aufgefüllt.
    // featureWeights: Wichtung pro Feature-Name. Fehlende Features haben die Wichtung 1.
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

    // Bringt jede Spalte auf Mittelwert 0 und Varianz 1. Konstante Spalten werden zu 0.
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

    // Multipliziert jede Spalte mit ihrer Wichtung.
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

    
    // Für jedes Sample die k nächsten anderen Samples (euklidischer Abstand), aufsteigend sortiert.
    // Statt einer vollen Distanzmatrix werden nur die Nachbarn behalten, damit der Speicherbedarf
    // bei vielen Samples nicht quadratisch wächst.
    public static (int Index, double Distance)[][] NearestNeighbours(
        double[][] rows, int k, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var n = rows.Length;
        k = Math.Clamp(k, 0, Math.Max(0, n - 1));

        var result = new (int Index, double Distance)[n][];

        // Ohne angeforderte Nachbarn ist keine Distanzberechnung notwendig
        if (k == 0)
        {
            Array.Fill(result, Array.Empty<(int Index, double Distance)>());

            return result;
        }

        // Ermöglicht den Abbruch der parallelen Nachbarberechnung.
        var options = new ParallelOptions
        {
            CancellationToken = cancellationToken
        };

        Parallel.For(0, n, options, i =>
        {
            // Behält nur die k nächsten Nachbarn des aktuellen Samples
            var nearest = new PriorityQueue<
                (int Index, double Distance),
                (double NegativeDistance, int NegativeIndex)>();

            for (var j = 0; j < n; j++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Ein Sample ist nicht sein eigener Nachbar
                if (i == j)
                {
                    continue;
                }

                var distance = EuclideanDistance(rows[i], rows[j]);

                var neighbour = (Index: j, Distance: distance);
                var priority = (-distance, -j);

                if (nearest.Count < k)
                {
                    nearest.Enqueue(neighbour, priority);
                }
                else
                {
                    // Verwirft den am weitesten entfernten Kandidaten
                    nearest.EnqueueDequeue(neighbour, priority);
                }
            }

            // Übernimmt die Nachbarn in aufsteigender Distanzreihenfolge
            var neighbours = new (int Index, double Distance)[nearest.Count];

            for (var index = neighbours.Length - 1; index >= 0; index--)
            {
                cancellationToken.ThrowIfCancellationRequested();

                neighbours[index] = nearest.Dequeue();
            }

            result[i] = neighbours;
        });

        cancellationToken.ThrowIfCancellationRequested();

        return result;
    }


    
    
    // Projiziert die mehrdimensionalen Feature-Vektoren mittels UMAP auf zwei Dimensionen.
    // Die Reihenfolge der Samples bleibt erhalten, damit die Koordinaten den Dateien zugeordnet werden können.
    public static (double x, double y)[] ReduceTo2D(double[][] rows, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (rows.Length == 0)
        {
            return Array.Empty<(double x, double y)>();
        }
        // beim programmieren immer über ausnahmefälle denken wenn die daten/variablen doch falschen ankmmen!!!!!!!!
        if (rows[0].Length == 0)
        {
            return new (double x, double y)[rows.Length];
        }

        if (rows.Length == 1)
        {
            return new[] { (0.0, 0.0) };
        }
        // Identische Feature-Vektoren besitzen keine unterscheidbare Struktur
        if (rows.All(row => row.SequenceEqual(rows[0])))
        {
            return new (double x, double y)[rows.Length];
        }

        // Bei zwei Samples entspricht der Abstand im Plot ihrem euklidischen Abstand.
        if (rows.Length == 2)
        {
            var distance = EuclideanDistance(rows[0], rows[1]);
            return new[] { (0.0, 0.0), (distance, 0.0) };
        }

        // UMAP erwartet float statt double. Die ursprüngliche Matrix bleibt unverändert.
        var vectors = rows
            .Select(row => row.Select(value => (float)value).ToArray())
            .ToArray();

        // Begrenzt die Nachbarschaftsgröße bei kleinen Sample-Bibliotheken.
        const int defaultNeighbors = 13;
        var numberOfNeighbors = Math.Min(defaultNeighbors, rows.Length - 1);

        // Verwendet dieselbe Distanzmetrik wie NearestNeighbours.
        var umap = new Umap(
            distance: Umap.DistanceFunctions.Euclidean,
            dimensions: 2,
            numberOfNeighbors: numberOfNeighbors);

        // Initialisiert die Projektion und ermittelt die Anzahl der Optimierungsdurchläufe.
        cancellationToken.ThrowIfCancellationRequested();
        var epochs = umap.InitializeFit(vectors);

        for (var i = 0; i < epochs; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            umap.Step();
        }

        // Wandelt das Embedding in das von DataControl erwartete Koordinatenformat um.
        return umap.GetEmbedding()
            .Select(point => (x: (double)point[0], y: (double)point[1]))
            .ToArray();
    }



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
