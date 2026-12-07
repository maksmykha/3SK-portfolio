namespace _3SK.ANALYSIS;

public interface IFeatureParameter
{
    public abstract uint GetResultDimension();

    public abstract IAudioFeature.Enum GetFeature();
}