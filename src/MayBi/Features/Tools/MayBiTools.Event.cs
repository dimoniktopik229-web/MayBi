using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace MayBi;

public sealed class MayBiEventState
{
    public string Name {get;set;}=Localization.Text("Break");
    public Countdown Countdown {get;set;}=new();
    public bool CompletionPending {get;set;}
}

internal static class EventCountdownText
{
    internal static string Format(double seconds){long total=(long)Math.Ceiling(Math.Max(0,seconds));return total>=3600?$"{total/3600}:{total/60%60:00}:{total%60:00}":$"{total/60:00}:{total%60:00}";}
}

internal sealed partial class MayBiTools
{
    private MayBiEventState eventState=new();
    private readonly DispatcherTimer eventTick=new(){Interval=TimeSpan.FromSeconds(1)};
    internal MayBiEventState EventState=>eventState;
    private void InitializeEventTools(){eventTick.Tick+=(_,_)=>EventChanged();RestoreEventState(App.DiagnosticMode?new():App.Store.Load<MayBiEventState>("tools-event"));}
    private void RestoreEventState(MayBiEventState state){eventTick.Stop();eventState=state;eventState.Countdown??=new();eventState.Name=string.IsNullOrWhiteSpace(eventState.Name)?"Event":eventState.Name[..Math.Min(80,eventState.Name.Length)];if(eventState.Countdown.Running&&!App.DiagnosticMode)eventTick.Start();EventChanged();}
    private void SaveEvent(){App.Store.Save("tools-event",eventState);}
    internal void StartEvent(string name,double seconds,DateTimeOffset now){if(!double.IsFinite(seconds)||seconds<1||seconds>86400*365)throw new ArgumentOutOfRangeException(nameof(seconds));eventState.Name=string.IsNullOrWhiteSpace(name)?"Event":name.Trim()[..Math.Min(80,name.Trim().Length)];eventState.Countdown.Start(seconds,now);eventState.CompletionPending=false;SaveEvent();if(!App.DiagnosticMode)eventTick.Start();EventChanged();}
    internal void PauseEvent(){eventState.Countdown.Pause(DateTimeOffset.UtcNow);eventTick.Stop();SaveEvent();EventChanged();}
    internal void ResumeEvent(){eventState.Countdown.Resume(DateTimeOffset.UtcNow);if(eventState.Countdown.Running&&!App.DiagnosticMode)eventTick.Start();SaveEvent();EventChanged();}
    internal void CancelEvent(){eventTick.Stop();eventState.Countdown.Reset();eventState.CompletionPending=false;SaveEvent();RemoveActivity("event-countdown");}
    private void EventChanged()
    {
        var now=DateTimeOffset.UtcNow;if(eventState.Countdown.Complete(now)){eventTick.Stop();eventState.CompletionPending=true;SaveEvent();RecordLocalActivity("event-finished");InsideNotice("event-complete",eventState.Name,"The event has arrived.");if(!App.DiagnosticMode)App.CountdownAudio.Play(App.Settings);}
        if(eventState.Countdown.Remaining(now)>0||eventState.CompletionPending)PublishActivity("event-countdown",eventState.Name,"timer",EventCountdownText.Format(eventState.Countdown.Remaining(now)),Localization.Text(eventState.CompletionPending?"Event reached":eventState.Countdown.Running?"Until an event":"Pause"),()=>OpenPage("tools-event"),CancelEvent,eventState.Countdown.Progress(now));
        else RemoveActivity("event-countdown");
    }
    private FrameworkElement EventPage(ToolPageNavigation? navigation = null)
    {
        bool compact=navigation!=null;
        var p=new StackPanel();var help=ToolText("This countdown only reminds you. It never runs power actions.",11,true);if(!compact)p.Children.Add(help);
        var name=UI.Input("Event name",eventState.Name,"For example, a meeting");p.Children.Add(name);
        var amount=UI.Input("Time until event","5","Duration");var unit=new ComboBox{ItemsSource=new[]{Localization.Text("Seconds"),Localization.Text("Minutes"),Localization.Text("Hours")},SelectedIndex=1,Margin=new(0,5,0,8)};UI.Named(unit,"Event duration unit");p.Children.Add(PrimaryRow(compact,amount,unit));
        var remaining=ToolText("",30);remaining.HorizontalAlignment=HorizontalAlignment.Center;p.Children.Add(remaining);var info=ToolText("",11,true);p.Children.Add(info);
        p.Children.Add(ToolButton("Start event countdown",()=>{if(!double.TryParse(amount.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double value)||value<=0){info.Text=Localization.Text("Enter a positive number.");return;}try{StartEvent(name.Text,value*(unit.SelectedIndex==0?1:unit.SelectedIndex==2?3600:60),DateTimeOffset.UtcNow);}catch(ArgumentOutOfRangeException){info.Text=Localization.Text("Choose a duration from one second to 365 days.");}}));
        var pause=ToolButton("Pause",()=>{if(eventState.Countdown.Running)PauseEvent();else ResumeEvent();});p.Children.Add(PrimaryRow(compact,pause,ToolButton("Cancel event",CancelEvent)));
        if(compact)p.Children.Add(PrimaryDetails(true,help));
        void Refresh(){remaining.Text=EventCountdownText.Format(eventState.Countdown.Remaining(DateTimeOffset.UtcNow));pause.Content=Localization.Text(eventState.Countdown.Running?"Pause":"Resume");pause.IsEnabled=eventState.Countdown.Remaining(DateTimeOffset.UtcNow)>0;info.Text=Localization.Text(eventState.CompletionPending?"The event has arrived.":eventState.Countdown.Running?"The countdown is shown beside the pet.":"The countdown is stopped or paused.");}
        p.Loaded+=(_,_)=>{Changed-=Refresh;Changed+=Refresh;Refresh();};p.Unloaded+=(_,_)=>Changed-=Refresh;Refresh();return p;
    }
    private void InsideNotice(string kind,string title,string detail,string? reason=null)=>App.Notifications.Post(App.Settings,new(kind,kind=="event-complete"?title:Localization.Text(title),Localization.Text(detail),null,"MayBi",Reason:reason),false,_=>{},DateTimeOffset.UtcNow,insideOnly:true);
    private void DisposeEventTools(){eventTick.Stop();if(eventState.Countdown.Running)SaveEvent();}
}
