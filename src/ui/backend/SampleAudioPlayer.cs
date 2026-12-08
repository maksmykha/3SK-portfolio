using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using _3SK.DATA_CONTROL;

namespace _3SK.UI;

internal sealed class SampleAudioPlayer
{
    private const uint SoundFilename = 0x00020000;
    private const uint SoundNoDefault = 0x00000002;
    private const uint SoundAsync = 0x00000001;
    private readonly object playbackLock = new();
    private bool isPlaying;
    private CancellationTokenSource? windowsPlaybackEnded;
    private Process? macPlayback;

    public Task Play(FileIdentifier sample)
    {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS())
        {
            throw new PlatformNotSupportedException("Sample playback is currently supported on Windows and macOS.");
        }

        if (!File.Exists(sample.FullPath))
        {
            throw new FileNotFoundException("The selected sample could not be found.", sample.FullPath);
        }

        Stop();

        if (OperatingSystem.IsMacOS())
        {
            return PlayOnMac(sample);
        }

        // Asynchron abspielen: PlaySound kehrt sofort zurück, und ein neuer Aufruf (oder PlaySound(null))
        // bricht den laufenden Sound ab. Synchron in einem eigenen Thread ließ sich ein laufendes Sample
        // nicht zuverlässig abbrechen, ein neues Sample konnte dann erst nach dem Ende des alten starten.
        if (!PlaySound(sample.FullPath, IntPtr.Zero, SoundFilename | SoundNoDefault | SoundAsync))
        {
            throw new InvalidOperationException($"Windows could not play the sample '{sample.FileName}'.");
        }

        // PlaySound meldet das Ende nicht, deshalb wird es aus der Länge der WAV-Datei bestimmt.
        // Unbekannte Länge: Der Task endet erst mit Stop() bzw. dem nächsten Sample.
        var playbackEnded = new CancellationTokenSource();
        lock (playbackLock)
        {
            windowsPlaybackEnded = playbackEnded;
            isPlaying = true;
        }

        return WaitForWindowsPlaybackAsync(WavDuration(sample.FullPath), playbackEnded);
    }

    private async Task WaitForWindowsPlaybackAsync(TimeSpan? duration, CancellationTokenSource playbackEnded)
    {
        try
        {
            await Task.Delay(duration ?? Timeout.InfiniteTimeSpan, playbackEnded.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Durch Stop() oder ein neues Sample abgebrochen
        }
        finally
        {
            lock (playbackLock)
            {
                if (ReferenceEquals(windowsPlaybackEnded, playbackEnded))
                {
                    windowsPlaybackEnded = null;
                    isPlaying = false;
                }
            }
        }
    }

    // Abspieldauer aus dem WAV-Header (Größe des data-Chunks / Bytes pro Sekunde), null wenn nicht lesbar
    private static TimeSpan? WavDuration(string path)
    {
        try
        {
            using var reader = new BinaryReader(File.OpenRead(path));
            if (System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4)) != "RIFF")
            {
                return null;
            }

            reader.ReadUInt32();
            if (System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4)) != "WAVE")
            {
                return null;
            }

            uint byteRate = 0;
            while (reader.BaseStream.Position + 8 <= reader.BaseStream.Length)
            {
                var chunkId = System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4));
                var chunkSize = reader.ReadUInt32();
                var chunkStart = reader.BaseStream.Position;
                if (chunkId == "fmt " && chunkSize >= 12)
                {
                    reader.ReadUInt16();
                    reader.ReadUInt16();
                    reader.ReadUInt32();
                    byteRate = reader.ReadUInt32();
                }
                else if (chunkId == "data")
                {
                    // Bei abgeschnittenen Dateien zählt nur, was wirklich da ist
                    var dataSize = Math.Min(chunkSize, reader.BaseStream.Length - chunkStart);
                    return byteRate > 0 ? TimeSpan.FromSeconds((double)dataSize / byteRate) : null;
                }

                // Chunks sind auf gerade Längen aufgefüllt
                reader.BaseStream.Position = chunkStart + chunkSize + (chunkSize % 2);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }

        return null;
    }

    public void Stop()
    {
        if (OperatingSystem.IsMacOS())
        {
            StopOnMac();
            return;
        }

        CancellationTokenSource? playbackEnded;
        lock (playbackLock)
        {
            if (!isPlaying)
            {
                return;
            }

            playbackEnded = windowsPlaybackEnded;
            windowsPlaybackEnded = null;
            isPlaying = false;
        }

        // Liefert false, wenn gerade nichts mehr spielt, z. B. weil das Sample kurz vorher zu Ende war
        PlaySound(null, IntPtr.Zero, 0);
        playbackEnded?.Cancel();
    }

    private Task PlayOnMac(FileIdentifier sample)
    {
        var startInfo = new ProcessStartInfo("/usr/bin/afplay") { UseShellExecute = false };
        startInfo.ArgumentList.Add(sample.FullPath);

        Process process;
        try
        {
            process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("macOS could not start sample playback.");
        }
        catch (Win32Exception exception)
        {
            throw new InvalidOperationException("macOS could not start sample playback.", exception);
        }

        lock (playbackLock)
        {
            macPlayback = process;
        }

        return WaitForMacPlaybackAsync(process, sample.FileName);
    }

    private async Task WaitForMacPlaybackAsync(Process process, string fileName)
    {
        using (process)
        {
            try
            {
                await process.WaitForExitAsync().ConfigureAwait(false);
                lock (playbackLock)
                {
                    if (ReferenceEquals(macPlayback, process) && process.ExitCode != 0)
                    {
                        throw new InvalidOperationException($"macOS could not play the sample '{fileName}'.");
                    }
                }
            }
            finally
            {
                lock (playbackLock)
                {
                    if (ReferenceEquals(macPlayback, process))
                    {
                        macPlayback = null;
                    }
                }
            }
        }
    }

    private void StopOnMac()
    {
        lock (playbackLock)
        {
            if (macPlayback is not { } process)
            {
                return;
            }

            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                }
            }
            catch (Win32Exception) when (process.HasExited)
            {
                // Playback finished between checking and stopping the process.
            }
            catch (Win32Exception exception)
            {
                throw new InvalidOperationException("macOS could not stop sample playback.", exception);
            }

            macPlayback = null;
        }
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "PlaySoundW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(string? sound, IntPtr module, uint flags);
}
