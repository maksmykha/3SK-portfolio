using Avalonia.Controls;
using Avalonia.Layout;

namespace _3SK.UI;


public class MainScreen : UserControl
{
    public MainScreen(int val)
    {
        Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(24),
            Spacing = 12,
            Children =
            {
                new TextBlock
                {
                    Text = $"3SK {val}",
                    FontSize = 24
                },
                new TextBlock
                {
                    Text = "test 3SK"
                }
            }
        };
    }
}