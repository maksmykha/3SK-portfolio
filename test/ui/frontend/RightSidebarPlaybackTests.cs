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
                Assert.IsType<Grid>(content.Children[4]).Children[0]).IsEnabled);
        });

    [Fact]
    public Task SampleMetadataIsDisplayedInTheSidebar() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sidebar = new RightSidebar();
            sidebar.SetSelectedSample(new FileIdentifier { FullPath = @"C:\samples\kick.wav" });

            var content = Assert.IsType<StackPanel>(
                Assert.IsType<ScrollViewer>(sidebar.Child).Content);
            var metadataPanel = Assert.IsType<StackPanel>(content.Children[7]);
            var metadataPath = Assert.IsType<TextBox>(metadataPanel.Children[1]);
            Assert.True(metadataPath.IsReadOnly);
            Assert.Equal(string.Empty, metadataPath.Text);
            Assert.Equal("Loading metadata...", Assert.IsType<TextBlock>(metadataPanel.Children[6]).Text);

            sidebar.SetSampleMetadata(new SampleMetadata(
                @"C:\samples\kick.wav",
                2048,
                new DateTime(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc)));

            Assert.Equal(@"C:\samples\kick.wav", metadataPath.Text);
            Assert.Equal($"{2048:N0} bytes", Assert.IsType<TextBlock>(metadataPanel.Children[3]).Text);
            Assert.Equal(
                new DateTime(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc).ToLocalTime().ToString("g"),
                Assert.IsType<TextBlock>(metadataPanel.Children[5]).Text);
        });

    [Fact]
    public Task WaveformLengthIsDisplayedBelowTheWaveform() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sidebar = new RightSidebar();
            sidebar.SetSelectedSample(new FileIdentifier { FullPath = @"C:\samples\kick.wav" });

            var content = Assert.IsType<StackPanel>(
                Assert.IsType<ScrollViewer>(sidebar.Child).Content);
            var sampleLength = Assert.IsType<TextBlock>(content.Children[3]);
            sidebar.SetWaveform(new[] { 0.1f, 0.4f, 0.2f }, TimeSpan.FromSeconds(2.5));

            Assert.Equal($"Sample length: {2.5:0.##} s", sampleLength.Text);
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
                        Assert.IsType<ScrollViewer>(sidebar.Child).Content).Children[4])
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
                        Assert.IsType<ScrollViewer>(sidebar.Child).Content).Children[4])
                    .Children[0]);
            var glyph = Assert.IsType<TextBlock>(button.Content);

            sidebar.SetPlaybackState(isPlaying: true);
            Assert.Equal("Ⅱ", glyph.Text);

            sidebar.SetPlaybackState(isPlaying: false);

            Assert.Equal("▶", glyph.Text);
        });
}
