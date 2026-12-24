using System;
using System.Linq;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MayBi;

internal enum StartPowerAction { Shutdown,Restart,Sleep,Hibernate,UpdateShutdown,UpdateRestart,Lock,SignOut }
internal enum StartPowerUnit { Seconds,Minutes,Hours }
internal static class StartPowerDuration
{
    internal static bool TryParse(string value,StartPowerUnit unit,out TimeSpan duration)
    {
        duration=TimeSpan.Zero;if(!int.TryParse(value,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out int amount)||amount<0)return false;
        long seconds=(long)amount*(unit==StartPowerUnit.Hours?3600:unit==StartPowerUnit.Minutes?60:1);if(seconds>86400)return false;duration=TimeSpan.FromSeconds(seconds);return true;
    }
}
internal static class StartPower
{
    internal static string Name(StartPowerAction action)=>action switch{StartPowerAction.Shutdown=>"Shut down",StartPowerAction.Restart=>"Restart",StartPowerAction.Sleep=>"Sleep",StartPowerAction.Hibernate=>"Hibernate",StartPowerAction.UpdateShutdown=>"Update and shut down",StartPowerAction.Lock=>"Lock",StartPowerAction.SignOut=>"Sign out",_=>"Update and restart"};
    internal static uint Flags(StartPowerAction action)=>action switch{StartPowerAction.Shutdown=>8,StartPowerAction.Restart=>4,StartPowerAction.UpdateShutdown=>8|64,StartPowerAction.UpdateRestart=>4|64,_=>0};
    internal static bool UpdatesPending=>StartPowerUpdates.Cached;
    internal static void Execute(StartPowerAction action)
    {
        if(action==StartPowerAction.Lock){if(!LockWorkStation())throw new Win32Exception(Marshal.GetLastWin32Error());return;}
        // Not forced: apps with unsaved work can still stop the sign-out.
        if(action==StartPowerAction.SignOut){if(!ExitWindowsEx(0,0x80000000))throw new Win32Exception(Marshal.GetLastWin32Error());return;}
        EnableShutdownPrivilege();
        if(action is StartPowerAction.Sleep or StartPowerAction.Hibernate){if(!SetSuspendState(action==StartPowerAction.Hibernate,false,false))throw new Win32Exception(Marshal.GetLastWin32Error());return;}
        uint error=InitiateShutdown(null,null,0,Flags(action),0x80000000);if(error!=0)throw new Win32Exception((int)error);
    }
    private static void EnableShutdownPrivilege()
    {
        if(!OpenProcessToken(GetCurrentProcess(),0x20|8,out var token))throw new Win32Exception(Marshal.GetLastWin32Error());
        try{if(!LookupPrivilegeValue(null,"SeShutdownPrivilege",out var luid))throw new Win32Exception(Marshal.GetLastWin32Error());var privileges=new TokenPrivileges{Count=1,Luid=luid,Attributes=2};if(!AdjustTokenPrivileges(token,false,ref privileges,0,IntPtr.Zero,IntPtr.Zero)||Marshal.GetLastWin32Error()!=0)throw new Win32Exception(Marshal.GetLastWin32Error());}finally{CloseHandle(token);}
    }
    [StructLayout(LayoutKind.Sequential)]private struct Luid{internal uint Low;internal int High;}
    [StructLayout(LayoutKind.Sequential)]private struct TokenPrivileges{internal uint Count;internal Luid Luid;internal uint Attributes;}
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,EntryPoint="InitiateShutdownW")]private static extern uint InitiateShutdown(string? machine,string? message,uint grace,uint flags,uint reason);
    [DllImport("kernel32.dll")]private static extern IntPtr GetCurrentProcess();
    [DllImport("user32.dll",SetLastError=true)]private static extern bool LockWorkStation();
    [DllImport("user32.dll",SetLastError=true)]private static extern bool ExitWindowsEx(uint flags,uint reason);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
    [DllImport("advapi32.dll",SetLastError=true)]private static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]private static extern bool LookupPrivilegeValue(string? system,string name,out Luid luid);
    [DllImport("advapi32.dll",SetLastError=true)]private static extern bool AdjustTokenPrivileges(IntPtr token,bool disable,ref TokenPrivileges state,uint length,IntPtr previous,IntPtr returned);
    [DllImport("powrprof.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.U1)]private static extern bool SetSuspendState([MarshalAs(UnmanagedType.U1)]bool hibernate,[MarshalAs(UnmanagedType.U1)]bool force,[MarshalAs(UnmanagedType.U1)]bool disableWake);
}
public sealed partial class SessionState
{
    public SavedPowerTimer? PowerTimer {get;set;}
}
public sealed record SavedPowerTimer(string Action,DateTimeOffset Due,double Seconds,DateTimeOffset Logon)
{
    // A timer belongs to the sign-in it was set in: after the PC was off it must not turn the PC off again.
    // The uptime can't tell that, because Fast Startup keeps it running through a shutdown.
    internal static readonly TimeSpan Grace=TimeSpan.FromMinutes(1),Late=TimeSpan.FromMinutes(10);
    // How long is left, or nothing when the timer is out of date. One that ran out while MayBi restarted gets a last minute.
    internal TimeSpan? Remaining(DateTimeOffset now,DateTimeOffset? logon)
    {
        if(logon is not {} signedIn||(signedIn-Logon).Duration()>TimeSpan.FromSeconds(1)||!Enum.TryParse<StartPowerAction>(Action,out var action)||!Enum.IsDefined(action))return null;
        var left=Due-now;if(left>TimeSpan.FromDays(1)||left<-Late)return null;
        return left>Grace?left:Grace;
    }
}
internal sealed class StartPowerTimer:IDisposable
{
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    private readonly Action<StartPowerAction> execute;
    private readonly Action<Exception> error;
    private readonly Func<string>? appearanceChoice;
    private readonly Func<int>? rareChance;
    internal PowerReactionSession Reactions {get;}
    internal DateTimeOffset? Due {get;private set;}
    internal double DurationSeconds {get;private set;}
    internal StartPowerAction Action {get;private set;}
    internal event Action? Changed;
    internal StartPowerTimer(Action<StartPowerAction> execute,Action<Exception> error,Func<int,int>? random=null,Func<string>? appearanceChoice=null,Func<int>? rareChance=null){this.rareChance=rareChance;this.appearanceChoice=appearanceChoice;Reactions=new(random);this.execute=execute;this.error=error;timer.Tick+=(_,_)=>Tick(DateTimeOffset.UtcNow);}
    internal void Schedule(StartPowerAction action,int minutes,DateTimeOffset now,bool automatic=true)
    {
        if(minutes<0||minutes>1440)throw new ArgumentOutOfRangeException(nameof(minutes));
        ScheduleDuration(action,TimeSpan.FromMinutes(minutes),now,automatic);
    }
    internal void ScheduleDuration(StartPowerAction action,TimeSpan duration,DateTimeOffset now,bool automatic=true)
    {if(duration<TimeSpan.Zero||duration>TimeSpan.FromDays(1))throw new ArgumentOutOfRangeException(nameof(duration));Cancel();Action=action;DurationSeconds=duration.TotalSeconds;Reactions.Begin(duration,now,appearanceChoice?.Invoke()??"Auto",rareChance?.Invoke()??15);Due=now+duration;if(automatic)timer.Start();Changed?.Invoke();Tick(now);}
    internal SavedPowerTimer? Saved(DateTimeOffset? logon)=>Due is {} due&&logon is {} signedIn?new(Action.ToString(),due,DurationSeconds,signedIn):null;
    internal bool Resume(SavedPowerTimer? saved,DateTimeOffset now,DateTimeOffset? logon,bool automatic=true)
    {
        if(saved?.Remaining(now,logon) is not {} left)return false;
        ScheduleDuration(Enum.Parse<StartPowerAction>(saved.Action),left,now,automatic);
        DurationSeconds=Math.Max(saved.Seconds,left.TotalSeconds);Changed?.Invoke();return true;
    }
    internal void Tick(DateTimeOffset now){if(Due is not DateTimeOffset due||now<due){Changed?.Invoke();return;}var action=Action;Cancel();try{execute(action);}catch(Exception ex){error(ex);}}
    internal void RunNow(StartPowerAction action){try{execute(action);}catch(Exception ex){error(ex);}}
    internal void Cancel(){timer.Stop();Reactions.Clear();Due=null;Changed?.Invoke();}
    public void Dispose(){timer.Stop();Due=null;Changed=null;}
}
internal sealed partial class StartPowerView:Border,IDisposable
{
    private readonly StartPowerTimer timer;
    private readonly Action update;
    private readonly DispatcherTimer availabilityTimer=new(){Interval=TimeSpan.FromSeconds(15)};
    internal ScrollViewer OptionsScroll {get;}
    private bool disposed,refreshing;
    private static readonly DependencyProperty TooltipConfiguredProperty=DependencyProperty.RegisterAttached("TooltipConfigured",typeof(bool),typeof(StartPowerView),new PropertyMetadata(false));
    internal event Action? ContentChanged;
    internal StartPowerView(StartPowerTimer timer,StartPowerAction initial,Action closeAction,StartPowerCapabilities? fixture=null,bool confirm=false,bool showTimer=true)
    {
        this.timer=timer;Padding=new(14);Background=Brushes.Transparent;Focusable=true;
        // Reserve the header and primary action before offering remaining height
        // to options. A short drop must never expose only a sliver of its action.
        var layout=new Grid();layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new());layout.RowDefinitions.Add(new(){Height=GridLength.Auto});Child=layout;
        var body=new StackPanel{Margin=new(0,0,0,6)};var scroll=OptionsScroll=UI.Scroll(body);scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;Grid.SetRow(scroll,1);layout.Children.Add(scroll);
        // The options viewport can be short in an upper corner. Always expose
        // its thin scrollbar when there is overflow so a clipped next row is
        // an invitation to scroll, not an apparently broken control.
        ScrollChrome.SetEnabled(scroll,false);scroll.Loaded+=(_,_)=>{scroll.ApplyTemplate();if(scroll.Template.FindName("PART_VerticalScrollBar",scroll) is System.Windows.Controls.Primitives.ScrollBar bar)bar.Opacity=.8;};
        var footer=new StackPanel{Margin=new(0,10,0,0)};Grid.SetRow(footer,2);layout.Children.Add(footer);footer.SizeChanged+=(_,_)=>ContentChanged?.Invoke();
        var header=new DockPanel{Margin=new(0,0,0,12)};var close=Icons.Button("x","Close",closeAction,false,26);close.Content=Icons.Create("x",14,MayFinderAppearance.Ink);close.Margin=new(0);close.Background=Brushes.Transparent;DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);header.Children.Add(UI.Caption("Power",17));var top=new StackPanel{Children={header}};layout.Children.Add(top);
        Loaded+=(_,_)=>ContentChanged?.Invoke();
        var capabilities=fixture??StartPowerCapabilities.Read();var available=capabilities.Actions();StartPowerAction selected=System.Linq.Enumerable.Contains(available,initial)?initial:StartPowerAction.Shutdown;
        top.Children.Add(BuildQuickActions(capabilities,confirm,closeAction,out var quickUpdates));
        // Delayed actions stay out of the way until asked for.
        bool timerOpen=showTimer||(timer.Due!=null&&timer.DurationSeconds>UndoSeconds);
        var timerToggle=UI.CaptionButton("Power timer",()=>{});timerToggle.Content=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Children={Icons.Create("timer",14,MayFinderAppearance.Ink),new TextBlock{Text=Localization.Text("Timer"),Margin=new(7,0,0,0)}}};
        timerToggle.Margin=new(2,8,2,6);timerToggle.MinHeight=32;timerToggle.Background=Brushes.Transparent;MayFinderAppearance.Preserve(timerToggle);top.Children.Add(timerToggle);
        ComboBox? extraActions=null;var actionButtons=new System.Collections.Generic.Dictionary<StartPowerAction,Button>();
        void PaintActions(){foreach(var entry in actionButtons){bool on=entry.Key==selected;entry.Value.Background=on?MayFinderAppearance.Ink:MayFinderAppearance.Tile;entry.Value.Foreground=on?(MayFinderAppearance.Light?Brushes.White:UI.Brush("#17191F")):MayFinderAppearance.Ink;System.Windows.Automation.AutomationProperties.SetItemStatus(entry.Value,Localization.Text(on?"Selected":""));entry.Value.FontWeight=on?FontWeights.SemiBold:FontWeights.Normal;}}
        Button ActionButton(StartPowerAction action)
        {
            var button=UI.CaptionButton(StartPower.Name(action),()=>{selected=action;if(extraActions!=null)extraActions.SelectedIndex=-1;PaintActions();});
            button.Content=ActionGlyph(action,button);button.ToolTip=Localization.Text(StartPower.Name(action));ToolTipService.SetShowOnDisabled(button,true);button.MinHeight=40;button.Padding=new(8);button.Margin=new(2);button.Tag=new CornerRadius(10);
            actionButtons[action]=button;MayFinderAppearance.Preserve(button);return button;
        }
        var actionsRow=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new(0,0,0,8)};
        foreach(var action in new[]{StartPowerAction.Shutdown,StartPowerAction.Sleep,StartPowerAction.Restart})
        {
            var button=ActionButton(action);button.IsEnabled=System.Linq.Enumerable.Contains(available,action);if(!button.IsEnabled)button.ToolTip=Localization.Text(StartPower.Name(action))+" · "+Localization.Text("Unavailable on this device");actionsRow.Children.Add(button);
        }
        body.Children.Add(actionsRow);PaintActions();
        var updateActions=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new(0,0,0,8)};
        foreach(var action in new[]{StartPowerAction.UpdateShutdown,StartPowerAction.UpdateRestart})
        {
            var button=ActionButton(action);button.Visibility=(action==StartPowerAction.UpdateShutdown?capabilities.UpdateShutdown:capabilities.UpdateRestart)?Visibility.Visible:Visibility.Collapsed;updateActions.Children.Add(button);
        }
        void UpdateAvailability(bool ready)
        {
            capabilities=capabilities.WithUpdates(ready);updateActions.Visibility=quickUpdates.Visibility=ready?Visibility.Visible:Visibility.Collapsed;
            foreach(var action in new[]{StartPowerAction.UpdateShutdown,StartPowerAction.UpdateRestart})actionButtons[action].Visibility=ready?Visibility.Visible:Visibility.Collapsed;
            if(!ready&&selected is StartPowerAction.UpdateShutdown or StartPowerAction.UpdateRestart)selected=StartPowerAction.Shutdown;
            PaintActions();ContentChanged?.Invoke();
        }
        updateActions.Visibility=capabilities.UpdateShutdown||capabilities.UpdateRestart?Visibility.Visible:Visibility.Collapsed;body.Children.Add(updateActions);
        async void RefreshAvailability()
        {
            if(disposed||refreshing||fixture!=null)return;refreshing=true;
            try{bool ready=await StartPowerUpdates.Refresh();if(!disposed&&ready!=(updateActions.Visibility==Visibility.Visible))UpdateAvailability(ready);}
            finally{refreshing=false;}
        }
        availabilityTimer.Tick+=(_,_)=>RefreshAvailability();Loaded+=(_,_)=>{if(fixture==null){availabilityTimer.Start();RefreshAvailability();}};Unloaded+=(_,_)=>availabilityTimer.Stop();
        var extra=System.Linq.Enumerable.Where(available,a=>a is StartPowerAction.Hibernate).ToArray();
        if(extra.Length>0){var more=new ComboBox{ItemsSource=System.Linq.Enumerable.Select(extra,a=>Localization.Text(StartPower.Name(a))).ToArray(),SelectedIndex=Array.IndexOf(extra,selected),Margin=new(0,0,0,10)};extraActions=more;UI.LocalizedName(more,"More power actions");more.ToolTip=Localization.Text("More power actions");more.SelectionChanged+=(_,_)=>{if(more.SelectedIndex>=0){selected=extra[more.SelectedIndex];PaintActions();}};var expanded=new Expander{Header=Localization.Text("More power actions"),Content=more,IsExpanded=extra.Contains(selected),Margin=new(0,0,0,8)};expanded.Expanded+=(_,_)=>ContentChanged?.Invoke();expanded.Collapsed+=(_,_)=>ContentChanged?.Invoke();body.Children.Add(expanded);}
        var amount=UI.Input("Delay amount","5");amount.Width=45;amount.Margin=new(2,0,2,0);amount.Padding=new(2,5,2,5);amount.FontSize=18;amount.TextAlignment=TextAlignment.Center;
        var inputRow=new Grid{Margin=new(0,0,0,10)};inputRow.ColumnDefinitions.Add(new(){Width=GridLength.Auto});inputRow.ColumnDefinitions.Add(new());
        var stepper=new StackPanel{Orientation=Orientation.Horizontal};
        void Step(int step){if(int.TryParse(amount.Text,out int value))amount.Text=Math.Clamp((long)value+step,0,86400).ToString(System.Globalization.CultureInfo.InvariantCulture);}
        var minus=UI.CaptionButton("Decrease delay",()=>Step(-1));minus.Content="−";minus.Width=26;minus.Padding=new(2);minus.Margin=new(0);var plus=UI.CaptionButton("Increase delay",()=>Step(1));plus.Content="+";plus.Width=26;plus.Padding=new(2);plus.Margin=new(0);stepper.Children.Add(minus);stepper.Children.Add(amount);stepper.Children.Add(plus);inputRow.Children.Add(stepper);
        var units=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new(8,0,0,0)};Grid.SetColumn(units,1);inputRow.Children.Add(units);body.Children.Add(inputRow);
        int unit=1;if(timer.Due!=null){int seconds=(int)timer.DurationSeconds;unit=seconds>=3600&&seconds%3600==0?2:seconds>=60&&seconds%60==0?1:0;amount.Text=(seconds/(unit==2?3600:unit==1?60:1)).ToString(System.Globalization.CultureInfo.InvariantCulture);}
        var presets=new System.Windows.Controls.Primitives.UniformGrid{Columns=4,Margin=new(0,0,0,10)};var unitButtons=new System.Collections.Generic.List<Button>();
        void Presets(){presets.Children.Clear();foreach(int value in unit switch{0=>new[]{0,5,30,60},2=>new[]{0,1,2,8},_=>new[]{0,5,15,60}}){int saved=value;var button=UI.Button(value==0?Localization.Text("Now"):value.ToString(),()=>amount.Text=saved.ToString(System.Globalization.CultureInfo.InvariantCulture));button.MinHeight=28;button.Padding=new(3);button.Margin=new(2);presets.Children.Add(button);}MayFinderAppearance.Apply(presets);ApplyTooltips(presets);}
        void PaintUnits(){for(int i=0;i<unitButtons.Count;i++){bool on=i==unit;unitButtons[i].Background=on?MayFinderAppearance.Ink:MayFinderAppearance.Tile;unitButtons[i].Foreground=on?(MayFinderAppearance.Light?Brushes.White:UI.Brush("#17191F")):MayFinderAppearance.Ink;System.Windows.Automation.AutomationProperties.SetItemStatus(unitButtons[i],Localization.Text(on?"Selected":""));unitButtons[i].FontWeight=on?FontWeights.SemiBold:FontWeights.Normal;}Presets();}
        for(int i=0;i<3;i++){int at=i;var button=UI.CaptionButton(new[]{"Seconds","Minutes","Hours"}[i],()=>{unit=at;PaintUnits();});button.Content=Localization.Text(new[]{"sec","min","hr"}[i]);button.FontSize=11;button.MinHeight=30;button.Padding=new(2);button.Margin=new(1);unitButtons.Add(button);units.Children.Add(button);MayFinderAppearance.Preserve(button);}PaintUnits();body.Children.Add(presets);
        var status=UI.Text("",11,UI.Muted);Accessibility.Live(status);var cancel=UI.CaptionButton("Cancel timer",timer.Cancel);cancel.Margin=new(0,6,0,0);
        var schedule=UI.CaptionButton("Schedule action",()=>{if(!StartPowerDuration.TryParse(amount.Text,(StartPowerUnit)unit,out var delay)){Accessibility.Announce(status,Localization.Text("Choose a duration from 0 to 24 hours."));return;}timer.ScheduleDuration(selected,delay,DateTimeOffset.UtcNow);},true);schedule.Background=MayFinderAppearance.Ink;schedule.Foreground=MayFinderAppearance.Light?Brushes.White:UI.Brush("#17191F");MayFinderAppearance.Preserve(schedule);schedule.MinHeight=34;schedule.Margin=new(0,0,0,9);footer.Children.Add(schedule);footer.Children.Add(status);footer.Children.Add(cancel);
        void ScheduleCaption(){bool now=StartPowerDuration.TryParse(amount.Text,(StartPowerUnit)unit,out var delay)&&delay==TimeSpan.Zero;schedule.Content=Localization.Text(now?"Run now":"Schedule action");UI.LocalizedName(schedule,now?"Run now":"Schedule action");schedule.ToolTip=Localization.Text(now?"Run now":"Schedule action");}
        amount.TextChanged+=(_,_)=>ScheduleCaption();ScheduleCaption();
        var hint=UI.Caption("The timer runs while MayBi is open.",10,UI.Muted);hint.Margin=new(0,8,0,0);footer.Children.Add(hint);
        void Update(){bool undoing=UpdateUndoBanner();cancel.Visibility=timer.Due!=null&&!undoing?Visibility.Visible:Visibility.Collapsed;status.Text=timer.Due is DateTimeOffset due?Localization.Text(StartPower.Name(timer.Action))+" · "+PowerDropPlacement.Remaining((due-DateTimeOffset.UtcNow).TotalSeconds):Localization.Text("No timer scheduled.");}
        void ShowTimer(){scroll.Visibility=footer.Visibility=timerOpen?Visibility.Visible:Visibility.Collapsed;}
        timerToggle.Click+=(_,_)=>{timerOpen=!timerOpen;ShowTimer();ContentChanged?.Invoke();};ShowTimer();
        update=Update;timer.Changed+=update;Update();MayFinderAppearance.Apply(this);PaintActions();PaintUnits();ApplyTooltips(this);
    }

    internal double NaturalHeight(double width)
    {
        // Measure the content, not this positioned Border: its Margin includes
        // the flyout's screen offset and Height already contains the viewport cap.
        Child.Measure(new Size(Math.Max(1,width-Padding.Left-Padding.Right),double.PositiveInfinity));
        double height=Child.DesiredSize.Height+Padding.Top+Padding.Bottom;InvalidateMeasure();return height;
    }
    internal static FrameworkElement ActionGlyph(StartPowerAction action,Button button)
    {
        string icon=action switch{StartPowerAction.Lock=>"lock",StartPowerAction.SignOut=>"sign-out",StartPowerAction.Restart or StartPowerAction.UpdateRestart=>"restart",StartPowerAction.Sleep=>"sleep",_=>"power"};
        void Follow(DependencyObject root)
        {
            if(root is System.Windows.Shapes.Shape shape)System.Windows.Data.BindingOperations.SetBinding(shape,shape.Stroke!=null?System.Windows.Shapes.Shape.StrokeProperty:System.Windows.Shapes.Shape.FillProperty,new System.Windows.Data.Binding("Foreground"){Source=button});
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)Follow(VisualTreeHelper.GetChild(root,i));
        }
        var glyph=Icons.Create(icon,20);Follow(glyph);
        if(action is not (StartPowerAction.UpdateShutdown or StartPowerAction.UpdateRestart))return glyph;
        var host=new Grid{Width=26,Height=26};glyph.HorizontalAlignment=HorizontalAlignment.Center;glyph.VerticalAlignment=VerticalAlignment.Bottom;host.Children.Add(glyph);
        var dot=new System.Windows.Shapes.Ellipse{Width=5,Height=5,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,0,1,0),IsHitTestVisible=false};
        dot.SetBinding(System.Windows.Shapes.Shape.FillProperty,new System.Windows.Data.Binding("Foreground"){Source=button});host.Children.Add(dot);return host;
    }
    private static void ApplyTooltips(DependencyObject root)
    {
        if(root is Control control && (root is Button or ComboBox or TextBox or Expander) && !(bool)control.GetValue(TooltipConfiguredProperty))
        {
            control.SetValue(TooltipConfiguredProperty,true);
            if(control.ToolTip==null){string name=System.Windows.Automation.AutomationProperties.GetName(control);if(name.Length==0&&control is ContentControl content)name=content.Content as string??"";if(name.Length==0&&control is Expander expander)name=expander.Header as string??"";if(name.Length>0)control.ToolTip=name;}
            ToolTipService.SetShowOnDisabled(control,true);ToolTipService.SetInitialShowDelay(control,400);
            control.GotKeyboardFocus+=(_,e)=>{if(e.OriginalSource!=control||control.ToolTip is not string caption)return;control.ToolTip=new ToolTip{Content=caption,PlacementTarget=control,IsOpen=true};};
            control.LostKeyboardFocus+=(_,_)=>{if(control.ToolTip is ToolTip tooltip){tooltip.IsOpen=false;control.ToolTip=tooltip.Content;}};
        }
        foreach(object child in LogicalTreeHelper.GetChildren(root))if(child is DependencyObject element)ApplyTooltips(element);
    }
    public void Dispose(){disposed=true;availabilityTimer.Stop();timer.Changed-=update;ContentChanged=null;}
}
// Standalone host for isolated timer diagnostics. The product uses the inline drop below.
internal sealed class StartPowerWindow:StableWindow
{
    internal StartPowerWindow(StartPowerTimer timer,StartPowerAction initial)
    {
        Title=Localization.Text("Power timer");Width=344;SizeToContent=SizeToContent.Height;WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;
        var view=new StartPowerView(timer,initial,Close,new(true,true,true,true));Content=new Border{Background=UI.Brush("#0C0D0F"),CornerRadius=new(24),Child=view};Closed+=(_,_)=>view.Dispose();
    }
}
internal sealed partial class CornerStartWindow
{
    private StartPowerTimer? powerTimer;
    private StartPowerFlyout? powerFlyout;
    private Button powerButton=null!;
    private Action? restorePowerReadability,releasePowerMotionCache;
    internal bool PowerContentBlurActive=>restorePowerReadability!=null&&content.Effect is BlurEffect;
    internal bool PowerForegroundSharp=>root.Effect==null&&powerFlyout?.Effect==null;
    internal bool PowerFlyoutOpen=>powerFlyout!=null;
    internal FrameworkElement? PowerFlyoutVisual=>powerFlyout;
    internal void OpenPowerTimer(){if(powerFlyout==null)ShowPower(true);}
    internal void DiagnosticShowPower(StartPowerTimer timer,bool showTimer=true){if(!diagnostic)throw new InvalidOperationException();powerTimer=timer;ShowPower(showTimer);}
    private bool PreparePowerReadability()
    {
        RestorePowerReadability();
        // Material blur is independent of animation preferences. Only the sibling
        // launcher content is blurred; the timer's text and controls stay sharp.
        if(app.Settings.MayFinderStyle!="Glass"||Motion.SimplifyEffects||Accessibility.HighContrast||(RenderCapability.Tier>>16)==0)return false;
        var effect=content.Effect;var cache=content.CacheMode;
        restorePowerReadability=()=>{content.Effect=effect;content.CacheMode=cache;};
        releasePowerMotionCache=()=>cache=null;
        var blur=new BlurEffect{Radius=16,KernelType=KernelType.Gaussian,RenderingBias=RenderingBias.Performance};blur.Freeze();
        content.CacheMode=new BitmapCache{EnableClearType=false,RenderAtScale=Math.Min(2,VisualTreeHelper.GetDpi(content).DpiScaleX)};content.Effect=blur;
        return true;
    }
    private void RestorePowerReadability(){var restore=restorePowerReadability;restorePowerReadability=null;releasePowerMotionCache=null;restore?.Invoke();}
    private void ReleaseContentMotionCache(){if(restorePowerReadability==null)content.CacheMode=null;else releasePowerMotionCache?.Invoke();}
    private void ShowPower(bool showTimer=false)
    {
        if(powerFlyout!=null){HidePower();return;}
        EnsureContent();
        powerTimer??=app.PowerTimer;
        bool above=powerButton.TranslatePoint(new Point(0,powerButton.ActualHeight/2),root).Y>viewportHeight*.55,left=CornerStartLayout.Left(app.Settings.StartMenuCorner);
        var anchor=powerButton.TranslatePoint(new Point(powerButton.ActualWidth/2,above?0:powerButton.ActualHeight),root);
        var view=new StartPowerView(powerTimer,powerTimer.Due!=null?powerTimer.Action:StartPowerAction.Shutdown,()=>HidePower(),diagnostic?new StartPowerCapabilities(true,true,true,true):null,app.Settings.StartPowerConfirm,showTimer);
        double width=Math.Min(300,viewportWidth-32);
        double available=above?anchor.Y-26:viewportHeight-anchor.Y-26;double height=Math.Max(1,Math.Min(view.NaturalHeight(width),available));
        double inset=content.Margin.Left;
        double x=Math.Clamp(left?anchor.X-18:anchor.X-width+18,inset+16,inset+Math.Max(16,viewportWidth-width-16));
        var bounds=new Rect(x,above?anchor.Y-10-height:anchor.Y+10,width,height);
        bool blurred=PreparePowerReadability();
        powerFlyout=new StartPowerFlyout(view,anchor,bounds,above,denseFallback:app.Settings.MayFinderStyle=="Glass"&&!Accessibility.HighContrast&&!blurred,disposedAction:RestorePowerReadability,maxHeight:Math.Max(1,available));root.Children.Add(powerFlyout);powerFlyout.Open();view.Focus();
    }
    internal void HidePower(bool immediate=false)
    {
        var flyout=powerFlyout;if(flyout==null){RestorePowerReadability();return;}
        void Remove(){root.Children.Remove(flyout);flyout.Dispose();RestorePowerReadability();if(ReferenceEquals(powerFlyout,flyout))powerFlyout=null;if(opened)powerButton.Focus();}
        if(immediate)Remove();else flyout.Close(Remove);
    }
}
