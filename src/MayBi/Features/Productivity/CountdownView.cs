using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// A single state-driven action prevents accidentally restarting a running countdown.
// Uses the shared heartbeat only while visible; no private timer or render loop.
internal sealed class CountdownView : StackPanel
{
    private readonly App? app;
    private readonly Settings? draft;
    private readonly Countdown previewState=new();
    private Settings Preferences=>app?.Settings??draft!;
    private readonly bool focus;
    private readonly TextBlock digits=UI.Caption("",29), status=ReadableCaption("Ready"), hint=ReadableCaption(""), durationLabel=ReadableCaption("");
    private readonly List<TextBlock> secondaryLabels=new();
    private readonly ProgressRing progress=new();
    private readonly TextBox minutes, breaks;
    private readonly Button primary, reset;
    private readonly Button? dim;
    private bool syncing, subscribed;
    private int knownWork,knownRest;
    private Guid shownRun;
    private double shownDuration=-1;
    private Countdown State=>app is {} runtime?(focus?runtime.Session.Focus:runtime.Session.Timer):previewState;
    internal int Refreshes {get;private set;}
    internal bool Subscribed=>subscribed;

    internal CountdownView(App app,bool focus,bool heading=true):this(app,null,focus,heading){}
    internal CountdownView(Settings draft,bool focus,bool heading=true):this(null,draft,focus,heading){}

    private CountdownView(App? app,Settings? draft,bool focus,bool heading)
    {
        this.app=app;this.draft=draft;this.focus=focus;knownWork=Preferences.FocusMinutes;knownRest=Preferences.BreakMinutes;
        secondaryLabels.AddRange(new[]{status,hint,durationLabel});
        string id=focus?"focus":"timer";
        var header=new DockPanel{LastChildFill=true,Margin=new(0,0,0,9)};
        status.HorizontalAlignment=HorizontalAlignment.Right;DockPanel.SetDock(status,Dock.Right);header.Children.Add(status);
        if(heading){var title=UI.Heading(Localization.Text(focus?"Focus":"Timer"),13);title.FontWeight=FontWeights.SemiBold;header.Children.Add(title);}Children.Add(header);
        Typography.SetNumeralAlignment(digits,FontNumeralAlignment.Tabular);digits.FontWeight=FontWeights.Medium;digits.TextWrapping=TextWrapping.NoWrap;digits.HorizontalAlignment=HorizontalAlignment.Center;
        progress.Accent(focus);UI.Named(progress,focus?"Focus session progress":"Timer progress");
        var instrument=new Grid{Margin=new(0,4,0,14)};instrument.Children.Add(progress);
        var center=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,IsHitTestVisible=false};center.Children.Add(digits);durationLabel.HorizontalAlignment=HorizontalAlignment.Center;durationLabel.Margin=new(0,4,0,0);center.Children.Add(durationLabel);instrument.Children.Add(center);Children.Add(instrument);
        minutes=UI.Input(focus?"Focus minutes":"Timer duration in minutes",focus?Preferences.FocusMinutes.ToString(CultureInfo.CurrentCulture):"5",focus?"1–240 minutes. Reset the session to change its duration.":"0.1–1440 minutes. Reset the timer to change its duration.");
        breaks=UI.Input("Break minutes",Preferences.BreakMinutes.ToString(CultureInfo.CurrentCulture),"1–120 minutes. Reset the session to change its duration.");
        var fields=new Grid();fields.ColumnDefinitions.Add(new());
        if(focus)fields.ColumnDefinitions.Add(new());
        fields.Children.Add(Field(focus?"Focus · min":"Duration · min",minutes));
        if(focus){var field=Field("Break · min",breaks);field.Margin=new(8,0,0,0);Grid.SetColumn(field,1);fields.Children.Add(field);}
        primary=UI.CaptionButton("Start",Activate,true);AutomationProperties.SetAutomationId(primary,id+"-primary");
        reset=UI.CaptionButton("Reset",()=>{if(app is {} runtime)runtime.ChangePetCountdown(State,State.Reset);else State.Reset();app?.SaveSession();Refresh();});UI.Named(reset,Localization.Text(focus?"Reset focus":"Reset timer"));AutomationProperties.SetAutomationId(reset,id+"-reset");
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,0,0,18)};
        foreach(var button in new[]{primary,reset}){button.Width=button.Height=36;button.MinHeight=36;button.Margin=new(0);button.Padding=new(9);button.Tag=new CornerRadius(18);button.ToolTip=Localization.Text("Tab to select; Space or Enter to activate");}
        primary.Margin=new(0,0,12,0);reset.Background=Brushes.Transparent;reset.Foreground=UI.Muted;reset.BorderThickness=new(1);reset.BorderBrush=UI.Brush("#3C4048");reset.Content=Icons.Create("reset",17,UI.Muted);actions.Children.Add(primary);actions.Children.Add(reset);
        if(focus)
        {
            // Dims everything except the window in front; the shade itself lives in FocusDimController.
            dim=UI.CaptionButton("Dim other windows",()=>{app?.FocusDim?.Toggle();Refresh();});AutomationProperties.SetAutomationId(dim,id+"-dim");
            dim.Width=dim.Height=36;dim.MinHeight=36;dim.Margin=new(12,0,0,0);dim.Padding=new(9);dim.Tag=new CornerRadius(18);dim.BorderThickness=new(1);
            dim.IsEnabled=app?.FocusDim!=null;actions.Children.Add(dim);
        }
        Children.Add(actions);
        Children.Add(fields);hint.MinHeight=20;hint.Margin=new(0,10,0,0);hint.VerticalAlignment=VerticalAlignment.Top;Children.Add(hint);
        if(!focus)Children.Add(new NamedTimersView(app));
        foreach(var input in new[]{minutes,breaks})
        {
            input.TextChanged+=(_,_)=>{if(!syncing)Refresh();};
            input.LostKeyboardFocus+=(_,_)=>CommitPreferences();
            input.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter){CommitPreferences();e.Handled=true;}};
        }
        Loaded+=(_,_)=>Subscribe();Unloaded+=(_,_)=>Unsubscribe();
        IsVisibleChanged+=(_,_)=>{if(IsVisible)Subscribe();else Unsubscribe();};
        Refresh();
    }

    private static TextBlock ReadableCaption(string caption)
    {
        var text=UI.Caption(caption,12,IslandCaptionInk.Secondary(false,false));text.FontWeight=FontWeights.Medium;return text;
    }
    private StackPanel Field(string label,TextBox input)
    {
        var panel=new StackPanel();var text=ReadableCaption(label);secondaryLabels.Add(text);text.Margin=new(0,0,0,7);panel.Children.Add(text);
        input.MinHeight=32;input.MinHeight=32;input.FontSize=12;input.MaxLength=8;input.Padding=new(0,5,0,5);input.Margin=new(0);input.BorderThickness=new(0);input.Background=Brushes.Transparent;input.HorizontalContentAlignment=HorizontalAlignment.Center;
        input.GotKeyboardFocus+=(_,_)=>input.SelectAll();
        double maximum=label.StartsWith("Break")?120:label.StartsWith("Focus")?240:1440;
        var controls=new Grid();controls.ColumnDefinitions.Add(new(){Width=new GridLength(28)});controls.ColumnDefinitions.Add(new());controls.ColumnDefinitions.Add(new(){Width=new GridLength(28)});
        Grid.SetColumn(input,1);controls.Children.Add(input);
        void Step(int direction){if(double.TryParse(input.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out double value)){input.Text=Math.Clamp(value+direction,label.StartsWith("Duration")?.1:1,maximum).ToString("0.###",CultureInfo.CurrentCulture);}}
        foreach(int direction in new[]{-1,1})
        {
            var button=Icons.Button(direction<0?"minus":"plus",(direction<0?"Decrease ":"Increase ")+label,()=>Step(direction),false,28);button.Content=Icons.Create(direction<0?"minus":"plus",12,UI.Muted);button.Margin=new(0);button.Padding=new(7);button.Background=Brushes.Transparent;
            button.SetBinding(IsEnabledProperty,new System.Windows.Data.Binding("IsEnabled"){Source=input});Grid.SetColumn(button,direction<0?0:2);controls.Children.Add(button);
        }
        var well=new Border{BorderThickness=new(1),CornerRadius=new(10),Child=controls};well.SetResourceReference(Border.BackgroundProperty,"ControlFill");well.SetResourceReference(Border.BorderBrushProperty,"ControlBorder");panel.Children.Add(well);return panel;
    }

    private void Subscribe(){if(app==null || !IsLoaded || !IsVisible || subscribed)return;app.Updated+=OnUpdate;subscribed=true;Refresh();}
    private void Unsubscribe(){if(app==null || !subscribed)return;app.Updated-=OnUpdate;subscribed=false;}
    private void OnUpdate(){if(app!=null&&(app.CurrentUpdate & (RuntimeChange.Countdown|RuntimeChange.Settings))!=0)Refresh();}
    private bool Valid(out double seconds,out int work,out int rest)
    {
        seconds=0;work=rest=0;
        if(!focus)return (double.TryParse(minutes.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out var n) || double.TryParse(minutes.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out n)) && double.IsFinite(n) && n>=.1 && n<=1440 && (seconds=n*60)>0;
        bool valid=int.TryParse(minutes.Text,out work) && work>=1 && work<=240 && int.TryParse(breaks.Text,out rest) && rest>=1 && rest<=120;seconds=work*60;return valid;
    }
    private void CommitPreferences()
    {
        if(app==null || !focus || State.Remaining(DateTimeOffset.UtcNow)>0 || !Valid(out _,out int work,out int rest))return;
        if(app.Settings.FocusMinutes==work && app.Settings.BreakMinutes==rest)return;
        app.Settings.FocusMinutes=work;app.Settings.BreakMinutes=rest;app.ChangeSettings();
    }
    private void Activate()
    {
        if(app==null)return;
        var now=DateTimeOffset.UtcNow;
        app.ChangePetCountdown(State,()=>
        {
        if(State.Running)State.Pause(now);
        else if(State.Remaining(now)>0)State.Resume(now);
        else
        {
            if(!Valid(out double seconds,out _,out _)){Refresh();minutes.Focus();return;}
            CommitPreferences();State.Start(seconds,now,focus?"work":"");
        }
        });
        app.SaveSession();Refresh();
    }
    private void PaintDim()
    {
        if(dim==null)return;
        bool on=app?.FocusDim?.IsOn==true;
        string state=on?"On":"Off";
        if(AutomationProperties.GetItemStatus(dim)==state&&dim.Content!=null)return;
        var accent=new SolidColorBrush(CursorController.Accent(Preferences));
        dim.Background=on?accent:Brushes.Transparent;dim.BorderBrush=on?accent:UI.Brush("#3C4048");
        dim.Content=Icons.Create("focus-dim",17,on?Brushes.Black:UI.Muted);
        AutomationProperties.SetItemStatus(dim,state);
        AutomationProperties.SetName(dim,Localization.Text(on?"Stop dimming other windows":"Dim other windows"));
        dim.ToolTip=Localization.Text(on?"Stop dimming other windows":"Dim other windows")+" · "+(Preferences.FocusDimHotkeyEnabled?Preferences.FocusDimHotkeyModifiers+"+"+Preferences.FocusDimHotkeyKey:Localization.Text("Focus dimming"));
    }
    private void Refresh()
    {
        if(Window.GetWindow(this)?.WindowState==WindowState.Minimized)return;
        Refreshes++;var now=DateTimeOffset.UtcNow;var state=State;double remaining=state.Remaining(now);bool active=remaining>0, completed=!active && state.DurationSeconds>0;
        if(!focus && state.DurationSeconds>0 && (shownRun!=state.RunId || shownDuration!=state.DurationSeconds))
        {
            syncing=true;minutes.Text=(state.DurationSeconds/60).ToString("0.###",CultureInfo.CurrentCulture);syncing=false;
            shownRun=state.RunId;shownDuration=state.DurationSeconds;
        }
        // External preference changes update only unfocused editors; typing and selection survive heartbeats.
        if(focus && !active && !syncing)
        {
            syncing=true;
            if(knownWork!=Preferences.FocusMinutes && !minutes.IsKeyboardFocusWithin && minutes.Text==knownWork.ToString(CultureInfo.CurrentCulture))minutes.Text=Preferences.FocusMinutes.ToString(CultureInfo.CurrentCulture);
            if(knownRest!=Preferences.BreakMinutes && !breaks.IsKeyboardFocusWithin && breaks.Text==knownRest.ToString(CultureInfo.CurrentCulture))breaks.Text=Preferences.BreakMinutes.ToString(CultureInfo.CurrentCulture);
            knownWork=Preferences.FocusMinutes;knownRest=Preferences.BreakMinutes;syncing=false;
        }
        bool valid=Valid(out double seconds,out _,out _);
        digits.Text=active || completed?state.Display(now):Countdown.FormatSeconds(valid?seconds:0);
        Accessibility.Announce(status,Localization.Text(active?(state.Running?(focus?(state.Phase=="break"?"Break":"Focusing"):"Running"):"Paused"):completed?"Complete":"Ready"));
        string action=state.Running?"Pause":active?"Resume":"Start";
        if(AutomationProperties.GetItemStatus(primary)!=action){primary.Content=Icons.Create(state.Running?"pause":"play",17,ThemeInk.OnAccent);AutomationProperties.SetItemStatus(primary,action);}
        AutomationProperties.SetName(primary,Localization.Text(state.Running?(focus?"Pause focus":"Pause timer"):active?(focus?"Resume focus":"Resume timer"):(focus?"Start focus":"Start")));
        primary.IsEnabled=active || valid;reset.IsEnabled=active || completed;
        minutes.IsEnabled=breaks.IsEnabled=!active;
        if(dim!=null)PaintDim();
        progress.Value=active || completed?state.Progress(now):0;
        progress.Accent(focus && state.Phase!="break");
        durationLabel.Text=active || completed?Localization.Text("of ")+(state.DurationSeconds/60).ToString("0.#",CultureInfo.CurrentCulture)+Localization.Text(" min"):focus?Localization.Text("Focus · ")+minutes.Text+Localization.Text(" min"):Localization.Text("of ")+minutes.Text+Localization.Text(" min");
        hint.Text=!active && !valid?Localization.Text(focus?"Use 1–240 focus and 1–120 break minutes.":"Enter 0.1–1440 minutes."):completed?Localization.Text("Time is up."):focus?Localization.Format("{0} min break after focus.",breaks.Text):"";
        // Status and duration are essential information, even when secondary to
        // the large digits. Use the existing glass halo and avoid text plates.
        bool light=IslandCaptionInk.Light(Preferences),glass=IslandCaptionInk.Glass(Preferences),invalid=!active&&!valid;
        var normal=IslandCaptionInk.Secondary(light,glass);
        var effect=glass&&!(app==null?MonitoringPolicy.SimplifyEffects(Preferences):Motion.SimplifyEffects)?QuickAccessView.InlineSecondaryGlassInk:null;
        foreach(var text in secondaryLabels)
        {
            var ink=ReferenceEquals(text,hint)&&invalid?IslandCaptionInk.Warning(light):normal;
            if(!Equals(text.Foreground,ink))text.Foreground=ink;
            if(!ReferenceEquals(text.Effect,effect))text.Effect=effect;
        }
    }
}
