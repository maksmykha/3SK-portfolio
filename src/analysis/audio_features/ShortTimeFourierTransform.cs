using System.Numerics;
namespace _3SK.ANALYSIS;


public class ShortTimeFourierTransform : IAudioFeature
{
    public static FeatureResult Analyze(FeatureResult input, IFeatureParameter parameter)
    {
        if(input.ResultOfFeature != GetInput())
        {
            throw new ArgumentException($"The provided input is from {input.ResultOfFeature} and not from {GetInput()} as required");
        }

        if(parameter.GetType() != typeof(Parameter))
        {
            throw new ArgumentException($"The provided parameter are of type {parameter.GetType()} and not {typeof(Parameter)} as required");
        }

        if(input.CreatedWithParameters is not RawAudioMetaDataParameters audioMetadata)
        {
            throw new ArgumentException($"The provided input metadata are of type {input.CreatedWithParameters.GetType()} and not {typeof(RawAudioMetaDataParameters)} as required");
        }

        uint sampleRate = audioMetadata.SampleRate;
        ArgumentOutOfRangeException.ThrowIfZero(sampleRate);

        var rawData = input.ResultValues;
        var myParameter = (Parameter)parameter;
        ulong resultDimension = (ulong)myParameter.TemporalResolution * myParameter.FrequencyResolution;
        if(resultDimension > (ulong)Array.MaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(parameter), "The requested result is too large to represent as an array.");
        }

        int temporalResolution = (int)myParameter.TemporalResolution;
        int frequencyResolution = (int)myParameter.FrequencyResolution;
        var resultValues = new double[(int)resultDimension];
        int segmentLengthBase = rawData.Length / temporalResolution;
        int remainder = rawData.Length % temporalResolution;

        // Rest-Samples landen in den ersten Fenstern. Jedes Fenster schreibt über einen Span
        // direkt in seinen eigenen Ergebnisbereich, sodass die parallelen Schleifen ohne Kopien und Locks auskommen.
        Parallel.For(0, temporalResolution, AnalysisParallelism.Options, timeSegmentIdx =>
        {
            int segmentLength = segmentLengthBase + (timeSegmentIdx < remainder ? 1 : 0);
            if(segmentLength > 0)
            {
                int segmentStart = timeSegmentIdx * segmentLengthBase + Math.Min(timeSegmentIdx, remainder);
                var frequencies = new Complex[segmentLength];
                for(int sampleIdx = 0; sampleIdx < segmentLength; sampleIdx++)
                {
                    frequencies[sampleIdx] = new Complex(rawData[segmentStart + sampleIdx], 0);
                }

                FastFourier.Forward(frequencies);
                var bins = resultValues.AsSpan(timeSegmentIdx * frequencyResolution, frequencyResolution);
                AddAudibleCoefficientsToBins(frequencies, sampleRate, bins, myParameter.FrequencyResolution);

                // Mel-Bänder haben unterschiedliche Breiten in Hz. Die Division macht die Summen pro Hz vergleichbar.
                for(int binIdx = 0; binIdx < frequencyResolution; binIdx++)
                {
                    bins[binIdx] /= MelScaleHandler.HzSizeOfMelBin((uint)binIdx, myParameter.FrequencyResolution);
                }
            }
        });

        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.ShortTimeFourierTransform,
            CreatedWithParameters = parameter,
            ResultValues = resultValues,
        };
    }

    private static void AddAudibleCoefficientsToBins(
        Complex[] frequencies,
        uint sampleRate,
        Span<double> bins,
        uint frequencyResolution)
    {
        int sampleCount = frequencies.Length;
        int highestPositiveHarmonic = sampleCount / 2;

        for(int harmonic = 1; harmonic <= highestPositiveHarmonic; harmonic++)
        {
            double frequencyHz = harmonic * (double)sampleRate / sampleCount;
            if(frequencyHz < AudioKnowledge.MinAudibleHz || frequencyHz > AudioKnowledge.MaxAudibleHz)
            {
                continue;
            }

            // Die positiven und negativen FFT-Anteile eines reellen Signals bilden ein Paar.
            // Bei der Nyquist-Frequenz fällt dieses Paar zusammen. Ihr Kosinusanteil zählt einmal, der Sinusanteil entfällt.
            bool isNyquist = sampleCount % 2 == 0 && harmonic == sampleCount / 2;
            Complex fftValue = frequencies[harmonic];
            double cosineCoefficient = isNyquist
                ? fftValue.Real / sampleCount
                : 2 * fftValue.Real / sampleCount;
            double sineCoefficient = isNyquist
                ? 0
                : -2 * fftValue.Imaginary / sampleCount;

            int binIdx = FindMelBin(frequencyHz, frequencyResolution);
            bins[binIdx] += Math.Abs(cosineCoefficient) + Math.Abs(sineCoefficient);
        }
    }

    private static int FindMelBin(double frequencyHz, uint binCount)
    {
        int lowBin = 0;
        int highBin = (int)binCount - 1;

        while(lowBin < highBin)
        {
            int middleBin = lowBin + (highBin - lowBin) / 2;
            double boundaryHz = MelScaleHandler.StartHzOfMelBin((uint)(middleBin + 1), binCount);
            if(frequencyHz < boundaryHz)
            {
                highBin = middleBin;
            }
            else
            {
                lowBin = middleBin + 1;
            }
        }

        return lowBin;
    }

    public static IAudioFeature.Enum GetIdentity() => IAudioFeature.Enum.ShortTimeFourierTransform;

    public static IAudioFeature.Enum GetInput() => IAudioFeature.Enum.RawAudioData;

    public class Parameter : IFeatureParameter
    {
        // Anzahl der Zeitfenster im Amplitudenspektrum.
        public required uint TemporalResolution
        {
            get;
            init
            {
                ArgumentOutOfRangeException.ThrowIfZero(value);
                field = value;
            }
        }

        // Anzahl der Mel-Bänder je Zeitfenster.
        public required uint FrequencyResolution
        {
            get;
            init
            {
                ArgumentOutOfRangeException.ThrowIfZero(value);
                field = value;
            }
        }

        public IAudioFeature.Enum GetFeature() => GetIdentity();

        public uint GetResultDimension()
        {
            return TemporalResolution * FrequencyResolution;
        }
    }
}