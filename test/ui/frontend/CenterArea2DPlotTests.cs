using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using ScottPlot.Avalonia;
using _3SK.DATA_CONTROL;
using _3SK.UI;
using Xunit;

namespace TESTS._3SK.UI.FRONTEND;

[Collection("Avalonia UI")]
public sealed class CenterArea2DPlotTests
{
    [Fact]
    public Task SidebarShowsTheSameNeighboursAsThePlotAndCanRequestPlayback() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sample = CreateSample("anchor.wav");
            var nearest = CreateSample("nearest.wav");
            var next = CreateSample("next.wav");
            var screen = new MainScreen(new UIState { NearestNeighboursCount = 2 });
            var sidebar = Assert.Single(screen.GetLogicalDescendants().OfType<RightSidebar>());
            var section = Assert.Single(sidebar.GetLogicalDescendants().OfType<StackPanel>(), panel =>
                panel.Children.OfType<TextBlock>().Any(label => label.Text == "Nearest neighbours"));
            var plot = Assert.Single(screen.GetLogicalDescendants().OfType<AvaPlot>()).Plot;
            screen.UpdatePlot(new() { [sample] = (0, 0), [nearest] = (1, 1), [next] = (2, 2) }, new()
            {
                [sample] = [(nearest, 1), (next, 2)]
            });
            Assert.False(section.IsVisible);

            screen.SetSelectedSample(sample, toggleNeighbourAnchor: true);
            Assert.True(section.IsVisible);
            Assert.Equal(2, plot.GetPlottables<ScottPlot.Plottables.LinePlot>().Count());
            var names = section.GetLogicalDescendants().OfType<TextBlock>()
                .Select(label => label.Text).Where(text => text is "nearest.wav" or "next.wav");
            Assert.Equal(["nearest.wav", "next.wav"], names);

            var requests = new List<(FileIdentifier Sample, bool ShouldPlay)>();
            screen.NeighbourPlaybackRequested += (file, shouldPlay) => requests.Add((file, shouldPlay));
            var play = section.GetLogicalDescendants().OfType<ToggleButton>().First();
            play.IsChecked = true;
            play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal((nearest, true), Assert.Single(requests));

            screen.SetSelectedSample(nearest, toggleNeighbourAnchor: false);
            screen.SetPlaybackState(isPlaying: true, playingSample: nearest);
            Assert.True(play.IsChecked);
            Assert.True(section.IsVisible);
            play.IsChecked = false;
            play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal((nearest, false), requests[1]);

            screen.SetNearestNeighboursCount(1);
            Assert.Single(plot.GetPlottables<ScottPlot.Plottables.LinePlot>());
            Assert.Equal("nearest.wav", Assert.Single(names));

            screen.SetSelectedSample(sample, toggleNeighbourAnchor: true);
            Assert.False(section.IsVisible);
            Assert.Empty(plot.GetPlottables<ScottPlot.Plottables.LinePlot>());

            static FileIdentifier CreateSample(string name) => new() { FullPath = Path.Combine(Path.GetTempPath(), name) };
        });

    [Fact]
    public Task RightClickTogglesNeighbourConnectionsForTheSameSample() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sample = new FileIdentifier { FullPath = Path.Combine(Path.GetTempPath(), "sample.wav") };
            var neighbour = new FileIdentifier { FullPath = Path.Combine(Path.GetTempPath(), "neighbour.wav") };
            var center = new CenterArea2DPlot(1);
            center.UpdatePlot(new() { [sample] = (0, 0), [neighbour] = (1, 1) }, new()
            {
                [sample] = [(neighbour, 1)],
                [neighbour] = [(sample, 1)]
            });
            center.SampleClicked += (file, isLeftClick) => center.SetSelectedSample(file, !isLeftClick);

            var window = new Window { Width = 400, Height = 300, Content = center };
            window.Show();
            try
            {
                var plot = Assert.IsType<AvaPlot>(Assert.IsType<Grid>(center.Child).Children[0]);
                plot.Plot.RenderInMemory((int)plot.Bounds.Width, (int)plot.Bounds.Height);

                Assert.Empty(plot.Plot.GetPlottables<ScottPlot.Plottables.LinePlot>());
                RightClick(0, 0);
                Assert.Single(plot.Plot.GetPlottables<ScottPlot.Plottables.LinePlot>());
                RightClick(0, 0);
                Assert.Empty(plot.Plot.GetPlottables<ScottPlot.Plottables.LinePlot>());
                RightClick(0, 0);
                Assert.Single(plot.Plot.GetPlottables<ScottPlot.Plottables.LinePlot>());
                RightClick(1, 1);
                Assert.Single(plot.Plot.GetPlottables<ScottPlot.Plottables.LinePlot>());
                RightClick(1, 1);
                Assert.Empty(plot.Plot.GetPlottables<ScottPlot.Plottables.LinePlot>());

                void RightClick(double x, double y)
                {
                    var pixel = plot.Plot.GetPixel(new ScottPlot.Coordinates(x, y));
                    var point = plot.TranslatePoint(new Point(pixel.X / plot.DisplayScale, pixel.Y / plot.DisplayScale), window);
                    Assert.NotNull(point);
                    window.MouseDown(point.Value, MouseButton.Right);
                    window.MouseUp(point.Value, MouseButton.Right);
                }
            }
            finally
            {
                window.Close();
            }
        });

    [Fact]
    public Task PointClickAndDragDoNotInterfereWithPlotNavigation() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sample = new FileIdentifier { FullPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.wav") };
            var center = new CenterArea2DPlot(5);
            center.UpdatePlot(new() { [sample] = (0, 0) }, new());
            var window = new Window { Width = 400, Height = 300, Content = center };
            var clicks = new List<(FileIdentifier Sample, bool IsLeftClick)>();
            center.SampleClicked += (file, isLeftClick) => clicks.Add((file, isLeftClick));
            window.Show();
            try
            {
                var content = Assert.IsType<Grid>(center.Child);
                var plot = Assert.IsType<AvaPlot>(content.Children[0]);
                plot.Plot.RenderInMemory((int)plot.Bounds.Width, (int)plot.Bounds.Height);
                var pixel = plot.Plot.GetPixel(new ScottPlot.Coordinates(0, 0));
                var point = plot.TranslatePoint(new Point(pixel.X / plot.DisplayScale, pixel.Y / plot.DisplayScale), window);
                Assert.NotNull(point);
                var origin = point.Value;

                window.MouseDown(origin, MouseButton.Left);
                Assert.Empty(clicks);
                window.MouseUp(origin + new Vector(2, 0), MouseButton.Left);
                Assert.Equal((sample, true), Assert.Single(clicks));

                window.MouseDown(origin, MouseButton.Right);
                window.MouseUp(origin, MouseButton.Right);
                Assert.Equal((sample, false), clicks[1]);

                var originalLimits = plot.Plot.Axes.GetLimits();
                var pressedOnPlot = 0;
                plot.AddHandler(InputElement.PointerPressedEvent, (_, _) => pressedOnPlot++, RoutingStrategies.Tunnel);
                var dragged = origin + new Vector(24, 0);
                window.MouseDown(origin, MouseButton.Left);
                window.MouseMove(dragged, RawInputModifiers.LeftMouseButton);
                window.MouseUp(dragged, MouseButton.Left);
                Assert.Equal(2, clicks.Count);
                Assert.Equal(originalLimits, plot.Plot.Axes.GetLimits());
                Assert.Equal(0, pressedOnPlot);

                var empty = origin + new Vector(80, 0);
                window.MouseDown(empty, MouseButton.Left, RawInputModifiers.LeftMouseButton);
                window.MouseMove(empty + new Vector(12, 0), RawInputModifiers.LeftMouseButton);
                window.MouseMove(empty + new Vector(24, 0), RawInputModifiers.LeftMouseButton);
                window.MouseUp(empty + new Vector(24, 0), MouseButton.Left);
                Assert.Equal(2, clicks.Count);
                Assert.Equal(1, pressedOnPlot);
            }
            finally
            {
                window.Close();
            }
        });
}
