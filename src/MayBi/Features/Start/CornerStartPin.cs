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
        // Upright and filled while pinned; tilted outline otherwise.
        button.Content=new System.Windows.Shapes.Path
        {
            Data=Geometry.Parse("M9,3 H17 M10,3 L10,9 7,12 V14 H19 V12 L16,9 V3 Z M13,14 V22"),Width=16,Height=18,Stretch=Stretch.Uniform,
            Stroke=startPinned?accent:MayFinderAppearance.Ink,Fill=startPinned?accent:Brushes.Transparent,StrokeThickness=1.6,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,
            RenderTransformOrigin=new(.5,.5),RenderTransform=new RotateTransform(startPinned?0:45)
        };
        button.ToolTip=Localization.Text(startPinned?"Pinned. Click to unpin":"Pin Start");
        var tint=Color.FromArgb(70,accent.Color.R,accent.Color.G,accent.Color.B);
        button.Background=startPinned?new SolidColorBrush(tint):Brushes.Transparent;
        System.Windows.Automation.AutomationProperties.SetItemStatus(button,Localization.Text(startPinned?"Pinned":"Unpinned"));
    }
}
