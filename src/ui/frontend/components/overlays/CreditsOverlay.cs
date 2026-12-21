using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace _3SK.UI;

// About/Credits: Logo, Slogan und das Team mit Rollen. Wird über "About 3SK" in den Einstellungen geöffnet.
// Liegt wie die Ladeanzeige über dem ganzen Bereich unter der TopBar; ein Klick daneben oder "Close" schließt es.
public sealed class CreditsOverlay : Border
{
    public const string Slogan = "The perfect sound in a sea full of samples.";

    // Name, Rolle
    public static readonly (string Name, string Role)[] Team =
    [
        ("Lydia", "User Interface & Design"),
        ("Maksym", "Data Control & User Interface"),
        ("Elias", "Audio Analysis"),
        ("Pollen", "Audio Analysis"),
        ("Tim Bornemann", "Data Control & Producer Expertise ")
    ];

    private static readonly Uri LogoUri = new("avares://3SK/assets/logo/logo3SK-topbar.png");

    public CreditsOverlay()
    {
        IsVisible = false;
        Background = ThemeResources.Overlay;
        this[ThemedCorners.RadiusProperty] = 10d;
        AutomationProperties.SetName(this, "About 3SK");

        var closeButton = new Button { Content = "Close", HorizontalAlignment = HorizontalAlignment.Center };
        closeButton.Click += (_, _) => IsVisible = false;

        var card = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Width = 420,
            Padding = new Thickness(32, 28),
            [ThemedCorners.RadiusProperty] = 12d,
            BorderThickness = new Thickness(1),
            Background = ThemeResources.Surface,
            BorderBrush = ThemeResources.Border,
            Child = new StackPanel
            {
                Spacing = 14,
                Children =
                {
                    CreateLogo(),
                    new TextBlock
                    {
                        Text = "SimpleSampleSeaKing",
                        FontFamily = ThemeResources.DisplayFont,
                        FontSize = 24,
                        FontWeight = FontWeight.SemiBold,
                        HorizontalAlignment = HorizontalAlignment.Center
                    },
                    new TextBlock
                    {
                        Text = Slogan,
                        FontStyle = FontStyle.Italic,
                        FontSize = 15,
                        Foreground = ThemeResources.Accent,
                        TextAlignment = TextAlignment.Center,
                        TextWrapping = TextWrapping.Wrap
                    },
                    new Border { Height = 1, Background = ThemeResources.Border, Margin = new Thickness(0, 4) },
                    new TextBlock
                    {
                        Text = "CREDITS",
                        FontFamily = ThemeResources.DisplayFont,
                        FontSize = 12,
                        LetterSpacing = 3,
                        Foreground = ThemeResources.SecondaryText,
                        HorizontalAlignment = HorizontalAlignment.Center
                    },
                    CreateTeamList(),
                    closeButton
                }
            }
        };
        // Klicks auf die Karte sollen das Overlay nicht schließen
        card.PointerPressed += (_, args) => args.Handled = true;
        PointerPressed += (_, _) => IsVisible = false;
        Child = card;
    }

    public void Show() => IsVisible = true;

    private static Control CreateLogo()
    {
        using var logoStream = AssetLoader.Open(LogoUri);
        return new Border
        {
            Background = ThemeResources.LogoBackdrop,
            [ThemedCorners.RadiusProperty] = 10d,
            Padding = new Thickness(8, 4),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = new Image { Source = new Bitmap(logoStream), Width = 107, Height = 64 }
        };
    }

    // Wie im Film-Abspann: Rolle klein darüber, Name groß darunter, alles zentriert
    private static StackPanel CreateTeamList()
    {
        var list = new StackPanel { Spacing = 16 };
        foreach (var (name, role) in Team)
        {
            list.Children.Add(new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock
                    {
                        Text = role.Trim().ToUpperInvariant(),
                        FontSize = 11,
                        LetterSpacing = 2,
                        Foreground = ThemeResources.SecondaryText,
                        TextAlignment = TextAlignment.Center,
                        TextWrapping = TextWrapping.Wrap
                    },
                    new TextBlock
                    {
                        Text = name,
                        FontFamily = ThemeResources.DisplayFont,
                        FontSize = 20,
                        FontWeight = FontWeight.SemiBold,
                        TextAlignment = TextAlignment.Center
                    }
                }
            });
        }

        return list;
    }
}
