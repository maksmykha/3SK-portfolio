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

        var myParameter = (Parameter)parameter;

        var bins_per_segment = new double[myParameter.TemporalResolution][];

        // split rawData into TemporalResolution snippets of equal length (dividing issues may be ignored)
        for (int time_interval = 0; time_interval < myParameter.TemporalResolution; time_interval++)
        {
            // casting to an int is fine here because overflow would occur at audio length ~12h+
            int start = (int)(time_interval * rawData.Length / myParameter.TemporalResolution);
            int end = (int)((time_interval + 1) * rawData.Length / myParameter.TemporalResolution);
            var segment = rawData.AsSpan(start, end-start).ToArray();
            
            // setup frequency bins according to the frequency resolution
            var bins = new double[myParameter.FrequencyResolution];

            // calculate fft for each snippet
                        
            // convert the samples to complex values
            Complex[] complex_frequencies = Array.ConvertAll(segment, x => new Complex(x, 0));

            // convert the samples to frequencies in magnitude and phase
            Fourier.Forward(complex_frequencies, FourierOptions.AsymmetricScaling);

            // cut the first 20 inaudible frequencies
            complex_frequencies = complex_frequencies.AsSpan(20,complex_frequencies.Length).ToArray();

            // add each frequency produced by the fft to its bin
            int j = 0;
            int current_bin = 0;
            for (int i = 0; i < complex_frequencies.Length; i++)
            {
                int new_bin = (int)Math.Floor(MelScaleHandler.HzToMel(20+i));
                if(current_bin != new_bin)
                {
                    if(current_bin != 0)
                    {
                        current_bin /= j;
                        j = 0;
                    }
                    current_bin = new_bin;
                }
                
                bins[current_bin] += complex_frequencies[i].Magnitude;
                j++;
            }
            
            // normalize the value of each bin by the amount of frequencies included

            // 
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

    public static IAudioFeature.Enum GetIdentity() => IAudioFeature.Enum.ShortTimeFourierTransform;

    public static IAudioFeature.Enum GetInput() => IAudioFeature.Enum.RawAudioData;

    public class Parameter : IFeatureParameter
    {
        // parameters this feature needs can be defined here and like this:

        // specifies the amount of parts the sample will be divided into
        public required uint TemporalResolution {get; init;}

        // specifies the amount of frequency intervals the fft results for each part will be grouped into
        public required uint FrequencyResolution {get; init;}

        public uint GetResultDimension()
        {
            return TemporalResolution * FrequencyResolution;
        }
    }
}