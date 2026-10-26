namespace WavAudioAnalyzer.Analysis;

internal static class FourierTransform
{
    public static float[] GetMagnitudes(ReadOnlySpan<float> samples, int fftSize)
    {
        var real = new double[fftSize];
        var imaginary = new double[fftSize];
        var sampleCount = Math.Min(samples.Length, fftSize);

        for (var index = 0; index < sampleCount; index++)
        {
            var window = sampleCount <= 1
                ? 1.0
                : 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * index / (sampleCount - 1));
            real[index] = samples[index] * window;
        }

        var reversed = 0;
        for (var index = 1; index < fftSize; index++)
        {
            var bit = fftSize >> 1;
            for (; (reversed & bit) != 0; bit >>= 1)
            {
                reversed ^= bit;
            }

            reversed ^= bit;
            if (index < reversed)
            {
                (real[index], real[reversed]) = (real[reversed], real[index]);
            }
        }

        for (var length = 2; length <= fftSize; length <<= 1)
        {
            var angle = -2.0 * Math.PI / length;
            var rootReal = Math.Cos(angle);
            var rootImaginary = Math.Sin(angle);
            for (var start = 0; start < fftSize; start += length)
            {
                var factorReal = 1.0;
                var factorImaginary = 0.0;
                for (var offset = 0; offset < length / 2; offset++)
                {
                    var even = start + offset;
                    var odd = even + length / 2;
                    var oddReal = real[odd] * factorReal - imaginary[odd] * factorImaginary;
                    var oddImaginary = real[odd] * factorImaginary + imaginary[odd] * factorReal;
                    real[odd] = real[even] - oddReal;
                    imaginary[odd] = imaginary[even] - oddImaginary;
                    real[even] += oddReal;
                    imaginary[even] += oddImaginary;

                    (factorReal, factorImaginary) =
                        (factorReal * rootReal - factorImaginary * rootImaginary,
                         factorReal * rootImaginary + factorImaginary * rootReal);
                }
            }
        }

        var magnitudes = new float[fftSize / 2 + 1];
        for (var index = 0; index < magnitudes.Length; index++)
        {
            magnitudes[index] = (float)Math.Sqrt(real[index] * real[index] + imaginary[index] * imaginary[index]);
        }

        return magnitudes;
    }
}
