namespace _3SK.ANALYSIS;

public class NumericTransientAssessment : IAudioFeature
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
        
        // Vorläufige einfache Umsetzung, bis die Analyse ihre eigene liefert. Aus dem Lautstärkeverlauf (APD):
        // [0] wo die lauteste Stelle liegt (0 = am Anfang, 1 = am Ende), also wie schnell der Anschlag ist
        // [1] wie stark die Spitze den Durchschnitt überragt (Crest-Faktor), hoch bei perkussiven Sounds
        // [2] welcher Anteil nach der Spitze noch mindestens halb so laut ist, also wie lang der Sound ausklingt
        var profile = input.ResultValues;
        var result = new double[parameter.GetResultDimension()];

        var peak = profile.Length == 0 ? 0 : profile.Max();
        if (peak > 0)
        {
            var peakIndex = Array.IndexOf(profile, peak);
            var afterPeak = profile.Length - peakIndex - 1;

            result[0] = profile.Length > 1 ? peakIndex / (double)(profile.Length - 1) : 0;
            result[1] = peak / profile.Average();
            result[2] = afterPeak > 0 ? profile.Skip(peakIndex + 1).Count(value => value >= peak / 2) / (double)afterPeak : 0;
        }

        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.NumericTransientAssessment,

            CreatedWithParameters = parameter,

            ResultValues = result,
        };
    }

    public static IAudioFeature.Enum GetIdentity() => IAudioFeature.Enum.NumericTransientAssessment;

    public static IAudioFeature.Enum GetInput() => IAudioFeature.Enum.AmplitudeProfileDiscretization;

    public class Parameter : IFeatureParameter
    {
        // parameters this feature needs can be defined here and like this:

        public required int DummyParamNTA {get; init;}

        public IAudioFeature.Enum GetFeature() => GetIdentity();


        // Anschlagposition, Crest-Faktor, Ausklinganteil (siehe Analyze)
        public uint GetResultDimension() => 3;
    }
}