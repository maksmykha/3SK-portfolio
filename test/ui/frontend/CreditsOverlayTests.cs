using System.Threading.Channels;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using _3SK.CONTRACTS;
using _3SK.UI;
using Xunit;

namespace TESTS._3SK.UI.FRONTEND;

[Collection("Avalonia UI")]
public sealed class CreditsOverlayTests
{
    // "About 3SK" in den Einstellungen schließt das Popup und zeigt die Credits mit Slogan und allen Namen
    [Fact]
    public Task AboutButtonShowsCreditsWithSloganAndTeam() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var uiToDataControl = Channel.CreateUnbounded<IUI2DataControl>();
            var dataControlToUi = Channel.CreateUnbounded<IDataControl2UI>();
            var window = new MainWindow(dataControlToUi.Reader, uiToDataControl.Writer);
            try
            {
                var screen = Assert.IsType<MainScreen>(window.Content);
                var dock = Assert.IsType<DockPanel>(screen.Content);
                var layout = Assert.IsType<Grid>(dock.Children[1]);
                var credits = Assert.Single(layout.Children.OfType<CreditsOverlay>());
                var topBarGrid = Assert.IsType<Grid>(Assert.IsType<TopBar>(dock.Children[0]).Child);
                var popup = Assert.IsType<Popup>(topBarGrid.Children[1]);
                var options = Assert.IsType<StackPanel>(Assert.IsType<Border>(popup.Child).Child);
                var aboutButton = Assert.Single(options.Children.OfType<Button>(),
                    button => Equals(button.Content, "About 3SK"));
                Assert.False(credits.IsVisible);

                popup.IsOpen = true;
                aboutButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.False(popup.IsOpen);
                Assert.True(credits.IsVisible);
                var texts = credits.GetLogicalDescendants().OfType<TextBlock>().Select(text => text.Text).ToList();
                Assert.Contains("The perfect sound in a sea full of samples.", texts);
                Assert.Equal(5, CreditsOverlay.Team.Length);
                foreach (var (name, _) in CreditsOverlay.Team)
                {
                    Assert.Contains(name, texts);
                }

                // Third-party notices ersetzen das Team an derselben Stelle; "Back to credits" holt es zurück
                var noticesButton = Assert.Single(credits.GetLogicalDescendants().OfType<Button>(),
                    button => Equals(button.Content, "Third-party notices"));
                noticesButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var notices = credits.GetLogicalDescendants().OfType<TextBlock>()
                    .Where(text => text.IsEffectivelyVisible).Select(text => text.Text).ToList();
                Assert.Contains("THIRD-PARTY NOTICES", notices);
                Assert.Contains("NLayer", notices);
                Assert.DoesNotContain(CreditsOverlay.Team[0].Name, notices);
                Assert.Equal("Back to credits", noticesButton.Content);
                noticesButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal("Third-party notices", noticesButton.Content);

                var closeButton = Assert.Single(credits.GetLogicalDescendants().OfType<Button>(),
                    button => Equals(button.Content, "Close"));
                closeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.False(credits.IsVisible);
            }
            finally
            {
                uiToDataControl.Writer.TryComplete();
                dataControlToUi.Writer.TryComplete();
            }
        });
}
