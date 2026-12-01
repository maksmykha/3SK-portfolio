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

        // split rawData into TemporalResolution snippets of equal length (dividing issues may be ignored)
        for (int time = 0; time < myParameter.TemporalResolution; time++)
        {
            // casting to an int is fine here because overflow would occur at audio length ~12h+
            int start = (int)(time * rawData.Length / myParameter.TemporalResolution);
            int end = (int)((time + 1) * rawData.Length / myParameter.TemporalResolution);
            var segment = rawData.AsSpan(start, end-start).ToArray();
            
            // setup frequency bins according to the frequency resolution
            var bins = new double[myParameter.FrequencyResolution];

            // calculate fft for each snippet
                        
            Complex[] segment_complex = Array.ConvertAll(segment, x => new Complex(x, 0));

            Fourier.Forward(segment_complex, FourierOptions.AsymmetricScaling);

            segment_complex = segment_complex.AsSpan(20,segment_complex.Length).ToArray();

            // add each frequency produced by the fft to its bin

            // normalize the value of each bin by the amount of frequencies included

            // combine the results from each time step and flatten them into the output array
        }


        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.ShortTimeFourierTransform,

            CreatedWithParameters = parameter,

            ResultValues = /*calculated result values*/[],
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