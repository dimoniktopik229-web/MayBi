using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

internal sealed class NamedTimersView : StackPanel
{
    private readonly App? app;
    private readonly StackPanel timers=new();
    private readonly Dictionary<Guid,TimerRow> rows=new();
    private readonly TextBox name=UI.Input("Timer name",""),minutes=UI.Input("Timer duration in minutes","5");
    private readonly TextBlock status=UI.Caption("",11,UI.Muted);
    private readonly CheckBox playSound=new(){IsChecked=true,Content=Localization.Text("Play timer sound")};
    private readonly Expander add;
    private bool subscribed;

    internal NamedTimersView(App? app)
    {
        this.app=app;
        Margin=new(0,9,0,2);
        UI.LocalizedName(this,"Named timers");
        var title=UI.Caption("Named timers",13);title.FontWeight=FontWeights.SemiBold;Children.Add(title);
        var list=UI.Scroll(timers);list.MaxHeight=192;list.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        list.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;Children.Add(list);
        name.MaxLength=NamedTimerSchedule.NameLimit;minutes.MaxLength=8;
        UI.LocalizedName(minutes,"New timer duration in minutes");UI.LocalizedName(playSound,"Play timer sound");
        var fields=new StackPanel{Margin=new(3,6,3,2)};
        fields.Children.Add(UI.Caption("Timer name",11,UI.Muted));fields.Children.Add(name);
        fields.Children.Add(UI.Caption("Duration · min",11,UI.Muted));fields.Children.Add(minutes);
        fields.Children.Add(playSound);
        fields.Children.Add(UI.CaptionButton("Start named timer",Start,true));
        var visibleRows=new ComboBox{ItemsSource=new[]{1,2,3},SelectedItem=app?.Session.NamedTimerVisibleRows??3,Margin=new(0,4,0,5)};
        UI.LocalizedName(visibleRows,"Visible timer rows");
        visibleRows.SelectionChanged+=(_,_)=>{if(app!=null&&visibleRows.SelectedItem is int count){app.Session.NamedTimerVisibleRows=count;app.SaveSession();}};
        fields.Children.Add(UI.Caption("Visible timer rows",11,UI.Muted));fields.Children.Add(visibleRows);
        var reminders=new CheckBox{IsChecked=app?.Session.DeferTimerRemindersWhileLocked??false,Content=Localization.Text("Timer reminders after unlock")};
        UI.LocalizedName(reminders,"Timer reminders after unlock");
        void SaveReminderChoice(object sender,RoutedEventArgs args){if(app==null)return;app.Session.DeferTimerRemindersWhileLocked=reminders.IsChecked==true;app.SaveSession();}
        reminders.Checked+=SaveReminderChoice;reminders.Unchecked+=SaveReminderChoice;
        fields.Children.Add(reminders);
        add=new Expander{Header=Localization.Text("Add named timer"),Content=fields,Margin=new(0,5,0,4)};
        UI.LocalizedName(add,"Add named timer");Children.Add(add);
        Accessibility.Live(status);Children.Add(status);
        foreach(var input in new[]{name,minutes})input.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){Start();args.Handled=true;}};
        Loaded+=(_,_)=>SyncSubscription();Unloaded+=(_,_)=>Unsubscribe();IsVisibleChanged+=(_,_)=>SyncSubscription();
        Refresh();
    }

    private void Start()
    {
        if(app==null)return;
        bool valid=(double.TryParse(minutes.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out double duration)||
            double.TryParse(minutes.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out duration))&&double.IsFinite(duration)&&duration>=.1&&duration<=1440;
        if(!valid){Accessibility.Announce(status,Localization.Text("Enter 0.1–1440 minutes."));minutes.Focus();return;}
        if(!app.TryStartNamedTimer(name.Text,duration*60,playSound.IsChecked==true))
        {
            string reason=app.Session.NamedTimers.Count>=NamedTimerSchedule.Limit?"No more named timers can be started.":"Enter a valid timer name.";
            Accessibility.Announce(status,Localization.Text(reason));return;
        }
        name.Clear();Accessibility.Announce(status,Localization.Text("Timer started"));name.Focus();
    }

    private void SyncSubscription()
    {
        if(app==null||!IsLoaded||!IsVisible){Unsubscribe();return;}
        if(subscribed)return;
        subscribed=true;app.Updated+=OnUpdate;Refresh();
    }
    private void Unsubscribe(){if(app==null||!subscribed)return;subscribed=false;app.Updated-=OnUpdate;}
    private void OnUpdate(){if(app!=null&&(app.CurrentUpdate&(RuntimeChange.Countdown|RuntimeChange.Settings))!=0)Refresh();}

    private void Refresh()
    {
        if(app==null)return;
        var now=DateTimeOffset.UtcNow;
        var active=app.Session.NamedTimers;
        bool restoreFocus=false;
        foreach(Guid id in rows.Keys.Where(id=>!active.Any(timer=>timer.Id==id)).ToArray())
        {
            var old=rows[id];restoreFocus|=old.Root.IsKeyboardFocusWithin;
            timers.Children.Remove(old.Root);rows.Remove(id);
        }
        foreach(var timer in active)
        {
            if(!rows.TryGetValue(timer.Id,out var row))
            {
                row=new(app,timer.Id);timers.Children.Add(row.Root);rows.Add(timer.Id,row);
            }
            row.Update(timer,now);
        }
        timers.Visibility=active.Count==0?Visibility.Collapsed:Visibility.Visible;
        if(restoreFocus)Keyboard.Focus(rows.Values.FirstOrDefault()?.Primary??(IInputElement)add);
    }

    private sealed class TimerRow
    {
        internal readonly DockPanel Root=new(){Margin=new(0,4,0,4)};
        internal readonly Button Primary;
        private readonly Button cancel,sound;
        private readonly TextBlock title=UI.Caption("",11),time=UI.Caption("",12);
        private readonly string id;

        internal TimerRow(App app,Guid timerId)
        {
            id=timerId.ToString("N");var buttons=new StackPanel{Orientation=Orientation.Horizontal};
            Primary=Icons.Button("pause",Localization.Text("Pause"),()=>app.ToggleNamedTimer(timerId),false,26);
            cancel=Icons.Button("x",Localization.Text("Cancel"),()=>app.CancelNamedTimer(timerId),false,26);
            sound=Icons.Button("volume",Localization.Text("Play timer sound"),()=>app.ToggleNamedTimerSound(timerId),false,26);
            foreach(var (button,action) in new[]{(Primary,"toggle"),(sound,"sound"),(cancel,"cancel")})
            {
                button.Margin=new(3,0,0,0);buttons.Children.Add(button);
                AutomationProperties.SetAutomationId(button,"named-timer:"+id+":"+action);
            }
            DockPanel.SetDock(buttons,Dock.Right);Root.Children.Add(buttons);
            var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
            time.FontWeight=FontWeights.SemiBold;Typography.SetNumeralAlignment(time,FontNumeralAlignment.Tabular);
            text.Children.Add(title);text.Children.Add(time);Root.Children.Add(text);
        }

        internal void Update(NamedTimerState timer,DateTimeOffset now)
        {
            if(title.Text!=timer.Caption){title.Text=timer.Caption;title.ToolTip=timer.Caption;}
            string value=timer.Clock.Display(now)+(timer.Clock.Running?"":" · "+Localization.Text("Paused"));
            if(time.Text!=value)time.Text=value;
            ButtonState(Primary,timer.Clock.Running?"Pause":"Resume",timer.Clock.Running?"pause":"play");
            ButtonState(sound,timer.PlaySound?"Mute timer":"Unmute timer",timer.PlaySound?"volume":"muted");
            ButtonState(cancel,"Cancel","x");

            void ButtonState(Button button,string label,string icon)
            {
                string caption=Localization.Text(label)+" · "+timer.Caption;
                if(AutomationProperties.GetName(button)==caption)return;
                UI.Named(button,caption);button.ToolTip=caption;Motion.Icon(button,icon,13);
            }
        }
    }
}
