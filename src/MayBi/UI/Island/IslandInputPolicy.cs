using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

// Native selectors/editors own their own navigation. Carousel shortcuts must not
// steal selection, text editing, scroll or keypad input from these controls.
internal static class IslandInputPolicy
{
    internal static DependencyObject? Parent(DependencyObject node)
        =>node is Visual or System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetParent(node)??LogicalTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node);
    private static bool SelectorNode(DependencyObject node)=>node is Selector or ListBoxItem or DatePicker or Calendar or MenuItem or ContextMenu;
    internal static bool SelectorOwnsInput(DependencyObject? source)
    {
        for(int depth=0;source!=null&&depth<256;depth++,source=Parent(source))
            if(SelectorNode(source))return true;
        return false;
    }
    internal static bool BlocksCarouselArrow(DependencyObject? source)
    {
        for(int depth=0;source!=null&&depth<256;depth++,source=Parent(source))
            if(SelectorNode(source)||source is TextBoxBase or PasswordBox or Slider or Thumb or ScrollBar)return true;
        return false;
    }
    internal static bool BlocksPointerGesture(DependencyObject? source)
    {
        for(int depth=0;source!=null&&depth<256;depth++,source=Parent(source))
            if(SelectorNode(source)||source is ButtonBase or TextBoxBase or PasswordBox or Slider or Thumb or ScrollBar or PeekSeekStrip)return true;
        return false;
    }
}
