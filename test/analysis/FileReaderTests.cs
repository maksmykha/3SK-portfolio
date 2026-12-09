using System.Text;
using _3SK.ANALYSIS;
using _3SK.DATA_CONTROL;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

public class FileReaderTests
{
    [Fact]
    public void ReadRawAudioDataDecodesPcmAndDownmixesToMono()
    {
        byte[] pcmData =
        [
            0x00, 0x80, 0xff, 0x7f,
            0x00, 0x00, 0x00, 0x40
        ];
        string path = WriteWaveFile(1, 2, 16, 48000, pcmData);

        try
        {
            var (samples, sampleRate) = FileReader.ReadRawAudioData(new FileIdentifier { FullPath = path });

            Assert.Equal(48000u, sampleRate);
            Assert.Equal(2, samples.Length);
            Assert.Equal(-1.0 / 65536, samples[0], 10);
            Assert.Equal(0.25, samples[1], 10);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadRawAudioDataClampsIeeeFloatSamplesToNormalizedRange()
    {
        byte[] floatData = new byte[sizeof(float) * 2];
        BitConverter.GetBytes(0.5f).CopyTo(floatData, 0);
        BitConverter.GetBytes(-1.5f).CopyTo(floatData, sizeof(float));
        string path = WriteWaveFile(3, 1, 32, 44100, floatData);

        try
        {
            var (samples, sampleRate) = FileReader.ReadRawAudioData(new FileIdentifier { FullPath = path });

            Assert.Equal(44100u, sampleRate);
            Assert.Equal([0.5, -1.0], samples);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string WriteWaveFile(ushort format, ushort channels, ushort bitsPerSample, uint sampleRate, byte[] data)
    {
        ushort blockAlign = (ushort)(channels * (bitsPerSample / 8));
        uint byteRate = sampleRate * blockAlign;
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write((uint)(36 + data.Length));
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16u);
            writer.Write(format);
            writer.Write(channels);
            writer.Write(sampleRate);
            writer.Write(byteRate);
            writer.Write(blockAlign);
            writer.Write(bitsPerSample);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write((uint)data.Length);
            writer.Write(data);
        }

        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{Guid.NewGuid():N}.wav");
        File.WriteAllBytes(path, stream.ToArray());
        return path;
    }
}
