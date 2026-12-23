using _3SK.ANALYSIS;
using System.Runtime.Versioning;
using NAudio.Wave;
using NLayer.NAudioSupport;

namespace _3SK.UI;

[SupportedOSPlatform("windows")]
internal sealed class WindowsAudioOutput : AudioOutput
{
    // AudioFileReader wählt den Decoder nach der Endung. In .wav umbenannte MP3s liest deshalb NLayer wie auf
    // macOS und Linux.
    internal override WaveStream OpenSample(string path) =>
        !Mp3AudioReader.IsMp3(path) && Mp3AudioReader.HasMp3Content(path)
            ? new Mp3FileReaderBase(path, format => new Mp3FrameDecompressor(format))
            : new AudioFileReader(path);

    protected override IWavePlayer CreatePlayer() => new WasapiPlayerBuilder().Build();
}
