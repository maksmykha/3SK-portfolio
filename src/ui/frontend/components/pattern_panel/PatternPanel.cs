using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;

namespace _3SK.UI;

// Ausklappbares Pattern unter der Map: Samples auf bis zu 4 Spuren ziehen, Achtel in 4 Takten anklicken und im Kontext anhören.
// Wie im Channel Rack von FL Studio: Lautstärke und Panning je Spur als Drehknopf, Velocity je Schlag in einer
// aufklappbaren Leiste unter der Spur. Schläge und Velocity lassen sich mit gedrückter Maus über mehrere Achtel malen.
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
    private readonly Knob[] volumeKnobs = new Knob[PatternState.RowCount];
    private readonly Knob[] panKnobs = new Knob[PatternState.RowCount];
    private readonly ToggleButton[] velocityToggles = new ToggleButton[PatternState.RowCount];
    private readonly ToggleButton[,] stepButtons = new ToggleButton[PatternState.RowCount, PatternState.StepCount];
    private readonly TextBlock[] stepNumbers = new TextBlock[PatternState.StepCount];
    // Velocity-Leiste je Spur: ein Feld je Achtel, darin ein Balken so hoch wie die Velocity
    private readonly Control[] velocityLanes = new Control[PatternState.RowCount];
    private readonly Border[,] velocityCells = new Border[PatternState.RowCount, PatternState.StepCount];
    private readonly Border[,] velocityBars = new Border[PatternState.RowCount, PatternState.StepCount];
    private Grid grid = null!;

    // Malen mit gedrückter Maus: Spur, in der gemalt wird (-1 = gerade nicht), und der Wert, der gesetzt wird.
    // Gemalt wird nur in der Spur, in der man angefangen hat, damit ein leicht schiefer Zug nichts daneben setzt.
    private int paintRow = -1;
    private bool paintValue;
    private int velocityPaintRow = -1;
    private bool velocityPaintReset;

    // Breite eines Achtel-Knopfs; 32 Stück passen so neben die Spurnamen
    public const double StepButtonWidth = 22;
    // Höhe der Velocity-Leiste, ein voller Balken ist so hoch
    public const double VelocityLaneHeight = 40;

    public event Action<PatternState>? PatternChanged;
    // Doppelklick auf ein Sample: Pfad, damit es auf der Map gezeigt wird
    public event Action<string>? SampleLocateRequested;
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
            : "Pattern playback is currently supported on Windows, macOS and Linux.");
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
        // Spalte 0: Sample, dann 32 Achtel. Zeile 0: Takte, Zeile 1: Zählzeiten "1 & 2 & ...",
        // danach je Spur eine Zeile mit den Schlägen und eine (meist eingeklappte) mit der Velocity
        const int firstTrackRow = 2;
        grid = new Grid { RowSpacing = 6, Background = Brushes.Transparent };
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(300)));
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
            var trackRow = firstTrackRow + row * 2;
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var slot = CreateSampleSlot(row);
            Grid.SetRow(slot, trackRow);
            grid.Children.Add(slot);
            for (var step = 0; step < PatternState.StepCount; step++)
            {
                var button = CreateStepButton(row, step);
                Grid.SetRow(button, trackRow);
                Grid.SetColumn(button, step + 1);
                grid.Children.Add(button);
            }

            AddVelocityLane(row, trackRow + 1);
        }

        // Malen: die Maus bleibt nach dem Drücken beim Grid, das findet das Feld unter dem Zeiger
        grid.PointerMoved += (_, args) => PaintAt(args);
        grid.PointerReleased += (_, _) => StopPainting();
        grid.PointerCaptureLost += (_, _) => StopPainting();

        SetPlayhead(-1);
        return grid;
    }

    // Velocity-Leiste unter einer Spur, ausgerichtet an den Achteln. Links eine kurze Erklärung.
    private void AddVelocityLane(int row, int gridRow)
    {
        var label = new TextBlock
        {
            Text = "Velocity\nDrag to draw, right-drag resets",
            FontSize = 11,
            Foreground = ThemeResources.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 8, 0)
        };
        var cells = new List<Control> { label };
        Grid.SetRow(label, gridRow);
        for (var step = 0; step < PatternState.StepCount; step++)
        {
            var bar = new Border
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                [ThemedCorners.RadiusProperty] = 2d
            };
            var cell = new Border
            {
                Width = StepButtonWidth,
                Height = VelocityLaneHeight,
                Margin = StepMargin(step),
                Background = ThemeResources.Deep,
                [ThemedCorners.RadiusProperty] = 3d,
                Child = bar
            };
            AutomationProperties.SetName(cell, $"Velocity track {row + 1}, step {step + 1}");
            var position = (row, step);
            cell.PointerPressed += (_, args) => StartVelocityPaint(position, args);
            velocityCells[row, step] = cell;
            velocityBars[row, step] = bar;
            Grid.SetRow(cell, gridRow);
            Grid.SetColumn(cell, step + 1);
            cells.Add(cell);
        }

        // Alle Teile der Leiste werden gemeinsam ein- und ausgeblendet
        var lane = new Panel { IsVisible = false };
        velocityLanes[row] = lane;
        foreach (var cell in cells)
        {
            cell.Bind(IsVisibleProperty, lane.GetObservable(IsVisibleProperty));
            grid.Children.Add(cell);
        }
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

        var volume = new Knob
        {
            Minimum = 0,
            Maximum = PatternState.MaxVolume,
            DefaultValue = PatternState.DefaultVolume,
            Format = value => $"Volume {value * 100:0} %",
            IsVisible = false,
            VerticalAlignment = VerticalAlignment.Center
        }.WithValue(PatternState.DefaultVolume);
        AutomationProperties.SetName(volume, $"Volume of track {row + 1}");
        volume.ValueChanged += value =>
        {
            if (!settingPattern)
            {
                pattern.Volumes[row] = value;
                NotifyChanged();
            }
        };
        volumeKnobs[row] = volume;

        var pan = new Knob
        {
            Minimum = -1,
            Maximum = 1,
            DefaultValue = PatternState.DefaultPan,
            IsBipolar = true,
            Format = value => Math.Abs(value) < 0.005 ? "Pan centre"
                : $"Pan {Math.Abs(value) * 100:0} % {(value < 0 ? "left" : "right")}",
            IsVisible = false,
            VerticalAlignment = VerticalAlignment.Center
        }.WithValue(PatternState.DefaultPan);
        AutomationProperties.SetName(pan, $"Panning of track {row + 1}");
        pan.ValueChanged += value =>
        {
            if (!settingPattern)
            {
                pattern.Pans[row] = value;
                NotifyChanged();
            }
        };
        panKnobs[row] = pan;

        // Klappt die Velocity-Leiste dieser Spur auf (wie der Graph-Editor in FL Studio)
        var velocityToggle = new ToggleButton
        {
            Width = 28,
            Height = 26,
            Padding = new Thickness(0),
            IsVisible = false,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = new PathIcon
            {
                Data = Geometry.Parse("M0,12 H2.5 V6 H0 Z M4.5,12 H7 V0 H4.5 Z M9,12 H11.5 V8 H9 Z"),
                Width = 12,
                Height = 12
            }
        };
        ToolTip.SetTip(velocityToggle, "Show the velocity of each beat");
        AutomationProperties.SetName(velocityToggle, $"Velocity of track {row + 1}");
        velocityToggle.IsCheckedChanged += (_, _) => velocityLanes[row].IsVisible = velocityToggle.IsChecked == true;
        velocityToggles[row] = velocityToggle;

        var content = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, Auto, Auto, Auto, Auto"),
            ColumnSpacing = 4,
            Children = { name, volume, pan, velocityToggle, remove }
        };
        Grid.SetColumn(volume, 1);
        Grid.SetColumn(pan, 2);
        Grid.SetColumn(velocityToggle, 3);
        Grid.SetColumn(remove, 4);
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
        // Doppelklick auf den Namen zeigt das Sample auf der Map; Knöpfe und Buttons haben eigene Doppelklicks
        slot.DoubleTapped += (_, args) =>
        {
            if (args.Source is Visual source
                && (source.FindAncestorOfType<Button>(includeSelf: true) is not null
                    || source.FindAncestorOfType<Knob>(includeSelf: true) is not null))
            {
                return;
            }

            if (pattern.Samples[row] is { } path)
            {
                SampleLocateRequested?.Invoke(path);
                args.Handled = true;
            }
        };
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
        ToolTip.SetTip(button, "Click or drag to add or remove, right-click or right-drag to remove");
        // Linksklick schaltet um, Rechtsklick nimmt weg. Mit gedrückter Taste geht es über die Nachbarn weiter:
        // jedes überstrichene Achtel bekommt denselben Zustand wie das erste.
        button.AddHandler(PointerPressedEvent, (_, args) =>
        {
            var kind = args.GetCurrentPoint(button).Properties.PointerUpdateKind;
            if (kind is not (PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.RightButtonPressed))
            {
                return;
            }

            paintRow = row;
            paintValue = kind == PointerUpdateKind.LeftButtonPressed && button.IsChecked != true;
            button.IsChecked = paintValue;
            args.Pointer.Capture(grid);
            args.Handled = true;
        }, RoutingStrategies.Tunnel);
        button.IsCheckedChanged += (_, _) =>
        {
            UpdateVelocityBar(row, step);
            if (!settingPattern)
            {
                pattern.Steps[row][step] = button.IsChecked == true;
                NotifyChanged();
            }
        };
        stepButtons[row, step] = button;
        return button;
    }

    private void StartVelocityPaint((int Row, int Step) position, PointerPressedEventArgs args)
    {
        var kind = args.GetCurrentPoint(grid).Properties.PointerUpdateKind;
        if (kind is not (PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.RightButtonPressed))
        {
            return;
        }

        velocityPaintRow = position.Row;
        velocityPaintReset = kind == PointerUpdateKind.RightButtonPressed;
        SetVelocityFromPointer(position, args);
        args.Pointer.Capture(grid);
        args.Handled = true;
    }

    // Malt beim Ziehen weiter: in der Spur, in der begonnen wurde, auf dem Achtel, das waagerecht unter dem Zeiger liegt.
    // Rutscht die Maus etwas über oder unter die Spur, geht es also trotzdem weiter.
    private void PaintAt(PointerEventArgs args)
    {
        if (paintRow >= 0 && StepAt(args, step => stepButtons[paintRow, step]) is { } step)
        {
            stepButtons[paintRow, step].IsChecked = paintValue;
        }
        else if (velocityPaintRow >= 0 && StepAt(args, step => velocityCells[velocityPaintRow, step]) is { } cell)
        {
            SetVelocityFromPointer((velocityPaintRow, cell), args);
        }
    }

    // Achtel, dessen Control waagerecht unter dem Zeiger liegt; null in den Lücken und außerhalb
    private static int? StepAt(PointerEventArgs args, Func<int, Control> controlOf)
    {
        for (var step = 0; step < PatternState.StepCount; step++)
        {
            var control = controlOf(step);
            var x = args.GetPosition(control).X;
            if (x >= 0 && x < control.Bounds.Width)
            {
                return step;
            }
        }

        return null;
    }

    // Oben im Feld = 100 %, unten = 0 %; Rechtsklick setzt auf den Standard zurück
    private void SetVelocityFromPointer((int Row, int Step) position, PointerEventArgs args)
    {
        var cell = velocityCells[position.Row, position.Step];
        var velocity = velocityPaintReset
            ? PatternState.DefaultVelocity
            : Math.Clamp(1 - args.GetPosition(cell).Y / cell.Bounds.Height, 0, 1);
        if (pattern.Velocities[position.Row][position.Step] == velocity)
        {
            return;
        }

        pattern.Velocities[position.Row][position.Step] = velocity;
        UpdateVelocityBar(position.Row, position.Step);
        NotifyChanged();
    }

    private void StopPainting()
    {
        paintRow = -1;
        velocityPaintRow = -1;
    }

    // Balken eines aktiven Schlags in der Akzentfarbe, sonst blass: die Velocity bleibt, gilt aber erst mit Schlag
    private void UpdateVelocityBar(int row, int step)
    {
        var velocity = pattern.Velocities[row][step];
        var bar = velocityBars[row, step];
        bar.Height = Math.Max(2, velocity * VelocityLaneHeight);
        bar.Background = stepButtons[row, step]?.IsChecked == true ? ThemeResources.Accent : ThemeResources.Border;
        ToolTip.SetTip(velocityCells[row, step], $"Velocity {velocity * 100:0} %");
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
                ToolTip.SetTip(sampleNames[row], path is null ? null : $"{path}\nDouble-click to show it on the map");
                removeButtons[row].IsVisible = path is not null;
                volumeKnobs[row].IsVisible = path is not null;
                panKnobs[row].IsVisible = path is not null;
                velocityToggles[row].IsVisible = path is not null;
                volumeKnobs[row].Value = pattern.Volumes[row];
                panKnobs[row].Value = pattern.Pans[row];
                for (var step = 0; step < PatternState.StepCount; step++)
                {
                    stepButtons[row, step].IsChecked = pattern.Steps[row][step];
                    UpdateVelocityBar(row, step);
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
