using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// "Keep Start open": the button and the window edge both show the state.
internal sealed partial class CornerStartWindow
{
    private bool startPinned=>app.Settings.StartMenuKeepOpen;

    private void ToggleStartPin()
    {
        app.Settings.StartMenuKeepOpen=!app.Settings.StartMenuKeepOpen;
        if(!diagnostic)app.Store.Save("settings",app.Settings);
        RefreshPinButton();
    }

    private void RefreshPinButton()
    {
        var accent=ThemePalette.LiveAccentBrush(ThemeSurface.Start);
        if(startPinned){skin.Stroke=accent;skin.StrokeThickness=2.5;}
        else{skin.Stroke=CornerStartVisual.Line(MayFinderAppearance.Live);skin.StrokeThickness=1;}
        var button=pinStartButton;
        if(startHeader==null||button==null)return;
        // Upright and in the accent colour while pinned; tilted otherwise.
        var pin=StartLineIcons.Fixed("pin",FromDock?20:18,startPinned?accent:StartCards.Muted(MayFinderAppearance.Live));
        pin.RenderTransformOrigin=new(.5,.5);pin.RenderTransform=new RotateTransform(startPinned?-45:0);button.Content=pin;
        if(LogicalTreeHelper.GetParent(button) is Panel row)foreach(var other in row.Children)
            if(other is Button cross&&UI.Identity(cross)=="Collapse Start")cross.Visibility=startPinned&&!FromDock?Visibility.Visible:Visibility.Collapsed;
        button.ToolTip=Localization.Text(startPinned?"Pinned. Click to unpin":"Pin Start");
        var tint=Color.FromArgb(70,accent.Color.R,accent.Color.G,accent.Color.B);
        button.Background=startPinned?new SolidColorBrush(tint):Brushes.Transparent;ColorHeaderButtons();
        System.Windows.Automation.AutomationProperties.SetItemStatus(button,Localization.Text(startPinned?"Pinned":"Unpinned"));
    }
}
