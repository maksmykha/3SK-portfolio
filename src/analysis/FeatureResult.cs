namespace _3SK.ANALYSIS;

// stores the result of an audio fetures analysis during the analysis of an audio file
public class FeatureResult
{
    public required IAudioFeature.Enum ResultOfFeature
    {
        get; 
        init
        {
            AssertFieldConsistencyIfAllInitialized();
            field = value;
        }
    }

    public required IFeatureParameter CreatedWithParameters
    {
        get; 
        init
        {
            AssertFieldConsistencyIfAllInitialized();
            field = value;
        }
    }

    private uint InitializedFieldTracker = 0;
    private const uint FieldCount = 2;

    private void AssertFieldConsistencyIfAllInitialized()
    {
        InitializedFieldTracker++;

        if(InitializedFieldTracker >= FieldCount)
        {
            if(CreatedWithParameters.GetFeature() != ResultOfFeature)
            {
                throw new InvalidOperationException("The Feature indicated by ResultOfFeature and CreatedWithParameters must be the same!");
            }  
        }
    }

    public required double[] ResultValues {get; init;}
}

