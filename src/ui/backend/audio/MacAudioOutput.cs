using _3SK.ANALYSIS;
using System.Runtime.Versioning;
using NAudio.Wave;
using NLayer.NAudioSupport;

namespace _3SK.UI;

[SupportedOSPlatform("macos10.5")]
internal sealed class MacAudioOutput : AudioOutput
{
    internal override WaveStream OpenSample(string path)
    {
        // MP3s (auch als .wav umbenannte) werden unabhängig von den AudioToolbox-Codecs des Macs dekodiert.
        if (Mp3AudioReader.HasMp3Content(path))
        {
            return new Mp3FileReaderBase(path, format => new Mp3FrameDecompressor(format));
        }

        return ExtendedAudioFileReaderFromURL.CreateFromFile(path, new() { RequestIeeeFloat = true });
    }

    protected override IWavePlayer CreatePlayer() => new CoreAudioPlayer();
}
