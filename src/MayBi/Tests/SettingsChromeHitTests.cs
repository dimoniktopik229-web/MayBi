using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class SettingsChromeHitTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value){if(!value)throw new InvalidOperationException("Settings chrome hit assertion failed.");}
        static bool Inside(DependencyObject? node,DependencyObject ancestor)
        {
            for(;node!=null;node=VisualTreeHelper.GetParent(node))if(ReferenceEquals(node,ancestor))return true;
            return false;
        }
        test("Settings caption row leaves the toolbar buttons under it clickable across their whole height",()=>
        {
            // Same layout as Settings: toolbar pills centred in the 56 px top row, window-button row laid over it.
            var toolbarButton=new Border{Width=120,Height=34,Background=Brushes.Transparent,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new(20,11,0,0)};
            var caption=SettingsWindow.SettingsCaptionRow();
            var windowButton=new Border{Width=46,Height=42,Background=Brushes.Transparent};
            Grid.SetColumn(windowButton,1);caption.Children.Add(windowButton);
            var frame=new Grid();
            frame.Children.Add(toolbarButton);frame.Children.Add(caption);
            frame.Measure(new Size(900,200));frame.Arrange(new Rect(0,0,900,200));
            foreach(double y in new[]{12.0,20,28,36,44})
                Assert(Inside(VisualTreeHelper.HitTest(frame,new Point(80,y))?.VisualHit,toolbarButton));
            Assert(Inside(VisualTreeHelper.HitTest(frame,new Point(880,20))?.VisualHit,windowButton));
            Assert(VisualTreeHelper.HitTest(frame,new Point(400,20))==null);
        });
    }
}
