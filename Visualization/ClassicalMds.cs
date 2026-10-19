using System;
using System.Linq;

namespace audioDWTvisualisation.Visualization;

internal static class ClassicalMds
{
    public static (double X, double Y)[] Project(double[,] distances)
    {
        var count = distances.GetLength(0);
        var coordinates = new (double X, double Y)[count];
        if (count < 2)
            return coordinates;

        var squaredDistances = new double[count, count];
        var rowMeans = new double[count];
        var totalMean = 0d;
        for (var row = 0; row < count; row++)
        {
            for (var column = 0; column < count; column++)
            {
                var squared = distances[row, column] * distances[row, column];
                squaredDistances[row, column] = squared;
                rowMeans[row] += squared;
            }

            rowMeans[row] /= count;
            totalMean += rowMeans[row];
        }

        totalMean /= count;
        var gram = new double[count, count];
        for (var row = 0; row < count; row++)
            for (var column = 0; column < count; column++)
                gram[row, column] = -0.5 * (squaredDistances[row, column] - rowMeans[row] - rowMeans[column] + totalMean);

        var (eigenvalues, eigenvectors) = SymmetricEigenvectors(gram);
        var order = Enumerable.Range(0, count).OrderByDescending(index => eigenvalues[index]).Take(2).ToArray();
        for (var dimension = 0; dimension < order.Length; dimension++)
        {
            var eigenIndex = order[dimension];
            var scale = Math.Sqrt(Math.Max(eigenvalues[eigenIndex], 0));
            for (var point = 0; point < count; point++)
            {
                var value = eigenvectors[point, eigenIndex] * scale;
                if (dimension == 0)
                    coordinates[point].X = value;
                else
                    coordinates[point].Y = value;
            }
        }

        return coordinates;
    }

    private static (double[] Values, double[,] Vectors) SymmetricEigenvectors(double[,] matrix)
    {
        var size = matrix.GetLength(0);
        var vectors = new double[size, size];
        for (var index = 0; index < size; index++)
            vectors[index, index] = 1;

        var maxSweeps = 50;
        for (var sweep = 0; sweep < maxSweeps; sweep++)
        {
            var largest = 0d;
            for (var row = 0; row < size; row++)
            {
                for (var column = row + 1; column < size; column++)
                    largest = Math.Max(largest, Math.Abs(matrix[row, column]));
            }

            if (largest < 1e-12)
                break;

            for (var p = 0; p < size - 1; p++)
            {
                for (var q = p + 1; q < size; q++)
                {
                    var apq = matrix[p, q];
                    if (Math.Abs(apq) < 1e-15)
                        continue;

                    var angle = 0.5 * Math.Atan2(2 * apq, matrix[q, q] - matrix[p, p]);
                    var cosine = Math.Cos(angle);
                    var sine = Math.Sin(angle);
                    var app = matrix[p, p];
                    var aqq = matrix[q, q];

                    matrix[p, p] = cosine * cosine * app - 2 * sine * cosine * apq + sine * sine * aqq;
                    matrix[q, q] = sine * sine * app + 2 * sine * cosine * apq + cosine * cosine * aqq;
                    matrix[p, q] = matrix[q, p] = 0;

                    for (var index = 0; index < size; index++)
                    {
                        if (index != p && index != q)
                        {
                            var aip = matrix[index, p];
                            var aiq = matrix[index, q];
                            matrix[index, p] = matrix[p, index] = cosine * aip - sine * aiq;
                            matrix[index, q] = matrix[q, index] = sine * aip + cosine * aiq;
                        }

                        var vip = vectors[index, p];
                        var viq = vectors[index, q];
                        vectors[index, p] = cosine * vip - sine * viq;
                        vectors[index, q] = sine * vip + cosine * viq;
                    }
                }
            }
        }

        var values = new double[size];
        for (var index = 0; index < size; index++)
            values[index] = matrix[index, index];
        return (values, vectors);
    }
}