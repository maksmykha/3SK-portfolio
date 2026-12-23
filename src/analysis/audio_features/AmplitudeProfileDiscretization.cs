namespace _3SK.ANALYSIS;

public class AmplitudeProfileDiscretization : IAudioFeature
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

        var myParameter = (Parameter)parameter;
        uint resultDimension = myParameter.GetResultDimension();
        if(resultDimension > Array.MaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(parameter), "The requested result is too large to represent as an array.");
        }

        var rawData = input.ResultValues;
        int temporalResolution = (int)resultDimension;
        // Der Mittelwert der absoluten Amplituden beschreibt die Hüllkurve, die anschließend für
        // die Transientenanalyse verwendet wird. Die ersten Abschnitte nehmen den Rest der ganzzahligen Teilung auf.
        int samplesPerSegment = rawData.Length / temporalResolution;
        int segmentsWithExtraSample = rawData.Length % temporalResolution;
        var resultValues = new double[temporalResolution];

        Parallel.For(0, temporalResolution, AnalysisParallelism.Options, segmentIndex =>
        {
            int sampleCount = samplesPerSegment + (segmentIndex < segmentsWithExtraSample ? 1 : 0);
            if(sampleCount == 0)
            {
                return;
            }

            int sampleOffset = segmentIndex * samplesPerSegment + Math.Min(segmentIndex, segmentsWithExtraSample);
            double absoluteValueSum = 0;
            for(int sampleIndex = sampleOffset; sampleIndex < sampleOffset + sampleCount; sampleIndex++)
            {
                absoluteValueSum += Math.Abs(rawData[sampleIndex]);
            }

            resultValues[segmentIndex] = absoluteValueSum / sampleCount;
        });

        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.AmplitudeProfileDiscretization,

            CreatedWithParameters = parameter,

            ResultValues = resultValues,
        };
    }

    public static IAudioFeature.Enum GetIdentity() => IAudioFeature.Enum.AmplitudeProfileDiscretization;

    public static IAudioFeature.Enum GetInput() => IAudioFeature.Enum.RawAudioData;

    public class Parameter : IFeatureParameter
    {
        // Anzahl der Zeitabschnitte im Amplitudenprofil.
        public required uint TemporalResolution
        {
            get;
            init
            {
                ArgumentOutOfRangeException.ThrowIfZero(value);
                field = value;
            }
        }

        public IAudioFeature.Enum GetFeature() => GetIdentity();


        public uint GetResultDimension() => TemporalResolution;
    }
}