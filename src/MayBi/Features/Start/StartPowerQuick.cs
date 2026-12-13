using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

// The one-click part of the power menu. Actions that lose open work wait a few
// seconds behind a Cancel button; the others run at once.
internal sealed partial class StartPowerView
{
    internal const int UndoSeconds=5;
    private Border? undoBanner;
    private TextBlock? undoText;

    private static bool LosesWork(StartPowerAction action)=>action is StartPowerAction.Shutdown or StartPowerAction.Restart
        or StartPowerAction.SignOut or StartPowerAction.UpdateShutdown or StartPowerAction.UpdateRestart;

    private FrameworkElement BuildQuickActions(StartPowerCapabilities capabilities,bool confirm,Action close,out UniformGrid updates)
    {
        var panel=new StackPanel();
        undoText=UI.Text("",12.5,MayFinderAppearance.Ink);undoText.VerticalAlignment=VerticalAlignment.Center;undoText.TextWrapping=TextWrapping.Wrap;Accessibility.Live(undoText);
        var undo=UI.CaptionButton("Undo power action",timer.Cancel,true);undo.Content=Localization.Text("Cancel");undo.Margin=new(8,0,0,0);undo.MinHeight=32;
        undo.Background=MayFinderAppearance.Ink;undo.Foreground=MayFinderAppearance.Light?Brushes.White:UI.Brush("#17191F");MayFinderAppearance.Preserve(undo);
        var row=new DockPanel();DockPanel.SetDock(undo,Dock.Right);row.Children.Add(undo);row.Children.Add(undoText);
        undoBanner=new Border{Child=row,Padding=new(12,8,8,8),CornerRadius=new(12),Background=MayFinderAppearance.Tile,BorderThickness=new(1),
            BorderBrush=ThemePalette.LiveAccentBrush(ThemeSurface.Start),Margin=new(0,0,0,10),Visibility=Visibility.Collapsed};
        panel.Children.Add(undoBanner);

        var actions=new List<StartPowerAction>{StartPowerAction.Shutdown,StartPowerAction.Restart,StartPowerAction.Sleep,StartPowerAction.Lock,StartPowerAction.SignOut};
        if(capabilities.Hibernate)actions.Add(StartPowerAction.Hibernate);
        var grid=new UniformGrid{Columns=3};
        foreach(var action in actions)
        {
            var button=QuickButton(action,confirm,close);
            if(action==StartPowerAction.Sleep&&!capabilities.Sleep){button.IsEnabled=false;button.ToolTip=Localization.Text("Sleep")+" · "+Localization.Text("Unavailable on this device");}
            grid.Children.Add(button);
        }
        panel.Children.Add(grid);
        updates=new UniformGrid{Columns=2,Visibility=capabilities.UpdateShutdown||capabilities.UpdateRestart?Visibility.Visible:Visibility.Collapsed};
        updates.Children.Add(QuickButton(StartPowerAction.UpdateShutdown,confirm,close));updates.Children.Add(QuickButton(StartPowerAction.UpdateRestart,confirm,close));
        panel.Children.Add(updates);
        return panel;
    }

    private Button QuickButton(StartPowerAction action,bool confirm,Action close)
    {
        bool armed=false;TextBlock caption=null!;
        var button=UI.CaptionButton(StartPower.Name(action),()=>{});
        button.Click+=(_,_)=>
        {
            if(!LosesWork(action)){close();timer.RunNow(action);return;}
            if(!confirm){timer.ScheduleDuration(action,TimeSpan.FromSeconds(UndoSeconds),DateTimeOffset.UtcNow);return;}
            if(!armed){armed=true;caption.Text=Localization.Text("Click again");button.BorderBrush=ThemePalette.LiveAccentBrush(ThemeSurface.Start);return;}
            timer.Cancel();close();timer.RunNow(action);
        };
        System.Windows.Automation.AutomationProperties.SetAutomationId(button,"StartPowerNow."+action);
        caption=new TextBlock{Text=Localization.Text(StartPower.Name(action)),FontSize=11,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,Margin=new(0,5,0,0)};
        var glyph=ActionGlyph(action,button);glyph.HorizontalAlignment=HorizontalAlignment.Center;
        button.Content=new StackPanel{Children={glyph,caption}};
        button.ToolTip=Localization.Text(StartPower.Name(action));button.MinHeight=62;button.Padding=new(4,8,4,6);button.Margin=new(2);button.Tag=new CornerRadius(12);
        button.Background=MayFinderAppearance.Tile;MayFinderAppearance.Preserve(button);
        button.MouseLeave+=(_,_)=>{if(armed&&!button.IsKeyboardFocused){armed=false;caption.Text=Localization.Text(StartPower.Name(action));button.ClearValue(Control.BorderBrushProperty);}};
        return button;
    }

    private bool UpdateUndoBanner()
    {
        bool pending=timer.Due!=null&&timer.DurationSeconds is >0 and <=UndoSeconds;
        if(undoBanner!=null)undoBanner.Visibility=pending?Visibility.Visible:Visibility.Collapsed;
        if(pending&&undoText!=null&&timer.Due is DateTimeOffset due)
            undoText.Text=Localization.Text(StartPower.Name(timer.Action))+" · "+Math.Max(0,(int)Math.Ceiling((due-DateTimeOffset.UtcNow).TotalSeconds))+" "+Localization.Text("sec");
        return pending;
    }
}
