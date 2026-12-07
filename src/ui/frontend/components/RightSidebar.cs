using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Avalonia;
using _3SK.DATA_CONTROL;

namespace _3SK.UI;
public class RightSidebar : Sidebar
{
    private readonly TextBlock selectionLabel;
    private readonly TextBlock playbackStatus;
    private readonly ToggleButton playbackButton;
    private readonly Border sampleDragSource;
    private readonly TextBlock dragStatus;
    private readonly WaveformView waveformView;
    private readonly TextBlock waveformStatus;
    private readonly TextBlock waveformLength;
    private readonly TextBox metadataPath;
    private readonly TextBlock metadataSize;
    private readonly TextBlock metadataModified;
    private readonly TextBlock metadataStatus;
    private readonly ComboBox favoriteGroupSelector;
    private readonly Button addFavoriteButton;
    private readonly TextBlock favoriteStatus;
    private IStorageFile? selectedSampleFile;
    private long sampleFileGeneration;

    public event Action<bool>? PlaybackRequested;
    public event Action<string>? FavoriteSampleRequested;

    public RightSidebar()
    {
        selectionLabel = new TextBlock
        {
            Text = "Select a point in the visualization.",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        var dragGlyph = new TextBlock
        {
            Text = "⧉",
            FontSize = 20,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        sampleDragSource = new Border
        {
            Padding = new Thickness(8, 6),
            BorderThickness = new Thickness(1),
            BorderBrush = ThemeResources.GetBrush("SystemControlForegroundBaseMediumBrush"),
            CornerRadius = new CornerRadius(4),
            IsEnabled = false,
            Child = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(new GridLength(1, GridUnitType.Star)),
                    new ColumnDefinition(GridLength.Auto)
                },
                Children =
                {
                    selectionLabel,
                    dragGlyph
                }
            }
        };
        Grid.SetColumn(dragGlyph, 1);
        ToolTip.SetTip(sampleDragSource, "Drag the sample to another app");
        sampleDragSource.PointerPressed += StartSampleDrag;
        dragStatus = new TextBlock
        {
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            IsVisible = false
        };
        var selectionPanel = new StackPanel
        {
            Spacing = 4,
            Children = { sampleDragSource, dragStatus }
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
        favoriteGroupSelector = new ComboBox
        {
            PlaceholderText = "Select a favorite group",
            IsEnabled = false
        };
        addFavoriteButton = new Button
        {
            Content = "Add to favorite group",
            IsEnabled = false
        };
        addFavoriteButton.Click += (_, _) =>
        {
            if (favoriteGroupSelector.SelectedItem is string groupName)
            {
                FavoriteSampleRequested?.Invoke(groupName);
            }
        };
        favoriteStatus = new TextBlock
        {
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };
        favoriteGroupSelector.SelectionChanged += (_, _) =>
            addFavoriteButton.IsEnabled = sampleDragSource.IsEnabled
                && favoriteGroupSelector.SelectedItem is string;

        Child = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new Thickness(12),
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = "Selected sample", FontSize = 18, FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    selectionPanel,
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
                    new TextBlock { Text = "Favorite group", FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    favoriteGroupSelector,
                    addFavoriteButton,
                    favoriteStatus
                }
            }
        };
    }

    public void SetSelectedSample(FileIdentifier? sample)
    {
        selectedSampleFile = null;
        var generation = ++sampleFileGeneration;
        selectionLabel.Text = sample is null
            ? "Select a point in the visualization."
            : sample.FileName;
        sampleDragSource.IsEnabled = sample is not null;
        dragStatus.Text = string.Empty;
        dragStatus.IsVisible = false;
        playbackButton.IsEnabled = sample is not null;
        playbackButton.IsChecked = false;
        addFavoriteButton.IsEnabled = sample is not null
            && favoriteGroupSelector.SelectedItem is string;
        favoriteStatus.Text = string.Empty;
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
        dragStatus.Text = "Preparing sample for drag...";
        dragStatus.IsVisible = true;
        _ = ResolveSampleFileAsync(sample.FullPath, generation);
    }

    private async void StartSampleDrag(object? sender, PointerPressedEventArgs args)
    {
        if (!args.GetCurrentPoint(sampleDragSource).Properties.IsLeftButtonPressed
            || !sampleDragSource.IsEnabled)
        {
            return;
        }

        try
        {
            if (selectedSampleFile is null)
            {
                ShowDragError("The sample file is still being prepared or is unavailable.");
                return;
            }

            dragStatus.Text = string.Empty;
            dragStatus.IsVisible = false;
            var transfer = new DataTransfer();
            transfer.Add(DataTransferItem.CreateFile(selectedSampleFile));
            await DragDrop.DoDragDropAsync(args, transfer, DragDropEffects.Copy);
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException
            or InvalidOperationException)
        {
            ShowDragError($"Could not drag sample: {exception.Message}");
        }
    }

    private async Task ResolveSampleFileAsync(string path, long generation)
    {
        try
        {
            var storageProvider = TopLevel.GetTopLevel(sampleDragSource)?.StorageProvider;
            if (storageProvider is null)
            {
                if (generation == sampleFileGeneration)
                {
                    ShowDragError("File drag-and-drop is unavailable.");
                }

                return;
            }

            var file = await storageProvider.TryGetFileFromPathAsync(path);
            if (generation != sampleFileGeneration)
            {
                return;
            }

            selectedSampleFile = file;
            if (file is null)
            {
                ShowDragError("The selected sample file could not be opened.");
                return;
            }

            dragStatus.Text = string.Empty;
            dragStatus.IsVisible = false;
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException
            or InvalidOperationException)
        {
            if (generation == sampleFileGeneration)
            {
                ShowDragError($"Could not prepare sample for drag: {exception.Message}");
            }
        }
    }

    private void ShowDragError(string message)
    {
        dragStatus.Text = message;
        dragStatus.IsVisible = true;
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

    public void SetFavoriteGroups(Dictionary<string, List<string>> groups)
    {
        var selectedGroup = favoriteGroupSelector.SelectedItem as string;
        var groupNames = groups.Keys.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList();
        favoriteGroupSelector.ItemsSource = groupNames;
        favoriteGroupSelector.SelectedItem = selectedGroup is not null && groupNames.Contains(selectedGroup)
            ? selectedGroup
            : groupNames.FirstOrDefault();
        favoriteGroupSelector.IsEnabled = groupNames.Count > 0;
        addFavoriteButton.IsEnabled = sampleDragSource.IsEnabled
            && favoriteGroupSelector.SelectedItem is string;
    }

    public void SetFavoriteStatus(string message) => favoriteStatus.Text = message;

}