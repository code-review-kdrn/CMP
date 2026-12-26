using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace MusicPlayer.Controls;

public static class VisualTree
{
    /// <summary>안에 들어 있는 T를 찾는다. 아직 화면에 만들어지지 않았으면 null.</summary>
    public static T? Find<T>(this DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as T ?? child.Find<T>()) is { } found) return found;
        }
        return null;
    }
}
