using System.Reflection;
using System.Threading.Channels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;
using _3SK.UI;
using Xunit;

namespace TESTS._3SK.UI.BACKEND;

[Collection("Avalonia UI")]
public sealed class KeyboardShortcutTests
{
    [Fact]
    public void NeighboursArePlayedInACircleBackToTheStart()
    {
        string[] neighbours = ["b", "c"];

        Assert.Equal("b", KeyboardShortcuts.NextInCycle("a", neighbours, "a", 1));
        Assert.Equal("c", KeyboardShortcuts.NextInCycle("a", neighbours, "b", 1));
        Assert.Equal("a", KeyboardShortcuts.NextInCycle("a", neighbours, "c", 1));
        Assert.Equal("c", KeyboardShortcuts.NextInCycle("a", neighbours, "a", -1));
        // Ein Sample außerhalb des Kreises: vorwärts geht es beim Ausgangssample los
        Assert.Equal("a", KeyboardShortcuts.NextInCycle("a", neighbours, "x", 1));
        Assert.Equal("c", KeyboardShortcuts.NextInCycle("a", neighbours, null, -1));
        Assert.Equal("a", KeyboardShortcuts.NextInCycle("a", [], "a", 1));
    }

    [Fact]
    public Task KeysAreIgnoredWhileTyping() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            KeyEventArgs Press(Key key, object? source, KeyModifiers modifiers = KeyModifiers.None) =>
                new() { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers, Source = source };

            Assert.Equal(Shortcut.NextNeighbour, KeyboardShortcuts.Find(Press(Key.Right, new Button())));
            Assert.Equal(Shortcut.TogglePattern, KeyboardShortcuts.Find(Press(Key.Space, null)));
            Assert.Equal(Shortcut.ToggleMetronome, KeyboardShortcuts.Find(Press(Key.M, null)));
            Assert.Equal(Shortcut.FocusSearch, KeyboardShortcuts.Find(Press(Key.F, null, KeyModifiers.Control)));
            Assert.Null(KeyboardShortcuts.Find(Press(Key.Right, new TextBox())));
            Assert.Null(KeyboardShortcuts.Find(Press(Key.Space, new TextBox())));
            Assert.Null(KeyboardShortcuts.Find(Press(Key.Left, new Slider())));
            Assert.Null(KeyboardShortcuts.Find(Press(Key.A, null)));
        });

    [Fact]
    public Task ArrowKeysWalkThroughTheNearestNeighbours() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var uiToDataControl = Channel.CreateUnbounded<IUI2DataControl>();
            var dataControlToUi = Channel.CreateUnbounded<IDataControl2UI>();
            var window = new MainWindow(dataControlToUi.Reader, uiToDataControl.Writer);
            T Call<T>(string name, params object?[] arguments) => (T)window.GetType()
                .GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, arguments)!;
            FileIdentifier? Selected() => (FileIdentifier?)window.GetType()
                .GetField("selectedSample", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window);
            void Press(Key key) =>
                window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, Source = window });
            try
            {
                FileIdentifier Sample(string name) => new() { FullPath = Path.Combine(Path.GetTempPath(), name) };
                var (a, b, c, far) = (Sample("a.wav"), Sample("b.wav"), Sample("c.wav"), Sample("far.wav"));
                Call<object?>("ApplyMessage", new UpdatePlotVariables(
                    new() { [a] = (0, 0), [b] = (1, 0), [c] = (2, 0), [far] = (9, 9) },
                    new() { [a] = [(b, 1), (c, 2), (far, 9)] }));
                var screen = Assert.IsType<MainScreen>(window.Content);
                if (screen.IsLoading)
                {
                    screen.HideLoading();
                }

                // Zwei Nachbarn anzeigen, dann a auswählen (wie ohne Rechtsklick): die Pfeiltaste macht a zum Ausgangssample
                screen.SetNearestNeighboursCount(2);
                Call<object?>("SelectSample", a, false, false);

                Press(Key.Right);
                Assert.Equal(b, Selected());
                Press(Key.Right);
                Assert.Equal(c, Selected());
                // Nach dem N-ten Nachbarn wieder beim Ausgangssample, "far" ist nicht unter den 2 nächsten
                Press(Key.Down);
                Assert.Equal(a, Selected());
                Press(Key.Left);
                Assert.Equal(c, Selected());
            }
            finally
            {
                uiToDataControl.Writer.TryComplete();
                dataControlToUi.Writer.TryComplete();
            }
        });

    [Fact]
    public Task FKeyAddsAndRemovesTheSelectedSample() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var uiToDataControl = Channel.CreateUnbounded<IUI2DataControl>();
            var dataControlToUi = Channel.CreateUnbounded<IDataControl2UI>();
            var window = new MainWindow(dataControlToUi.Reader, uiToDataControl.Writer);
            void Call(string name, params object?[] arguments) => window.GetType()
                .GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, arguments);
            void Press(Key key) =>
                window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, Source = window });
            try
            {
                var kick = new FileIdentifier { FullPath = Path.Combine(Path.GetTempPath(), "kick.wav") };
                Call("ApplyMessage", new SendUIState(new UIState
                {
                    FavoriteGroups = new(StringComparer.Ordinal) { ["Drums"] = [] }
                }));
                Call("ApplyMessage", new UpdatePlotVariables(new() { [kick] = (0, 0) }, new()));
                var screen = Assert.IsType<MainScreen>(window.Content);
                if (screen.IsLoading)
                {
                    screen.HideLoading();
                }

                Call("SelectSample", kick, false, false);
                var sidebar = Assert.Single(window.GetLogicalDescendants().OfType<RightSidebar>());
                Button FavoriteButton() => Assert.Single(sidebar.GetLogicalDescendants().OfType<Button>(),
                    button => button.Content is "Add to favorite group" or "Remove from favorite group");
                Assert.Equal("Add to favorite group", FavoriteButton().Content);

                Press(Key.F);
                Assert.Equal("Remove from favorite group", FavoriteButton().Content);
                Assert.Contains(sidebar.GetLogicalDescendants().OfType<TextBlock>(), text => text.Text == "Added to Drums.");

                Press(Key.F);
                Assert.Equal("Add to favorite group", FavoriteButton().Content);
                Assert.Contains(sidebar.GetLogicalDescendants().OfType<TextBlock>(), text => text.Text == "Removed from Drums.");
            }
            finally
            {
                uiToDataControl.Writer.TryComplete();
                dataControlToUi.Writer.TryComplete();
            }
        });

    [Fact]
    public Task SearchHighlightsWhileTypingAndArrowKeysCombineResultsAndNeighbours() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var uiToDataControl = Channel.CreateUnbounded<IUI2DataControl>();
            var dataControlToUi = Channel.CreateUnbounded<IDataControl2UI>();
            var window = new MainWindow(dataControlToUi.Reader, uiToDataControl.Writer);
            void Call(string name, params object?[] arguments) => window.GetType()
                .GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, arguments);
            T Field<T>(string name) => (T)window.GetType()
                .GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!;
            FileIdentifier? Selected() => Field<FileIdentifier?>("selectedSample");
            void Press(Key key) =>
                window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, Source = window });
            try
            {
                // Die Dateien gibt es nicht, beim Abspielen ist also nichts zu hören
                FileIdentifier Sample(string name) => new() { FullPath = Path.Combine(Path.GetTempPath(), name) };
                var (kickB, kickA, snare) = (Sample("kick b.wav"), Sample("Kick A.wav"), Sample("snare.wav"));
                Call("ApplyMessage", new UpdatePlotVariables(
                    new() { [kickB] = (0, 0), [kickA] = (1, 0), [snare] = (2, 0) },
                    new() { [kickA] = [(snare, 1), (kickB, 2)], [kickB] = [(snare, 1), (kickA, 2)] }));
                var screen = Assert.IsType<MainScreen>(window.Content);
                if (screen.IsLoading)
                {
                    screen.HideLoading();
                }

                screen.SetNearestNeighboursCount(1);
                var search = Assert.Single(screen.GetLogicalDescendants().OfType<TextBox>(),
                    box => box.PlaceholderText == "Find a sample by name");

                // Beim Tippen werden die Treffer bestimmt, alle Samples bleiben auf der Map
                search.Text = "kick";
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Equal([kickA, kickB], Field<List<FileIdentifier>>("searchResults"));
                Assert.Equal(3, Field<Dictionary<FileIdentifier, (double x, double y)>>("visiblePoints").Count);
                Assert.Null(Selected());

                // ↑/↓ gehen durch die Treffer
                Press(Key.Down);
                Assert.Equal(kickA, Selected());
                Press(Key.Down);
                Assert.Equal(kickB, Selected());

                // ←/→ gehen durch die Nachbarn des Treffers, auch zu snare, das nicht zur Suche passt
                Press(Key.Right);
                Assert.Equal(snare, Selected());
                Press(Key.Right);
                Assert.Equal(kickB, Selected());

                // Wieder ↓: nächster Treffer, die Nachbarn wechseln mit
                Press(Key.Down);
                Assert.Equal(kickA, Selected());
                Press(Key.Right);
                Assert.Equal(snare, Selected());

                // Leeres Suchfeld: keine Suche mehr, ↓ geht wieder durch die Nachbarn
                search.Text = string.Empty;
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Empty(Field<List<FileIdentifier>>("searchResults"));
                Press(Key.Down);
                Assert.Equal(kickA, Selected());
            }
            finally
            {
                uiToDataControl.Writer.TryComplete();
                dataControlToUi.Writer.TryComplete();
            }
        });
}
