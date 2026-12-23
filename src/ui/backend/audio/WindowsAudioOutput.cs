using System.Runtime.Versioning;
using NAudio.Wave;

namespace _3SK.UI;

[SupportedOSPlatform("windows")]
internal sealed class WindowsAudioOutput : AudioOutput
{
    internal override WaveStream OpenSample(string path) => new AudioFileReader(path);

    protected override IWavePlayer CreatePlayer() => new WasapiPlayerBuilder().Build();
}
