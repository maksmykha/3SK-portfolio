namespace _3SK.ANALYSIS;

// Metadaten der Rohdaten im FeatureTemplate. Die Vektorlänge hängt hier von der Datei ab.
public class RawAudioMetaDataParameters : IFeatureParameter
{
    public required uint SampleRate {get; init;}
    
    public IAudioFeature.Enum GetFeature() => IAudioFeature.Enum.RawAudioData;

    public uint GetResultDimension() => throw new InvalidOperationException("RawAudioData is the only FeatureResult of non constant length."+
                                                                            "This Method is therfore not meant to be called and exists only to implement the interface.");
}