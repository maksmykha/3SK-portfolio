using System.Numerics;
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
            // Spektrum in Blöcken von höchstens MaxFrameLength Samples, die Beträge werden über alle Blöcke gemittelt.
            // Bis MaxFrameLength ist das genau die DFT des ganzen Signals. Längere Signale in einem Stück zu transformieren
            // wäre sehr langsam und brächte nichts: Bei 0,3 Hz Auflösung landen alle gefundenen Tonhöhen
            // direkt nebeneinander auf derselben Spitze.
            int frameLength = Math.Min(rawData.Length, MaxFrameLength);
            var magnitudes = AveragedMagnitudes(rawData, frameLength);

            int highestPositiveHarmonic = frameLength / 2;
            Parallel.For(
                1,
                highestPositiveHarmonic + 1,
                AnalysisParallelism.Options,
                () => new List<(double Magnitude, double FrequencyHz)>(),
                (harmonic, _, localCandidates) =>
                {
                    bool isNyquist = frameLength % 2 == 0 && harmonic == highestPositiveHarmonic;
                    if(isNyquist)
                    {
                        return localCandidates;
                    }

                    double magnitude = magnitudes[harmonic];
                    if(!(magnitude > 0))
                    {
                        return localCandidates;
                    }

                    double frequencyHz = harmonic * (double)audioMetadata.SampleRate / frameLength;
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

    // 16384 Samples: bei 44,1 kHz etwa 0,37 s und 2,7 Hz Frequenzauflösung, genug auch für tiefe 808s.
    // Eine Zweierpotenz, damit die FFT der Blöcke schnell ist.
    public const int MaxFrameLength = 16384;

    // Mittlerer Betrag jeder Frequenz über alle Blöcke. Der letzte Block wird mit Nullen aufgefüllt,
    // damit alle Blöcke dasselbe Frequenzraster haben.
    private static double[] AveragedMagnitudes(double[] rawData, int frameLength)
    {
        var magnitudes = new double[frameLength / 2 + 1];
        var frame = new Complex[frameLength];
        int frameCount = (rawData.Length + frameLength - 1) / frameLength;
        for(int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            int start = frameIndex * frameLength;
            int length = Math.Min(frameLength, rawData.Length - start);
            for(int sampleIndex = 0; sampleIndex < frameLength; sampleIndex++)
            {
                frame[sampleIndex] = sampleIndex < length ? new Complex(rawData[start + sampleIndex], 0) : Complex.Zero;
            }

            FastFourier.Forward(frame);
            for(int harmonic = 0; harmonic < magnitudes.Length; harmonic++)
            {
                magnitudes[harmonic] += frame[harmonic].Magnitude / frameCount;
            }
        }

        return magnitudes;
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