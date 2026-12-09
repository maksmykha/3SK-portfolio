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
    private readonly NeighbourList neighbourList = new();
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
    public event Action<FileIdentifier, bool>? NeighbourPlaybackRequested;
    // Legt das ausgewählte Sample in die Gruppe oder nimmt es wieder heraus, falls es schon drin ist
    public event Action<string>? FavoriteSampleRequested;
    private Dictionary<string, List<string>> favoriteGroups = new(StringComparer.Ordinal);
    private FileIdentifier? favoriteCandidate;

    public RightSidebar()
    {
        selectionLabel = new TextBlock
        {
            Text = "Select a point in the visualization.",
            FontFamily = ThemeResources.DisplayFont,
            FontSize = 15,
            FontWeight = Avalonia.Media.FontWeight.SemiBold,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        var dragGlyph = new TextBlock
        {
            Text = "⧉",
            FontSize = 18,
            Foreground = ThemeResources.SecondaryText,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        sampleDragSource = new Border
        {
            Padding = new Thickness(12, 10),
            Background = ThemeResources.Raised,
            BorderThickness = new Thickness(1),
            BorderBrush = ThemeResources.ControlBorder,
            [ThemedCorners.RadiusProperty] = 8d,
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.DragMove),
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
            // Segoe UI Symbol zeichnet ▶ einfarbig, sonst nimmt Windows das bunte Emoji
            FontFamily = new Avalonia.Media.FontFamily("Segoe UI Symbol"),
            FontSize = 22,
            Foreground = ThemeResources.Beacon,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        playbackButton = new ToggleButton
        {
            Content = playbackGlyph,
            Width = 56,
            Height = 56,
            [ThemedCorners.RadiusProperty] = 28d,
            BorderThickness = new Thickness(1.5),
            BorderBrush = ThemeResources.Beacon,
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
                // Beim Abspielen ist der Button bernsteinfarben gefüllt, das Symbol muss dann dunkel sein
                playbackGlyph.Foreground = playbackButton.IsChecked == true ? ThemeResources.Deep : ThemeResources.Beacon;
            }
        };
        ToolTip.SetTip(playbackButton, "Start or stop playback");
        playbackStatus = new TextBlock
        {
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };
        neighbourList.PlaybackRequested += (sample, shouldPlay) => NeighbourPlaybackRequested?.Invoke(sample, shouldPlay);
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
            FontSize = 12,
            Foreground = ThemeResources.SecondaryText,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        metadataPath = new TextBox
        {
            Classes = { ThemeResources.PlainClass },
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
            Foreground = ThemeResources.SecondaryText,
            Text = "Select a sample to display its metadata.",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };
        var metadataPanel = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                FieldLabel("Path"),
                metadataPath,
                FieldLabel("File size"),
                metadataSize,
                FieldLabel("Last modified"),
                metadataModified,
                metadataStatus
            }
        };
        favoriteGroupSelector = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            PlaceholderText = "Select a favorite group",
            IsEnabled = false
        };
        addFavoriteButton = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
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
        favoriteGroupSelector.SelectionChanged += (_, _) => UpdateFavoriteButton();

        Child = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new Thickness(16),
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = "Selected sample", FontFamily = ThemeResources.DisplayFont, FontSize = 18, FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    selectionPanel,
                    new Border
                    {
                        MinHeight = 150,
                        Background = ThemeResources.Deep,
                        BorderThickness = new Thickness(1),
                        BorderBrush = ThemeResources.Border,
                        [ThemedCorners.RadiusProperty] = 8d,
                        ClipToBounds = true,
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
                    neighbourList,
                    ThemeResources.SectionTitle("File details"),
                    metadataPanel,
                    ThemeResources.SectionTitle("Favorite group"),
                    favoriteGroupSelector,
                    addFavoriteButton,
                    favoriteStatus
                }
            }
        };
    }

    private static TextBlock FieldLabel(string text) => new()
    {
        Text = text,
        FontSize = 12,
        Foreground = ThemeResources.SecondaryText,
        Margin = new Thickness(0, 4, 0, 0)
    };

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
        favoriteCandidate = sample;
        UpdateFavoriteButton();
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
            await SampleFileDrag.StartAsync(args, selectedSampleFile);
        }
        catch (Exception exception) when (SampleFileDrag.IsFileDragError(exception))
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
        catch (Exception exception) when (SampleFileDrag.IsFileDragError(exception))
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

    public void SetNeighbours(FileIdentifier? anchor, IReadOnlyList<FileIdentifier> neighbours) =>
        neighbourList.SetNeighbours(anchor, neighbours);

    public void SetPlaybackState(bool isPlaying, string? message = null, FileIdentifier? playingSample = null)
    {
        playbackButton.IsChecked = isPlaying;
        playbackStatus.Text = message ?? string.Empty;
        neighbourList.SetPlayingSample(isPlaying ? playingSample : null);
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
        favoriteGroups = groups;
        UpdateFavoriteButton();
    }

    // Ist das Sample schon in der gewählten Gruppe, wird aus "Add" ein "Remove"
    private void UpdateFavoriteButton()
    {
        var groupName = favoriteGroupSelector.SelectedItem as string;
        addFavoriteButton.IsEnabled = favoriteCandidate is not null && groupName is not null;
        var isFavorite = favoriteCandidate is not null && groupName is not null
            && favoriteGroups.TryGetValue(groupName, out var samples)
            && samples.Contains(favoriteCandidate.FullPath, StringComparer.OrdinalIgnoreCase);
        addFavoriteButton.Content = isFavorite ? "Remove from favorite group" : "Add to favorite group";
    }

    public void SetFavoriteStatus(string message) => favoriteStatus.Text = message;

    // Wie ein Klick auf den Favoriten-Knopf; ohne gewählte Gruppe oder Sample passiert nichts
    public bool ToggleSelectedFavorite()
    {
        if (!addFavoriteButton.IsEnabled || favoriteGroupSelector.SelectedItem is not string groupName)
        {
            return false;
        }

        FavoriteSampleRequested?.Invoke(groupName);
        return true;
    }

}
