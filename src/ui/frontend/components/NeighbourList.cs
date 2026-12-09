using _3SK.DATA_CONTROL;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace _3SK.UI;

internal sealed class NeighbourList : StackPanel
{
    private readonly TextBlock anchorLabel = new()
    {
        Foreground = ThemeResources.SecondaryText,
        FontSize = 12,
        TextTrimming = TextTrimming.CharacterEllipsis
    };
    private readonly TextBlock emptyLabel = new()
    {
        Text = "No neighbours to display.",
        Foreground = ThemeResources.SecondaryText,
        IsVisible = false
    };
    private readonly TextBlock dragError = new()
    {
        Foreground = ThemeResources.Danger,
        TextWrapping = TextWrapping.Wrap,
        IsVisible = false
    };
    private readonly StackPanel rows = new() { Spacing = 4 };
    private readonly ScrollViewer scroll;
    private readonly List<(FileIdentifier Sample, ToggleButton Button, TextBlock Glyph)> playbackButtons = [];
    private FileIdentifier? anchor;
    private FileIdentifier? playingSample;

    public event Action<FileIdentifier, bool>? PlaybackRequested;

    public NeighbourList()
    {
        IsVisible = false;
        Spacing = 5;
        scroll = new ScrollViewer
        {
            MaxHeight = 176,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = rows
        };
        Children.Add(ThemeResources.SectionTitle("Nearest neighbours"));
        Children.Add(anchorLabel);
        Children.Add(scroll);
        Children.Add(emptyLabel);
        Children.Add(dragError);
    }

    public void SetNeighbours(FileIdentifier? sample, IReadOnlyList<FileIdentifier> neighbours)
    {
        if (Equals(anchor, sample) && neighbours.SequenceEqual(playbackButtons.Select(entry => entry.Sample)))
        {
            return;
        }

        anchor = sample;
        IsVisible = sample is not null;
        anchorLabel.Text = sample is null ? string.Empty : $"Of {sample.FileName}";
        ToolTip.SetTip(anchorLabel, sample?.FullPath);
        dragError.IsVisible = false;
        scroll.IsVisible = neighbours.Count > 0;
        emptyLabel.IsVisible = neighbours.Count == 0;
        rows.Children.Clear();
        playbackButtons.Clear();

        foreach (var neighbour in neighbours)
        {
            rows.Children.Add(CreateRow(neighbour));
        }

        scroll.Offset = default;
        SetPlayingSample(playingSample);
    }

    public void SetPlayingSample(FileIdentifier? sample)
    {
        playingSample = sample;
        foreach (var (neighbour, button, glyph) in playbackButtons)
        {
            var isPlaying = neighbour.Equals(sample);
            button.IsChecked = isPlaying;
            glyph.Text = isPlaying ? "Ⅱ" : "▶";
            AutomationProperties.SetName(button, $"{(isPlaying ? "Stop" : "Play")} {neighbour.FileName}");
        }
    }

    private Grid CreateRow(FileIdentifier sample)
    {
        var playbackGlyph = new TextBlock { FontFamily = new FontFamily("Segoe UI Symbol") };
        var playbackButton = new ToggleButton
        {
            Content = playbackGlyph,
            Width = 36,
            Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center
        };
        playbackButton.Click += (_, _) => PlaybackRequested?.Invoke(sample, playbackButton.IsChecked == true);
        playbackButtons.Add((sample, playbackButton, playbackGlyph));

        var dragGlyph = new TextBlock { Text = "⧉", Foreground = ThemeResources.SecondaryText };
        Grid.SetColumn(dragGlyph, 1);
        var dragSource = new Border
        {
            Background = ThemeResources.Raised,
            [ThemedCorners.RadiusProperty] = 6d,
            Padding = new Thickness(7, 5),
            Cursor = new Cursor(StandardCursorType.DragMove),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*, Auto"),
                ColumnSpacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = sample.FileName, TextTrimming = TextTrimming.CharacterEllipsis },
                    dragGlyph
                }
            }
        };
        ToolTip.SetTip(dragSource, $"Drag to another app\n{sample.FullPath}");
        dragSource.PointerPressed += async (_, args) => await StartDragAsync(dragSource, sample, args);

        Grid.SetColumn(dragSource, 1);
        return new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto, *"),
            ColumnSpacing = 4,
            Children = { playbackButton, dragSource }
        };
    }

    private async Task StartDragAsync(Border source, FileIdentifier sample, PointerPressedEventArgs args)
    {
        if (args.GetCurrentPoint(source).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed)
        {
            return;
        }

        args.Handled = true;
        dragError.IsVisible = false;
        try
        {
            var topLevel = TopLevel.GetTopLevel(source);
            var file = topLevel is null ? null : await topLevel.StorageProvider.TryGetFileFromPathAsync(sample.FullPath);
            if (topLevel != TopLevel.GetTopLevel(source))
            {
                return;
            }

            if (file is null)
            {
                ShowDragError("The sample file could not be opened.");
                return;
            }

            await SampleFileDrag.StartAsync(args, file);
        }
        catch (Exception exception) when (SampleFileDrag.IsFileDragError(exception))
        {
            if (TopLevel.GetTopLevel(source) is not null)
            {
                ShowDragError($"Could not drag sample: {exception.Message}");
            }
        }
    }

    private void ShowDragError(string message)
    {
        dragError.Text = message;
        dragError.IsVisible = true;
    }
}
