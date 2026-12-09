using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;

namespace _3SK.UI;

// Eingabe, wie viele Pfeile zu den nächsten Nachbarn gezeichnet werden. Liegt in den Einstellungen der TopBar.
public class NeighbourCountInput : UserControl
{
    private readonly NumericUpDown input;
    private uint lastCount;
    private bool settingCount;

    // Meldet nur Änderungen durch den Nutzer, nicht SetCount
    public event Action<uint>? CountChanged;

    public uint Count =>
        decimal.TryParse(input.Text, input.ParsingNumberStyle, input.NumberFormat, out var count)
            ? (uint)Math.Clamp(count, input.Minimum, input.Maximum)
            : lastCount;

    public NeighbourCountInput(uint count)
    {
        input = new NumericUpDown
        {
            Minimum = 0,
            Increment = 1,
            FormatString = "0",
            ParsingNumberStyle = NumberStyles.Integer,
            ClipValueToMinMax = true,
            ShowButtonSpinner = true,
            Width = 84
        };
        AutomationProperties.SetName(input, "Nearest neighbours");
        input.ValueChanged += (_, _) =>
        {
            if (input.Value is { } value)
            {
                lastCount = (uint)value;
                // Die Nachbaranzahl wirkt sofort, ohne "Update visualization"; nicht beim Setzen von außen
                if (!settingCount)
                {
                    CountChanged?.Invoke(lastCount);
                }
            }
        };
        SetCount(count);
        Content = ThemeResources.Framed(input);
    }

    public void SetCount(uint count)
    {
        // Werte über 100 aus alten Einstellungen bleiben erhalten
        settingCount = true;
        try
        {
            input.Maximum = Math.Max(100u, count);
            input.Value = count;
        }
        finally
        {
            settingCount = false;
        }

        lastCount = count;
    }
}
