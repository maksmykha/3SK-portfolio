using NAudio.Wave;

namespace WavAudioAnalyzer.Audio;

public static class AudioSettings
{
    public const double MaximumDurationSeconds = 2.0;
    public const int AnalysisSampleRate = 44_100;
}

public sealed class AudioFile
{
    private AudioFile(string path, float[] samples)
    {
        Path = path;
        Samples = samples;
    }

    public string Path { get; }
    public string Name => System.IO.Path.GetFileName(Path);
    public float[] Samples { get; }

    public static AudioFile Load(string path)
    {
        using var reader = new AudioFileReader(path);
        var channels = reader.WaveFormat.Channels;
        var sourceRate = reader.WaveFormat.SampleRate;
        var sourceFrameLimit = (int)Math.Ceiling(sourceRate * AudioSettings.MaximumDurationSeconds);
        var byteBuffer = new byte[Math.Min(32_768, sourceFrameLimit * channels * sizeof(float))];
        var interleaved = new List<float>(sourceFrameLimit * channels);

        while (interleaved.Count < sourceFrameLimit * channels)
        {
            var requested = Math.Min(byteBuffer.Length,
                (sourceFrameLimit * channels - interleaved.Count) * sizeof(float));
            var bytesRead = reader.Read(byteBuffer, 0, requested);
            if (bytesRead == 0)
            {
                break;
            }

            var floatCount = bytesRead / sizeof(float);
            var decoded = new float[floatCount];
            Buffer.BlockCopy(byteBuffer, 0, decoded, 0, floatCount * sizeof(float));
            interleaved.AddRange(decoded);
        }

        var frameCount = interleaved.Count / channels;
        var mono = new float[frameCount];
        for (var frame = 0; frame < frameCount; frame++)
        {
            var sum = 0f;
            for (var channel = 0; channel < channels; channel++)
            {
                sum += interleaved[frame * channels + channel];
            }

            mono[frame] = sum / channels;
        }

        var outputLength = (int)Math.Round(
            AudioSettings.AnalysisSampleRate * AudioSettings.MaximumDurationSeconds);
        var samples = new float[outputLength];
        for (var index = 0; index < outputLength; index++)
        {
            var sourcePosition = (double)index * sourceRate / AudioSettings.AnalysisSampleRate;
            var leftIndex = (int)sourcePosition;
            if (leftIndex >= mono.Length)
            {
                break;
            }

            var rightIndex = Math.Min(leftIndex + 1, mono.Length - 1);
            var fraction = (float)(sourcePosition - leftIndex);
            samples[index] = mono[leftIndex] + (mono[rightIndex] - mono[leftIndex]) * fraction;
        }

        return new AudioFile(path, samples);
    }
}
