using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia;
using Avalonia.Media;

namespace _3SK.UI;
public class RightSidebar : Sidebar
{
    public RightSidebar()
    {
        Child = new StackPanel
        {
            Children =
            {
                new TextBlock
                {
                    Text = "RightSidebar",
                    Margin = new Thickness(10)
                },
            }
        };
    }

}