using System.Numerics;
using MathNet.Numerics.IntegralTransforms;
using MathNet.Numerics.Statistics;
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
        float sampleLength = sampleRate * rawData.Length;

        var myParameter = (Parameter)parameter;

        // fourier transformation

        Complex[] complex_frequencies = Array.ConvertAll(rawData, x => new Complex(x, 0));

        Fourier.Forward(complex_frequencies, FourierOptions.AsymmetricScaling);

        double[] Frequencies = [];
        for(int i = 0; i < complex_frequencies.Length; i++)
        {
            Frequencies[i] = complex_frequencies[i].Magnitude;
        }

        // getting the top x frequencies into an array

        double[] DominantPitches = [];

        for(int i = 0; i < myParameter.NumberOfReturns; i++)
        {
            DominantPitches[i] = Frequencies.Max() / sampleLength;
            int maxIndex = Frequencies.ToList().IndexOf(DominantPitches[i]);
            Frequencies[maxIndex] = 0;
        }


        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.DominantPitchDetection,

            CreatedWithParameters = parameter,

            ResultValues = DominantPitches,
        };
    }

    public static IAudioFeature.Enum GetIdentity() => IAudioFeature.Enum.DominantPitchDetection;

    public static IAudioFeature.Enum GetInput() => IAudioFeature.Enum.RawAudioData;

    public class Parameter : IFeatureParameter
    {
        // parameters this feature needs can be defined here and like this:

        public required int DummyParamDPD {get; init;}

        public required int NumberOfReturns {get; init;}

        public IAudioFeature.Enum GetFeature() => GetIdentity();


        public uint GetResultDimension()
        {
            throw new NotImplementedException();
        }
    }
}