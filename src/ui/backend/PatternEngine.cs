using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using NLayer.NAudioSupport;

namespace _3SK.UI;

// Lautstärke und Panning je Spur, Velocity je Schlag, fertig für den Audio-Thread
public sealed record PatternMix(float[] Volumes, float[] Pans, float[][] Velocities)
{
    public static PatternMix Default { get; } = From(new PatternState());

    public static PatternMix From(PatternState pattern)
    {
        var normalized = pattern.Normalized();
        return new(
            [.. normalized.Volumes.Select(value => (float)value)],
            [.. normalized.Pans.Select(value => (float)value)],
            [.. normalized.Velocities.Select(row => row.Select(value => (float)value).ToArray())]);
    }
}

// Mischt das Pattern sample-genau und spielt die benutzten Takte endlos im Kreis. Läuft auf dem Audio-Thread;
// die UI tauscht mit Update nur einen fertigen, unveränderlichen Stand aus (wie bei UpdatePlotVariables).
public sealed class PatternEngine : ISampleProvider
{
    public const int SampleRate = 44100;
    private const int Channels = 2;
    // Damit vier gleichzeitige Samples nicht übersteuern
    private const float MixGain = 0.7f;
    // Metronom: die Eins jedes Takts voll, die anderen Viertel leiser
    public const float MetronomeAccentGain = 1f;
    public const float MetronomeBeatGain = 0.55f;

    // LoopSteps: nur die benutzten Takte laufen im Kreis
    // Metronome: Klick-Sound, null = Metronom aus
    private sealed record Snapshot(float[]?[] Sounds, bool[][] Steps, int Bpm, float Volume, int LoopSteps, float[]? Metronome,
        PatternMix Mix);

    private volatile Snapshot snapshot;
    private readonly float[]?[] voices = new float[PatternState.RowCount][];
    private readonly int[] voicePositions = new int[PatternState.RowCount];
    // Velocity des Schlags, der gerade klingt
    private readonly float[] voiceVelocities = new float[PatternState.RowCount];
    private float[]? click;
    private int clickPosition;
    private float clickGain;
    private int step = -1;
    private double framesUntilNextStep;
    private volatile int currentStep = -1;

    public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, Channels);

    // Das gerade hörbare Achtel, -1 vor dem Start
    public int CurrentStep => currentStep;

    public PatternEngine(float[]?[] sounds, bool[][] steps, int bpm, float volume = 1f, float[]? metronome = null,
        PatternMix? mix = null) =>
        snapshot = CreateSnapshot(sounds, steps, bpm, volume, metronome, mix);

    // sounds: je Spur Stereo-Samples (abwechselnd links/rechts) mit 44,1 kHz, null = leer.
    // metronome: Klick im selben Format, null = kein Metronom. mix: null = alles Standard (100 %, Mitte)
    public void Update(float[]?[] sounds, bool[][] steps, int bpm, float volume = 1f, float[]? metronome = null,
        PatternMix? mix = null) =>
        snapshot = CreateSnapshot(sounds, steps, bpm, volume, metronome, mix);

    private static Snapshot CreateSnapshot(float[]?[] sounds, bool[][] steps, int bpm, float volume, float[]? metronome,
        PatternMix? mix)
    {
        bool[][] grid = [.. Enumerable.Range(0, PatternState.RowCount).Select(row => Enumerable.Range(0, PatternState.StepCount)
            .Select(index => steps.ElementAtOrDefault(row)?.ElementAtOrDefault(index) ?? false).ToArray())];
        return new(
            [.. Enumerable.Range(0, PatternState.RowCount).Select(row => sounds.ElementAtOrDefault(row))],
            grid,
            Math.Clamp(bpm, PatternState.MinBpm, PatternState.MaxBpm),
            Math.Clamp(volume, 0f, 1f),
            PatternState.UsedBars(grid) * PatternState.StepsPerBar,
            metronome is { Length: > 0 } ? metronome : null,
            mix ?? PatternMix.Default);
    }

    // Ein Schritt ist ein Achtel
    private static double FramesPerStep(int bpm) => SampleRate * 60.0 / bpm / PatternState.StepsPerBeat;

    public int Read(Span<float> buffer)
    {
        var current = snapshot;
        // Ein neues Tempo gilt ab dem nächsten Achtel
        var framesPerStep = FramesPerStep(current.Bpm);
        var gain = MixGain * current.Volume;
        buffer.Clear();
        for (var frame = 0; frame + 1 < buffer.Length; frame += Channels)
        {
            if (framesUntilNextStep <= 0)
            {
                step = (step + 1) % current.LoopSteps;
                currentStep = step;
                framesUntilNextStep += framesPerStep;
                for (var row = 0; row < PatternState.RowCount; row++)
                {
                    // Ein neuer Schlag schneidet den alten derselben Spur ab, wie bei einer Drum-Machine
                    if (current.Steps[row][step] && current.Sounds[row] is { } sound)
                    {
                        voices[row] = sound;
                        voicePositions[row] = 0;
                        voiceVelocities[row] = current.Mix.Velocities[row][step];
                    }
                }

                if (current.Metronome is { } metronome && step % PatternState.StepsPerBeat == 0)
                {
                    click = metronome;
                    clickPosition = 0;
                    clickGain = step % PatternState.StepsPerBar == 0 ? MetronomeAccentGain : MetronomeBeatGain;
                }
            }

            framesUntilNextStep--;
            float left = 0, right = 0;
            for (var row = 0; row < PatternState.RowCount; row++)
            {
                if (voices[row] is not { } voice)
                {
                    continue;
                }

                var position = voicePositions[row];
                if (position + 1 >= voice.Length)
                {
                    voices[row] = null;
                    continue;
                }

                // Lautstärke und Panning wirken sofort, auch auf einen schon klingenden Schlag.
                // Panning als Balance: zur einen Seite wird die andere leiser, die eigene bleibt voll.
                var rowGain = current.Mix.Volumes[row] * voiceVelocities[row];
                var pan = current.Mix.Pans[row];
                left += voice[position] * rowGain * (pan > 0 ? 1 - pan : 1);
                right += voice[position + 1] * rowGain * (pan < 0 ? 1 + pan : 1);
                voicePositions[row] = position + Channels;
            }

            if (click is { } clickSound)
            {
                if (clickPosition + 1 >= clickSound.Length)
                {
                    click = null;
                }
                else
                {
                    left += clickSound[clickPosition] * clickGain;
                    right += clickSound[clickPosition + 1] * clickGain;
                    clickPosition += Channels;
                }
            }

            buffer[frame] = Math.Clamp(left * gain, -1f, 1f);
            buffer[frame + 1] = Math.Clamp(right * gain, -1f, 1f);
        }

        return buffer.Length;
    }

    // Nachklang beim Export mit Fade-out
    public const double FadeOutSeconds = 1.0;

    // Rendert die benutzten Takte einmal in voller Lautstärke (Stereo, 44,1 kHz).
    // fadeOut: danach klingen die letzten Schläge eine Sekunde nach und werden dabei bis auf 0 leiser;
    // sonst endet die Datei genau nach dem letzten benutzten Takt und lässt sich in der DAW nahtlos loopen.
    public static float[] Render(float[]?[] sounds, bool[][] steps, int bpm, bool fadeOut, PatternMix? mix = null)
    {
        var engine = new PatternEngine(sounds, steps, bpm, mix: mix);
        var current = engine.snapshot;
        var patternFrames = (int)Math.Round(FramesPerStep(current.Bpm) * current.LoopSteps);
        var tailFrames = fadeOut ? (int)(SampleRate * FadeOutSeconds) : 0;
        var output = new float[(patternFrames + tailFrames) * Channels];
        engine.Read(output.AsSpan(0, patternFrames * Channels));
        if (tailFrames == 0)
        {
            return output;
        }

        // Im Nachklang beginnt kein neuer Durchlauf, nur die schon klingenden Samples laufen weiter
        engine.Update(sounds, [], bpm, mix: mix);
        var tail = output.AsSpan(patternFrames * Channels);
        engine.Read(tail);
        for (var frame = 0; frame < tailFrames; frame++)
        {
            var gain = 1f - (float)(frame + 1) / tailFrames;
            tail[frame * Channels] *= gain;
            tail[frame * Channels + 1] *= gain;
        }

        return output;
    }

    // Schreibt gerenderten Ton als WAV mit 24 Bit, das liest jede DAW
    public static void WriteWave(string path, float[] samples)
    {
        using var writer = new WaveFileWriter(path, new WaveFormat(SampleRate, 24, Channels));
        writer.WriteSamples(samples, 0, samples.Length);
    }

    // Ersatz, wenn keine Metronom-Datei mitgeliefert ist: 30 ms Sinus bei 1,5 kHz, der schnell ausklingt
    public static float[] CreateClick()
    {
        const double frequency = 1500;
        var frames = SampleRate * 30 / 1000;
        var stereo = new float[frames * Channels];
        for (var frame = 0; frame < frames; frame++)
        {
            var envelope = Math.Exp(-frame / (SampleRate * 0.006));
            var value = (float)(0.8 * envelope * Math.Sin(2 * Math.PI * frequency * frame / SampleRate));
            stereo[frame * Channels] = value;
            stereo[frame * Channels + 1] = value;
        }

        return stereo;
    }

    // Lädt eine WAV- oder MP3-Datei als Stereo mit 44,1 kHz. Mehr als 8 s braucht ein Sound im Pattern nicht.
    public static float[] LoadSound(string path)
    {
        // MP3 mit dem verwalteten NLayer-Decoder, damit es auf allen Systemen gleich klingt
        if (string.Equals(Path.GetExtension(path), ".mp3", StringComparison.OrdinalIgnoreCase))
        {
            using var mp3 = new Mp3FileReaderBase(path, format => new Mp3FrameDecompressor(format));
            return LoadSound(mp3.ToSampleProvider());
        }

        using var stream = File.OpenRead(path);
        return LoadSound(stream);
    }

    public static float[] LoadSound(Stream stream)
    {
        using var reader = new WaveFileReader(stream);
        return LoadSound(reader.ToSampleProvider());
    }

    private static float[] LoadSound(ISampleProvider source)
    {
        const int maxSeconds = 8;
        if (source.WaveFormat.SampleRate != SampleRate)
        {
            source = new WdlResamplingSampleProvider(source, SampleRate);
        }

        var channels = source.WaveFormat.Channels;
        var raw = new float[SampleRate * maxSeconds * channels];
        var read = 0;
        int count;
        while (read < raw.Length && (count = source.Read(raw.AsSpan(read))) > 0)
        {
            read += count;
        }

        // Mono wird auf beide Seiten gelegt, bei mehr als zwei Kanälen zählen die ersten beiden
        var frames = read / channels;
        var stereo = new float[frames * Channels];
        for (var frame = 0; frame < frames; frame++)
        {
            stereo[frame * 2] = raw[frame * channels];
            stereo[frame * 2 + 1] = raw[frame * channels + (channels > 1 ? 1 : 0)];
        }

        return stereo;
    }
}
