using _3SK.UI;
using Xunit;
using System.Threading.Channels;
using _3SK.CONTRACTS;

namespace TESTS._3SK.UI.BACKEND;

[Collection("Avalonia UI")]
public sealed class MainWindowTests
{

    // Only as example - checks for hardcoded temporary stuff
    // has to be removed when ui development starts
    [Fact]
    public Task ConstructorSetsWindowTitleAndSize() =>
        AvaloniaTestSession.Dispatch(() =>
    {
        var dataControlToUi = Channel.CreateUnbounded<IDataControl2UI>();
        var uiToDataControl = Channel.CreateUnbounded<IUI2DataControl>();

        dataControlToUi.Writer.Complete();
        var window = new MainWindow(dataControlToUi.Reader, uiToDataControl.Writer);

        Assert.Equal("SimpleSampleSeaKing", window.Title);
        Assert.Equal(900, window.Width);
        Assert.Equal(600, window.Height);
    });
}
