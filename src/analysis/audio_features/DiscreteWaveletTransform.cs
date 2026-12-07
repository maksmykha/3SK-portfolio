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
        
        var stubResult = new double[parameter.GetResultDimension()];
        var rng = new Random(2);
        stubResult = [.. stubResult.Select(_ => rng.NextDouble())];

        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.DiscreteWaveletTransform,

            CreatedWithParameters = parameter,

            ResultValues = stubResult,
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

        public uint GetResultDimension()
        {
            return (uint)Math.Pow(2, SegmentResolution-1) * AveragedSegmentsCount;
        }
    }
}