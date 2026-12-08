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

        var myParameter = (Parameter)parameter;

        // fourier transformation, see MagnitudeSpectrum for why the signal is zero-padded to a power of two.
        // Only frequencies from 0 Hz to half the sample rate: the second half of the spectrum mirrors the
        // first one for real signals, so every peak would otherwise show up twice.

        using var spectrum = MagnitudeSpectrum.Of(rawData);
        var magnitudes = spectrum.Magnitudes;

        // getting the top x frequencies into an array, strongest first.
        // One pass over the spectrum instead of sorting it, which matters for long files (millions of bins)

        var topBins = new int[myParameter.NumberOfDominantPitches];
        var topMagnitudes = new double[myParameter.NumberOfDominantPitches];
        Array.Fill(topBins, -1);
        Array.Fill(topMagnitudes, double.NegativeInfinity);

        for (int bin = 0; bin < magnitudes.Length; bin++)
        {
            // strictly greater: with equal magnitudes the lower frequency wins
            int position = topMagnitudes.Length;
            while (position > 0 && magnitudes[bin] > topMagnitudes[position - 1])
            {
                position--;
            }

            if (position == topMagnitudes.Length)
            {
                continue;
            }

            // insert at position, the weakest entry falls out
            Array.Copy(topMagnitudes, position, topMagnitudes, position + 1, topMagnitudes.Length - position - 1);
            Array.Copy(topBins, position, topBins, position + 1, topBins.Length - position - 1);
            topMagnitudes[position] = magnitudes[bin];
            topBins[position] = bin;
        }

        // very short samples can have fewer bins than requested pitches, the remaining entries stay 0
        var dominantPitches = new double[myParameter.NumberOfDominantPitches];

        for(int i = 0; i < myParameter.NumberOfDominantPitches; i++)
        {
            dominantPitches[i] = topBins[i] >= 0 ? spectrum.FrequencyOfBin(topBins[i], sampleRate) : 0;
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