using Avalonia.Controls;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace audioDWTvisualisation;

public partial class DwtCoefficientsWindow : Window
{
    public DwtCoefficientsWindow()
    {
        InitializeComponent();
    }

    public DwtCoefficientsWindow(string sampleName, IReadOnlyList<double> coefficients)
        : this()
    {
        FileNameText.Text = sampleName;
        SummaryText.Text = $"Raw Haar DWT coefficients · {coefficients.Count:N0} values";
        CoefficientsText.Text = FormatCoefficients(coefficients);
    }

    private static string FormatCoefficients(IReadOnlyList<double> coefficients)
    {
        var builder = new StringBuilder(coefficients.Count * 20);
        for (var index = 0; index < coefficients.Count; index++)
        {
            builder.Append(index.ToString("D6", CultureInfo.InvariantCulture));
            builder.Append(": ");
            builder.AppendLine(coefficients[index].ToString("G10", CultureInfo.InvariantCulture));
        }

        return builder.ToString();
    }

    private void Close_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Close();
}