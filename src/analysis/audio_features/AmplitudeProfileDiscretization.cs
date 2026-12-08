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
        
        // Vorläufige einfache Umsetzung, bis die Analyse ihre eigene liefert:
        // Lautstärkeverlauf als RMS (Effektivwert) pro Zeitabschnitt
        var rawData = input.ResultValues;
        var segmentCount = (int)parameter.GetResultDimension();
        var profile = new double[segmentCount];

        for (var segment = 0; segment < segmentCount; segment++)
        {
            var start = (int)((long)segment * rawData.Length / segmentCount);
            var end = (int)((long)(segment + 1) * rawData.Length / segmentCount);
            if (end <= start)
            {
                continue;
            }

            var sumOfSquares = 0.0;
            for (var i = start; i < end; i++)
            {
                sumOfSquares += rawData[i] * rawData[i];
            }
            profile[segment] = Math.Sqrt(sumOfSquares / (end - start));
        }

        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.AmplitudeProfileDiscretization,

            CreatedWithParameters = parameter,

            ResultValues = profile,
        };
    }

    public static IAudioFeature.Enum GetIdentity() => IAudioFeature.Enum.AmplitudeProfileDiscretization;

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

        public IAudioFeature.Enum GetFeature() => GetIdentity();


        public uint GetResultDimension() => TemporalResolution;
    }
}