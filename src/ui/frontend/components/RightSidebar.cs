using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia;
using Avalonia.Threading;
using _3SK.DATA_CONTROL;

namespace _3SK.UI;
public class RightSidebar : Sidebar
{
    private readonly TextBlock selectionLabel;
    private readonly TextBlock playbackStatus;
    private readonly ToggleButton playbackButton;
    private readonly WaveformView waveformView;
    private readonly TextBlock waveformStatus;
    private long waveformGeneration;

    public event Action<bool>? PlaybackRequested;

    public RightSidebar()
    {
        selectionLabel = new TextBlock
        {
            Text = "Select a point in the visualization.",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };

        var playbackGlyph = new TextBlock
        {
            Text = "▶",
            FontSize = 20,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        playbackButton = new ToggleButton
        {
            Content = playbackGlyph,
            Width = 44,
            Height = 40,
            IsEnabled = false,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        playbackButton.Click += (_, _) =>
            PlaybackRequested?.Invoke(playbackButton.IsChecked == true);
        playbackButton.PropertyChanged += (_, args) =>
        {
            if (args.Property == ToggleButton.IsCheckedProperty)
            {
                playbackGlyph.Text = playbackButton.IsChecked == true ? "Ⅱ" : "▶";
            }
        };
        ToolTip.SetTip(playbackButton, "Start or stop playback");
        playbackStatus = new TextBlock
        {
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };
        waveformView = new WaveformView();
        waveformStatus = new TextBlock
        {
            Text = "Select a sample to display its waveform.",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            IsHitTestVisible = false
        };
        var addFavoriteButton = new Button
        {
            Content = "Add to favorite group",
            IsEnabled = false
        };
        ToolTip.SetTip(addFavoriteButton, "Sample details and a stable sample identifier are not provided yet.");

        Child = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new Thickness(12),
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = "Selected sample", FontSize = 18, FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    selectionLabel,
                    new Border
                    {
                        MinHeight = 180,
                        BorderThickness = new Thickness(1),
                        BorderBrush = ThemeResources.GetBrush("SystemControlForegroundBaseMediumBrush"),
                        CornerRadius = new CornerRadius(4),
                        Child = new Grid
                        {
                            Children =
                            {
                                waveformView,
                                waveformStatus
                            }
                        }
                    },
                    new Grid
                    {
                        Children = { playbackButton }
                    },
                    playbackStatus,
                    new TextBlock { Text = "Metadata", FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    new TextBlock
                    {
                        Text = "Sample metadata will be shown when it is included in the DataControl-to-UI data.",
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap
                    },
                    addFavoriteButton
                }
            }
        };
    }

    public void SetSelectedSample(FileIdentifier? sample)
    {
        selectionLabel.Text = sample is null
            ? "Select a point in the visualization."
            : sample.FileName;
        playbackButton.IsEnabled = sample is not null;
        playbackButton.IsChecked = false;
        playbackStatus.Text = string.Empty;

        var generation = ++waveformGeneration;
        waveformView.SetAmplitudes(null);
        if (sample is null)
        {
            waveformStatus.Text = "Select a sample to display its waveform.";
            return;
        }

        waveformStatus.Text = "Loading waveform...";
        _ = LoadWaveformAsync(sample.FullPath, generation);
    }

    public void SetPlaybackState(bool isPlaying, string? message = null)
    {
        playbackButton.IsChecked = isPlaying;
        // playbackStatus.Text = message ?? (isPlaying ? "Playing sample." : string.Empty);
    }

    private async Task LoadWaveformAsync(string path, long generation)
    {
        try
        {
            var amplitudes = await Task.Run(() => WaveformReader.Read(path)).ConfigureAwait(false);
            Dispatcher.UIThread.Post(() =>
            {
                if (generation != waveformGeneration)
                {
                    return;
                }

                waveformView.SetAmplitudes(amplitudes);
                waveformStatus.Text = string.Empty;
            });
        }
        catch (Exception exception) when (
            exception is IOException
            or InvalidDataException
            or UnauthorizedAccessException
            or NotSupportedException
            or ArgumentException)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (generation != waveformGeneration)
                {
                    return;
                }

                waveformView.SetAmplitudes(null);
                waveformStatus.Text = $"Waveform unavailable: {exception.Message}";
            });
        }
    }
}