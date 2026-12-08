using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;

namespace _3SK.UI;

// Farbpalette "Tiefsee": Die Map ist das Meer (oben heller, nach unten tiefer), die Samples sind Punkte darin,
// das ausgewÃ¤hlte Sample ist die Boje. Bernstein (Beacon) ist nur fÃ¼r Auswahl und Nachbarn reserviert, damit die
// Auswahl auch bei Tausenden Punkten sofort auffÃ¤llt. Feste Werte, weil die App nur im Dark Mode lÃ¤uft.
//
// Kontraste nach WCAG 2.2 AA (https://www.w3.org/TR/WCAG22/#contrast-minimum, #non-text-contrast):
// Text mindestens 4,5:1, Bedienelemente und Grafik mindestens 3:1. Gemessen:
// Foam/Hull 13,0  Mist/Hull 7,8  Mist/Raised 6,5  Rule/Raised 3,1  Seaglass/Deep 9,4  Beacon/Deep 10,4
// Coral/Hull 6,4  WeiÃŸ/Primary 5,5. Wer Farben Ã¤ndert, sollte diese Werte neu prÃ¼fen.
internal static class ThemeResources
{
    public static readonly Color AbyssColor = Color.Parse("#051729");
    public static readonly Color DeepColor = Color.Parse("#082036");
    public static readonly Color HullColor = Color.Parse("#0E2C4A");
    // Eingabefelder und ListeneintrÃ¤ge, eine Stufe heller als die FlÃ¤che
    public static readonly Color RaisedColor = Color.Parse("#14395C");
    // Dekorative Kanten von FlÃ¤chen; Rahmen von Bedienelementen nutzen Rule
    public static readonly Color SeamColor = Color.Parse("#24496B");
    public static readonly Color RuleColor = Color.Parse("#5A88AC");
    public static readonly Color FoamColor = Color.Parse("#EEF6FA");
    public static readonly Color MistColor = Color.Parse("#A8C4D8");
    public static readonly Color SeaglassColor = Color.Parse("#5BD3E6");
    public static readonly Color BeaconColor = Color.Parse("#FFC261");
    public static readonly Color CoralColor = Color.Parse("#FF8F80");
    // FÃ¼llfarbe gefÃ¼llter Buttons: dunkel genug fÃ¼r weiÃŸe Schrift
    public static readonly Color PrimaryColor = Color.Parse("#1A6FA3");

    public static IBrush Deep => new SolidColorBrush(DeepColor);
    public static IBrush Surface => new SolidColorBrush(HullColor);
    public static IBrush Raised => new SolidColorBrush(RaisedColor);
    public static IBrush Border => new SolidColorBrush(SeamColor);
    public static IBrush ControlBorder => new SolidColorBrush(RuleColor);
    public static IBrush PrimaryText => new SolidColorBrush(FoamColor);
    public static IBrush SecondaryText => new SolidColorBrush(MistColor);
    public static IBrush Beacon => new SolidColorBrush(BeaconColor);
    public static IBrush Danger => new SolidColorBrush(CoralColor);
    public static Color AccentColor => SeaglassColor;

    // Wasser wird nach unten dunkler: Verlauf fÃ¼r Fenster und Map
    public static IBrush Water => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#0B2A47"), 0),
            new GradientStop(DeepColor, 0.45),
            new GradientStop(AbyssColor, 1)
        }
    };

    // Bahnschrift ist bei Windows dabei und wirkt wie GerÃ¤tebeschriftung, nur fÃ¼r Ãœberschriften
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
        var focus = new SolidColorBrush(SeaglassColor);
        return new Styles
        {
            For(TextInput, ControlBorder, 1),
            For(x => x.OfType<ComboBox>(), ControlBorder, 1),
            For(x => TextInput(x).Class(":focus-within"), focus, 2),
            For(x => x.OfType<ComboBox>().Class(":focus-within"), focus, 2)
        };
    }

    // Bei TextBox und NumericUpDown liegt der Rahmen von SukiUI so tief in der Vorlage, dass der Style oben
    // ihn nicht erreicht. Diese Felder bekommen deshalb einen eigenen Rahmen auÃŸen herum, der im Fokus aufleuchtet.
    public static Border Framed(Control input)
    {
        var frame = new Border
        {
            Child = input,
            Background = Raised,
            BorderBrush = ControlBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(1)
        };
        frame.AddHandler(Avalonia.Input.InputElement.GotFocusEvent, (_, _) =>
        {
            frame.BorderBrush = new SolidColorBrush(SeaglassColor);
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

    // Ãœberschreibt die Grundfarben von SukiUI (sonst Grau), damit Eingabefelder, Popups und Listen
    // zur Tiefsee-Palette passen. Application.Resources haben Vorrang vor den Ressourcen des SukiTheme.
    public static void ApplySukiOverrides(IResourceDictionary resources)
    {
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
