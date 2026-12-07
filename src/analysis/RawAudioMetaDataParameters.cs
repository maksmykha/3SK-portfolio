namespace _3SK.ANALYSIS;

// Created as dummy value for raw audio data as FeatureResult
public class RawAudioMetaDataParameters : IFeatureParameter
{
    // the sample rate of the recorded audio data in samples per second
    public required uint SampleRate {get; init;}
    
    public IAudioFeature.Enum GetFeature() => IAudioFeature.Enum.RawAudioData;

    public uint GetResultDimension() => throw new InvalidOperationException("RawAudioData is the only FeatureResult of non constant length."+
                                                                            "This Method is therfore not meant to be called and exists only to implement the interface.");
}