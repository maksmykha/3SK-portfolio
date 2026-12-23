using Avalonia.Threading;

namespace _3SK.UI;

internal sealed class PatternTransport
{
    private readonly MainScreen view;
    private readonly PatternPlayer player = new();
    private readonly DispatcherTimer playheadTimer = new() { Interval = TimeSpan.FromMilliseconds(30) };

    public PatternTransport(MainScreen view)
    {
        this.view = view;
        playheadTimer.Tick += (_, _) => view.SetPatternPlayhead(player.CurrentStep);
    }

    public bool IsPlaying => player.IsPlaying;

    public void Update(PatternState pattern, int volume, bool reportLoadErrors = true)
    {
        var failedSamples = player.Update(pattern, volume);
        if (reportLoadErrors)
        {
            view.SetPatternStatus(failedSamples.Count == 0 ? null : $"Could not load {string.Join(", ", failedSamples)}.");
        }
    }

    public void Export(string path, bool fadeOut) =>
        view.SetPatternStatus(player.Export(path, fadeOut) ?? $"Exported {Path.GetFileName(path)}.");

    public void SetPlaying(bool play)
    {
        if (play)
        {
            try
            {
                player.Start();
                playheadTimer.Start();
            }
            catch (Exception exception) when (exception is InvalidOperationException or PlatformNotSupportedException)
            {
                view.SetPatternStatus(exception.Message);
                play = false;
            }
        }

        if (!play)
        {
            playheadTimer.Stop();
            try
            {
                player.Stop();
            }
            catch (InvalidOperationException exception)
            {
                view.SetPatternStatus(exception.Message);
            }
        }

        view.SetPatternPlaying(play);
    }
}
