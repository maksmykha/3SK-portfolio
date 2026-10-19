using System;
using System.Collections.Generic;
using System.Numerics;

namespace audioDWTvisualisation.Dwt;

internal static class HaarDwt
{
    private const double InverseSqrtTwo = 0.7071067811865475244;

    public static double[] Transform(double[] samples)
    {
        var length = 1;
        while (length < samples.Length)
            length = checked(length * 2);

        var approximation = new double[length];
        Array.Copy(samples, approximation, samples.Length);
        var details = new List<double[]>(BitOperations.Log2((uint)length));
        var currentLength = length;

        while (currentLength > 1)
        {
            var halfLength = currentLength / 2;
            var nextApproximation = new double[halfLength];
            var levelDetails = new double[halfLength];
            for (var index = 0; index < halfLength; index++)
            {
                var first = approximation[index * 2];
                var second = approximation[index * 2 + 1];
                nextApproximation[index] = (first + second) * InverseSqrtTwo;
                levelDetails[index] = (first - second) * InverseSqrtTwo;
            }

            details.Add(levelDetails);
            approximation = nextApproximation;
            currentLength = halfLength;
        }

        var coefficients = new double[length];
        var offset = 0;
        Array.Copy(approximation, 0, coefficients, offset, approximation.Length);
        offset += approximation.Length;
        foreach (var levelDetails in details)
        {
            Array.Copy(levelDetails, 0, coefficients, offset, levelDetails.Length);
            offset += levelDetails.Length;
        }

        return coefficients;
    }
}