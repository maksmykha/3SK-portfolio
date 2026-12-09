using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using _3SK.DATA_CONTROL;
using _3SK.UI;
using Xunit;

namespace TESTS._3SK.UI.FRONTEND;

[Collection("Avalonia UI")]
public sealed class DuplicatesScreenTests
{
    // Der Play-Button einer Zeile startet genau diese Datei, ein zweiter Klick auf das laufende Sample stoppt es
    [Fact]
    public Task PlayButtonStartsAndStopsTheFileOfItsRow() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var first = new FileIdentifier { FullPath = Path.Combine(Path.GetTempPath(), "a", "kick.wav") };
            var second = new FileIdentifier { FullPath = Path.Combine(Path.GetTempPath(), "b", "kick.wav") };
            var screen = new DuplicatesScreen();
            screen.SetDuplicates([[first, second]], errorMessage: null);
            // Die Liste ist virtualisiert, Karten entstehen erst in einem sichtbaren Fenster
            var window = new Window { Width = 900, Height = 600, Content = screen };
            window.Show();
            var requests = new List<FileIdentifier?>();
            screen.PlaybackRequested += sample => requests.Add(sample);

            // Die Play-Buttons stehen in derselben Reihenfolge wie die Dateien der Gruppe
            var playButtons = screen.GetLogicalDescendants().OfType<Button>()
                .Where(button => Avalonia.Automation.AutomationProperties.GetName(button) == "Play kick.wav")
                .ToArray();
            Assert.Equal(2, playButtons.Length);
            Button PlayButton(FileIdentifier file) => playButtons[file == first ? 0 : 1];

            PlayButton(second).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(second, Assert.Single(requests));

            screen.SetPlayingSample(second);
            Assert.Equal("■", Assert.IsType<TextBlock>(PlayButton(second).Content).Text);
            Assert.Equal("▶", Assert.IsType<TextBlock>(PlayButton(first).Content).Text);

            PlayButton(second).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Null(requests[^1]);
            window.Close();
        });

    // Große Bibliotheken haben tausende Gruppen; gebaut werden nur die sichtbaren Karten, sonst hängt die UI
    [Fact]
    public Task OnlyVisibleGroupsAreBuilt() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var groups = Enumerable.Range(0, 2000)
                .Select(index => (IReadOnlyList<FileIdentifier>)
                [
                    new FileIdentifier { FullPath = Path.Combine(Path.GetTempPath(), "a", $"sample{index}.wav") },
                    new FileIdentifier { FullPath = Path.Combine(Path.GetTempPath(), "b", $"sample{index}.wav") }
                ])
                .ToList();
            var screen = new DuplicatesScreen();
            var window = new Window { Width = 900, Height = 600, Content = screen };
            window.Show();
            try
            {
                screen.SetDuplicates(groups, errorMessage: null);
                window.UpdateLayout();

                var builtPlayButtons = screen.GetLogicalDescendants().OfType<Button>()
                    .Count(button => Avalonia.Automation.AutomationProperties.GetName(button)?.StartsWith("Play ") == true);
                Assert.InRange(builtPlayButtons, 2, 100);
            }
            finally
            {
                window.Close();
            }
        });
}
