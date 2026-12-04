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
        
        throw new NotImplementedException();

        // highlevel steps:

        // divide the input into snippets of length 1/AudioKnowledge.MinAudibleHz seconds using the specified sample rate

        // calculate a DWT for each snipped with respect to the SegmentResolution parameter
        // use the DWTParamsExplained.pptx file in this folder for the meaning of the parameter

        // since the amount of segments you will have by now can vary with the sample length we again have to do some binning
        // here the AveragedSegmentsCount parameter comes in:
        // divide the segment array from the prev step in AveragedSegmentsCount sections and average the segments of each section together

        // any  questions just call or text me:)

        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.DiscreteWaveletTransform,

            CreatedWithParameters = parameter,

            ResultValues = /*calculated result values*/[],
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