namespace _3SK.ANALYSIS;

public class FeatureTemplate
{
    // in here, the features to analyze are defined in the order they are to be analyzed
    // right now there is only one parameter object per feature so this must be changed later to support multiple presets
    public static readonly (IAudioFeature.Enum, IFeatureParameter)[] AnalysisQueue = [

        (IAudioFeature.Enum.ShortTimeFourierTransform, 
         new ShortTimeFourierTransform.Parameter(){
            TemporalResolution = 5,
            FrequencyResolution = 30
         }),

        (IAudioFeature.Enum.DiscreteWaveletTransform,
         new DiscreteWaveletTransform.Parameter(){
             SegmentResolution = 42,
             AveragedSegmentsCount = 0

         }),

        (IAudioFeature.Enum.AmplitudeProfileDiscretization,
         new AmplitudeProfileDiscretization.Parameter(){
             TemporalResolution = 42
         }),

        (IAudioFeature.Enum.DominantPitchDetection,
         new DominantPitchDetection.Parameter{
            NumberOfDominantPitches = 3
         }),

        (IAudioFeature.Enum.NumericTransientAssessment,
         new NumericTransientAssessment.Parameter{
             ApproximationDegree = 42
         }),

    ];

    // stores the result of all feature analysises during the analysis of the sample
    public Dictionary<IAudioFeature.Enum, FeatureResult> TemporaryResults = [];

    // stores the result for the file after the analysis is complete
    public Dictionary<IAudioFeature.Enum, double[]> Result = [];

    public void BuildResult()
    {
        TemporaryResults.Remove(IAudioFeature.Enum.RawAudioData);

        foreach (var (feature_enum, feature_result) in TemporaryResults)
        {
            Result.Add(feature_enum, feature_result.ResultValues);
        }

        TemporaryResults.Clear();
    }
}