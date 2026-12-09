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
        for (int timeSegmentIdx = 0; timeSegmentIdx < myParameter.TemporalResolution; timeSegmentIdx++)
        {
            // casting to an int is fine here because overflow would occur at audio length ~24h+
            uint idxSegmentStart = (uint)( timeSegmentIdx * rawData.Length / myParameter.TemporalResolution);
            uint idxSegmentEnd   = (uint)((timeSegmentIdx + 1) * rawData.Length / myParameter.TemporalResolution);
            double[] segment = rawData.AsSpan(new Range((int)idxSegmentStart, (int)idxSegmentEnd)).ToArray();

            // skip the segment if it is empty
            if(segment.Length <= 0)
            {
                bins_per_segment[timeSegmentIdx] = new double[myParameter.FrequencyResolution];
                continue;
            }

            // length of the segment in seconds
            double segmentLengthSec = segment.Length / (double)sampleRate;

            // calculate the fft for each snippet
                        
            // convert the samples to complex values
            Complex[] complex_frequencies = Array.ConvertAll(segment, x => new Complex(x, 0));

            // convert the samples to frequencies in magnitude and phase
            Fourier.Forward(complex_frequencies, FourierOptions.AsymmetricScaling);

            // cut all frequencies outside the audible spectrum

            // calculate the indices for the audible segment in the frequency array
            uint idxMinAudibleFreq = HzToFrequencyIdx(segmentLengthSec, AudioKnowledge.MinAudibleHz);
            uint idxMaxAudibleFreq = uint.Min( HzToFrequencyIdx(segmentLengthSec, AudioKnowledge.MaxAudibleHz), (uint)complex_frequencies.Length  );

            // trim the frequency array to its audible part
            complex_frequencies = complex_frequencies.AsSpan(new Range((int)idxMinAudibleFreq, (int)idxMaxAudibleFreq)).ToArray();

            // skip the rest if no audible frequecies are contained
            if(complex_frequencies.Length <= 0)
            {
                bins_per_segment[timeSegmentIdx] = new double[myParameter.FrequencyResolution];
                continue;
            }

            // add each audible frequency produced by the fft to its bin and normalize

            // setup the frequency bins according to the frequency resolution
            var bins = new double[myParameter.FrequencyResolution];

            for (uint binIdx = 0; binIdx < bins.Length; binIdx++)
            { 
                // calculate the highest and lowest mel for the current bin
                double melLow  = MelScaleHandler.MinAudibleMel + binIdx * MelScaleHandler.SizeAudibleMelSpectrum / bins.Length;
                double melHigh = MelScaleHandler.MinAudibleMel + (binIdx + 1) * MelScaleHandler.SizeAudibleMelSpectrum / bins.Length;

                // convert the bounds in mel to hz and from there to indices in the frequency array
                uint freqIdxStart = HzToFrequencyIdx(segmentLengthSec, MelScaleHandler.MelToHz(melLow));
                uint freqIdxEnd   = uint.Min( HzToFrequencyIdx(segmentLengthSec, MelScaleHandler.MelToHz(melHigh)), 
                                              (uint)complex_frequencies.Length);

                // sum up all the frequencies for the current bin
                bins[binIdx] = complex_frequencies
                                    // create a subsegment array via the calculated indices
                                    .AsSpan(new Range((int)freqIdxStart, (int)freqIdxEnd)).ToArray()
                                    // transform every complex number to a real number via the magnitude and add them up
                                    .Sum(x => x.Magnitude);

                // normalize the value by dividing with the bins size
                bins[binIdx] /= freqIdxEnd - freqIdxStart;
            }

            bins_per_segment[timeSegmentIdx] = bins;
        }

        
    List<double> combined_bins =  [];

    for(int i = 0; i < myParameter.TemporalResolution; i++)
        {
            combined_bins.AddRange(bins_per_segment[i].ToList());
        }
        // build the result
        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.ShortTimeFourierTransform,

            CreatedWithParameters = parameter,

            // combine the bin arrays into one and do nothing else
            // if the input is [f(x_0),f(x_1),f(x_2),f(x_3),f(x_4)...]
            // and f(x) = c_0 + c_1*cos(x) + c_2*sin(x) + c_3*cos(2*x) + c_4*sin(2*x) + ...
            // this result has to be in the form [c_0,c_1,c_2,c_3,c_4,...]
            ResultValues = combined_bins.ToArray() //new double[myParameter.TemporalResolution * myParameter.FrequencyResolution],
        };
    }

    // a segment of 1 sec length means that a frequency of x Hz is at complex_frequencies[x-1]
    // if the segment gets longer but the amount of sampled amplitudes is fix, frequencies of x Hz are located later in the array
    // e.g. if the length is doubled, complex_frequencies will mean 0.5Hz, 1Hz, 1.5Hz, ... instead of 1Hz, 2Hz, 3Hz, etc.
    // to account for this, we have to scale the Hz by the segment length to get the indices
    private static uint HzToFrequencyIdx(double segmentLengthSec, double hz)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(segmentLengthSec);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(hz);

        return (uint)Math.Ceiling( hz * segmentLengthSec - 1);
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