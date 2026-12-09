using System.Reflection;
using System.Threading.Channels;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;
using _3SK.UI;
using Xunit;
namespace TESTS._3SK.UI.BACKEND;
// Ein Linksklick auf der Map spielt das Sample nur, wenn "Play samples on click" an ist
[Collection("Avalonia UI")]
public sealed class SampleClickPlaybackTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task LeftClickPlaysTheSampleOnlyWhenPlayOnClickIsOn(bool playOnClick) => AvaloniaTestSession.Dispatch(() =>
    {
        var toDc = Channel.CreateUnbounded<IUI2DataControl>();
        var toUi = Channel.CreateUnbounded<IDataControl2UI>();
        var window = new MainWindow(toUi.Reader, toDc.Writer);
        var apply = typeof(MainWindow).GetMethod("ApplyMessage", BindingFlags.NonPublic | BindingFlags.Instance)!;
        apply.Invoke(window, [new SendUIState(new UIState { PlaySamplesOnClick = playOnClick })]);
        // Nicht vorhandene Datei: Abspielen wird versucht und scheitert ohne Ton
        var sample = new FileIdentifier { FullPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.wav") };
        apply.Invoke(window, [new UpdatePlotVariables(new() { [sample] = (0, 0) }, new())]);
        var screen = Assert.IsType<MainScreen>(window.Content);
        var ev = typeof(MainScreen).GetField("SampleClicked", BindingFlags.NonPublic | BindingFlags.Instance)!;
        ((Action<FileIdentifier, bool>)ev.GetValue(screen)!).Invoke(sample, true);
        var texts = screen.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).Where(t => t is not null).ToList();
        var attempted = texts.Any(t => t!.Contains("could not be found"));
        Assert.Equal(playOnClick, attempted);
    });
}
