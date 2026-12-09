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

        if(input.CreatedWithParameters is not RawAudioMetaDataParameters audioMetadata)
        {
            throw new ArgumentException($"The provided input metadata are of type {input.CreatedWithParameters.GetType()} and not {typeof(RawAudioMetaDataParameters)} as required");
        }

        ArgumentOutOfRangeException.ThrowIfZero(audioMetadata.SampleRate);

        var rawData = input.ResultValues;
        var myParameter = (Parameter)parameter;
        uint resultDimension = myParameter.GetResultDimension();
        if(resultDimension > Array.MaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(parameter), "The requested result is too large to represent as an array.");
        }

        var dominantPitches = new double[(int)resultDimension];
        var candidates = new List<(double Magnitude, double FrequencyHz)>();

        if(rawData.Length > 0)
        {
            var frequencies = Array.ConvertAll(rawData, sample => new Complex(sample, 0));
            Fourier.Forward(frequencies, FourierOptions.AsymmetricScaling);

            int highestPositiveHarmonic = rawData.Length / 2;
            Parallel.For(
                1,
                highestPositiveHarmonic + 1,
                () => new List<(double Magnitude, double FrequencyHz)>(),
                (harmonic, _, localCandidates) =>
                {
                    bool isNyquist = rawData.Length % 2 == 0 && harmonic == highestPositiveHarmonic;
                    if(isNyquist)
                    {
                        return localCandidates;
                    }

                    double magnitude = frequencies[harmonic].Magnitude;
                    if(!(magnitude > 0))
                    {
                        return localCandidates;
                    }

                    double frequencyHz = harmonic * (double)audioMetadata.SampleRate / rawData.Length;
                    localCandidates.Add((magnitude, frequencyHz));
                    return localCandidates;
                },
                localCandidates =>
                {
                    lock(candidates)
                    {
                        candidates.AddRange(localCandidates);
                    }
                });

            candidates.Sort((left, right) =>
            {
                int magnitudeOrder = right.Magnitude.CompareTo(left.Magnitude);
                return magnitudeOrder != 0
                    ? magnitudeOrder
                    : left.FrequencyHz.CompareTo(right.FrequencyHz);
            });
        }

        int pitchesToCopy = Math.Min(candidates.Count, dominantPitches.Length);
        for(int pitchIndex = 0; pitchIndex < pitchesToCopy; pitchIndex++)
        {
            dominantPitches[pitchIndex] = candidates[pitchIndex].FrequencyHz;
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