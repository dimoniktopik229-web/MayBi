using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;
namespace MayBi;
public sealed partial class SettingsWindow
{
    private Grid? settingsChromeFrame;
    private Border? settingsFooter;
    private FrameworkElement SettingsFrame(UIElement content)
    {
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.CanResize;UseLayoutRounding=true;
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=48,ResizeBorderThickness=new(6),CornerRadius=new(10),GlassFrameThickness=new(0),UseAeroCaptionButtons=false});
        var frame=new Grid();frame.RowDefinitions.Add(new(){Height=new GridLength(42)});frame.RowDefinitions.Add(new());
        settingsChromeFrame=frame;
        // The caption buttons share the top row with the Settings toolbar.
        var bar=CreateSettingsCaption(this);
        StateChanged+=(_,_)=>frame.Margin=WindowState==WindowState.Maximized?new Thickness(7):new Thickness(0);
        Grid.SetRowSpan(content,2);frame.Children.Add(content);frame.Children.Add(bar);return frame;
    }
    // The row that holds the window buttons. It has no background: its empty part lies over the Settings
    // toolbar (search, mode and preset buttons), and a transparent fill would swallow their hover and clicks
    // there, leaving only the strip below the row clickable. Dragging still works, because WindowChrome treats
    // any point that is not marked hit-test visible in chrome as the caption.
    internal static Grid SettingsCaptionRow()
    {
        var bar=new Grid{Background=null,VerticalAlignment=VerticalAlignment.Top,Height=42};
        bar.ColumnDefinitions.Add(new());bar.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        return bar;
    }
    internal static Grid CreateSettingsCaption(Window owner,bool trackState=true)
    {
        var bar=SettingsCaptionRow();
        var actions=new StackPanel{Orientation=Orientation.Horizontal};Grid.SetColumn(actions,1);bar.Children.Add(actions);
        Button Caption(string name,string data,Action action)
        {
            var button=UI.CaptionButton(name,action);button.Width=46;button.Height=42;button.MinHeight=42;button.Padding=new(0);button.Margin=new(0);button.Tag=new CornerRadius(0);button.Background=Brushes.Transparent;button.ToolTip=Localization.Text(name);
            button.Content=new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Stroke=SettingsTheme.Quiet,StrokeThickness=1.15,Width=11,Height=11,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            WindowChrome.SetIsHitTestVisibleInChrome(button,true);
            button.MouseEnter+=(_,_)=>button.Background=name=="Close Settings"&&!Accessibility.HighContrast
                ?UI.Brush("#B32632"):SettingsTheme.SelectionSurface;
            button.MouseLeave+=(_,_)=>button.Background=Brushes.Transparent;
            actions.Children.Add(button);
            return button;
        }
        Caption("Minimize Settings","M0,5 H10",()=>SystemCommands.MinimizeWindow(owner));
        var maximize=Caption("Maximize Settings","M0,0 H10 V10 H0 Z",()=>{if(owner.WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(owner);else SystemCommands.MaximizeWindow(owner);});
        if(trackState)owner.StateChanged+=(_,_)=>UI.LocalizedName(maximize,owner.WindowState==WindowState.Maximized?"Restore Settings":"Maximize Settings");
        Caption("Close Settings","M0,0 L10,10 M10,0 L0,10",()=>SystemCommands.CloseWindow(owner));
        return bar;
    }

}
