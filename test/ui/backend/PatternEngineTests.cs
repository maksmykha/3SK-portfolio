using NAudio.Wave;
using _3SK.UI;
using Xunit;

namespace TESTS._3SK.UI.BACKEND;

public sealed class PatternEngineTests
{
    // Bei 60 BPM dauert ein Viertel eine Sekunde, ein Schritt (Achtel) also eine halbe
    private const int FramesPerStep = PatternEngine.SampleRate / 2;

    private static bool[][] Steps(params int[] onSteps) =>
    [
        [.. Enumerable.Range(0, PatternState.StepCount).Select(onSteps.Contains)],
        new bool[PatternState.StepCount],
        new bool[PatternState.StepCount],
        new bool[PatternState.StepCount]
    ];

    // Kurzer Klick: 10 Frames mit Wert 1 auf beiden Kanälen
    private static readonly float[] Click = Enumerable.Repeat(1f, 20).ToArray();

    private static float[] Render(PatternEngine engine, int frames)
    {
        var buffer = new float[frames * 2];
        // In kleinen Stücken lesen, wie die Soundkarte es tut
        for (var offset = 0; offset < buffer.Length; offset += 1024)
        {
            engine.Read(buffer.AsSpan(offset, Math.Min(1024, buffer.Length - offset)));
        }

        return buffer;
    }

    [Fact]
    public void SamplesStartExactlyOnTheirBeats()
    {
        var engine = new PatternEngine([Click], Steps(0, 2), bpm: 60);

        var output = Render(engine, FramesPerStep * 3);

        Assert.True(output[0] > 0);
        Assert.Equal(0f, output[FramesPerStep * 2]);
        Assert.True(output[FramesPerStep * 2 * 2] > 0);
        Assert.Equal(0f, output[FramesPerStep * 2 * 2 - 2]);
        Assert.Equal(2, engine.CurrentStep);
    }

    // Nur bis zum letzten benutzten Takt, danach geht es wieder von vorn los
    [Theory]
    [InlineData(0, 1)]
    [InlineData(20, 3)]
    [InlineData(31, 4)]
    public void PatternLoopsAfterTheLastUsedBar(int lastStep, int usedBars)
    {
        var engine = new PatternEngine([Click], Steps(0, lastStep), bpm: 60);
        var loopSteps = usedBars * PatternState.StepsPerBar;

        var output = Render(engine, FramesPerStep * loopSteps + 100);

        Assert.True(output[FramesPerStep * loopSteps * 2] > 0);
        Assert.Equal(0, engine.CurrentStep);
        Assert.Equal(usedBars, PatternState.UsedBars(Steps(0, lastStep)));
    }

    [Fact]
    public void AnEmptyPatternCountsAsOneBar() =>
        Assert.Equal(1, PatternState.UsedBars(Steps()));

    [Fact]
    public void EmptyTracksAndMutedVolumeAreSilent()
    {
        Assert.All(Render(new PatternEngine([null], Steps(0, 1, 2), 200), 5000), value => Assert.Equal(0f, value));
        Assert.All(Render(new PatternEngine([Click], Steps(0), 200, volume: 0), 5000), value => Assert.Equal(0f, value));
    }

    [Fact]
    public void TempoIsLimitedTo60To200Bpm()
    {
        var tooSlow = new PatternEngine([Click], Steps(1), bpm: 10);
        Render(tooSlow, FramesPerStep + 10);
        Assert.Equal(1, tooSlow.CurrentStep);

        Assert.Equal(PatternState.MaxBpm, new PatternState { Bpm = 999 }.Normalized().Bpm);
        Assert.Equal(PatternState.MinBpm, new PatternState { Bpm = 1 }.Normalized().Bpm);
    }

    [Fact]
    public void IncompleteSavedPatternIsFilledUp()
    {
        var pattern = new PatternState { Samples = ["a.wav"], Steps = [[true]] }.Normalized();

        Assert.Equal(["a.wav", null, null, null], pattern.Samples);
        Assert.Equal(PatternState.RowCount, pattern.Steps.Count);
        Assert.All(pattern.Steps, row => Assert.Equal(PatternState.StepCount, row.Count));
        Assert.True(pattern.Steps[0][0]);
    }

    [Fact]
    public void MonoSamplesAreLoadedAsStereoAt44100Hz()
    {
        var path = Path.Combine(Path.GetTempPath(), $"3sk-pattern-{Guid.NewGuid():N}.wav");
        try
        {
            using (var writer = new WaveFileWriter(path, WaveFormat.CreateIeeeFloatWaveFormat(22050, 1)))
            {
                writer.WriteSamples(Enumerable.Repeat(0.5f, 22050).ToArray(), 0, 22050);
            }

            var sound = PatternEngine.LoadSound(path);

            // Eine Sekunde Stereo mit 44,1 kHz; der Resampler darf ein paar Frames abweichen
            Assert.InRange(sound.Length, 2 * 44100 - 400, 2 * 44100 + 400);
            Assert.Equal(sound[2000], sound[2001]);
            Assert.InRange(sound[2000], 0.45f, 0.55f);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Mp3SamplesAreLoadedAsStereo()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "assets", "sine-440-880.mp3");

        var sound = PatternEngine.LoadSound(path);

        // Gut eine Sekunde Stereo; links 440 Hz und rechts 880 Hz, die Kanäle bleiben also getrennt
        Assert.InRange(sound.Length, 2 * 44100, 2 * (44100 + 4000));
        var left = Enumerable.Range(4000, 1000).Select(frame => sound[frame * 2]).ToArray();
        var right = Enumerable.Range(4000, 1000).Select(frame => sound[frame * 2 + 1]).ToArray();
        Assert.InRange(left.Max(), 0.4f, 0.6f);
        Assert.NotEqual(left, right);
    }

    // Exportiert werden die Takte bis zum letzten benutzten, auch wenn einer dazwischen leer ist
    [Fact]
    public void ExportContainsOnlyTheUsedBars()
    {
        var output = PatternEngine.Render([Click], Steps(0, 17), bpm: 60, fadeOut: false);

        Assert.Equal(FramesPerStep * PatternState.StepsPerBar * 3 * 2, output.Length);
    }

    // Ein langer Ton, der über das Ende des Takts hinaus klingt
    private static readonly float[] LongTone = Enumerable.Repeat(0.5f, PatternEngine.SampleRate * 4 * 2).ToArray();

    [Fact]
    public void CutExportEndsExactlyAfterTwoBars()
    {
        var output = PatternEngine.Render([LongTone], Steps(7), bpm: 60, fadeOut: false);

        Assert.Equal(FramesPerStep * PatternState.StepsPerBar * 2, output.Length);
        // Der Ton auf dem letzten Viertel klingt bis zum letzten Frame und wird hart abgeschnitten
        Assert.True(output[^1] > 0);
    }

    [Fact]
    public void FadeOutExportRingsOutAndEndsSilent()
    {
        var output = PatternEngine.Render([LongTone], Steps(7), bpm: 60, fadeOut: true);
        var patternLength = FramesPerStep * PatternState.StepsPerBar * 2;
        var tailFrames = (int)(PatternEngine.SampleRate * PatternEngine.FadeOutSeconds);

        Assert.Equal(patternLength + tailFrames * 2, output.Length);
        Assert.True(output[patternLength] > output[patternLength + tailFrames]);
        Assert.True(output[patternLength + tailFrames] > 0);
        Assert.Equal(0f, output[^1]);
        // Kein neuer Durchlauf im Nachklang: Schritt 0 ist aus, also bleibt es beim einen Ton
        Assert.True(output[patternLength + 2] <= output[patternLength - 2]);
    }

    [Fact]
    public void ExportIsAReadableWaveFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"3sk-export-{Guid.NewGuid():N}.wav");
        try
        {
            PatternEngine.WriteWave(path, PatternEngine.Render([Click], Steps(0, 4), bpm: 120, fadeOut: false));

            using var reader = new WaveFileReader(path);
            Assert.Equal(PatternEngine.SampleRate, reader.WaveFormat.SampleRate);
            Assert.Equal(2, reader.WaveFormat.Channels);
            Assert.Equal(24, reader.WaveFormat.BitsPerSample);
            // Ein benutzter Takt bei 120 BPM = 2 Sekunden
            Assert.Equal(2.0, reader.TotalTime.TotalSeconds, precision: 3);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // Samples und Schläge sollen nach einem Neustart weg sein, Tempo und Einstellungen bleiben
    [Fact]
    public void OnlyPatternSettingsAreSaved()
    {
        var state = new UIState { Pattern = new PatternState { Bpm = 140, IsExpanded = true, ExportFadeOut = true } };
        state.Pattern.Samples[0] = "kick.wav";
        state.Pattern.Steps[0][3] = true;

        var options = new System.Text.Json.JsonSerializerOptions { IncludeFields = true };
        var json = System.Text.Json.JsonSerializer.Serialize(state, options);
        var loaded = System.Text.Json.JsonSerializer.Deserialize<UIState>(json, options)!.Pattern.Normalized();

        Assert.DoesNotContain("kick.wav", json);
        Assert.All(loaded.Samples, Assert.Null);
        Assert.All(loaded.Steps, row => Assert.DoesNotContain(true, row));
        Assert.Equal(140, loaded.Bpm);
        Assert.True(loaded.IsExpanded);
        Assert.True(loaded.ExportFadeOut);
    }

    // Das Metronom klickt auf jedem Viertel (jedem zweiten Achtel), auf der Eins lauter, auch ohne Schläge
    [Fact]
    public void MetronomeClicksOnEveryBeatWithAnAccentOnTheOne()
    {
        var engine = new PatternEngine([null], Steps(), bpm: 60, metronome: Click);
        var mix = 0.7f;

        var output = Render(engine, FramesPerStep * (PatternState.StepsPerBar + 1));

        Assert.Equal(PatternEngine.MetronomeAccentGain * mix, output[0], 3);
        Assert.Equal(0f, output[FramesPerStep * 2]);
        Assert.Equal(PatternEngine.MetronomeBeatGain * mix, output[FramesPerStep * 2 * 2], 3);
        // Nach einem Takt (8 Achtel) wieder die betonte Eins
        Assert.Equal(PatternEngine.MetronomeAccentGain * mix, output[FramesPerStep * PatternState.StepsPerBar * 2], 3);
    }

    [Fact]
    public void WithoutMetronomeAnEmptyPatternStaysSilent()
    {
        var engine = new PatternEngine([null], Steps(), bpm: 60);
        engine.Update([null], Steps(), 60, metronome: Click);
        engine.Update([null], Steps(), 60, metronome: null);

        Assert.All(Render(engine, FramesPerStep * 4), sample => Assert.Equal(0f, sample));
    }

    // Der Export enthält nie das Metronom, auch wenn es beim Abspielen an ist
    [Fact]
    public void ExportNeverContainsTheMetronome()
    {
        var state = new PatternState { Metronome = true };

        var output = PatternEngine.Render([null], Steps(), state.Bpm, fadeOut: false);

        Assert.All(output, sample => Assert.Equal(0f, sample));
    }

    [Fact]
    public void GeneratedClickIsShortAndAudible()
    {
        var click = PatternEngine.CreateClick();

        Assert.InRange(click.Length / 2, 1, PatternEngine.SampleRate / 10);
        Assert.Contains(click, sample => Math.Abs(sample) > 0.3f);
        Assert.All(click, sample => Assert.InRange(sample, -1f, 1f));
    }

    // Lautstärke und Panning je Spur, Velocity je Schlag wirken beim Abspielen und im Export
    [Fact]
    public void VolumePanAndVelocityShapeTheMix()
    {
        var pattern = new PatternState();
        pattern.Volumes[0] = 0.5;
        pattern.Pans[0] = -1;
        pattern.Velocities[0][2] = 0.5;
        var full = Render(new PatternEngine([Click], Steps(0, 2), bpm: 60), FramesPerStep * 3);

        var output = PatternEngine.Render([Click], Steps(0, 2), bpm: 60, fadeOut: false, PatternMix.From(pattern));

        // Ganz links: rechts still, links halb so laut wie ohne Mix; der zweite Schlag mit halber Velocity noch leiser
        Assert.Equal(full[0] * 0.5f, output[0], 0.0001f);
        Assert.Equal(0f, output[1]);
        Assert.Equal(full[0] * 0.25f, output[FramesPerStep * 2 * 2], 0.0001f);
    }

    // Unvollständige oder unsinnige Werte werden auf den Standard bzw. den erlaubten Bereich gebracht
    [Fact]
    public void MixValuesAreNormalized()
    {
        var pattern = new PatternState { Volumes = [9], Pans = [], Velocities = [[-1, double.NaN]] }.Normalized();

        Assert.Equal(PatternState.MaxVolume, pattern.Volumes[0]);
        Assert.Equal(PatternState.DefaultVolume, pattern.Volumes[3]);
        Assert.All(pattern.Pans, pan => Assert.Equal(PatternState.DefaultPan, pan));
        Assert.Equal(0, pattern.Velocities[0][0]);
        Assert.Equal(PatternState.DefaultVelocity, pattern.Velocities[0][1]);
        Assert.Equal(PatternState.StepCount, pattern.Velocities[3].Count);
    }
}
