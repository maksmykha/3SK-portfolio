using System.Buffers;
using System.Numerics;
using MathNet.Numerics.IntegralTransforms;

namespace _3SK.ANALYSIS;

// Betragsspektrum eines reellen Signals für die Frequenzen von 0 Hz bis zur halben Abtastrate.
//
// Schnell, weil das Signal mit Nullen auf die nächste Zweierpotenz verlängert wird (Zero-Padding).
// Für solche Längen nutzt MathNet die schnelle Radix-2-FFT. Bei anderen Längen (z. B. 88.200 Samples
// = 2 Sekunden bei 44,1 kHz) weicht MathNet auf den Bluestein-Algorithmus aus. Der rechnet mehrere FFTs
// der doppelten Größe und legt bei jedem Aufruf mehrere große Arrays an. Laufen viele Analysen parallel,
// ist der Garbage Collector dann ständig mit diesen Arrays beschäftigt.
// Zero-Padding ändert nicht das Spektrum, sondern tastet es nur feiner ab: Bin k liegt bei
// k * Abtastrate / FftLength Hz (siehe FrequencyOfBin).
//
// Die Puffer kommen aus dem ArrayPool und werden mit Dispose zurückgegeben, deshalb mit using verwenden:
//     using var spectrum = MagnitudeSpectrum.Of(signal);
public readonly struct MagnitudeSpectrum : IDisposable
{
    private readonly double[] magnitudes;

    // Länge der FFT (Zweierpotenz, mindestens so lang wie das Signal)
    public int FftLength { get; }

    // Beträge der Bins 0 bis FftLength / 2 (0 Hz bis halbe Abtastrate). Die zweite Hälfte des Spektrums
    // ist bei reellen Signalen gespiegelt und wird nicht gebraucht.
    public ReadOnlySpan<double> Magnitudes => magnitudes.AsSpan(0, FftLength / 2 + 1);

    private MagnitudeSpectrum(double[] magnitudes, int fftLength)
    {
        this.magnitudes = magnitudes;
        FftLength = fftLength;
    }

    // Frequenz in Hz, für die ein Bin steht
    public double FrequencyOfBin(int bin, uint sampleRate) => bin * (double)sampleRate / FftLength;

    public static MagnitudeSpectrum Of(ReadOnlySpan<double> signal)
    {
        // Mindestens 16, weil der ArrayPool keine kleineren Arrays verwaltet und sonst ein längeres zurückgäbe
        var fftLength = (int)Math.Max(16, BitOperations.RoundUpToPowerOf2((uint)signal.Length));

        var complex = ArrayPool<Complex>.Shared.Rent(fftLength);
        try
        {
            // Fourier.Forward rechnet über die ganze Array-Länge. Der Pool liefert für Zweierpotenzen
            // genau diese Länge, sonst wird zur Sicherheit ein passendes Array angelegt.
            if (complex.Length != fftLength)
            {
                ArrayPool<Complex>.Shared.Return(complex);
                complex = new Complex[fftLength];
            }

            for (var i = 0; i < signal.Length; i++)
            {
                complex[i] = new Complex(signal[i], 0);
            }
            complex.AsSpan(signal.Length).Clear();

            // AsymmetricScaling: Hinrichtung ohne Skalierung, wie bisher in STFT und Dominant Pitch Detection
            Fourier.Forward(complex, FourierOptions.AsymmetricScaling);

            var magnitudes = ArrayPool<double>.Shared.Rent(fftLength / 2 + 1);
            for (var i = 0; i <= fftLength / 2; i++)
            {
                magnitudes[i] = complex[i].Magnitude;
            }

            return new MagnitudeSpectrum(magnitudes, fftLength);
        }
        finally
        {
            ArrayPool<Complex>.Shared.Return(complex);
        }
    }

    public void Dispose()
    {
        if (magnitudes is not null)
        {
            ArrayPool<double>.Shared.Return(magnitudes);
        }
    }
}
