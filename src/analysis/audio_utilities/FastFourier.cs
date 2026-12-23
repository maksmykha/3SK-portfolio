using System.Buffers;
using System.Collections.Concurrent;
using System.Numerics;

namespace _3SK.ANALYSIS;

// Schnelle diskrete Fourier-Transformation für beliebige Längen. Liefert dasselbe Ergebnis wie
// MathNet Fourier.Forward(data, FourierOptions.AsymmetricScaling): X[k] = Summe x[n] * e^(-2*pi*i*k*n/N), ohne Skalierung.
//
// Warum nicht direkt MathNet: Für Längen, die keine Zweierpotenz sind (fast alle WAV-Dateien), nimmt MathNet den
// Bluestein-Algorithmus und legt dabei bei jedem Aufruf mehrere große Arrays neu an. Das war bei 3SK über 90 %
// der Analysezeit. Hier läuft derselbe Algorithmus mit wiederverwendeten Puffern (ArrayPool) und
// zwischengespeicherten Drehfaktoren, das Ergebnis ist bis auf Rundungsfehler gleich.
// Bluestein: https://de.wikipedia.org/wiki/Chirp-z-Transformation
public static class FastFourier
{
    // Drehfaktoren werden bis zu dieser FFT-Länge zwischengespeichert (2^20: 8 MB pro Länge), darüber neu berechnet
    private const int MaxCachedLength = 1 << 20;
    private static readonly ConcurrentDictionary<int, Complex[]> TwiddleCache = new();

    public static void Forward(Complex[] data) => Forward(data.AsSpan());

    public static void Forward(Span<Complex> data)
    {
        var n = data.Length;
        if (n <= 1)
        {
            return;
        }

        // Audiosignale sind reell: Bei gerader Länge reicht eine komplexe FFT der halben Länge
        if (n % 2 == 0 && n >= 4 && IsReal(data))
        {
            RealEven(data);
            return;
        }

        if (BitOperations.IsPow2(n))
        {
            Radix2(data, inverse: false);
            return;
        }

        Bluestein(data);
    }

    private static bool IsReal(ReadOnlySpan<Complex> data)
    {
        foreach (var value in data)
        {
            if (value.Imaginary != 0)
            {
                return false;
            }
        }

        return true;
    }

    // Reelles Signal der Länge N = 2h: gerade Samples als Realteil, ungerade als Imaginärteil, eine FFT der Länge h,
    // danach werden die beiden Hälften wieder getrennt. Die zweite Hälfte des Spektrums ist bei reellen Signalen
    // gespiegelt (konjugiert komplex) und wird daraus gefüllt.
    private static void RealEven(Span<Complex> data)
    {
        var n = data.Length;
        var h = n / 2;
        var packed = ArrayPool<Complex>.Shared.Rent(h);
        try
        {
            var z = packed.AsSpan(0, h);
            for (var k = 0; k < h; k++)
            {
                z[k] = new Complex(data[2 * k].Real, data[2 * k + 1].Real);
            }

            Forward(z);
            for (var k = 0; k <= h; k++)
            {
                var zk = z[k % h];
                var zMirror = Complex.Conjugate(z[(h - k) % h]);
                var even = (zk + zMirror) * 0.5;
                var odd = (zk - zMirror) * new Complex(0, -0.5);
                var value = even + Complex.FromPolarCoordinates(1, -2 * Math.PI * k / n) * odd;
                data[k] = value;
                if (k > 0 && k < h)
                {
                    data[n - k] = Complex.Conjugate(value);
                }
            }
        }
        finally
        {
            ArrayPool<Complex>.Shared.Return(packed);
        }
    }

    // Bluestein: Die DFT der Länge N wird als Faltung geschrieben und mit drei FFTs der Zweierpotenz-Länge M >= 2N-1 berechnet
    private static void Bluestein(Span<Complex> data)
    {
        var n = data.Length;
        var kernel = BluesteinKernel.For(n);
        var m = kernel.Spectrum.Length;
        // Ein Pool-Array kann größer sein und alte Werte enthalten. Die FFT darf nur m Elemente sehen,
        // und der unbenutzte Teil des Faltungsvektors muss für das Zero-Padding gelöscht werden.
        var a = ArrayPool<Complex>.Shared.Rent(m);
        try
        {
            var aSpan = a.AsSpan(0, m);
            for (var k = 0; k < n; k++)
            {
                aSpan[k] = data[k] * kernel.Chirp[k];
            }
            aSpan[n..].Clear();

            Radix2(aSpan, inverse: false);
            for (var k = 0; k < m; k++)
            {
                aSpan[k] *= kernel.Spectrum[k];
            }

            Radix2(aSpan, inverse: true);
            var scale = 1.0 / m;
            for (var k = 0; k < n; k++)
            {
                data[k] = aSpan[k] * kernel.Chirp[k] * scale;
            }
        }
        finally
        {
            ArrayPool<Complex>.Shared.Return(a);
        }
    }

    // Chirp und FFT des Faltungskerns hängen nur von der Länge ab. Die STFT transformiert pro Datei viele Abschnitte
    // fast gleicher Länge, deshalb merkt sich jeder Thread die zuletzt benutzten Längen.
    private sealed class BluesteinKernel
    {
        private const int CachedPerThread = 4;
        [ThreadStatic] private static List<BluesteinKernel>? recent;

        public required int Length { get; init; }
        // w[k] = e^(-pi*i*k^2/N)
        public required Complex[] Chirp { get; init; }
        // FFT der Länge M >= 2N-1 des Kerns conj(w), zyklisch angeordnet
        public required Complex[] Spectrum { get; init; }

        public static BluesteinKernel For(int n)
        {
            recent ??= new List<BluesteinKernel>(CachedPerThread);
            foreach (var cached in recent)
            {
                if (cached.Length == n)
                {
                    return cached;
                }
            }

            var kernel = Create(n);
            if (recent.Count == CachedPerThread)
            {
                recent.RemoveAt(0);
            }

            recent.Add(kernel);
            return kernel;
        }

        private static BluesteinKernel Create(int n)
        {
            var m = (int)BitOperations.RoundUpToPowerOf2((uint)(2 * n - 1));
            var chirp = new Complex[n];
            // k^2 modulo 2N, damit der Winkel auch bei langen Signalen genau bleibt
            for (var k = 0; k < n; k++)
            {
                var square = (long)k * k % (2L * n);
                chirp[k] = Complex.FromPolarCoordinates(1, -Math.PI * square / n);
            }

            var spectrum = new Complex[m];
            spectrum[0] = Complex.Conjugate(chirp[0]);
            for (var k = 1; k < n; k++)
            {
                spectrum[k] = spectrum[m - k] = Complex.Conjugate(chirp[k]);
            }

            Radix2(spectrum, inverse: false);
            return new BluesteinKernel { Length = n, Chirp = chirp, Spectrum = spectrum };
        }
    }

    // Iterative Radix-2-FFT (Cooley-Tukey) für Zweierpotenz-Längen, ohne Skalierung
    private static void Radix2(Span<Complex> data, bool inverse)
    {
        var n = data.Length;
        var bits = BitOperations.Log2((uint)n);
        for (var i = 1; i < n; i++)
        {
            var j = (int)(ReverseBits((uint)i) >> (32 - bits));
            if (j > i)
            {
                (data[i], data[j]) = (data[j], data[i]);
            }
        }

        // twiddles[k] = e^(-2*pi*i*k/n) für k < n/2; eine Stufe der Länge len nutzt jeden (n/len)-ten
        var twiddles = Twiddles(n, out var rented);
        try
        {
            for (var length = 2; length <= n; length <<= 1)
            {
                var half = length >> 1;
                var step = n / length;
                for (var start = 0; start < n; start += length)
                {
                    for (var k = 0; k < half; k++)
                    {
                        var w = twiddles[k * step];
                        if (inverse)
                        {
                            w = Complex.Conjugate(w);
                        }

                        var even = data[start + k];
                        var odd = data[start + k + half] * w;
                        data[start + k] = even + odd;
                        data[start + k + half] = even - odd;
                    }
                }
            }
        }
        finally
        {
            if (rented)
            {
                ArrayPool<Complex>.Shared.Return(twiddles);
            }
        }
    }

    private static Complex[] Twiddles(int n, out bool rented)
    {
        if (n <= MaxCachedLength)
        {
            rented = false;
            return TwiddleCache.GetOrAdd(n, CreateTwiddles);
        }

        rented = true;
        var table = ArrayPool<Complex>.Shared.Rent(n / 2);
        FillTwiddles(table.AsSpan(0, n / 2), n);
        return table;
    }

    private static Complex[] CreateTwiddles(int n)
    {
        var table = new Complex[n / 2];
        FillTwiddles(table, n);
        return table;
    }

    private static void FillTwiddles(Span<Complex> table, int n)
    {
        for (var k = 0; k < table.Length; k++)
        {
            table[k] = Complex.FromPolarCoordinates(1, -2 * Math.PI * k / n);
        }
    }

    private static uint ReverseBits(uint value)
    {
        value = ((value >> 1) & 0x55555555u) | ((value & 0x55555555u) << 1);
        value = ((value >> 2) & 0x33333333u) | ((value & 0x33333333u) << 2);
        value = ((value >> 4) & 0x0F0F0F0Fu) | ((value & 0x0F0F0F0Fu) << 4);
        value = ((value >> 8) & 0x00FF00FFu) | ((value & 0x00FF00FFu) << 8);
        return (value >> 16) | (value << 16);
    }
}
