using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia;
using Avalonia.Media;

namespace _3SK.UI;
public class LeftSidebar : Border
{
    public LeftSidebar()
    {
        Child = new StackPanel
        {
            Children = 
            {
                new PathInputField(),
                new FeatureControl("Fourier Analysis"),
                new FeatureControl("Length"),
            }
        };
    }

}