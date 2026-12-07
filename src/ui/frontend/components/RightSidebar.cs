using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia;
using _3SK.DATA_CONTROL;

namespace _3SK.UI;
public class RightSidebar : Sidebar
{
    private readonly TextBlock selectionLabel;
    private readonly TextBlock playbackStatus;
    private readonly ToggleButton playbackButton;
    private readonly WaveformView waveformView;
    private readonly TextBlock waveformStatus;
    private readonly TextBlock waveformLength;
    private readonly TextBox metadataPath;
    private readonly TextBlock metadataSize;
    private readonly TextBlock metadataModified;
    private readonly TextBlock metadataStatus;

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
        waveformLength = new TextBlock
        {
            Text = "Sample length unavailable.",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        metadataPath = new TextBox
        {
            IsReadOnly = true,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            AcceptsReturn = true,
            MinHeight = 44,
            MaxHeight = 80,
            Background = Avalonia.Media.Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            CaretBrush = Avalonia.Media.Brushes.Transparent
        };
        ToolTip.SetTip(metadataPath, "Select the path and copy it with Ctrl+C.");
        metadataSize = new TextBlock();
        metadataModified = new TextBlock();
        metadataStatus = new TextBlock
        {
            Text = "Select a sample to display its metadata.",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };
        var metadataPanel = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = "Path", FontWeight = Avalonia.Media.FontWeight.SemiBold },
                metadataPath,
                new TextBlock { Text = "File size", FontWeight = Avalonia.Media.FontWeight.SemiBold },
                metadataSize,
                new TextBlock { Text = "Last modified", FontWeight = Avalonia.Media.FontWeight.SemiBold },
                metadataModified,
                metadataStatus
            }
        };
        var addFavoriteButton = new Button
        {
            Content = "Add to favorite group",
            IsEnabled = false
        };
        ToolTip.SetTip(addFavoriteButton, "Favorite groups are not available yet.");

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
                    waveformLength,
                    new Grid
                    {
                        Children = { playbackButton }
                    },
                    playbackStatus,
                    new TextBlock { Text = "Metadata", FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    metadataPanel,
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
        metadataPath.Text = string.Empty;
        metadataSize.Text = string.Empty;
        metadataModified.Text = string.Empty;
        metadataStatus.Text = sample is null
            ? "Select a sample to display its metadata."
            : "Loading metadata...";
        waveformLength.Text = sample is null ? "Sample length unavailable." : "Loading sample length...";

        waveformView.SetAmplitudes(null);
        if (sample is null)
        {
            waveformStatus.Text = "Select a sample to display its waveform.";
            return;
        }

        waveformStatus.Text = "Loading waveform...";
    }

    public void SetSampleMetadata(SampleMetadata? metadata, string? errorMessage = null)
    {
        metadataPath.Text = metadata?.FullPath ?? string.Empty;
        metadataSize.Text = metadata is null ? string.Empty : $"{metadata.Length:N0} bytes";
        metadataModified.Text = metadata is null
            ? string.Empty
            : metadata.LastWriteTimeUtc.ToLocalTime().ToString("g");
        metadataStatus.Text = metadata is null
            ? errorMessage is null ? "Metadata unavailable." : $"Metadata unavailable: {errorMessage}"
            : string.Empty;
    }

    public void SetWaveform(float[]? amplitudes, TimeSpan? duration)
    {
        waveformView.SetAmplitudes(amplitudes);
        waveformStatus.Text = string.Empty;
        waveformLength.Text = duration is null
            ? "Sample length unavailable."
            : $"Sample length: {duration.Value.TotalSeconds:0.##} s";
    }

    public void SetWaveformError(string message)
    {
        waveformView.SetAmplitudes(null);
        waveformStatus.Text = $"Waveform unavailable: {message}";
        waveformLength.Text = "Sample length unavailable.";
    }

    public void SetPlaybackState(bool isPlaying, string? message = null)
    {
        playbackButton.IsChecked = isPlaying;
        // playbackStatus.Text = message ?? (isPlaying ? "Playing sample." : string.Empty);
    }

}