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
    // Die feste Sortierung (Ordinal, unabhängig von der Spracheinstellung) sorgt dafür, dass jede Spalte
    // bei allen Samples dasselbe Feature enthält.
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

    // Bringt jede Spalte auf Mittelwert 0 und Varianz 1 (z-Standardisierung: https://de.wikipedia.org/wiki/Standardisierung_(Statistik)).
    // Konstante Spalten werden zu 0. Der Schwellwert 1e-12 statt == 0 fängt Rundungsfehler ab,
    // durch die eine konstante Spalte eine winzige Standardabweichung bekommen kann.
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
    //
    // Die Rechenzeit ist trotzdem O(n² · Features), weil jedes Paar verglichen wird. Für einige tausend Samples
    // reicht das. Suchbäume wie ein KD-Baum bringen bei vielen Feature-Dimensionen kaum Vorteil
    // (Fluch der Dimensionalität: https://de.wikipedia.org/wiki/Fluch_der_Dimensionalit%C3%A4t),
    // erst bei sehr großen Bibliotheken wäre eine approximative Suche sinnvoll.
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

        var options = new ParallelOptions
        {
            CancellationToken = cancellationToken
        };

        Parallel.For(0, n, options, i =>
        {
            // Behält nur die k nächsten Nachbarn des aktuellen Samples. PriorityQueue gibt immer das Element mit
            // der kleinsten Priorität zuerst heraus. Durch die negierte Distanz ist das der am weitesten entfernte
            // Kandidat, der so als Erster verdrängt wird. Bei gleicher Distanz wird über den negierten
            // Index der größere Index verdrängt, so ist das Ergebnis immer gleich.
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

            // Die Queue gibt den entferntesten zuerst heraus, deshalb wird das Array von hinten befüllt,
            // damit es aufsteigend nach Distanz sortiert ist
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
    // UMAP-Verfahren: https://arxiv.org/abs/1802.03426, verwendete Bibliothek: https://www.nuget.org/packages/UMAP
    public static (double x, double y)[] ReduceTo2D(double[][] rows, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (rows.Length == 0)
        {
            return Array.Empty<(double x, double y)>();
        }
        // Sonderfälle vorab, weil UMAP dafür keine sinnvolle Projektion liefert:
        // ohne Features, mit nur einem Sample oder wenn alle Vektoren gleich sind (alle Abstände 0) → Ursprung
        if (rows[0].Length == 0)
        {
            return new (double x, double y)[rows.Length];
        }

        if (rows.Length == 1)
        {
            return new[] { (0.0, 0.0) };
        }
        if (rows.All(row => row.SequenceEqual(rows[0])))
        {
            return new (double x, double y)[rows.Length];
        }

        // Zwei Punkte lassen sich exakt in 2D darstellen, UMAP ist dafür nicht nötig:
        // der Abstand im Plot entspricht ihrem euklidischen Abstand.
        if (rows.Length == 2)
        {
            var distance = EuclideanDistance(rows[0], rows[1]);
            return new[] { (0.0, 0.0), (distance, 0.0) };
        }

        // UMAP erwartet float statt double. Die ursprüngliche Matrix bleibt unverändert.
        var vectors = rows
            .Select(row => row.Select(value => (float)value).ToArray())
            .ToArray();

        // Anzahl Nachbarn, die UMAP pro Punkt betrachtet: klein = lokale Struktur, groß = globale Struktur.
        // Mehr als n - 1 Nachbarn gibt es nicht, deshalb bei kleinen Bibliotheken begrenzt.
        // TODO: Wahl von 13 begründen, der Default der UMAP-Referenzimplementierung ist 15
        const int defaultNeighbors = 13;
        var numberOfNeighbors = Math.Min(defaultNeighbors, rows.Length - 1);

        // Verwendet dieselbe Distanzmetrik wie NearestNeighbours.
        // Fester Seed: Dieselben Daten ergeben immer dieselbe Karte. Sonst würfelt jede Neuberechnung
        // (z. B. wenn DataControl nach einem Rescan von sich aus neue Plot-Daten schickt) die Anordnung neu.
        var umap = new Umap(
            distance: Umap.DistanceFunctions.Euclidean,
            random: new SeededRandom(UmapSeed),
            dimensions: 2,
            numberOfNeighbors: numberOfNeighbors);

        // Schrittweise statt in einem Aufruf, damit zwischen den Optimierungsdurchläufen abgebrochen werden kann
        // (z. B. wenn schon eine neuere Plot-Anfrage wartet)
        cancellationToken.ThrowIfCancellationRequested();
        var epochs = umap.InitializeFit(vectors);

        for (var i = 0; i < epochs; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            umap.Step();
        }

        return umap.GetEmbedding()
            .Select(point => (x: (double)point[0], y: (double)point[1]))
            .ToArray();
    }



    public const int UmapSeed = 3;

    // Zufallsquelle für UMAP mit festem Seed. IsThreadSafe = false, damit UMAP die Zufallszahlen in fester
    // Reihenfolge zieht; parallel gezogen wäre das Ergebnis trotz Seed nicht reproduzierbar.
    private sealed class SeededRandom(int seed) : IProvideRandomValues
    {
        private readonly Random random = new(seed);

        public bool IsThreadSafe => false;

        public int Next(int minValue, int maxValue) => random.Next(minValue, maxValue);

        public float NextFloat() => random.NextSingle();

        public void NextFloats(Span<float> buffer)
        {
            for (var i = 0; i < buffer.Length; i++)
            {
                buffer[i] = random.NextSingle();
            }
        }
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
