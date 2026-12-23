using System.Runtime.Versioning;
using NAudio.Wave;
using NLayer.NAudioSupport;

namespace _3SK.UI;

[SupportedOSPlatform("macos10.5")]
internal sealed class MacAudioOutput : AudioOutput
{
    internal override WaveStream OpenSample(string path)
    {
        // MP3s werden unabhängig von den auf dem Mac verfügbaren AudioToolbox-Codecs dekodiert.
        if (string.Equals(Path.GetExtension(path), ".mp3", StringComparison.OrdinalIgnoreCase))
        {
            return new Mp3FileReaderBase(path, format => new Mp3FrameDecompressor(format));
        }

        return ExtendedAudioFileReaderFromURL.CreateFromFile(path, new() { RequestIeeeFloat = true });
    }

    protected override IWavePlayer CreatePlayer() => new CoreAudioPlayer();
}
