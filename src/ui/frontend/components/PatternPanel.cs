using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace _3SK.UI;

// Ausklappbares Pattern unter der Map: Samples auf bis zu 4 Spuren ziehen, Achtel in 4 Takten anklicken und im Kontext anhören.
// Meldet Änderungen nur als Ereignisse, abgespielt wird im Backend (PatternPlayer).
public class PatternPanel : Border
{
    private PatternState pattern = new();
    private bool settingPattern;

    private readonly Button expandButton;
    private readonly ToggleButton playButton;
    private readonly NumericUpDown bpmInput;
    private readonly TextBlock status;
    private readonly CheckBox fadeOutBox;
    private readonly ToggleButton metronomeButton;
    private readonly Control body;
    private readonly TextBlock[] sampleNames = new TextBlock[PatternState.RowCount];
    private readonly Button[] removeButtons = new Button[PatternState.RowCount];
    private readonly ToggleButton[,] stepButtons = new ToggleButton[PatternState.RowCount, PatternState.StepCount];
    private readonly TextBlock[] stepNumbers = new TextBlock[PatternState.StepCount];

    // Breite eines Achtel-Knopfs; 32 Stück passen so neben die Spurnamen
    public const double StepButtonWidth = 22;

    public event Action<PatternState>? PatternChanged;
    public event Action<bool>? PlayRequested;
    // Pfad der neuen WAV-Datei und ob sie mit Fade-out enden soll
    public event Action<string, bool>? ExportRequested;

    public PatternState Pattern => pattern.Normalized();

    public PatternPanel()
    {
        Background = ThemeResources.Surface;
        BorderBrush = ThemeResources.Border;
        BorderThickness = new Thickness(1);
        Padding = new Thickness(12, 8);
        Margin = new Thickness(0, 10, 0, 0);
        // Nichts über den Panelrand hinaus zeichnen, auch wenn das Panel sehr schmal gezogen wird
        ClipToBounds = true;
        this[ThemedCorners.RadiusProperty] = 10d;

        expandButton = new Button { Classes = { "Flat" }, Padding = new Thickness(8, 4) };
        AutomationProperties.SetName(expandButton, "Show pattern");
        expandButton.Click += (_, _) => ToggleExpanded();

        playButton = new ToggleButton
        {
            Content = TransportIcon(isPlaying: false),
            Width = 40,
            Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            IsEnabled = PatternPlayer.IsSupported
        };
        AutomationProperties.SetName(playButton, "Play pattern");
        ToolTip.SetTip(playButton, PatternPlayer.IsSupported
            ? "Play the pattern in a loop"
            : "Pattern playback is currently available on Windows only.");
        playButton.Click += (_, _) => PlayRequested?.Invoke(playButton.IsChecked == true);

        bpmInput = new NumericUpDown
        {
            Minimum = PatternState.MinBpm,
            Maximum = PatternState.MaxBpm,
            Increment = 1,
            FormatString = "0",
            ClipValueToMinMax = true,
            Width = 96,
            Value = PatternState.DefaultBpm
        };
        AutomationProperties.SetName(bpmInput, "Tempo in BPM");
        bpmInput.ValueChanged += (_, _) =>
        {
            if (!settingPattern && bpmInput.Value is { } bpm)
            {
                pattern.Bpm = (int)bpm;
                NotifyChanged();
            }
        };

        metronomeButton = new ToggleButton { Content = "Metronome" };
        AutomationProperties.SetName(metronomeButton, "Metronome");
        ToolTip.SetTip(metronomeButton, "Click on every beat while the pattern plays (M). Not included in the export.");
        metronomeButton.IsCheckedChanged += (_, _) =>
        {
            if (!settingPattern)
            {
                pattern.Metronome = metronomeButton.IsChecked == true;
                NotifyChanged();
            }
        };

        var clearButton = new Button { Content = "Clear" };
        ToolTip.SetTip(clearButton, "Remove all samples and steps");
        clearButton.Click += (_, _) =>
        {
            SetPattern(new PatternState
            {
                Bpm = pattern.Bpm,
                IsExpanded = pattern.IsExpanded,
                ExportFadeOut = pattern.ExportFadeOut,
                Metronome = pattern.Metronome
            });
            NotifyChanged();
        };

        var exportButton = new Button { Content = "Export ..." };
        ToolTip.SetTip(exportButton, "Save the bars up to the last used one as a WAV file");
        exportButton.Click += async (_, _) => await ChooseExportFileAsync();
        fadeOutBox = new CheckBox { Content = "Fade out", VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(fadeOutBox, "Checked: the last beats ring out and fade. "
                                   + "Unchecked: cut exactly after the last used bar, ready to loop.");
        fadeOutBox.IsCheckedChanged += (_, _) =>
        {
            if (!settingPattern)
            {
                pattern.ExportFadeOut = fadeOutBox.IsChecked == true;
                NotifyChanged();
            }
        };

        status = new TextBlock
        {
            FontSize = 12,
            Foreground = ThemeResources.SecondaryText,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };

        // WrapPanel statt fester Spalten: bei schmalem Panel rutschen die Bedienelemente in die nächste Zeile,
        // statt über den Rand in die Nachbarbereiche zu laufen
        var header = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            ItemSpacing = 8,
            LineSpacing = 8,
            Children =
            {
                expandButton,
                playButton,
                new TextBlock { Text = "BPM", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) },
                ThemeResources.Framed(bpmInput),
                metronomeButton,
                clearButton,
                exportButton,
                fadeOutBox,
                status
            }
        };

        body = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Margin = new Thickness(0, 8, 0, 0),
            Content = CreateGrid()
        };

        Child = new StackPanel { Children = { header, body } };
        UpdateExpanded();
        SetPattern(pattern);
    }

    private Grid CreateGrid()
    {
        // Spalte 0: Sample, dann 32 Achtel. Zeile 0: Takte, Zeile 1: Zählzeiten "1 & 2 & ...", danach die Spuren
        const int firstTrackRow = 2;
        var grid = new Grid { RowSpacing = 6 };
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(210)));
        for (var step = 0; step < PatternState.StepCount; step++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        }

        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (var bar = 0; bar < PatternState.BarCount; bar++)
        {
            var barLabel = new TextBlock
            {
                Text = $"Bar {bar + 1}",
                FontSize = 11,
                FontWeight = FontWeight.SemiBold,
                Foreground = ThemeResources.SecondaryText,
                Margin = StepMargin(bar * PatternState.StepsPerBar)
            };
            Grid.SetColumn(barLabel, bar * PatternState.StepsPerBar + 1);
            Grid.SetColumnSpan(barLabel, PatternState.StepsPerBar);
            grid.Children.Add(barLabel);
        }

        for (var step = 0; step < PatternState.StepCount; step++)
        {
            // Viertel mit Zahl, Achtel dazwischen mit "&"; das gerade gespielte wird hervorgehoben
            var isBeat = step % PatternState.StepsPerBeat == 0;
            stepNumbers[step] = new TextBlock
            {
                Text = isBeat ? $"{step % PatternState.StepsPerBar / PatternState.StepsPerBeat + 1}" : "&",
                FontSize = isBeat ? 11 : 9,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = StepMargin(step)
            };
            Grid.SetRow(stepNumbers[step], 1);
            Grid.SetColumn(stepNumbers[step], step + 1);
            grid.Children.Add(stepNumbers[step]);
        }

        for (var row = 0; row < PatternState.RowCount; row++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var slot = CreateSampleSlot(row);
            Grid.SetRow(slot, row + firstTrackRow);
            grid.Children.Add(slot);
            for (var step = 0; step < PatternState.StepCount; step++)
            {
                var button = CreateStepButton(row, step);
                Grid.SetRow(button, row + firstTrackRow);
                Grid.SetColumn(button, step + 1);
                grid.Children.Add(button);
            }
        }

        SetPlayhead(-1);
        return grid;
    }

    // Abstand vor einem Schritt: groß zwischen Takten, mittel zwischen Vierteln, klein vor dem Achtel dazwischen
    private static Thickness StepMargin(int step) => new(
        step == 0 ? 0
        : step % PatternState.StepsPerBar == 0 ? 14
        : step % PatternState.StepsPerBeat == 0 ? 5
        : 2, 0, 0, 0);

    private Control CreateSampleSlot(int row)
    {
        var name = new TextBlock
        {
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        sampleNames[row] = name;
        var remove = new Button { Content = "✕", Classes = { "Flat" }, Padding = new Thickness(6, 0), IsVisible = false };
        ToolTip.SetTip(remove, "Remove this sample");
        AutomationProperties.SetName(remove, $"Remove sample from track {row + 1}");
        remove.Click += (_, _) => SetSample(row, null);
        removeButtons[row] = remove;
        var content = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, Auto"),
            Children = { name, remove }
        };
        Grid.SetColumn(remove, 1);
        var slot = new Border
        {
            Height = 32,
            Padding = new Thickness(10, 0, 2, 0),
            Margin = new Thickness(0, 0, 8, 0),
            Background = ThemeResources.Deep,
            BorderBrush = ThemeResources.ControlBorder,
            BorderThickness = new Thickness(1),
            [ThemedCorners.RadiusProperty] = 6d,
            Child = content
        };
        AutomationProperties.SetName(slot, $"Track {row + 1}");
        DragDrop.SetAllowDrop(slot, true);
        slot.AddHandler(DragDrop.DragOverEvent, (_, args) =>
        {
            args.DragEffects = WavePath(args.DataTransfer) is null ? DragDropEffects.None : DragDropEffects.Copy;
            slot.BorderBrush = args.DragEffects == DragDropEffects.None ? ThemeResources.ControlBorder : ThemeResources.Accent;
        });
        slot.AddHandler(DragDrop.DragLeaveEvent, (_, _) => slot.BorderBrush = ThemeResources.ControlBorder);
        slot.AddHandler(DragDrop.DropEvent, (_, args) =>
        {
            slot.BorderBrush = ThemeResources.ControlBorder;
            if (WavePath(args.DataTransfer) is { } path)
            {
                SetSample(row, path);
                args.DragEffects = DragDropEffects.Copy;
            }
        });
        return slot;
    }

    // Erste WAV-Datei aus dem Drag, z. B. von der Map, aus der Nachbarliste oder aus dem Datei-Explorer
    private static string? WavePath(IDataTransfer data) =>
        data.TryGetFiles()?
            .OfType<IStorageFile>()
            .Select(file => file.Path is { IsFile: true } uri ? uri.LocalPath : null)
            .FirstOrDefault(path => path is not null
                                    && string.Equals(Path.GetExtension(path), ".wav", StringComparison.OrdinalIgnoreCase));

    private ToggleButton CreateStepButton(int row, int step)
    {
        var button = new ToggleButton
        {
            Width = StepButtonWidth,
            Height = 28,
            Padding = new Thickness(0),
            Margin = StepMargin(step),
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(button, $"Track {row + 1}, bar {step / PatternState.StepsPerBar + 1}, "
            + $"eighth {step % PatternState.StepsPerBar + 1}");
        ToolTip.SetTip(button, "Click to add or remove, right-click to remove");
        // Rechtsklick nimmt den Sound auf diesem Schlag weg (ein Linksklick schaltet um)
        button.AddHandler(PointerPressedEvent, (_, args) =>
        {
            if (args.GetCurrentPoint(button).Properties.PointerUpdateKind == PointerUpdateKind.RightButtonPressed)
            {
                button.IsChecked = false;
                args.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
        button.IsCheckedChanged += (_, _) =>
        {
            if (!settingPattern)
            {
                pattern.Steps[row][step] = button.IsChecked == true;
                NotifyChanged();
            }
        };
        stepButtons[row, step] = button;
        return button;
    }

    // Die Schläge setzt der Nutzer selbst, ein neues Sample füllt keine Schläge automatisch aus
    public void SetSample(int row, string? path)
    {
        pattern.Samples[row] = path;
        SetPattern(pattern);
        NotifyChanged();
    }

    public void SetPattern(PatternState newPattern)
    {
        pattern = newPattern.Normalized();
        settingPattern = true;
        try
        {
            bpmInput.Value = pattern.Bpm;
            fadeOutBox.IsChecked = pattern.ExportFadeOut;
            metronomeButton.IsChecked = pattern.Metronome;
            for (var row = 0; row < PatternState.RowCount; row++)
            {
                var path = pattern.Samples[row];
                sampleNames[row].Text = path is null ? "Drop a sample here" : Path.GetFileNameWithoutExtension(path);
                sampleNames[row].Foreground = path is null ? ThemeResources.SecondaryText : ThemeResources.PrimaryText;
                ToolTip.SetTip(sampleNames[row], path);
                removeButtons[row].IsVisible = path is not null;
                for (var step = 0; step < PatternState.StepCount; step++)
                {
                    stepButtons[row, step].IsChecked = pattern.Steps[row][step];
                }
            }
        }
        finally
        {
            settingPattern = false;
        }

        UpdateExpanded();
    }

    private async Task ChooseExportFileAsync()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return;
        }

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export pattern",
            SuggestedFileName = $"3SK pattern {pattern.Bpm} BPM{(pattern.ExportFadeOut ? " fade" : string.Empty)}.wav",
            DefaultExtension = "wav",
            ShowOverwritePrompt = true,
            FileTypeChoices = [new FilePickerFileType("WAV audio") { Patterns = ["*.wav"] }]
        });
        if (file?.Path is { IsFile: true } uri)
        {
            ExportRequested?.Invoke(uri.LocalPath, pattern.ExportFadeOut);
        }
    }

    public void ToggleMetronome() => metronomeButton.IsChecked = metronomeButton.IsChecked != true;

    public void ToggleExpanded()
    {
        pattern.IsExpanded = !pattern.IsExpanded;
        UpdateExpanded();
        NotifyChanged();
    }

    // Gezeichnete statt Schrift-Symbole: "▶" und "■" sitzen je nach Schrift wegen der Grundlinie
    // nicht mittig im Knopf. Das Dreieck rückt optisch einen Pixel nach rechts, damit es mittig wirkt.
    private static PathIcon TransportIcon(bool isPlaying) => new()
    {
        Data = Geometry.Parse(isPlaying ? "M0,0 H10 V10 H0 Z" : "M0,0 L10,6 L0,12 Z"),
        Width = 10,
        Height = isPlaying ? 10 : 12,
        Margin = new Thickness(isPlaying ? 0 : 2, 0, 0, 0),
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };

    public void SetPlaying(bool isPlaying)
    {
        playButton.IsChecked = isPlaying;
        playButton.Content = TransportIcon(isPlaying);
        AutomationProperties.SetName(playButton, isPlaying ? "Stop pattern" : "Play pattern");
        if (!isPlaying)
        {
            SetPlayhead(-1);
        }
    }

    public void SetPlayhead(int step)
    {
        for (var index = 0; index < PatternState.StepCount; index++)
        {
            var active = index == step;
            stepNumbers[index].Foreground = active ? ThemeResources.Beacon : ThemeResources.SecondaryText;
            stepNumbers[index].FontWeight = active ? FontWeight.Bold : FontWeight.Normal;
        }
    }

    // message: z. B. welche Samples nicht geladen werden konnten; null blendet den Hinweis aus
    public void SetStatus(string? message) => status.Text = message ?? string.Empty;

    private void UpdateExpanded()
    {
        body.IsVisible = pattern.IsExpanded;
        expandButton.Content = pattern.IsExpanded ? "▾ Pattern" : "▸ Pattern";
        AutomationProperties.SetName(expandButton, pattern.IsExpanded ? "Hide pattern" : "Show pattern");
    }

    private void NotifyChanged() => PatternChanged?.Invoke(pattern.Normalized());
}
