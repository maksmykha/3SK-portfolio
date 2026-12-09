using System.Numerics;
using MathNet.Numerics.IntegralTransforms;
using _3SK.ANALYSIS;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

// FastFourier muss genau dasselbe liefern wie MathNet mit AsymmetricScaling, nur schneller
[Collection("Analysis")]
public class FastFourierTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(8)]
    [InlineData(12)]
    [InlineData(97)]
    [InlineData(1000)]
    [InlineData(1024)]
    [InlineData(44101)]
    [InlineData(88200)]
    [InlineData(2 * 44101)]
    public void MatchesMathNetForAnyLength(int length)
    {
        var random = new Random(length);
        var signal = Enumerable.Range(0, length).Select(_ => new Complex(random.NextDouble() * 2 - 1, 0)).ToArray();
        var expected = signal.ToArray();
        Fourier.Forward(expected, FourierOptions.AsymmetricScaling);

        var actual = signal.ToArray();
        FastFourier.Forward(actual);

        var tolerance = 1e-9 * Math.Max(1, length);
        for (var i = 0; i < length; i++)
        {
            Assert.True(Complex.Abs(expected[i] - actual[i]) < tolerance, $"bin {i}: {expected[i]} vs {actual[i]}");
        }
    }

    // Komplexe Eingaben (nicht nur reelle Audiosignale) werden genauso richtig transformiert
    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(16)]
    [InlineData(1000)]
    public void MatchesMathNetForComplexInput(int length)
    {
        var random = new Random(length);
        var signal = Enumerable.Range(0, length)
            .Select(_ => new Complex(random.NextDouble() * 2 - 1, random.NextDouble() * 2 - 1)).ToArray();
        var expected = signal.ToArray();
        Fourier.Forward(expected, FourierOptions.AsymmetricScaling);

        var actual = signal.ToArray();
        FastFourier.Forward(actual);

        for (var i = 0; i < length; i++)
        {
            Assert.True(Complex.Abs(expected[i] - actual[i]) < 1e-9 * length, $"bin {i}: {expected[i]} vs {actual[i]}");
        }
    }

    [Fact]
    public void EmptyInputStaysEmpty()
    {
        var data = Array.Empty<Complex>();
        FastFourier.Forward(data);
        Assert.Empty(data);
    }
}
