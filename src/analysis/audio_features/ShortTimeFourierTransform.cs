namespace _3SK.ANALYSIS;

// Grundlage ist der Entwurf von analysis_draft. Fertiggestellt, damit 3SK mit echten Daten ausprobiert werden kann:
// Ergebnis wird zurückgegeben, leere Frequenzbänder ergeben 0 statt NaN, Indizes beziehen sich auf das ungekürzte Spektrum.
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

        var rawData = input.ResultValues;

        uint sampleRate = ((RawAudioMetaDataParameters)input.CreatedWithParameters).SampleRate;

        var myParameter = (Parameter)parameter;

        var bins_per_segment = new double[myParameter.TemporalResolution][];

        // split rawData into TemporalResolution snippets of equal length (dividing issues may be ignored)
        for (int timeSegmentIdx = 0; timeSegmentIdx < myParameter.TemporalResolution; timeSegmentIdx++)
        {
            int idxSegmentStart = (int)((long)timeSegmentIdx * rawData.Length / myParameter.TemporalResolution);
            int idxSegmentEnd   = (int)((long)(timeSegmentIdx + 1) * rawData.Length / myParameter.TemporalResolution);
            // Span statt Kopie, MagnitudeSpectrum kopiert die Werte ohnehin in seinen eigenen Puffer
            ReadOnlySpan<double> segment = rawData.AsSpan(idxSegmentStart, idxSegmentEnd - idxSegmentStart);

            var bins = new double[myParameter.FrequencyResolution];
            bins_per_segment[timeSegmentIdx] = bins;

            // skip the segment if it is empty
            if(segment.Length <= 1)
            {
                continue;
            }

            // convert the samples to frequencies (magnitudes only), see MagnitudeSpectrum for why the
            // segment is zero-padded to a power of two
            using var spectrum = MagnitudeSpectrum.Of(segment);
            var magnitudes = spectrum.Magnitudes;

            // length of the zero-padded segment in seconds, it determines the frequency of each bin
            double fftLengthSec = spectrum.FftLength / (double)sampleRate;

            // Bei reellen Signalen ist die zweite Hälfte des Spektrums gespiegelt und wird nicht gebraucht
            int usableLength = spectrum.FftLength / 2;

            // group the frequencies into bins of equal size on the mel scale and normalize by the bin size
            for (uint binIdx = 0; binIdx < bins.Length; binIdx++)
            {
                double melLow  = MelScaleHandler.MinAudibleMel + binIdx * MelScaleHandler.SizeAudibleMelSpectrum / bins.Length;
                double melHigh = MelScaleHandler.MinAudibleMel + (binIdx + 1) * MelScaleHandler.SizeAudibleMelSpectrum / bins.Length;

                int freqIdxStart = Math.Min(HzToFrequencyIdx(fftLengthSec, MelScaleHandler.MelToHz(melLow)), usableLength);
                int freqIdxEnd   = Math.Min(HzToFrequencyIdx(fftLengthSec, MelScaleHandler.MelToHz(melHigh)), usableLength);

                // Bei kurzen Segmenten können tiefe Bänder schmaler als die Frequenzauflösung sein, dann bleibt das Band 0
                if (freqIdxEnd <= freqIdxStart)
                {
                    continue;
                }

                var sum = 0.0;
                for (int i = freqIdxStart; i < freqIdxEnd; i++)
                {
                    sum += magnitudes[i];
                }

                bins[binIdx] = sum / (freqIdxEnd - freqIdxStart);
            }
        }

        // build the result
        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.ShortTimeFourierTransform,

            CreatedWithParameters = parameter,

            // die Bänder aller Zeitabschnitte hintereinander
            ResultValues = bins_per_segment.SelectMany(bins => bins).ToArray(),
        };
    }

    // an fft of 1 sec length means that a frequency of x Hz is at magnitudes[x]
    // if the fft gets longer but the amount of sampled amplitudes per second is fix, frequencies of x Hz are located later in the array
    // e.g. if the length is doubled, magnitudes will mean 0.5Hz, 1Hz, 1.5Hz, ... instead of 1Hz, 2Hz, 3Hz, etc.
    // to account for this, we have to scale the Hz by the fft length (including the zero-padding) to get the indices
    private static int HzToFrequencyIdx(double fftLengthSec, double hz)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fftLengthSec);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(hz);

        return (int)Math.Ceiling(hz * fftLengthSec);
    }

    public static IAudioFeature.Enum GetIdentity() => IAudioFeature.Enum.ShortTimeFourierTransform;

    public static IAudioFeature.Enum GetInput() => IAudioFeature.Enum.RawAudioData;

    public class Parameter : IFeatureParameter
    {
        // parameters this feature needs can be defined here and like this:

        // specifies the amount of parts the sample will be divided into
        public required uint TemporalResolution
        {
            get;
            // this checks for a valid value of the TemporalResolution parameter
            init
            {
                ArgumentOutOfRangeException.ThrowIfZero(value);
                field = value;
            }
        }

        // specifies the amount of frequency intervals the fft results for each part will be grouped into
        public required uint FrequencyResolution
        {
            get;
            // this checks for a valid value of the FrequencyResolution parameter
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
