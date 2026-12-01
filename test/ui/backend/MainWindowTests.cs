using System.Threading.Channels;
using _3SK.CONTRACTS;
using _3SK.UI;
using Xunit;

namespace TESTS._3SK.UI.BACKEND;

[Collection("Avalonia UI")]
public sealed class MainWindowTests
{
    [Fact]
    public Task ConstructorCreatesMainScreen() =>
        AvaloniaTestSession.Dispatch(() =>
    {
        var uiToDataControl = Channel.CreateUnbounded<IUI2DataControl>();
        var dataControlToUi = Channel.CreateUnbounded<IDataControl2UI>();
        var window = new MainWindow(dataControlToUi.Reader, uiToDataControl.Writer);
        try
        {
            Assert.Equal("SimpleSampleSeaKing", window.Title);
            Assert.IsType<MainScreen>(window.Content);
            Assert.True(uiToDataControl.Reader.TryRead(out var request));
            Assert.IsType<RequestSampleRoot>(request);
            Assert.True(uiToDataControl.Reader.TryRead(out request));
            Assert.IsType<RequestUIState>(request);
        }
        finally
        {
            uiToDataControl.Writer.TryComplete();
            dataControlToUi.Writer.TryComplete();
        }
    });
}
