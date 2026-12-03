using System;
using System.IO;
using System.Runtime.InteropServices;
using LibVLCSharp.Shared;

namespace UmapViewer;

internal sealed class VlcAudioPlayer : IDisposable
{
    private readonly LibVLC _engine;
    private readonly MediaPlayer _player;

    public VlcAudioPlayer(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Die Audiodatei wurde nicht gefunden.", path);

        string? directory = Environment.GetEnvironmentVariable("LIBVLC_DIRECTORY");
        if (string.IsNullOrWhiteSpace(directory) && OperatingSystem.IsMacOS())
        {
            const string macLibraryDirectory = "/Applications/VLC.app/Contents/MacOS/lib";
            if (Directory.Exists(macLibraryDirectory))
                directory = macLibraryDirectory;
        }

        try
        {
            if (OperatingSystem.IsMacOS() && !string.IsNullOrWhiteSpace(directory))
            {
                // The VLC app stores its plugins next to lib, outside LibVLC's default search path.
                string plugins = Path.GetFullPath(Path.Combine(directory, "..", "plugins"));
                if (Directory.Exists(plugins) && SetNativeEnvironment("VLC_PLUGIN_PATH", plugins, 0) != 0)
                    throw new IOException("Der Ordner mit VLC-Plugins konnte nicht registriert werden.");
            }

            Core.Initialize(string.IsNullOrWhiteSpace(directory) ? null : directory);
            _engine = new LibVLC("--no-video");
        }
        catch (VLCException ex)
        {
            throw new InvalidOperationException(
                "LibVLC konnte nicht geladen werden. Installiere eine passende VLC-Version " +
                "oder setze LIBVLC_DIRECTORY auf den Ordner der nativen Bibliotheken.", ex);
        }

        try
        {
            using var media = new Media(_engine, path, FromType.FromPath);
            _player = new MediaPlayer(media);
        }
        catch
        {
            _engine.Dispose();
            throw;
        }
    }

    [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "setenv")]
    private static extern int SetNativeEnvironment(string name, string value, int overwrite);

    public VLCState State => _player.State;

    public void Play()
    {
        if (!_player.Play())
            throw new IOException("Die Wiedergabe konnte nicht gestartet werden.");
    }

    public void Pause() => _player.SetPause(true);

    public void Dispose()
    {
        _player.Stop();
        _player.Dispose();
        _engine.Dispose();
    }
}
