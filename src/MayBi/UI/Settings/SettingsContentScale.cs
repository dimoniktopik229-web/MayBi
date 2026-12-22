using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private readonly ScaleTransform settingsContentTransform=new();
    private readonly TextBlock settingsScaleLabel=UI.Text("",12,SettingsTheme.Bone);
    private Button decreaseSettingsScale=null!,increaseSettingsScale=null!;

    private FrameworkElement InitializeSettingsContentScale(Grid body,Panel actions)
    {
        // Keep the shared title bar and its native hit-test area outside the transform.
        // At high zoom, let the body pan instead of squeezing the form behind the sidebar.
        var viewport=new ScrollViewer
        {
            Content=body,LayoutTransform=settingsContentTransform,Focusable=false,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,
            Style=null // The application template only supplies a vertical scrollbar.
        };
        body.MinWidth=MinimumSettingsWidth;
        body.SetBinding(WidthProperty,new Binding(nameof(ActualWidth)){Source=viewport});
        viewport.Loaded+=(_,_)=>
        {
            if(viewport.Template.FindName("PART_HorizontalScrollBar",viewport) is ScrollBar bar)
                bar.Style=null; // The shared track is vertical only.
        };

        Button StepButton(string symbol,string name,int direction)
        {
            var button=UI.CaptionButton(symbol,()=>StepSettingsContentScale(direction));
            UI.LocalizedName(button,name);
            button.ToolTip=Localization.Text(name);
            button.Width=28;button.MinHeight=28;button.Padding=new(0);button.Margin=new(0);
            return button;
        }
        decreaseSettingsScale=StepButton("−","Decrease settings content scale",-1);
        increaseSettingsScale=StepButton("+","Increase settings content scale",1);
        settingsScaleLabel.MinWidth=48;
        settingsScaleLabel.TextAlignment=TextAlignment.Center;
        settingsScaleLabel.TextWrapping=TextWrapping.NoWrap;
        settingsScaleLabel.ToolTip=Localization.Text("Settings content scale (Ctrl + mouse wheel)");
        var controls=UI.Row(decreaseSettingsScale,settingsScaleLabel,increaseSettingsScale);
        // One pill, as in the mockups, at the left of the bottom row.
        var pill=new Border{Child=controls,CornerRadius=new(16),Padding=new(3,1,3,1),Margin=new(0,0,14,0),HorizontalAlignment=HorizontalAlignment.Left,
            BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,VerticalAlignment=VerticalAlignment.Center};
        foreach(var button in new[]{decreaseSettingsScale,increaseSettingsScale}){button.Background=Brushes.Transparent;button.BorderThickness=new(0);}
        actions.Children.Insert(0,pill);

        // Consume the tunneling event before slider handlers and page scrolling, even at a limit.
        PreviewMouseWheel+=(_,e)=>
        {
            if((Keyboard.Modifiers&ModifierKeys.Control)==0||!Draft.SettingsWheelZoom)return;
            e.Handled=true;
            if(e.Delta!=0)StepSettingsContentScale(Math.Sign(e.Delta));
        };
        return viewport;
    }

    private void StepSettingsContentScale(int direction)
    {
        if(comparingSaved)return; // Draft is the saved settings while comparing: nothing may be edited.
        double next=Math.Clamp(Math.Round(Draft.SettingsContentScale+direction*.05,12),
            Settings.MinSettingsContentScale,Settings.MaxSettingsContentScale);
        if(next==Draft.SettingsContentScale)return;
        Draft.SettingsContentScale=next;
        Save();
    }

    private void RefreshSettingsContentScale()
    {
        double scale=Draft.SettingsContentScale;
        if(settingsContentTransform.ScaleX==scale && settingsScaleLabel.Text.Length!=0)return;
        settingsContentTransform.ScaleX=settingsContentTransform.ScaleY=scale;
        settingsSidebarTop.Width=SidebarWidth*scale;
        if(contentScaleDial!=null)contentScaleDial.Value=Math.Round(scale*100);
        settingsScaleLabel.Text=Localization.Format("{0:0} %",scale*100);
        decreaseSettingsScale.IsEnabled=scale>Settings.MinSettingsContentScale;
        increaseSettingsScale.IsEnabled=scale<Settings.MaxSettingsContentScale;
    }
}
