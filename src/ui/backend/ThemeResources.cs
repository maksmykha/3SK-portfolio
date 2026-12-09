using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;
using SukiUI;
using SukiUI.Models;

namespace _3SK.UI;

// Ein Theme ist eine Palette mit festen Rollen. Die Namen der Rollen stammen vom ersten Theme "Water" (Tiefsee):
// Die Map ist das Meer (oben heller, nach unten tiefer), die Samples sind Punkte darin, das ausgewählte Sample ist
// die Boje. Beacon ist nur für Auswahl und Nachbarn reserviert, damit die Auswahl bei Tausenden Punkten auffällt.
//
// Kontraste nach WCAG 2.2 AA (https://www.w3.org/TR/WCAG22/#contrast-minimum, #non-text-contrast):
// Text mindestens 4,5:1, Bedienelemente und Grafik mindestens 3:1. Für jedes Theme geprüft: Foam und Mist auf
// Hull, Raised und Deep; Rule auf Raised und Hull (3:1); Seaglass und Beacon als Text auf Hull; Deep als Schrift
// auf Beacon und Coral (gefüllte Buttons); Weiß auf Primary. Wer Farben ändert, sollte diese Werte neu prüfen.
// Im Light Mode sind Beacon und Coral deshalb dunkel, damit die helle Schrift (Deep) darauf lesbar bleibt.
internal sealed record ThemePalette(
    string Name,
    bool IsLight,
    Color Abyss,
    Color Deep,
    Color Hull,
    Color Raised,
    Color Seam,
    Color Rule,
    Color Foam,
    Color Mist,
    Color Seaglass,
    Color Beacon,
    Color Coral,
    Color Primary,
    Color WaterTop)
{
    // Eckig statt abgerundet: Karten, Buttons und Eingabefelder ohne Rundung (Lydias Legacy)
    public bool Boxy { get; init; }

    // Farben der Sample-Arten in der Reihenfolge von SampleCategory, die letzte ist "Other" (neutrales Grau).
    // Für jedes Theme geprüft: mindestens 3:1 auf allen Wassertönen der Map, jedes Paar bei normalem Sehen
    // deutlich verschieden (Delta E OKLab >= 15) und bei Deuteranopie, Protanopie und Tritanopie >= 8,
    // dazu Abstand zu Beacon, das für die Auswahl reserviert ist. Zusätzlich hat jede Art eine eigene Punktform.
    public Color[] CategoryColors { get; init; } = [];
}

// Radius, der dem Theme folgt: In eckigen Themes 0, sonst der angegebene Wert. Gesetzt wird er im Initializer
// mit [ThemedCorners.RadiusProperty] = 10d statt CornerRadius = new CornerRadius(10). Ein fester CornerRadius
// würde jeden Style überstimmen, deshalb setzt diese Property ihn selbst und aktualisiert ihn bei jedem Wechsel.
internal sealed class ThemedCorners
{
    public static readonly AttachedProperty<double> RadiusProperty =
        AvaloniaProperty.RegisterAttached<ThemedCorners, Control, double>("Radius", double.NaN);

    static ThemedCorners()
    {
        RadiusProperty.Changed.AddClassHandler<Control>((control, change) =>
        {
            // Beim ersten Setzen anmelden, aber nur solange das Control angezeigt wird, damit das statische
            // Ereignis keine verworfenen Controls festhält (z. B. Karten der virtualisierten Duplikat-Liste)
            if (change.OldValue is double old && double.IsNaN(old))
            {
                void Apply() => ApplyRadius(control);
                control.AttachedToVisualTree += (_, _) =>
                {
                    Apply();
                    ThemeResources.ThemeChanged += Apply;
                };
                control.DetachedFromVisualTree += (_, _) => ThemeResources.ThemeChanged -= Apply;
            }

            ApplyRadius(control);
        });
    }

    private static void ApplyRadius(Control control)
    {
        var radius = control.GetValue(RadiusProperty);
        var value = new CornerRadius(ThemeResources.Current.Boxy || double.IsNaN(radius) ? 0 : radius);
        switch (control)
        {
            case Border border:
                border.CornerRadius = value;
                break;
            case TemplatedControl templated:
                templated.CornerRadius = value;
                break;
        }
    }
}

internal static class ThemeResources
{
    public const string DefaultTheme = "Water";

    // Reihenfolge der Farben: Abyss, Deep, Hull, Raised, Seam, Rule, Foam, Mist, Seaglass, Beacon, Coral,
    // Primary, WaterTop
    private static ThemePalette Palette(string name, bool isLight, params string[] colors)
    {
        var c = colors.Select(Color.Parse).ToArray();
        return new(name, isLight, c[0], c[1], c[2], c[3], c[4], c[5], c[6], c[7], c[8], c[9], c[10], c[11], c[12]);
    }

    private static Color[] CategoryPalette(params string[] colors) => colors.Select(Color.Parse).ToArray();

    public static Color CategoryColor(SampleCategory category) => Current.CategoryColors[(int)category];

    public static readonly IReadOnlyList<ThemePalette> Themes =
    [
        // Tiefsee: Wasser wird nach unten dunkler, Bernstein als Boje
        Palette(DefaultTheme, false, "#051729", "#082036", "#0E2C4A", "#14395C", "#24496B", "#5A88AC",
            "#EEF6FA", "#A8C4D8", "#5BD3E6", "#FFC261", "#FF8F80", "#1A6FA3", "#0B2A47")
            with { CategoryColors = CategoryPalette("#82D11A", "#C378EE", "#EFBDF3", "#DE4E4E", "#81FCB4", "#8FA3B3") },
        // Neutrales Anthrazit mit weißer Schrift, Indigo als Akzent
        Palette("Dark mode", false, "#0A0A0C", "#111113", "#19191C", "#232327", "#2F2F35", "#71717C",
            "#FFFFFF", "#B6B6C0", "#9AA8FF", "#FFD166", "#FF8A80", "#4C56C9", "#16161A")
            with { CategoryColors = CategoryPalette("#F4741E", "#D4A4D8", "#27FDF7", "#588CFF", "#29D885", "#8E8E96") },
        // Angelehnt an den Stand vor dem Umbau auf SukiUI: Fluent Dark mit schwarzen Seitenleisten,
        // grauen Rahmen, dunkelgrauem Plot (#1E1E1E/#171717) und Windows-Blau
        Palette("Lydias Legacy", false, "#171717", "#1E1E1E", "#000000", "#2B2B2B", "#5A5A5A", "#9A9A9A",
            "#FFFFFF", "#C8C8C8", "#60CDFF", "#FFA94D", "#FF8A80", "#0067C0", "#1E1E1E")
            with { Boxy = true, CategoryColors = CategoryPalette("#27FDF7", "#C0ABE9", "#CFEF54", "#E84306", "#56D38E", "#8A8A8A") },
        // Hell: weiße Flächen, dunkle Schrift, Petrol als Akzent
        Palette("Light mode", true, "#D6DEE6", "#F3F5F8", "#FFFFFF", "#EEF1F5", "#D3DAE2", "#7B8794",
            "#141A21", "#4B5664", "#0B6E80", "#A34A06", "#B42318", "#1A6FA3", "#FFFFFF")
            with { CategoryColors = CategoryPalette("#311CAE", "#246827", "#760C50", "#2C61E6", "#984B9F", "#6E7A84") },
        // Nachtlila mit Schleimgrün für die Samples und Kürbisorange für die Auswahl
        Palette("Halloween", false, "#0D0614", "#150A20", "#21102E", "#2D173E", "#402256", "#9068B8",
            "#FBF1FF", "#D3BEE6", "#8EE86F", "#FF8C1A", "#FF7A9A", "#7438B0", "#2A1140")
            with { CategoryColors = CategoryPalette("#77F8E1", "#7EC137", "#D79AFC", "#4D7FF1", "#FCDD5B", "#9A8AA6") }
    ];

    public static ThemePalette Current { get; private set; } = Themes[0];

    // Nach einem Wechsel, für alles, was seine Farben selbst zeichnet (Map, Wellenform) statt Brushes zu halten
    public static event Action? ThemeChanged;

    public static Color AbyssColor => Current.Abyss;
    public static Color DeepColor => Current.Deep;
    public static Color HullColor => Current.Hull;
    // Eingabefelder und Listeneinträge, eine Stufe heller als die Fläche
    public static Color RaisedColor => Current.Raised;
    // Dekorative Kanten von Flächen; Rahmen von Bedienelementen nutzen Rule
    public static Color SeamColor => Current.Seam;
    public static Color RuleColor => Current.Rule;
    public static Color FoamColor => Current.Foam;
    public static Color MistColor => Current.Mist;
    public static Color SeaglassColor => Current.Seaglass;
    public static Color BeaconColor => Current.Beacon;
    public static Color CoralColor => Current.Coral;
    // Füllfarbe gefüllter Buttons: dunkel genug für weiße Schrift
    public static Color PrimaryColor => Current.Primary;
    public static Color AccentColor => SeaglassColor;

    // Ein Brush pro Rolle, den sich alle Controls teilen. Beim Theme-Wechsel ändert sich nur seine Farbe,
    // so färbt sich die ganze UI sofort um, ohne neu aufgebaut zu werden.
    private static readonly SolidColorBrush deep = new();
    private static readonly SolidColorBrush surface = new();
    private static readonly SolidColorBrush raised = new();
    private static readonly SolidColorBrush border = new();
    private static readonly SolidColorBrush controlBorder = new();
    private static readonly SolidColorBrush primaryText = new();
    private static readonly SolidColorBrush secondaryText = new();
    private static readonly SolidColorBrush beacon = new();
    private static readonly SolidColorBrush danger = new();
    private static readonly SolidColorBrush accent = new();
    private static readonly SolidColorBrush overlay = new() { Opacity = 0.8 };
    private static readonly SolidColorBrush logoBackdrop = new();
    // Wasser wird nach unten dunkler: Verlauf für Fenster und Map
    private static readonly LinearGradientBrush water = new()
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative)
    };

    public static IBrush Deep => deep;
    public static IBrush Surface => surface;
    public static IBrush Raised => raised;
    public static IBrush Border => border;
    public static IBrush ControlBorder => controlBorder;
    public static IBrush PrimaryText => primaryText;
    public static IBrush SecondaryText => secondaryText;
    public static IBrush Beacon => beacon;
    public static IBrush Danger => danger;
    // Akzent als Schrift- und Rahmenfarbe (Werte neben Slidern, Fokusrahmen)
    public static IBrush Accent => accent;
    // Abgedunkelte Fläche über gesperrten Bereichen (Ladeanzeige)
    public static IBrush Overlay => overlay;
    // Das Logo ist hell gezeichnet; in hellen Themes liegt es deshalb auf einer dunklen Plakette
    public static IBrush LogoBackdrop => logoBackdrop;
    public static IBrush Water => water;

    static ThemeResources() => UpdateBrushes();

    // Unbekannte oder fehlende Namen (z. B. aus einem älteren UIState) ergeben das Standard-Theme
    public static ThemePalette Find(string? name) =>
        Themes.FirstOrDefault(theme => theme.Name == name) ?? Themes[0];

    // Wechselt das Theme zur Laufzeit: eigene Brushes, Ressourcen und Farbschema von SukiUI, Hell/Dunkel
    public static void ApplyTheme(string? name)
    {
        Current = Find(name);
        UpdateBrushes();
        if (Application.Current is { } application)
        {
            application.RequestedThemeVariant = Current.IsLight ? ThemeVariant.Light : ThemeVariant.Dark;
            ApplySukiOverrides(application.Resources);
            if (application.Styles.OfType<SukiTheme>().FirstOrDefault() is { } sukiTheme)
            {
                ApplySukiColorTheme(sukiTheme);
            }
        }

        ThemeChanged?.Invoke();
    }

    private static readonly Dictionary<string, SukiColorTheme> sukiColorThemes = new();

    // Buttons, Slider und Auswahlfarben von SukiUI in den Farben des Themes. Jedes Farbschema wird nur einmal
    // registriert, weil SukiUI keinen Namen doppelt annimmt.
    public static void ApplySukiColorTheme(SukiTheme sukiTheme)
    {
        if (!sukiColorThemes.TryGetValue(Current.Name, out var colorTheme))
        {
            colorTheme = new SukiColorTheme(Current.Name, Current.Primary, Current.Beacon);
            sukiTheme.AddColorTheme(colorTheme);
            sukiColorThemes[Current.Name] = colorTheme;
        }

        sukiTheme.ChangeColorTheme(colorTheme);
    }

    private static void UpdateBrushes()
    {
        deep.Color = Current.Deep;
        surface.Color = Current.Hull;
        raised.Color = Current.Raised;
        border.Color = Current.Seam;
        controlBorder.Color = Current.Rule;
        primaryText.Color = Current.Foam;
        secondaryText.Color = Current.Mist;
        beacon.Color = Current.Beacon;
        danger.Color = Current.Coral;
        accent.Color = Current.Seaglass;
        overlay.Color = Current.Deep;
        logoBackdrop.Color = Current.IsLight ? Current.Foam : Colors.Transparent;
        // Neue Sammlung statt geänderter Stopps, damit der Verlauf sicher neu gezeichnet wird
        water.GradientStops =
        [
            new GradientStop(Current.WaterTop, 0),
            new GradientStop(Current.Deep, 0.45),
            new GradientStop(Current.Abyss, 1)
        ];
    }

    // Bahnschrift ist bei Windows dabei und wirkt wie Gerätebeschriftung, nur für Überschriften
    public static readonly FontFamily DisplayFont = new("Bahnschrift, Segoe UI, sans-serif");

    public static TextBlock SectionTitle(string text) => new()
    {
        Text = text,
        FontFamily = DisplayFont,
        FontSize = 14,
        FontWeight = FontWeight.SemiBold,
        Foreground = PrimaryText
    };

    // Eingabefelder brauchen einen sichtbaren Rahmen (WCAG 1.4.11, mindestens 3:1) und einen deutlich
    // anderen Rahmen im Fokus, damit man bei Tastaturbedienung sieht, wo man ist.
    // Die Vorlagen von SukiUI ignorieren BorderBrush am Control selbst, deshalb wird der Rahmen in der Vorlage
    // gesetzt (/template/ Border). Textfelder mit der Klasse "Plain" (z. B. der Pfad rechts) bleiben rahmenlos.
    public const string PlainClass = "Plain";

    public static Styles CreateInputStyles()
    {
        Style For(Func<Selector?, Selector> control, IBrush border, double thickness) =>
            new(x => control(x).Template().OfType<Avalonia.Controls.Border>())
            {
                Setters =
                {
                    new Setter(Avalonia.Controls.Border.BorderBrushProperty, border),
                    new Setter(Avalonia.Controls.Border.BorderThicknessProperty, new Thickness(thickness))
                }
            };

        Selector TextInput(Selector? x) => x.OfType<TextBox>().Not(y => y.Class(PlainClass));
        var focus = Accent;
        return new Styles
        {
            For(TextInput, ControlBorder, 1),
            For(x => x.OfType<ComboBox>(), ControlBorder, 1),
            For(x => TextInput(x).Class(":focus-within"), focus, 2),
            For(x => x.OfType<ComboBox>().Class(":focus-within"), focus, 2)
        };
    }

    // Bei TextBox und NumericUpDown liegt der Rahmen von SukiUI so tief in der Vorlage, dass der Style oben
    // ihn nicht erreicht. Diese Felder bekommen deshalb einen eigenen Rahmen außen herum, der im Fokus aufleuchtet.
    public static Border Framed(Control input)
    {
        var frame = new Border
        {
            Child = input,
            Background = Raised,
            BorderBrush = ControlBorder,
            BorderThickness = new Thickness(1),
            [ThemedCorners.RadiusProperty] = 8d,
            Padding = new Thickness(1)
        };
        frame.AddHandler(Avalonia.Input.InputElement.GotFocusEvent, (_, _) =>
        {
            frame.BorderBrush = Accent;
            frame.BorderThickness = new Thickness(2);
            frame.Padding = new Thickness(0);
        });
        frame.AddHandler(Avalonia.Input.InputElement.LostFocusEvent, (_, _) =>
        {
            frame.BorderBrush = ControlBorder;
            frame.BorderThickness = new Thickness(1);
            frame.Padding = new Thickness(1);
        });
        return frame;
    }

    // Überschreibt die Grundfarben von SukiUI (sonst Grau), damit Eingabefelder, Popups und Listen
    // zum Theme passen; wird bei jedem Wechsel neu gesetzt. Application.Resources haben Vorrang vor den Ressourcen des SukiTheme.
    public static void ApplySukiOverrides(IResourceDictionary resources)
    {
        // Rundungen in den Vorlagen von SukiUI; entfernt, gelten wieder die Werte von SukiUI
        foreach (var key in new[] { "SmallCornerRadius", "MediumCornerRadius", "ControlCornerRadius" })
        {
            if (Current.Boxy)
            {
                resources[key] = new CornerRadius(0);
            }
            else
            {
                resources.Remove(key);
            }
        }

        resources["SukiBackground"] = DeepColor;
        resources["SukiStrongBackground"] = AbyssColor;
        resources["SukiLightBackground"] = RaisedColor;
        resources["SukiCardBackground"] = HullColor;
        resources["SukiPopupBackground"] = HullColor;
        resources["SukiDialogBackground"] = HullColor;
        resources["SukiGlassCardBackground"] = HullColor;
        resources["SukiGlassCardOpaqueBackground"] = HullColor;
        resources["SukiBorderBrush"] = SeamColor;
        resources["SukiLightBorderBrush"] = SeamColor;
        resources["SukiMediumBorderBrush"] = RuleColor;
        resources["SukiControlBorderBrush"] = RuleColor;
        resources["SukiMenuBorderBrush"] = SeamColor;
        resources["SukiText"] = FoamColor;
        resources["SukiLowText"] = MistColor;
        resources["SukiMuteText"] = MistColor;
    }
}
