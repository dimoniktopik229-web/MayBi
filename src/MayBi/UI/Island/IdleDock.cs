using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace MayBi;

public sealed partial class OverlayWindow
{
    private readonly bool idleDockReady;
    private readonly TextBlock idleDate=new(){FontSize=11,FontWeight=FontWeights.Medium,Foreground=UI.Muted,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.NoWrap,ClipToBounds=true,Visibility=Visibility.Collapsed};
    private DateTime idleDateDay;
    // "Quiet until 8:00" stands in the place of the clock while nothing else is on the closed island.
    private readonly StackPanel quietMark=new(){Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false,Visibility=Visibility.Collapsed};
    private string quietShown="";
    private bool ClockWanted=>!FeedbackVisible && !RecordingOnIsland && System.Linq.Enumerable.Any(app.Settings.Widgets,w=>w.Id=="clock" && w.Enabled);
    private void RefreshQuietMark()
    {
        var until=idleClosed && ClockWanted && app.Settings.NotificationDelivery!="Off"?NotificationPolicy.QuietUntil(app.Settings,DateTimeOffset.Now):null;
        quietMark.Visibility=until!=null?Visibility.Visible:Visibility.Collapsed;
        compactClock.Visibility=ClockWanted && until==null?Visibility.Visible:Visibility.Collapsed;
        if(until is not {} end)return;
        if(quietMark.Parent==null && compactClock.Parent is Grid header)
        {
            header.Children.Add(quietMark);
            // Spark's walk fades the clock; the mark in its place fades with it.
            quietMark.SetBinding(OpacityProperty,new System.Windows.Data.Binding(nameof(Opacity)){Source=compactClock});
        }
        quietMark.Background=compactClock.Background;
        var ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:ThemeInk.LightAt(compact)?ThemeInk.Remap(UI.Brush("#F2F3F5"),ThemeInk.Role.Ink):UI.Brush("#F2F3F5");
        double free=ClosedContentWidth-compact.Padding.Left-compact.Padding.Right,character=assistantHeaderSpace.Visibility==Visibility.Visible&&assistantHeaderSpace.Width>0?assistantHeaderSpace.Width:0;
        string key=free+"|"+character+"|"+end.ToString("t")+"|"+app.Settings.Clock24Hour+"|"+ink+"|"+Accessibility.TextScale+"|"+Localization.DisplayCulture.Name;
        if(key!=quietShown){quietShown=key;IslandPanelPresentation.PaintQuiet(quietMark,end,ink,app.Settings.Clock24Hour);}
        if(quietMark.Parent is not Grid row)return;
        var slot=ClosedClockLayout.Slot(app.Settings.ClosedClockPosition,true);IslandPanelPresentation.PlaceClosedClock(row,quietMark,slot);
        if(slot!=ClosedClockSlot.Center||assistantHeaderSpace.Visibility!=Visibility.Visible)return;
        // On a narrow island the middle would run under the character, so the mark is centered in what is left beside it.
        quietMark.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
        // "Quiet until 20:00" is a touch longer than the room beside the character: the words give way, not the character.
        double over=quietMark.DesiredSize.Width-(free-character);
        if(over>0&&quietMark.Children.Count==2&&quietMark.Children[1] is TextBlock words&&words.DesiredSize.Width>0)
        {
            words.FontSize*=Math.Max(.75,(words.DesiredSize.Width-over-1)/words.DesiredSize.Width);
            quietMark.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
        }
        if((free+quietMark.DesiredSize.Width)/2>free-character)quietMark.Margin=new(0,0,character,0);
    }
    private bool idleClosed;
    private double lastClosedWidth=double.NaN;
    private bool? idleLayoutState;
    private bool ClosedVoiceActivity=>app.Assistant.VoiceConnected || app.Assistant.Busy || app.Assistant.Desktop.Sharing;
    private bool IdleContent=>!FeedbackVisible && app.Notifications.Current==null && !ClosedVoiceActivity &&
        !(ClosedMediaActive) && !ClosedRowActive &&
        !(IslandClock("focus") && app.Session.Focus.Remaining(DateTimeOffset.UtcNow)>0) &&
        !(IslandClock("timer") && app.Session.Timer.Remaining(DateTimeOffset.UtcNow)>0);
    private double ClosedSurfaceWidth=>ClosedRecordingWidth;
    private double ClosedContentWidth=>ClosedClockLayout.ContentWidth(ClosedSurfaceWidth,expandedWidth,surface.Notch);
    private ClosedClockSlot? clockSlot;
    // Applies the Settings > Layout > Closed island clock position (see ClosedClockLayout for the rules).
    private void PlaceClosedClock()
    {
        var slot=ClosedClockLayout.Slot(app.Settings.ClosedClockPosition,idleClosed);
        // Beside a small value, such as the battery, the clock keeps its idle place on the left.
        if(app.Settings.ClosedClockPosition is not ("Left" or "Right" or "Center")&&ClosedContent is {Progress:null})slot=ClosedClockSlot.Leading;
        if(clockSlot!=slot && compactClock.Parent is Grid header)
        {
            clockSlot=slot;IslandPanelPresentation.PlaceClosedClock(header,compactClock,slot);
        }
        double inset=ClosedClockLayout.LeadingInset(slot,idleClosed,compactClock.Visibility==Visibility.Visible,Math.Max(compactClock.ActualWidth,compactClock.DesiredSize.Width));
        if(Math.Abs(activity.Margin.Left-inset)>.5){activity.Margin=new(inset,0,9,0);closedCover.Margin=new(inset,0,9,0);}
    }
    private string ClosedVoiceLabel=>app.Assistant.State switch
    {
        AssistantState.Listening=>"Listening",AssistantState.Thinking=>"Thinking…",AssistantState.Speaking=>"Speaking",AssistantState.Connecting=>"Connecting…",AssistantState.Error=>"Voice needs attention",_=>app.Assistant.Desktop.Sharing?"Screen sharing":"May Ai voice"
    };
    private string closedWeatherShown="";
    private void PaintClosedWeather(WeatherSnapshot weather)
    {
        string degrees=IslandPanelPresentation.ClosedDegrees(weather.Temperature);
        var ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:ThemeInk.LightAt(compact)?ThemeInk.Remap(UI.Brush("#E5E8ED"),ThemeInk.Role.Ink):UI.Brush("#E5E8ED");
        string key=weather.Code+"|"+weather.Day+"|"+degrees+"|"+ink+"|"+Accessibility.TextScale;
        if(key==closedWeatherShown&&idleDateDay==default)return;
        closedWeatherShown=key;idleDateDay=default;
        IslandPanelPresentation.PaintClosedWeather(idleDate,weather.Code,weather.Day,degrees,ink);
    }
    private void RefreshIdleDock()
    {
        if(!idleDockReady)return;
        idleClosed=IdleContent && !TuckRequested && !dockEditing;
        if(idleLayoutState!=idleClosed)
        {
            idleLayoutState=idleClosed;
            Accessibility.SetFontSize(compactClock,idleClosed?11:12);compactClock.FontWeight=idleClosed?FontWeights.Medium:FontWeights.Bold;
            if(idleClosed){activity.Visibility=closedTitleWave.Visibility=closedCover.Visibility=summary.Visibility=Visibility.Collapsed;}
            else summary.Visibility=closedTitleWave.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
            UpdateAmbientMotion();
        }
        RefreshQuietMark();PlaceClosedClock();
        if(idleClosed)summary.Visibility=Visibility.Collapsed;
        // Equal side clearance keeps the date on the dock's center, independent of the clock or character;
        // a centered clock takes the middle, so the date moves to the left edge.
        // The weather takes the date's place while it is switched on, at the edge across from the clock.
        var weather=app.Settings.WeatherOnClosed?app.Weather?.Saved(app.Settings):null;
        var side=clockSlot??ClosedClockSlot.Leading;
        double headerWidth=ClosedContentWidth-compact.Padding.Left-compact.Padding.Right,character=assistantHeaderSpace.Visibility==Visibility.Visible && assistantHeaderSpace.Width>0?assistantHeaderSpace.Width:0;
        var dateRoom=weather!=null?ClosedClockLayout.Weather(side,headerWidth,compactClock.ActualWidth,character,ClosedClockLayout.WeatherWidth(IslandPanelPresentation.ClosedDegrees(weather.Temperature),Accessibility.TextScale)):
            ClosedClockLayout.Date(side,headerWidth,compactClock.ActualWidth);
        if(weather!=null)IslandPanelPresentation.PlaceClosedWeather(idleDate,dateRoom,character);
        else{idleDate.Margin=new(0);idleDate.MaxWidth=dateRoom.MaxWidth;idleDate.HorizontalAlignment=dateRoom.Leading?HorizontalAlignment.Left:HorizontalAlignment.Center;idleDate.TextAlignment=dateRoom.Leading?TextAlignment.Left:TextAlignment.Center;}
        idleDate.Visibility=idleClosed && (app.Settings.ShowDate || weather!=null) && compactClock.Visibility==Visibility.Visible && dateRoom.Visible?Visibility.Visible:Visibility.Collapsed;
        if(idleDate.Visibility==Visibility.Visible && weather!=null)PaintClosedWeather(weather);
        else if(idleDate.Visibility==Visibility.Visible && idleDateDay!=DateTime.Today)
        {
            idleDateDay=DateTime.Today;
            System.Windows.Media.Brush DateInk(string color)=>Accessibility.HighContrast?SystemColors.WindowTextBrush:closedTextBacking!=null?ThemeInk.LightAt(compact)?ThemeInk.Remap(UI.Brush("#F2F3F5"),ThemeInk.Role.Ink):UI.Brush("#F2F3F5"):ThemeInk.LightAt(compact)?ThemeInk.Remap(UI.Brush(color),ThemeInk.Role.Ink):UI.Brush(color);
            IslandPanelPresentation.PaintClosedDate(idleDate,idleDateDay,DateInk);
        }
        compact.Width=ClosedContentWidth;assistantCharacterHost.Width=ClosedContentWidth;
        if(!expanded && !peeking && !userHidden && !TuckRequested && !dockEditing)
        {
            double target=ClosedSurfaceWidth;
            if(lastClosedWidth!=target || !motion.Active && Math.Abs(surface.SurfaceWidth-target)>.5)
            {lastClosedWidth=target;motion.Go(surface,IslandSurface.SurfaceWidthProperty,target,app.Settings.AnimationMs);WakeLiveRendering();}
        }
    }
}
