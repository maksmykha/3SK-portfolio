using System.Runtime.Versioning;
using Avalonia.Platform;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace _3SK.UI;

// Spielt das Pattern über die Soundkarte ab und merkt sich die schon geladenen Samples.
// Die Ausgabe läuft wie die Vorschau über WASAPI und damit nur unter Windows.
public sealed class PatternPlayer : IDisposable
{
    private readonly Dictionary<string, float[]> loadedSounds = new(StringComparer.OrdinalIgnoreCase);
    private float[]?[] sounds = new float[PatternState.RowCount][];
    private PatternState pattern = new();
    private float volume = 1f;
    private PatternEngine? engine;
    private IDisposable? output;

    // Eigener Metronom-Sound; fehlt die Datei, klickt 3SK mit einem erzeugten Ton
    public static readonly Uri MetronomeUri = new("avares://3SK/assets/sounds/metronome.wav");
    private float[]? metronome;

    public static bool IsSupported => OperatingSystem.IsWindows();

    public bool IsPlaying => output is not null;

    public int CurrentStep => IsPlaying && engine is not null ? engine.CurrentStep : -1;

    // Gibt die Namen der Samples zurück, die nicht geladen werden konnten; ihre Spur bleibt stumm
    public IReadOnlyList<string> Update(PatternState newPattern, int volumePercent)
    {
        pattern = newPattern.Normalized();
        volume = Math.Clamp(volumePercent, 0, 100) / 100f;
        var failed = new List<string>();
        var newSounds = new float[]?[PatternState.RowCount];
        for (var row = 0; row < PatternState.RowCount; row++)
        {
            if (pattern.Samples[row] is not { } path)
            {
                continue;
            }

            if (!loadedSounds.TryGetValue(path, out var sound))
            {
                try
                {
                    sound = PatternEngine.LoadSound(path);
                    loadedSounds[path] = sound;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                                      or FormatException or InvalidOperationException
                                                      or ArgumentException)
                {
                    failed.Add(Path.GetFileName(path));
                    continue;
                }
            }

            newSounds[row] = sound;
        }

        // Samples, die keine Spur mehr nutzt, werden freigegeben
        var used = pattern.Samples.OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var unused in loadedSounds.Keys.Where(path => !used.Contains(path)).ToList())
        {
            loadedSounds.Remove(unused);
        }

        sounds = newSounds;
        engine?.Update(sounds, Steps(), pattern.Bpm, volume, Metronome(), PatternMix.From(pattern));
        return failed;
    }

    // Erst laden, wenn das Metronom zum ersten Mal an ist
    private float[]? Metronome() => pattern.Metronome ? metronome ??= LoadMetronome() : null;

    public static float[] LoadMetronome()
    {
        try
        {
            if (AssetLoader.Exists(MetronomeUri))
            {
                using var stream = AssetLoader.Open(MetronomeUri);
                var sound = PatternEngine.LoadSound(stream);
                if (sound.Length > 0)
                {
                    return sound;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or FormatException or InvalidOperationException
                                              or ArgumentException)
        {
            // Unlesbare Datei: dann eben der erzeugte Klick
        }

        return PatternEngine.CreateClick();
    }

    private bool[][] Steps() => [.. pattern.Steps.Select(row => row.ToArray())];

    // Exportiert das Pattern als WAV; gibt bei einem Fehler den Grund zurück, sonst null
    public string? Export(string path, bool fadeOut)
    {
        if (!sounds.Any(sound => sound is not null) || !pattern.Steps.Any(row => row.Contains(true)))
        {
            return "Add a sample and some beats before exporting.";
        }

        try
        {
            PatternEngine.WriteWave(path, PatternEngine.Render(sounds, Steps(), pattern.Bpm, fadeOut, PatternMix.From(pattern)));
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return $"Could not save {Path.GetFileName(path)}: {exception.Message}";
        }
    }

    public void Start()
    {
        if (IsPlaying)
        {
            return;
        }

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Pattern playback is currently available on Windows only.");
        }

        // Jeder Start beginnt beim ersten Achtel
        engine = new PatternEngine(sounds, Steps(), pattern.Bpm, volume, Metronome(), PatternMix.From(pattern));
        output = StartOnWindows(engine);
    }

    [SupportedOSPlatform("windows")]
    private static IDisposable StartOnWindows(PatternEngine source)
    {
        var player = new WasapiPlayerBuilder().Build();
        try
        {
            player.Init(new SampleToWaveProvider(source));
            player.Play();
            return player;
        }
        catch (Exception exception)
        {
            player.Dispose();
            throw new InvalidOperationException("Windows could not start the pattern playback.", exception);
        }
    }

    public void Stop()
    {
        output?.Dispose();
        output = null;
        engine = null;
    }

    public void Dispose() => Stop();
}
