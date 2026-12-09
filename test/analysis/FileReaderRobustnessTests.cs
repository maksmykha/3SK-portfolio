using System.Text;
using _3SK.ANALYSIS;
using _3SK.DATA_CONTROL;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

// Kaputte WAV-Dateien aus Sample-Packs, die DAWs trotzdem abspielen: Die Audiodaten sollen gelesen werden.
public class FileReaderRobustnessTests
{
    private static readonly byte[] FourSamples = [0x00, 0x40, 0x00, 0xC0, 0x00, 0x20, 0x00, 0xE0];

    // Wie bei "Clap - Tyla.wav": ein Chunk ungerader Länge ohne Füllbyte hinter den Audiodaten, danach ist alles verschoben
    [Fact]
    public void BrokenChunksAfterTheAudioDataAreIgnored()
    {
        var trailing = new List<byte>();
        trailing.AddRange(Encoding.ASCII.GetBytes("inst"));
        trailing.AddRange(BitConverter.GetBytes(7u));
        trailing.AddRange(new byte[7]);
        // verschobener Header, dessen Größe weit hinter das Dateiende zeigt
        trailing.AddRange(Encoding.ASCII.GetBytes("IST\u008c"));
        trailing.AddRange(BitConverter.GetBytes(1_224_736_768u));

        AssertReadsFourSamples(Wave(FourSamples, trailing.ToArray(), riffSizeCorrection: 0));
    }

    [Fact]
    public void TooLargeRiffSizeReadsWhatIsInTheFile() =>
        AssertReadsFourSamples(Wave(FourSamples, [], riffSizeCorrection: 1000));

    [Fact]
    public void TruncatedAudioDataReadsTheCompleteFrames()
    {
        // Datenchunk meldet 6 Samples, in der Datei stehen 4 und ein halbes
        var bytes = Wave(FourSamples.Concat(new byte[] { 0x11 }).ToArray(), [], riffSizeCorrection: 0, declaredDataSize: 12);
        AssertReadsFourSamples(bytes);
    }

    private static void AssertReadsFourSamples(byte[] bytes)
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.wav");
        File.WriteAllBytes(path, bytes);
        try
        {
            var (samples, sampleRate) = FileReader.ReadRawAudioData(new FileIdentifier { FullPath = path });
            Assert.Equal(44100u, sampleRate);
            Assert.Equal([0.5, -0.5, 0.25, -0.25], samples);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static byte[] Wave(byte[] data, byte[] trailing, int riffSizeCorrection, uint? declaredDataSize = null)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write((uint)(36 + data.Length + trailing.Length + riffSizeCorrection));
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16u);
            writer.Write((ushort)1);
            writer.Write((ushort)1);
            writer.Write(44100u);
            writer.Write(44100u * 2);
            writer.Write((ushort)2);
            writer.Write((ushort)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(declaredDataSize ?? (uint)data.Length);
            writer.Write(data);
            writer.Write(trailing);
        }

        return stream.ToArray();
    }
}
