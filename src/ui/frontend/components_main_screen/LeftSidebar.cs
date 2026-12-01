using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia;
using _3SK.CONTRACTS;

namespace _3SK.UI;
public class LeftSidebar : Sidebar
{
    private readonly UIState state;
    private readonly PathInputField pathInput;
    private readonly StackPanel featureList;
    private readonly TextBox neighbourCountInput;
    private readonly TextBlock validationMessage;
    private readonly TextBlock featureStatus;

    public event Action<VisualisationWeights>? WeightsChanged;

    public uint NearestNeighboursCount =>
        uint.TryParse(neighbourCountInput.Text, out var count) ? count : state.NearestNeighboursCount;

    public LeftSidebar(UIState state, Action<string> sampleRootChanged, Action requestPlotUpdate)
    {
        this.state = state;
        pathInput = new PathInputField(sampleRootChanged);
        featureList = new StackPanel { Spacing = 2 };
        neighbourCountInput = new TextBox
        {
            Text = state.NearestNeighboursCount.ToString(),
            PlaceholderText = "0 or a positive whole number"
        };
        featureStatus = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        validationMessage = new TextBlock { IsVisible = false };
        neighbourCountInput.TextChanged += (_, _) =>
        {
            var valid = uint.TryParse(neighbourCountInput.Text, out _);
            validationMessage.Text = valid ? string.Empty : "Enter 0 or a positive whole number.";
            validationMessage.IsVisible = !valid;
        };

        var updateButton = new Button
        {
            Content = "Update visualization",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        updateButton.Click += (_, _) =>
        {
            if (uint.TryParse(neighbourCountInput.Text, out _))
            {
                requestPlotUpdate();
            }
            else
            {
                validationMessage.Text = "Enter 0 or a positive whole number.";
                validationMessage.IsVisible = true;
            }
        };

        BuildFeatureControls();
        Child = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new Thickness(12),
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = "Sample folder", FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    pathInput,
                    new TextBlock { Text = "Feature weights", FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    featureList,
                    featureStatus,
                    new TextBlock { Text = "Nearest neighbours", FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    neighbourCountInput,
                    validationMessage,
                    updateButton
                }
            }
        };
    }

    public void SetSampleRoot(string path) => pathInput.SetPath(path);

    public void ApplyState(UIState updatedState)
    {
        state.VisualisationWeights = updatedState.VisualisationWeights;
        state.NearestNeighboursCount = updatedState.NearestNeighboursCount;
        neighbourCountInput.Text = updatedState.NearestNeighboursCount.ToString();
        BuildFeatureControls();
    }

    public VisualisationWeights GetWeights()
    {
        return new VisualisationWeights
        {
            Values = featureList.Children
                .OfType<FeatureControl>()
                .ToDictionary(control => control.FeatureName, control => control.Weight, StringComparer.Ordinal)
        };
    }

    private void BuildFeatureControls()
    {
        featureList.Children.Clear();
        featureStatus.Text = state.VisualisationWeights.Values.Count == 0
            ? "Feature definitions are not available yet."
            : string.Empty;
        featureStatus.IsVisible = state.VisualisationWeights.Values.Count == 0;
        foreach (var feature in state.VisualisationWeights.Values)
        {
            var control = new FeatureControl(feature.Key, feature.Value);
            control.WeightChanged += (_, _) => WeightsChanged?.Invoke(GetWeights());
            featureList.Children.Add(control);
        }
    }
}