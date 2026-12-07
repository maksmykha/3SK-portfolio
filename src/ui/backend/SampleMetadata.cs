namespace _3SK.UI;

public sealed record SampleMetadata(string FullPath, long Length, DateTime LastWriteTimeUtc);

internal sealed record WaveformData(float[] Amplitudes, TimeSpan Duration);
