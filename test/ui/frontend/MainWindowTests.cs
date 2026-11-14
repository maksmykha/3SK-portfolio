using Avalonia.Controls;
using _3SK.UI;
using Xunit;

namespace _3SK.Tests.UI.Frontend;

[Collection("Avalonia UI")]
public sealed class MainWindowTests
{
    // Only as example - checks for hardcoded temporary stuff
    // has to be removed when ui development starts
    [Fact]
    public Task ConstructorCreatesExpectedFrontendContent() =>
        AvaloniaTestSession.Dispatch(() =>
    {
        var window = new MainWindow();

        var content = Assert.IsType<StackPanel>(window.Content);
        Assert.Equal(2, content.Children.Count);
        Assert.Equal(
            ["SimpleSampleSeaKing", "simply seek in the sea of samples like a king"],
            content.Children
                .OfType<TextBlock>()
                .Select(textBlock => textBlock.Text));
    });
}
