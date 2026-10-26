using Avalonia.Threading;
using WavAudioAnalyzer.Audio;

namespace WavAudioAnalyzer.Analysis;

public sealed record SimilarityParameters(AnalysisMethod Method, object ProcedureParameters);

public sealed class AudioSimilarityService(AudioAnalysisService analysisService)
{
    public uint Compare(AudioFile first, AudioFile second, SimilarityParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(parameters);

        var firstVector = analysisService.Analyze(first, parameters.Method, parameters.ProcedureParameters).ToVector();
        var secondVector = analysisService.Analyze(second, parameters.Method, parameters.ProcedureParameters).ToVector();
        if (firstVector.Length != secondVector.Length)
        {
            throw new InvalidOperationException("Die Analysevektoren haben unterschiedliche Dimensionen.");
        }

        var squaredDistance = 0.0;
        for (var index = 0; index < firstVector.Length; index++)
        {
            var difference = firstVector[index] - secondVector[index];
            squaredDistance += difference * difference;
        }

        var distance = Math.Sqrt(squaredDistance);
        return distance >= uint.MaxValue ? uint.MaxValue : (uint)Math.Round(distance);
    }

    public double[][] CreateDistanceMatrix(
        IReadOnlyList<AudioFile> audioFiles,
        SimilarityParameters parameters,
        MainWindow loggingWindow)
    {
        Dispatcher.UIThread.Invoke(() => {loggingWindow.StatusText.Text = $"Schritt (2/5) Erzeuge Distanzmatrix (0/2)";});

        var matrix = Enumerable.Range(0, audioFiles.Count)
            .Select(_ => new double[audioFiles.Count])
            .ToArray();
        Dispatcher.UIThread.Invoke(() => {loggingWindow.StatusText.Text = $"Schritt (2/5) Erzeuge Distanzmatrix (1/2)";});

        Parallel.For(0, audioFiles.Count, (row) =>
        {
            Dispatcher.UIThread.Invoke(() => {loggingWindow.StatusText.Text = $"Schritt (2/5) Erzeuge Distanzmatrix (1/2) Parallele Iteration {row} gestartet";});
            for (var column = row + 1; column < audioFiles.Count; column++)
            {
                var distance = Compare(audioFiles[row], audioFiles[column], parameters);
                matrix[row][column] = distance;
                matrix[column][row] = distance;
            }
            Dispatcher.UIThread.Invoke(() => {loggingWindow.StatusText.Text = $"Schritt (2/5) Erzeuge Distanzmatrix (1/2) Parallele Iteration {row} beendet";});
        } );

        Dispatcher.UIThread.Invoke(() => {loggingWindow.StatusText.Text = $"Schritt (2/5) Erzeuge Distanzmatrix (2/2)";});

        return matrix;
    }

    public static (double X, double Y)[] CalculatePositions(double[][] distances)
    {
        var count = distances.Length;
        if (count == 0)
        {
            return [];
        }

        if (count == 1)
        {
            return [(0, 0)];
        }

        var squared = new double[count, count];
        var rowMeans = new double[count];
        var grandMean = 0.0;
        for (var row = 0; row < count; row++)
        {
            for (var column = 0; column < count; column++)
            {
                squared[row, column] = distances[row][column] * distances[row][column];
                rowMeans[row] += squared[row, column] / count;
                grandMean += squared[row, column] / (count * count);
            }
        }

        var centered = new double[count, count];
        for (var row = 0; row < count; row++)
        {
            for (var column = 0; column < count; column++)
            {
                centered[row, column] = -0.5 * (squared[row, column] - rowMeans[row] -
                    rowMeans[column] + grandMean);
            }
        }

        var (eigenvalues, eigenvectors) = Diagonalize(centered);
        var order = Enumerable.Range(0, count)
            .OrderByDescending(index => eigenvalues[index])
            .Take(2)
            .ToArray();
        var positions = new (double X, double Y)[count];
        for (var index = 0; index < count; index++)
        {
            positions[index] = (
                eigenvectors[index, order[0]] * Math.Sqrt(Math.Max(0, eigenvalues[order[0]])),
                order.Length > 1
                    ? eigenvectors[index, order[1]] * Math.Sqrt(Math.Max(0, eigenvalues[order[1]]))
                    : 0);
        }

        return positions;
    }

    private static (double[] Values, double[,] Vectors) Diagonalize(double[,] matrix)
    {
        var size = matrix.GetLength(0);
        var vectors = new double[size, size];
        for (var index = 0; index < size; index++)
        {
            vectors[index, index] = 1;
        }

        for (var iteration = 0; iteration < size * size * 10; iteration++)
        {
            var p = 0;
            var q = 0;
            var largest = 0.0;
            for (var row = 0; row < size; row++)
            {
                for (var column = row + 1; column < size; column++)
                {
                    if (Math.Abs(matrix[row, column]) > largest)
                    {
                        largest = Math.Abs(matrix[row, column]);
                        p = row;
                        q = column;
                    }
                }
            }

            if (largest < 1e-10)
            {
                break;
            }

            var angle = 0.5 * Math.Atan2(2 * matrix[p, q], matrix[q, q] - matrix[p, p]);
            var cosine = Math.Cos(angle);
            var sine = Math.Sin(angle);
            var pp = cosine * cosine * matrix[p, p] - 2 * sine * cosine * matrix[p, q] +
                     sine * sine * matrix[q, q];
            var qq = sine * sine * matrix[p, p] + 2 * sine * cosine * matrix[p, q] +
                     cosine * cosine * matrix[q, q];

            for (var index = 0; index < size; index++)
            {
                if (index == p || index == q)
                {
                    continue;
                }

                var ip = matrix[index, p];
                var iq = matrix[index, q];
                matrix[index, p] = matrix[p, index] = cosine * ip - sine * iq;
                matrix[index, q] = matrix[q, index] = sine * ip + cosine * iq;
            }

            matrix[p, p] = pp;
            matrix[q, q] = qq;
            matrix[p, q] = matrix[q, p] = 0;

            for (var index = 0; index < size; index++)
            {
                var ip = vectors[index, p];
                var iq = vectors[index, q];
                vectors[index, p] = cosine * ip - sine * iq;
                vectors[index, q] = sine * ip + cosine * iq;
            }
        }

        var values = new double[size];
        for (var index = 0; index < size; index++)
        {
            values[index] = matrix[index, index];
        }

        return (values, vectors);
    }
}
