using Avalonia.Controls;
using _3SK.UI;
using Xunit;
using System.Threading.Channels;
using _3SK.CONTRACTS;

namespace TESTS._3SK.UI.FRONTEND;

[Collection("Avalonia UI")]
public sealed class MainWindowTests
{
    // Only as example - checks for hardcoded temporary stuff
    // has to be removed when ui development starts
    [Fact]
    public Task ConstructorCreatesExpectedFrontendContent() =>
        AvaloniaTestSession.Dispatch(() =>
    {
        var dataControlToUi = Channel.CreateUnbounded<IDataControl2UI>();
        var uiToDataControl = Channel.CreateUnbounded<IUI2DataControl>();

        dataControlToUi.Writer.Complete();
        var window = new MainWindow(dataControlToUi.Reader, uiToDataControl.Writer);

        var content = Assert.IsType<StackPanel>(window.Content);
        Assert.Equal(2, content.Children.Count);
        Assert.Equal(
            ["SimpleSampleSeaKing", "simply seek in the sea of samples like a king"],
            content.Children
                .OfType<TextBlock>()
                .Select(textBlock => textBlock.Text));
    });
}
