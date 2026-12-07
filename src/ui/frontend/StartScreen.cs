using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;

namespace _3SK.UI;


public class StartScreen : UserControl
{
    public event EventHandler<int>? OpenMainWinRequested;
    public StartScreen()
    {
        Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(24),
            Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                addTitle(),
                addPathInputField(),
                addButton(),
                
            }
        };
    }

    private TextBlock addTitle()
    {
        return new TextBlock
        {
            Text = "Select Your Sample Folder",
            FontSize = 24,
        };
    }

    private PathInputField addPathInputField()
    {
       return new PathInputField { Width = 350 };
    }

    private Button addButton()
    {
        int x = 10;

        var button = new Button { Content = "Start" };
        button.Click += (_, _) => OpenMainWinRequested?.Invoke(this, x);
        return button;
    }
}