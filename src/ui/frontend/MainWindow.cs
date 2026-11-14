using Avalonia.Controls;

namespace _3SK.UI;

public partial class MainWindow
{
    private void InitializeFrontend()
    {
        Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(24),
            Spacing = 12,
            Children =
            {
                new TextBlock
                {
                    Text = "SimpleSampleSeaKing",
                    FontSize = 24
                },
                new TextBlock
                {
                    Text = "simply seek in the sea of samples like a king"
                }
            }
        };
    }
}
