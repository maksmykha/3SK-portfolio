using _3SK.UI;
using Xunit;

namespace _3SK.Tests.UI.Backend;

[Collection("Avalonia UI")]
public sealed class MainWindowTests
{

    // Only as example - checks for hardcoded temporary stuff
    // has to be removed when ui development starts
    [Fact]
    public Task ConstructorSetsWindowTitleAndSize() =>
        AvaloniaTestSession.Dispatch(() =>
    {
        var window = new MainWindow();

        Assert.Equal("SimpleSampleSeaKing", window.Title);
        Assert.Equal(900, window.Width);
        Assert.Equal(600, window.Height);
    });
}
