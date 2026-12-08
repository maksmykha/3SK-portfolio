namespace _3SK.ANALYSIS;

public class DiscreteWaveletTransform : IAudioFeature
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
        // Das Signal wird in AveragedSegmentsCount Abschnitte geteilt. Für jeden Abschnitt wird eine Haar-Wavelet-
        // Zerlegung mit SegmentResolution Stufen berechnet (https://de.wikipedia.org/wiki/Haar-Wavelet) und pro Stufe
        // die mittlere Energie der Detailkoeffizienten gespeichert. Tiefe Stufen stehen für hohe Frequenzen.
        var myParameter = (Parameter)parameter;
        var rawData = input.ResultValues;
        var levels = (int)myParameter.SegmentResolution;
        var segments = (int)myParameter.AveragedSegmentsCount;
        var result = new double[parameter.GetResultDimension()];

        for (var segment = 0; segment < segments; segment++)
        {
            var start = (int)((long)segment * rawData.Length / segments);
            var end = (int)((long)(segment + 1) * rawData.Length / segments);
            var approximation = rawData[start..end];

            for (var level = 0; level < levels && approximation.Length >= 2; level++)
            {
                var half = approximation.Length / 2;
                var next = new double[half];
                var detailEnergy = 0.0;
                for (var i = 0; i < half; i++)
                {
                    var a = approximation[2 * i];
                    var b = approximation[2 * i + 1];
                    next[i] = (a + b) / Math.Sqrt(2);
                    var detail = (a - b) / Math.Sqrt(2);
                    detailEnergy += detail * detail;
                }

                result[segment * levels + level] = detailEnergy / half;
                approximation = next;
            }
        }

        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.DiscreteWaveletTransform,

            CreatedWithParameters = parameter,

            ResultValues = result,
        };
    }

    public static IAudioFeature.Enum GetIdentity() => IAudioFeature.Enum.DiscreteWaveletTransform;

    public static IAudioFeature.Enum GetInput() => IAudioFeature.Enum.RawAudioData;

    public class Parameter : IFeatureParameter
    {
        // parameters this feature needs can be defined here and like this:

        // specifies the subdivision of a segment of 1/AudioKnowledge.MinAudibleHz seconds length
        // each segment will be subdivided in (2^SegmentResolution)-1 cells
        public required uint SegmentResolution
        {
            get;
            // this checks for a valid value of the SegmentResolution parameter
            init
            {
                ArgumentOutOfRangeException.ThrowIfZero(value);
                field = value;
            }
        }

        // specifies the amount of averaged segments all segments will be combined into
        public required uint AveragedSegmentsCount
        {
            get;
            // this checks for a valid value of the AveragedSegmentsCount parameter
            init
            {
                ArgumentOutOfRangeException.ThrowIfZero(value);
                field = value;
            }
        }

        public IAudioFeature.Enum GetFeature() => GetIdentity();

        // Vorläufig: eine Energie pro Zerlegungsstufe und Abschnitt (siehe Analyze). Das geplante Format mit
        // 2^(SegmentResolution-1) Werten pro Abschnitt wären bei den aktuellen Parametern fast 70.000 Werte pro Datei.
        public uint GetResultDimension()
        {
            return SegmentResolution * AveragedSegmentsCount;
        }
    }
}