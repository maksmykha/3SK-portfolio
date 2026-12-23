using _3SK.ANALYSIS;
using _3SK.DATA_CONTROL;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

public sealed class Mp3AudioReaderTests
{
    // 1 s Stereo mit 44,1 kHz: links 440 Hz, rechts 880 Hz, jeweils mit halber Lautstärke
    private static readonly string SineMp3 = Path.Combine(AppContext.BaseDirectory, "assets", "sine-440-880.mp3");

    [Fact]
    public void FileReaderDecodesMp3AsMono()
    {
        var (samples, sampleRate) = FileReader.ReadRawAudioData(new FileIdentifier { FullPath = SineMp3 });

        Assert.Equal(44100u, sampleRate);
        // MP3-Encoder hängen am Anfang und Ende etwas Stille an
        Assert.InRange(samples.Length, 44100, 44100 + 4000);
        Assert.All(samples, sample => Assert.InRange(sample, -1.0, 1.0));
        // Mittel aus zwei Sinustönen mit 0,5: deutlich hörbar, aber nicht übersteuert
        Assert.InRange(samples.Max(), 0.3, 0.6);
    }

    [Fact]
    public void ReadDurationOfMp3IsAboutOneSecond()
    {
        Assert.InRange(Mp3AudioReader.ReadDuration(SineMp3).TotalSeconds, 0.95, 1.15);
    }
}
