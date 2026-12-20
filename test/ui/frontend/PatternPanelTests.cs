using Avalonia.Input;
using Avalonia.Headless;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using _3SK.UI;
using Xunit;

namespace TESTS._3SK.UI.FRONTEND;

[Collection("Avalonia UI")]
public sealed class PatternPanelTests
{
    private static ToggleButton[] StepButtons(PatternPanel panel) =>
        [.. panel.GetLogicalDescendants().OfType<ToggleButton>().Where(button => button.Width == PatternPanel.StepButtonWidth)];

    [Fact]
    public Task PanelIsCollapsedAndOpensBelowTheMap() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var screen = new MainScreen(new UIState());
            var layout = Assert.IsType<Grid>(Assert.IsType<DockPanel>(screen.Content).Children[1]);
            var panel = Assert.Single(layout.Children.OfType<PatternPanel>());
            var map = Assert.Single(layout.Children.OfType<CenterArea2DPlot>());

            // Gleiche Spalte wie die Map, eine Zeile darunter
            Assert.Equal(Grid.GetColumn(map), Grid.GetColumn(panel));
            Assert.Equal(Grid.GetRow(map) + 1, Grid.GetRow(panel));
            Assert.IsType<Border>(layout.Children[^1]);

            var expand = Assert.Single(panel.GetLogicalDescendants().OfType<Button>(),
                button => Equals(button.Content, "▸ Pattern"));
            var body = Assert.Single(panel.GetLogicalDescendants().OfType<ScrollViewer>());
            Assert.False(body.IsVisible);
            var changes = new List<PatternState>();
            screen.PatternChanged += changes.Add;

            expand.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.True(body.IsVisible);
            Assert.Equal("▾ Pattern", expand.Content);
            Assert.True(Assert.Single(changes).IsExpanded);
        });

    [Fact]
    public Task FourTracksWithEightBeatsCanBeFilled() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var panel = new PatternPanel();
            var changes = new List<PatternState>();
            panel.PatternChanged += changes.Add;
            Assert.Equal(PatternState.RowCount * PatternState.StepCount, StepButtons(panel).Length);

            panel.SetSample(1, Path.Combine(Path.GetTempPath(), "Kick 01.wav"));

            // Ein neues Sample setzt keine Schläge von selbst
            var added = changes[^1];
            Assert.EndsWith("Kick 01.wav", added.Samples[1]);
            Assert.DoesNotContain(true, added.Steps[1]);
            Assert.Contains(panel.GetLogicalDescendants().OfType<TextBlock>(), text => text.Text == "Kick 01");

            var step = StepButtons(panel)[1 * PatternState.StepCount + 2];
            step.IsChecked = true;
            Assert.True(changes[^1].Steps[1][2]);

            var remove = Assert.Single(panel.GetLogicalDescendants().OfType<Button>(),
                button => Equals(button.Content, "✕") && button.IsVisible);
            remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Null(changes[^1].Samples[1]);
        });

    [Fact]
    public Task TempoIsLimitedAndClearKeepsIt() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var panel = new PatternPanel();
            var bpm = Assert.Single(panel.GetLogicalDescendants().OfType<NumericUpDown>());
            Assert.Equal(PatternState.MinBpm, bpm.Minimum);
            Assert.Equal(PatternState.MaxBpm, bpm.Maximum);

            bpm.Value = 95;
            panel.SetSample(0, Path.Combine(Path.GetTempPath(), "snare.wav"));
            Assert.Single(panel.GetLogicalDescendants().OfType<Button>(), button => Equals(button.Content, "Clear"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.Equal(95, panel.Pattern.Bpm);
            Assert.All(panel.Pattern.Samples, Assert.Null);
            Assert.DoesNotContain(StepButtons(panel), button => button.IsChecked == true);
        });

    [Fact]
    public Task PatternIsRestoredFromTheSavedState() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var saved = new PatternState { Bpm = 140, IsExpanded = true };
            saved.Samples[3] = Path.Combine(Path.GetTempPath(), "hat.wav");
            saved.Steps[3][5] = true;
            var screen = new MainScreen(new UIState { Pattern = saved });

            var pattern = screen.Pattern;
            Assert.Equal(140, pattern.Bpm);
            Assert.True(pattern.IsExpanded);
            Assert.True(pattern.Steps[3][5]);
            Assert.EndsWith("hat.wav", pattern.Samples[3]);
        });

    // Der Metronom-Schalter steht im Pattern, M schaltet ihn um, und Clear lässt ihn stehen
    [Fact]
    public Task MetronomeCanBeSwitchedAndSurvivesClear() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var panel = new PatternPanel();
            var changes = new List<PatternState>();
            panel.PatternChanged += changes.Add;
            var metronome = Assert.Single(panel.GetLogicalDescendants().OfType<ToggleButton>(),
                button => Equals(button.Content, "Metronome"));
            Assert.False(metronome.IsChecked);

            metronome.IsChecked = true;
            Assert.True(panel.Pattern.Metronome);
            Assert.True(changes[^1].Metronome);

            Assert.Single(panel.GetLogicalDescendants().OfType<Button>(), button => Equals(button.Content, "Clear"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(panel.Pattern.Metronome);

            panel.ToggleMetronome();
            Assert.False(metronome.IsChecked);
            Assert.False(changes[^1].Metronome);

            panel.SetPattern(new PatternState { Metronome = true });
            Assert.True(metronome.IsChecked);
        });

    // Ohne mitgelieferte Datei (oder mit unlesbarer) gibt es trotzdem einen hörbaren Klick
    [Fact]
    public Task MetronomeSoundIsAlwaysAvailable() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sound = PatternPlayer.LoadMetronome();
            Assert.NotEmpty(sound);
            Assert.Equal(0, sound.Length % 2);
        });

    [Fact]
    public Task FadeOutChoiceIsKeptInThePattern() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var panel = new PatternPanel();
            var fadeOut = Assert.Single(panel.GetLogicalDescendants().OfType<CheckBox>(),
                box => Equals(box.Content, "Fade out"));
            Assert.Single(panel.GetLogicalDescendants().OfType<Button>(), button => Equals(button.Content, "Export ..."));
            Assert.False(fadeOut.IsChecked);

            fadeOut.IsChecked = true;
            Assert.True(panel.Pattern.ExportFadeOut);

            panel.SetPattern(new PatternState { ExportFadeOut = false });
            Assert.False(fadeOut.IsChecked);
        });

    [Fact]
    public Task RightClickRemovesTheSoundOnABeat() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var panel = new PatternPanel();
            panel.SetPattern(new PatternState { IsExpanded = true });
            panel.SetSample(0, Path.Combine(Path.GetTempPath(), "kick.wav"));
            var window = new Window { Width = 900, Height = 400, Content = panel };
            window.Show();
            try
            {
                var firstBeat = StepButtons(panel)[0];
                var secondBeat = StepButtons(panel)[1];
                var thirdBeat = StepButtons(panel)[2];
                Assert.False(firstBeat.IsChecked);

                void Click(Control target, MouseButton button)
                {
                    var center = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window);
                    Assert.NotNull(center);
                    window.MouseDown(center.Value, button);
                    window.MouseUp(center.Value, button);
                }

                // Linksklick setzt zwei Schläge, Rechtsklick nimmt nur den einen wieder weg
                Click(firstBeat, MouseButton.Left);
                Click(thirdBeat, MouseButton.Left);
                Assert.True(firstBeat.IsChecked);
                Click(firstBeat, MouseButton.Right);
                Assert.False(firstBeat.IsChecked);
                Assert.False(panel.Pattern.Steps[0][0]);
                Assert.True(panel.Pattern.Steps[0][2]);

                // Ein Rechtsklick auf einen leeren Schlag setzt keinen Sound
                Click(secondBeat, MouseButton.Right);
                Assert.False(secondBeat.IsChecked);
            }
            finally
            {
                window.Close();
            }
        });

    // Gedrückt halten und ziehen: links setzt alle überstrichenen Achtel der Spur, rechts nimmt sie wieder weg
    [Fact]
    public Task DraggingPaintsAndErasesSteps() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var panel = new PatternPanel();
            panel.SetPattern(new PatternState { IsExpanded = true });
            panel.SetSample(0, Path.Combine(Path.GetTempPath(), "hat.wav"));
            var window = new Window { Width = 1600, Height = 600, Content = panel };
            window.Show();
            try
            {
                var buttons = StepButtons(panel);
                Point Center(Control target) =>
                    target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;

                window.MouseDown(Center(buttons[0]), MouseButton.Left);
                for (var step = 1; step <= 5; step++)
                {
                    window.MouseMove(Center(buttons[step]));
                }

                // Ein Ausrutscher in die nächste Spur malt in der ersten weiter
                window.MouseMove(Center(buttons[PatternState.StepCount + 6]));
                window.MouseUp(Center(buttons[PatternState.StepCount + 6]), MouseButton.Left);

                Assert.Equal([true, true, true, true, true, true, true, false], panel.Pattern.Steps[0].Take(8));
                Assert.DoesNotContain(true, panel.Pattern.Steps[1]);

                window.MouseDown(Center(buttons[2]), MouseButton.Right);
                window.MouseMove(Center(buttons[3]));
                window.MouseMove(Center(buttons[4]));
                window.MouseUp(Center(buttons[4]), MouseButton.Right);

                Assert.Equal([true, true, false, false, false, true, true, false], panel.Pattern.Steps[0].Take(8));
            }
            finally
            {
                window.Close();
            }
        });

    // Velocity-Leiste: aufklappen, Höhe mit der Maus ziehen, Rechtsklick setzt zurück; dazu Lautstärke und Panning
    [Fact]
    public Task VelocityVolumeAndPanCanBeSetPerTrack() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var panel = new PatternPanel();
            panel.SetPattern(new PatternState { IsExpanded = true });
            panel.SetSample(0, Path.Combine(Path.GetTempPath(), "kick.wav"));
            var window = new Window { Width = 1600, Height = 700, Content = panel };
            window.Show();
            try
            {
                var toggle = Assert.Single(panel.GetLogicalDescendants().OfType<ToggleButton>(),
                    button => Avalonia.Automation.AutomationProperties.GetName(button) == "Velocity of track 1");
                var cells = panel.GetLogicalDescendants().OfType<Border>()
                    .Where(border => Avalonia.Automation.AutomationProperties.GetName(border)?.StartsWith("Velocity track 1,") == true)
                    .ToArray();
                Assert.Equal(PatternState.StepCount, cells.Length);
                Assert.False(cells[0].IsVisible);

                toggle.IsChecked = true;
                window.UpdateLayout();
                Assert.True(cells[0].IsVisible);

                // Ein Viertel von unten: 25 %, und mit gedrückter Taste geht es zum Nachbarn weiter
                Point At(Control cell, double fromTop) => cell.TranslatePoint(new Point(cell.Bounds.Width / 2, fromTop), window)!.Value;
                window.MouseDown(At(cells[0], PatternPanel.VelocityLaneHeight * 0.75), MouseButton.Left);
                window.MouseMove(At(cells[1], PatternPanel.VelocityLaneHeight * 0.75));
                window.MouseUp(At(cells[1], PatternPanel.VelocityLaneHeight * 0.75), MouseButton.Left);
                Assert.Equal(0.25, panel.Pattern.Velocities[0][0], 0.05);
                Assert.Equal(0.25, panel.Pattern.Velocities[0][1], 0.05);
                Assert.Equal(PatternState.DefaultVelocity, panel.Pattern.Velocities[0][2]);

                window.MouseDown(At(cells[0], 30), MouseButton.Right);
                window.MouseUp(At(cells[0], 30), MouseButton.Right);
                Assert.Equal(PatternState.DefaultVelocity, panel.Pattern.Velocities[0][0]);

                var knobs = panel.GetLogicalDescendants().OfType<Knob>().Where(knob => knob.IsVisible).ToArray();
                Assert.Equal(2, knobs.Length);
                knobs[0].Value = 0.4;
                knobs[1].Value = 5;
                Assert.Equal(0.4, panel.Pattern.Volumes[0]);
                Assert.Equal(1, panel.Pattern.Pans[0]);

                // Doppelklick auf den Knopf setzt ihn zurück
                var knobCenter = knobs[0].TranslatePoint(new Point(13, 13), window)!.Value;
                window.MouseDown(knobCenter, MouseButton.Left);
                window.MouseUp(knobCenter, MouseButton.Left);
                window.MouseDown(knobCenter, MouseButton.Left);
                window.MouseUp(knobCenter, MouseButton.Left);
                Assert.Equal(PatternState.DefaultVolume, panel.Pattern.Volumes[0]);

                // Clear setzt den Mix zurück
                Assert.Single(panel.GetLogicalDescendants().OfType<Button>(), button => Equals(button.Content, "Clear"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.All(panel.Pattern.Pans, pan => Assert.Equal(PatternState.DefaultPan, pan));
            }
            finally
            {
                window.Close();
            }
        });

    // Doppelklick auf den Namen meldet das Sample, damit es auf der Map gezeigt wird
    [Fact]
    public Task DoubleClickOnASampleAsksToShowItOnTheMap() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var panel = new PatternPanel();
            panel.SetPattern(new PatternState { IsExpanded = true });
            var path = Path.Combine(Path.GetTempPath(), "snare.wav");
            panel.SetSample(2, path);
            var requested = new List<string>();
            panel.SampleLocateRequested += requested.Add;
            var window = new Window { Width = 1600, Height = 600, Content = panel };
            window.Show();
            try
            {
                var name = Assert.Single(panel.GetLogicalDescendants().OfType<TextBlock>(), text => text.Text == "snare");
                var point = name.TranslatePoint(new Point(5, name.Bounds.Height / 2), window)!.Value;
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);

                Assert.Equal([path], requested);
            }
            finally
            {
                window.Close();
            }
        });
}
