using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace _3SK.UI;

// About/Credits: Logo, Slogan, das Team mit Rollen und die verwendeten Bibliotheken (Third-party notices). Wird über "About 3SK" in den Einstellungen geöffnet.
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

    // Mitgelieferte Bibliotheken: Name, Lizenz, Urheber. Angaben aus den NuGet-Paketen (SukiUI: LICENSE im Repo).
    // Neue Pakete in configs/3SK.csproj hier ergänzen.
    public static readonly (string Name, string License, string Copyright)[] ThirdPartyNotices =
    [
        ("Avalonia", "MIT", "© 2013-2026 The AvaloniaUI Project"),
        ("ANGLE (Avalonia.Angle.Windows.Natives)", "BSD-3-Clause", "© 2018 The ANGLE Project Authors"),
        ("SkiaSharp, HarfBuzzSharp", "MIT", "© Microsoft Corporation"),
        ("System.Numerics.Tensors", "MIT", "© Microsoft Corporation"),
        ("MicroCom.Runtime", "MIT", "© 2021 Nikita Tsukanov"),
        ("Tmds.DBus.Protocol", "MIT", "© Tom Deseyn"),
        ("SukiUI", "MIT", "© 2022 kikipoulet"),
        ("ScottPlot", "MIT", "© Scott Harden / Harden Technologies, LLC"),
        ("NAudio", "MIT", "© Mark Heath & Contributors"),
        ("NLayer", "MIT", "© Mark Heath, Andrew Ward"),
        ("Math.NET Numerics", "MIT", "© Math.NET Project"),
        ("UMAP (umap-sharp)", "MIT", "© 2025 Curiosity GmbH"),
        ("System.Linq.Dynamic.Core", "Apache-2.0", "© ZZZ Projects")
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

        // Team und Bibliotheken wechseln sich an derselben Stelle ab, damit die Karte nicht höher wird.
        // Die Liste scrollt; bei kleinem Fenster wird sie kürzer, damit Kopf und Knöpfe sichtbar bleiben.
        var sectionTitle = SectionTitle("CREDITS");
        var teamList = CreateTeamList();
        var notices = CreateNoticeList();
        notices.IsVisible = false;
        var list = new ScrollViewer { MaxHeight = 320, Content = new StackPanel { Children = { teamList, notices } } };
        var noticesButton = new Button { Content = "Third-party notices", HorizontalAlignment = HorizontalAlignment.Center };
        noticesButton.Click += (_, _) => ShowNotices(!notices.IsVisible);
        void ShowNotices(bool show)
        {
            list.Offset = default;
            notices.IsVisible = show;
            teamList.IsVisible = !show;
            sectionTitle.Text = show ? "THIRD-PARTY NOTICES" : "CREDITS";
            noticesButton.Content = show ? "Back to credits" : "Third-party notices";
        }

        // Beim nächsten Öffnen wieder mit dem Team beginnen
        PropertyChanged += (_, args) =>
        {
            if (args.Property == IsVisibleProperty && !IsVisible)
            {
                ShowNotices(false);
            }
        };

        var header = new StackPanel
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
                sectionTitle
            }
        };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children = { noticesButton, closeButton }
        };
        Grid.SetRow(list, 1);
        Grid.SetRow(buttons, 2);

        var card = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16),
            Width = 420,
            Padding = new Thickness(32, 28),
            [ThemedCorners.RadiusProperty] = 12d,
            BorderThickness = new Thickness(1),
            Background = ThemeResources.Surface,
            BorderBrush = ThemeResources.Border,
            Child = new Grid
            {
                RowDefinitions = new RowDefinitions("Auto, *, Auto"),
                RowSpacing = 14,
                Children = { header, list, buttons }
            }
        };
        // Klicks auf die Karte sollen das Overlay nicht schließen
        card.PointerPressed += (_, args) => args.Handled = true;
        PointerPressed += (_, _) => IsVisible = false;
        Child = card;
    }

    public void Show() => IsVisible = true;

    private static TextBlock SectionTitle(string text) => new()
    {
        Text = text,
        FontFamily = ThemeResources.DisplayFont,
        FontSize = 12,
        LetterSpacing = 3,
        Foreground = ThemeResources.SecondaryText,
        HorizontalAlignment = HorizontalAlignment.Center
    };

    // Name, darunter Lizenz und Urheber; am Ende der Hinweis auf die vollständigen Lizenztexte
    private static StackPanel CreateNoticeList()
    {
        var list = new StackPanel { Spacing = 10 };
        foreach (var (name, license, copyright) in ThirdPartyNotices)
        {
            list.Children.Add(new StackPanel
            {
                Spacing = 1,
                Children =
                {
                    new TextBlock { Text = name, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                    new TextBlock
                    {
                        Text = $"{license} · {copyright}",
                        FontSize = 12,
                        Foreground = ThemeResources.SecondaryText,
                        TextWrapping = TextWrapping.Wrap
                    }
                }
            });
        }

        list.Children.Add(new TextBlock
        {
            Text = "The full license texts can be found on the projects' websites.",
            FontSize = 12,
            FontStyle = FontStyle.Italic,
            Foreground = ThemeResources.SecondaryText,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0)
        });
        return list;
    }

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
