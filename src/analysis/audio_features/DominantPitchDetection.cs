using System.Numerics;
using MathNet.Numerics.IntegralTransforms;
namespace _3SK.ANALYSIS;

public class DominantPitchDetection : IAudioFeature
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

        // Sample length in seconds
        double sampleLengthSec = rawData.Length / (double)sampleRate;

        var myParameter = (Parameter)parameter;

        // fourier transformation

        Complex[] complex_frequencies = Array.ConvertAll(rawData, x => new Complex(x, 0));

        Fourier.Forward(complex_frequencies, FourierOptions.AsymmetricScaling);

        // getting the top x frequencies into an array

        double[] frequencies = Array.ConvertAll(complex_frequencies, x => x.Magnitude);

        double[] frequenciesSorted = frequencies.OrderDescending().ToArray();

        var dominantPitches = new double[myParameter.NumberOfDominantPitches];

        for(int i = 0; i < myParameter.NumberOfDominantPitches; i++)
        {
            dominantPitches[i] = frequencies.IndexOf(frequenciesSorted[i]) / sampleLengthSec;
        }

        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.DominantPitchDetection,

            CreatedWithParameters = parameter,

            ResultValues = dominantPitches,
        };
    }

    public static IAudioFeature.Enum GetIdentity() => IAudioFeature.Enum.DominantPitchDetection;

    public static IAudioFeature.Enum GetInput() => IAudioFeature.Enum.RawAudioData;

    public class Parameter : IFeatureParameter
    {
        public required uint NumberOfDominantPitches 
        {
            get;
            // this checks for a valid value of the NumberOfDominantPitches parameter
            init
            {
                ArgumentOutOfRangeException.ThrowIfZero(value);
                field = value;
            }
        }

        public IAudioFeature.Enum GetFeature() => GetIdentity();

        public uint GetResultDimension() => NumberOfDominantPitches;
    }
}