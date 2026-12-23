using _3SK.ANALYSIS;
using System.Runtime.Versioning;
using NAudio.Wave;
using NAudio.Wave.Alsa;
using NLayer.NAudioSupport;

namespace _3SK.UI;

// Ausgabe über ALSA (libasound.so.2, auf fast jedem Linux-Desktop vorhanden; PulseAudio und PipeWire
// leiten das ALSA-Standardgerät weiter). AudioFileReader gibt es unter Linux nicht, deshalb hier die
// plattformunabhängigen Reader.
[SupportedOSPlatform("linux")]
internal sealed class LinuxAudioOutput : AudioOutput
{
    internal override WaveStream OpenSample(string path)
    {
        var extension = Path.GetExtension(path);
        // MP3 (auch als .wav umbenannte) wie auf dem Mac mit dem verwalteten NLayer-Decoder
        if (Mp3AudioReader.HasMp3Content(path))
        {
            return new Mp3FileReaderBase(path, format => new Mp3FrameDecompressor(format));
        }

        if (string.Equals(extension, ".aif", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".aiff", StringComparison.OrdinalIgnoreCase))
        {
            return new AiffFileReader(path);
        }

        return new WaveFileReader(path);
    }

    protected override IWavePlayer CreatePlayer() => new AlsaOut();
}
