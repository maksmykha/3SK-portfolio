using System.Diagnostics;
using System.Numerics;
using MathNet.Numerics.IntegralTransforms;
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

        var rawData = input.ResultValues;

        uint sampleRate = ((RawAudioMetaDataParameters)input.CreatedWithParameters).SampleRate;

        var myParameter = (Parameter)parameter;

        var bins_per_segment = new double[myParameter.TemporalResolution][];

        // split rawData into TemporalResolution snippets of equal length (dividing issues may be ignored)
        for (int time_interval = 0; time_interval < myParameter.TemporalResolution; time_interval++)
        {
            // casting to an int is fine here because overflow would occur at audio length ~12h+
            int start = (int)(time_interval * rawData.Length / myParameter.TemporalResolution);
            int end = (int)((time_interval + 1) * rawData.Length / myParameter.TemporalResolution);
            var segment = rawData.AsSpan(start, end-start).ToArray();

            // holds temporal length of the segment in s
            float segmentLength = segment.Length / sampleRate;

            // setup frequency bins according to the frequency resolution
            var bins = new double[myParameter.FrequencyResolution];

            // calculate fft for each snippet
                        
            // convert the samples to complex values
            Complex[] complex_frequencies = Array.ConvertAll(segment, x => new Complex(x, 0));

            // convert the samples to frequencies in magnitude and phase
            Fourier.Forward(complex_frequencies, FourierOptions.AsymmetricScaling);

            // cut alld inaudible freqzencies (<20hz)
            // TODO: this must be based on the raw audio datas sampleRate, it is already declared and initialized
            // longer segment-> lower frequency at complex_frequencies[x]

            int startOfAudible = (int)Math.Floor( 20 * segmentLength);

            if(complex_frequencies.Length > startOfAudible)
            {
                complex_frequencies = complex_frequencies.AsSpan(startOfAudible,complex_frequencies.Length-1 - startOfAudible).ToArray();
            }
            else
            {
                complex_frequencies = [];
            }

            // add each frequency produced by the fft to its bin and normalize
            (uint idx, uint size) current_bin = (0,0);
            for (uint freq = 0; freq < complex_frequencies.Length; freq++)
            {
                // why did this take a frequency when the function said mel?
                if(current_bin.idx < MelToFrequencyBinIdx((uint)bins.Length, MelScaleHandler.HzToMel((startOfAudible + freq)/segmentLength)))
                {
                    if(current_bin.size != 0)
                    {
                        bins[current_bin.idx] /= current_bin.size;
                        current_bin.size = 0;
                    }

                    current_bin.idx++;
                }

                bins[current_bin.idx] += complex_frequencies[freq].Magnitude;
                current_bin.size++;
            }

            bins_per_segment[time_interval] = bins;
        }

        // build the result
        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.ShortTimeFourierTransform,

            CreatedWithParameters = parameter,

            // combine the bin arrays into one and do nothing else
            ResultValues = bins_per_segment.SelectMany(array => array).ToArray(),
        };
    }

    private static uint MelToFrequencyBinIdx(uint binCount, double mel)
    {
        // clamp the input mel to the audible spectrum
        mel = double.Clamp(mel, MelScaleHandler.MinAudibleMel, MelScaleHandler.MaxAudibleMel);

        // calculate the index by scaling by the binCount and dividing by the size of the audible mel spectrum
        return (uint)Math.Floor(binCount * mel / MelScaleHandler.SizeAudibleMelSpectrum);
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