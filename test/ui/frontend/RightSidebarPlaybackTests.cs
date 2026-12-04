using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using _3SK.DATA_CONTROL;
using _3SK.UI;
using Xunit;

namespace TESTS._3SK.UI.FRONTEND;

[Collection("Avalonia UI")]
public sealed class RightSidebarPlaybackTests
{
    [Fact]
    public Task SelectingASampleEnablesPlaybackAndDisplaysItsName() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sidebar = new RightSidebar();
            var sample = new FileIdentifier { FullPath = @"C:\samples\kick.wav" };
            sidebar.SetSelectedSample(sample);

            var content = Assert.IsType<StackPanel>(
                Assert.IsType<ScrollViewer>(sidebar.Child).Content);
            Assert.Equal("kick.wav", Assert.IsType<TextBlock>(content.Children[1]).Text);
            var waveformBorder = Assert.IsType<Border>(content.Children[2]);
            var waveformStatus = Assert.IsType<TextBlock>(
                Assert.IsType<Grid>(waveformBorder.Child).Children[1]);
            Assert.Equal("Loading waveform...", waveformStatus.Text);
            Assert.True(Assert.IsType<ToggleButton>(
                Assert.IsType<Grid>(content.Children[3]).Children[0]).IsEnabled);
        });

    [Fact]
    public Task PlaybackToggleRaisesTheRequestedState() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sidebar = new RightSidebar();
            sidebar.SetSelectedSample(new FileIdentifier { FullPath = @"C:\samples\kick.wav" });
            bool? requestedState = null;
            sidebar.PlaybackRequested += state => requestedState = state;
            var button = Assert.IsType<ToggleButton>(
                Assert.IsType<Grid>(
                    Assert.IsType<StackPanel>(
                        Assert.IsType<ScrollViewer>(sidebar.Child).Content).Children[3])
                    .Children[0]);

            button.IsChecked = true;
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.True(requestedState);
        });

    [Fact]
    public Task StoppedPlaybackStateDisplaysThePlayIcon() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sidebar = new RightSidebar();
            sidebar.SetSelectedSample(new FileIdentifier { FullPath = @"C:\samples\kick.wav" });
            var button = Assert.IsType<ToggleButton>(
                Assert.IsType<Grid>(
                    Assert.IsType<StackPanel>(
                        Assert.IsType<ScrollViewer>(sidebar.Child).Content).Children[3])
                    .Children[0]);
            var glyph = Assert.IsType<TextBlock>(button.Content);

            sidebar.SetPlaybackState(isPlaying: true);
            Assert.Equal("Ⅱ", glyph.Text);

            sidebar.SetPlaybackState(isPlaying: false);

            Assert.Equal("▶", glyph.Text);
        });
}
