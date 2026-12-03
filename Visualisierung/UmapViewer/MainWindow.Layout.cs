using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using ScottPlot.Avalonia;

namespace UmapViewer;

public partial class MainWindow
{
    private readonly AvaPlot UmapPlot = new() { Name = nameof(UmapPlot) };

    private readonly ListBox SampleList = new()
    {
        Name = nameof(SampleList),
        SelectionMode = SelectionMode.Multiple,
        Width = 200,
        Height = 180
    };

    private readonly TextBlock StatusText = new()
    {
        Name = nameof(StatusText),
        Text = "UMAP wird geladen …"
    };

    private readonly Button OpenSamplesButton = new()
    {
        Name = nameof(OpenSamplesButton),
        Content = "Samples hinzufügen"
    };

    private readonly TextBlock ImportStatusText = new()
    {
        Name = nameof(ImportStatusText),
        Text = "Noch keine Samples importiert.",
        TextWrapping = TextWrapping.Wrap
    };

    private readonly ListBox ImportedSamplesList = new() { Name = nameof(ImportedSamplesList) };

    private readonly Button PlayPauseButton = new()
    {
        Name = nameof(PlayPauseButton),
        Content = "Abspielen",
        IsEnabled = false
    };

    private readonly Button StopButton = new()
    {
        Name = nameof(StopButton),
        Content = "Stopp",
        IsEnabled = false
    };

    private readonly TextBlock PlaybackStatus = new()
    {
        Name = nameof(PlaybackStatus),
        Text = "Wähle ein Sample zum Abspielen.",
        TextWrapping = TextWrapping.Wrap
    };

    private readonly SelectableTextBlock DroppedPlotDetails = new()
    {
        Name = nameof(DroppedPlotDetails),
        Text = "Ziehe einen Plotpunkt hierher.",
        TextWrapping = TextWrapping.Wrap
    };

    private void BuildLayout()
    {
        Title = "Wissenschaftlicher UMAP-Explorer";
        Width = 1100;
        Height = 750;

        var toolbar = BuildToolbar();
        var sidebar = BuildSampleSidebar();
        Grid.SetColumnSpan(toolbar, 2);
        Grid.SetRow(UmapPlot, 1);
        Grid.SetRow(sidebar, 1);
        Grid.SetColumn(sidebar, 1);

        Content = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            ColumnDefinitions = new ColumnDefinitions("*,280"),
            ColumnSpacing = 12,
            Margin = new Thickness(12),
            RowSpacing = 10,
            Children = { toolbar, UmapPlot, sidebar }
        };
    }

    private StackPanel BuildToolbar()
    {
        var resetZoom = new Button { Content = "Zoom zurücksetzen" };
        resetZoom.Click += ResetZoom_Click;

        var recalculate = new Button { Content = "UMAP neu berechnen" };
        recalculate.Click += Recalculate_Click;

        var features = new Expander
        {
            Header = "Eigenschaften auswählen",
            Content = new StackPanel
            {
                Spacing = 10,
                Margin = new Thickness(10),
                Children = { SampleList, recalculate }
            }
        };

        var openFolder = new Button { Content = "Ordner hinzufügen" };
        openFolder.Click += OpenFolder_Click;

        var plotActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Children = { resetZoom, features }
        };

        return new StackPanel
        {
            Spacing = 8,
            Children = { plotActions, StatusText, openFolder }
        };
    }

    private Grid BuildSampleSidebar()
    {
        OpenSamplesButton.Click += OpenSamples_Click;
        ImportedSamplesList.SelectionChanged += OnSampleSelected;
        AutomationProperties.SetName(ImportedSamplesList, "Importierte Samples");
        ImportedSamplesList.ItemTemplate = new FuncDataTemplate<ImportedSample>(
            (sample, _) =>
            {
                var row = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = sample.Name, TextTrimming = TextTrimming.CharacterEllipsis },
                        new TextBlock
                        {
                            Text = sample.LocalPath,
                            FontSize = 11,
                            Opacity = 0.75,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        }
                    }
                };
                ToolTip.SetTip(row, sample.LocalPath);
                return row;
            });

        PlayPauseButton.Click += PlayPause_Click;
        StopButton.Click += Stop_Click;
        var playbackActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { PlayPauseButton, StopButton }
        };
        var playback = new StackPanel
        {
            Spacing = 6,
            Children = { playbackActions, PlaybackStatus }
        };

        var dropArea = new Border
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8),
            Child = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = DroppedPlotDetails
            }
        };
        dropArea.Bind(Border.BorderBrushProperty,
            dropArea.GetResourceObservable("SystemControlForegroundBaseMediumLowBrush"));
        DragDrop.SetAllowDrop(dropArea, true);
        DragDrop.AddDragOverHandler(dropArea, OnPlotDetailsDragOver);
        DragDrop.AddDropHandler(dropArea, OnPlotDetailsDrop);

        Grid.SetRow(ImportStatusText, 1);
        Grid.SetRow(ImportedSamplesList, 2);
        Grid.SetRow(playback, 3);
        Grid.SetRow(dropArea, 4);

        return new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,2*,Auto,*"),
            RowSpacing = 8,
            Children = { OpenSamplesButton, ImportStatusText, ImportedSamplesList, playback, dropArea }
        };
    }
}
