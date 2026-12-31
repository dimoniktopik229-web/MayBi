using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// The approved power card: choose what to do, choose when ("now" from the start), press one large button.
// Actions that can lose open work wait a few seconds behind that same button, which then cancels them.
internal sealed class StartPowerView:Border,IDisposable
{
    internal const int UndoSeconds=5;
    private const int Own=5;
    private static readonly int[] Presets=[0,5,15,30,60];
    private readonly StartPowerTimer timer;
    private readonly DispatcherTimer availabilityTimer=new(){Interval=TimeSpan.FromSeconds(15)};
    private readonly Action closeAction;
    private readonly bool confirm;
    private readonly MayFinderAppearance.Palette palette=MayFinderAppearance.Live;
    private readonly Dictionary<StartPowerAction,Button> tiles=new();
    private readonly List<Button> chips=new(),unitButtons=new();
    private readonly TextBlock when,note;
    private readonly TextBox amount=UI.Input("Delay amount","45");
    private readonly Grid ownRow=new(){Margin=new(0,10,0,0),Visibility=Visibility.Collapsed};
    private readonly UniformGrid updates=new(){Columns=2,Margin=new(-4.5,4.5,-4.5,-4.5)};
    private readonly Button run,cancel;
    private StartPowerCapabilities capabilities;
    private StartPowerAction selected;
    private int chosen,unit=1;
    private bool disposed,refreshing,armed;
    internal ScrollViewer OptionsScroll {get;}
    internal event Action? ContentChanged;

    internal StartPowerView(StartPowerTimer timer,StartPowerAction initial,Action closeAction,StartPowerCapabilities? fixture=null,bool confirm=false,bool showTimer=true)
    {
        this.timer=timer;this.closeAction=closeAction;this.confirm=confirm;capabilities=fixture??StartPowerCapabilities.Read();
        Padding=new(20);Background=Brushes.Transparent;Focusable=true;StartCards.TextElementFont(this);MayFinderAppearance.Preserve(this);
        selected=Available(initial)?initial:StartPowerAction.Shutdown;

        // The title and the large button always stay in view; only the choices between them may scroll.
        var layout=new Grid();layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new());layout.RowDefinitions.Add(new(){Height=GridLength.Auto});Child=layout;
        var header=new DockPanel{Margin=new(0,0,0,14)};
        var close=StartCards.Plain(Localization.Text("Close"),closeAction,StartLineIcons.Create("close",14,palette.Ink),15);
        close.Width=close.Height=30;close.HorizontalContentAlignment=HorizontalAlignment.Center;close.Background=StartCards.Raised(palette);UI.LocalizedName(close,"Close");
        DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);header.Children.Add(StartCards.Text(Localization.Text("Power"),20,palette.Ink,FontWeights.Bold));layout.Children.Add(header);

        var body=new StackPanel();var scroll=OptionsScroll=UI.Scroll(body);scroll.Margin=new(0,0,-StartCards.ScrollGutter,0);scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;Grid.SetRow(scroll,1);layout.Children.Add(scroll);
        var grid=new UniformGrid{Columns=3,Margin=new(-4.5,0,-4.5,0)};
        foreach(var action in new[]{StartPowerAction.Shutdown,StartPowerAction.Restart,StartPowerAction.Sleep,StartPowerAction.Lock,StartPowerAction.SignOut,StartPowerAction.Hibernate})grid.Children.Add(Tile(action));
        body.Children.Add(grid);
        foreach(var action in new[]{StartPowerAction.UpdateShutdown,StartPowerAction.UpdateRestart})updates.Children.Add(Tile(action));
        body.Children.Add(updates);

        when=StartCards.Text("",14,palette.Ink,FontWeights.Bold);when.Margin=new(0,17,0,10);body.Children.Add(when);
        var times=new UniformGrid{Columns=Presets.Length+1,Margin=new(-4,0,-4,0)};
        for(int i=0;i<=Presets.Length;i++)
        {
            int at=i;string caption=i==Own?Localization.Text("Own time"):Presets[i]==0?Localization.Text("Now"):Presets[i]==60?Localization.Text("1 hour"):Localization.Format("{0} min",Presets[i]);
            var chip=Choice(caption,()=>Choose(at),36);chip.Margin=new(4,0,4,0);AutomationProperties.SetAutomationId(chip,"StartPowerWhen."+(i==Own?"Own":Presets[i]));chips.Add(chip);times.Children.Add(chip);
        }
        body.Children.Add(times);
        BuildOwnRow();body.Children.Add(ownRow);

        var footer=new StackPanel{Margin=new(0,14,0,0)};Grid.SetRow(footer,2);layout.Children.Add(footer);
        run=StartCards.Plain("",Press,StartCards.Text("",16,Brushes.White,FontWeights.Bold),14);run.Height=46;run.HorizontalContentAlignment=HorizontalAlignment.Center;footer.Children.Add(run);
        note=StartCards.Text("",13,StartCards.Muted(palette),FontWeights.Normal);note.TextAlignment=TextAlignment.Center;note.TextWrapping=TextWrapping.Wrap;Accessibility.Live(note);
        cancel=StartCards.Plain(Localization.Text("Cancel timer"),timer.Cancel,StartCards.Text(Localization.Text("Cancel timer"),13,StartCards.AccentInk(MayFinderAppearance.Live),FontWeights.Bold),8);cancel.Padding=new(8,3,8,3);cancel.Margin=new(6,-3,-8,-3);UI.LocalizedName(cancel,"Cancel timer");
        footer.Children.Add(new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,11,0,0),Children={note,cancel}});

        if(timer.Due!=null&&!Undoing)
        {
            int seconds=(int)timer.DurationSeconds,preset=Array.IndexOf(Presets,seconds/60);
            if(seconds%60==0&&preset>0)chosen=preset;
            else{unit=seconds>=3600&&seconds%3600==0?2:seconds>=60&&seconds%60==0?1:0;amount.Text=(seconds/(unit==2?3600:unit==1?60:1)).ToString(CultureInfo.InvariantCulture);chosen=Own;}
        }
        else if(showTimer)chosen=Own;
        // Typing a time is the same as choosing "own time".
        amount.TextChanged+=(_,_)=>{if(chosen!=Own)Choose(Own);else Refresh();};
        availabilityTimer.Tick+=(_,_)=>RefreshAvailability();
        Loaded+=(_,_)=>{if(fixture==null){availabilityTimer.Start();RefreshAvailability();}ContentChanged?.Invoke();};Unloaded+=(_,_)=>availabilityTimer.Stop();
        timer.Changed+=Refresh;Refresh();

        async void RefreshAvailability()
        {
            if(disposed||refreshing)return;refreshing=true;
            try
            {
                bool ready=await StartPowerUpdates.Refresh();if(!disposed)UpdatesReady(ready);
            }
            finally{refreshing=false;}
        }
    }

    internal void UpdatesReady(bool ready)
    {
        if(ready==capabilities.UpdateShutdown)return;
        capabilities=capabilities.WithUpdates(ready);
        // The first press confirmed the action that is gone, not the one that takes its place.
        if(!Available(selected)){selected=StartPowerAction.Shutdown;armed=false;}
        Refresh();ContentChanged?.Invoke();
    }
    internal bool Armed=>armed;
    internal StartPowerAction Selected=>selected;

    private bool Undoing=>timer.Due!=null&&timer.DurationSeconds is >0 and <=UndoSeconds;
    private bool Available(StartPowerAction action)=>action switch
    {
        StartPowerAction.Sleep=>capabilities.Sleep,StartPowerAction.Hibernate=>capabilities.Hibernate,
        StartPowerAction.UpdateShutdown=>capabilities.UpdateShutdown,StartPowerAction.UpdateRestart=>capabilities.UpdateRestart,_=>true
    };
    internal static bool LosesWork(StartPowerAction action)=>action is StartPowerAction.Shutdown or StartPowerAction.Restart
        or StartPowerAction.SignOut or StartPowerAction.UpdateShutdown or StartPowerAction.UpdateRestart;
    // What the large button says, as something to do.
    private static string Verb(StartPowerAction action)=>Localization.Text(action switch{StartPowerAction.Sleep=>"Put to sleep",StartPowerAction.Lock=>"Lock the PC",StartPowerAction.Hibernate=>"Hibernate the PC",_=>StartPower.Name(action)});
    private static string When(StartPowerAction action)=>Localization.Text(action switch
    {
        StartPowerAction.Restart or StartPowerAction.UpdateRestart=>"When to restart",StartPowerAction.Sleep=>"When to put to sleep",StartPowerAction.Lock=>"When to lock",
        StartPowerAction.SignOut=>"When to sign out",StartPowerAction.Hibernate=>"When to hibernate",_=>"When to shut down"
    });
    private static (string Icon,Brush Fill) Look(StartPowerAction action)=>action switch
    {
        StartPowerAction.Restart=>("restart",StartCards.Gradient("#F7B35A","#E08A26")),StartPowerAction.Sleep=>("sleep",StartCards.Gradient("#6FA5FF","#3F74E0")),
        StartPowerAction.Lock=>("lock",StartCards.Gradient("#5FD0A0","#2FA276")),StartPowerAction.SignOut=>("sign-out",StartCards.Gradient("#AE8BFF","#7B55E0")),
        StartPowerAction.Hibernate=>("hibernate",StartCards.Gradient("#8F9AAB","#66707F")),_=>("power",StartCards.Gradient("#F2766F","#D9463F"))
    };

    private Button Tile(StartPowerAction action)
    {
        bool small=action is StartPowerAction.UpdateShutdown or StartPowerAction.UpdateRestart;string caption=Localization.Text(action==StartPowerAction.Lock?"Lock the PC":StartPower.Name(action));
        var button=StartCards.Plain(caption,()=>{selected=action;armed=false;Refresh();},new Grid(),16);UI.LocalizedName(button,StartPower.Name(action));
        AutomationProperties.SetAutomationId(button,"StartPowerNow."+action);
        var name=StartCards.Text(caption,small?13:14,palette.Ink,FontWeights.Bold);name.TextAlignment=TextAlignment.Center;
        if(small)
        {
            var glyph=ActionGlyph(action,button);glyph.Margin=new(0,0,8,0);
            button.Content=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Children={glyph,name}};
        }
        else
        {
            var (icon,fill)=Look(action);name.Margin=new(0,9,0,0);
            button.Content=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={StartCards.Tile(icon,fill,40),name}};
        }
        button.Height=small?42:98;button.Margin=new(4.5);button.Padding=new(8,0,8,0);button.Foreground=palette.Ink;ToolTipService.SetShowOnDisabled(button,true);
        tiles.Add(action,button);return button;
    }
    private Button Choice(string caption,Action press,double height)
    {
        var label=StartCards.Text(caption,13.5,palette.Ink,FontWeights.Bold);label.HorizontalAlignment=HorizontalAlignment.Center;
        var button=StartCards.Plain(caption,press,label,12);button.Height=height;button.Padding=new(4,0,4,0);button.HorizontalContentAlignment=HorizontalAlignment.Center;return button;
    }
    private void Mark(Button button,bool on)
    {
        button.Background=StartCards.Chip(palette);button.BorderBrush=on?StartCards.Accent():StartCards.Line(palette);button.BorderThickness=new(on?2:1);
        AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
    }

    private void BuildOwnRow()
    {
        ownRow.ColumnDefinitions.Add(new(){Width=new(92)});ownRow.ColumnDefinitions.Add(new());
        amount.FontSize=16;amount.FontWeight=FontWeights.Bold;amount.TextAlignment=TextAlignment.Center;amount.Height=36;amount.MinHeight=0;amount.Padding=new(6,0,6,0);amount.Margin=new(0,0,8,0);amount.MaxLength=5;
        amount.VerticalContentAlignment=VerticalAlignment.Center;amount.Foreground=palette.Ink;amount.CaretBrush=StartCards.AccentInk(MayFinderAppearance.Live);amount.Background=StartCards.Chip(palette);amount.BorderBrush=StartCards.Line(palette);
        amount.PreviewMouseWheel+=(_,e)=>{if(!amount.IsKeyboardFocused||!int.TryParse(amount.Text,out int value))return;amount.Text=Math.Clamp(value+Math.Sign(e.Delta),0,86400).ToString(CultureInfo.InvariantCulture);e.Handled=true;};
        ownRow.Children.Add(amount);
        var units=new UniformGrid{Columns=3,Margin=new(-4,0,-4,0)};Grid.SetColumn(units,1);ownRow.Children.Add(units);
        foreach(string name in new[]{"Seconds","Minutes","Hours"})
        {
            int at=unitButtons.Count;var button=Choice(Localization.Text(name),()=>{unit=at;Refresh();},36);button.Margin=new(4,0,4,0);UI.LocalizedName(button,name);unitButtons.Add(button);units.Children.Add(button);
        }
    }
    private void Choose(int at)
    {
        bool grows=(chosen==Own)!=(at==Own);chosen=at;armed=false;Refresh();
        if(grows)ContentChanged?.Invoke();
        if(at==Own&&IsLoaded&&!amount.IsKeyboardFocusWithin){amount.Focus();amount.SelectAll();}
    }

    // Nothing when the typed time is not between zero and a day.
    private TimeSpan? Delay=>chosen!=Own?TimeSpan.FromMinutes(Presets[chosen]):StartPowerDuration.TryParse(amount.Text.Trim(),(StartPowerUnit)unit,out var own)?own:null;
    private string DelayText(TimeSpan delay)=>chosen!=Own?chosen==4?Localization.Text("an hour"):Localization.Format("{0} min",Presets[chosen])
        :amount.Text.Trim()+" "+Localization.Text(unit switch{0=>"sec",1=>"min",_=>"hr"});

    internal void Press()
    {
        if(Undoing){timer.Cancel();return;}
        if(Delay is not {} delay){Accessibility.Announce(note,Localization.Text("Choose a duration from 0 to 24 hours."));return;}
        if(delay>TimeSpan.Zero){timer.ScheduleDuration(selected,delay,DateTimeOffset.UtcNow);return;}
        if(!LosesWork(selected)){closeAction();timer.RunNow(selected);return;}
        if(!confirm){timer.ScheduleDuration(selected,TimeSpan.FromSeconds(UndoSeconds),DateTimeOffset.UtcNow);return;}
        if(!armed){armed=true;Refresh();return;}
        timer.Cancel();closeAction();timer.RunNow(selected);
    }

    private void Refresh()
    {
        if(disposed)return;
        foreach(var (action,button) in tiles)
        {
            bool ready=Available(action);button.IsEnabled=ready;button.Opacity=ready?1:.4;
            button.ToolTip=Localization.Text(StartPower.Name(action))+(ready?"":" · "+Localization.Text("Unavailable on this device"));Mark(button,action==selected);
        }
        updates.Visibility=capabilities.UpdateShutdown||capabilities.UpdateRestart?Visibility.Visible:Visibility.Collapsed;
        when.Text=When(selected);
        for(int i=0;i<chips.Count;i++)Mark(chips[i],i==chosen);
        for(int i=0;i<unitButtons.Count;i++)Mark(unitButtons[i],i==unit);
        ownRow.Visibility=chosen==Own?Visibility.Visible:Visibility.Collapsed;

        bool undoing=Undoing;var delay=Delay;
        string caption=undoing?Localization.Text("Cancel"):armed?Localization.Text("Click again"):delay is not {} time||time==TimeSpan.Zero?Localization.Format("{0} now",Verb(selected)):Localization.Format("{0} in {1}",Verb(selected),DelayText(time));
        var label=(TextBlock)run.Content;label.Text=caption;label.Foreground=undoing?palette.Ink:StartCards.OnAccent();
        run.Background=undoing?StartCards.Raised(palette):StartCards.Accent();run.IsEnabled=undoing||delay!=null;run.Opacity=run.IsEnabled?1:.5;
        UI.LocalizedName(run,undoing?"Undo power action":delay==TimeSpan.Zero?"Run now":"Schedule action");AutomationProperties.SetName(run,caption);run.ToolTip=null;
        cancel.Visibility=timer.Due!=null&&!undoing?Visibility.Visible:Visibility.Collapsed;
        note.Text=undoing&&timer.Due is {} soon?Localization.Text(StartPower.Name(timer.Action))+" · "+Math.Max(0,(int)Math.Ceiling((soon-DateTimeOffset.UtcNow).TotalSeconds))+" "+Localization.Text("sec")
            :timer.Due is {} due?Localization.Text(StartPower.Name(timer.Action))+" · "+PowerDropPlacement.Remaining((due-DateTimeOffset.UtcNow).TotalSeconds)
            :delay==null?Localization.Text("Choose a duration from 0 to 24 hours.")
            :delay>TimeSpan.Zero?Localization.Text("The timer runs while MayBi is open.")
            :LosesWork(selected)?Localization.Text("Windows with unsaved work will ask what to do")
            :Localization.Text(selected==StartPowerAction.Lock?"Programs keep running":"Open programs stay as they are");
    }

    // The height Start can give. Only when even that is too little do the six large buttons get lower.
    internal double Room {get;set;}=double.PositiveInfinity;
    internal double NaturalHeight(double width)
    {
        Lower(false);double height=Measure();if(height>Room){Lower(true);height=Measure();}InvalidateMeasure();return height;
        double Measure()
        {
            // Measure the content, not this positioned Border: its Margin includes
            // the flyout's screen offset and Height already contains the viewport cap.
            Child.Measure(new Size(Math.Max(1,width-Padding.Left-Padding.Right),double.PositiveInfinity));
            return Child.DesiredSize.Height+Padding.Top+Padding.Bottom;
        }
        void Lower(bool on)
        {
            foreach(var button in tiles.Values)
                if(button.Content is StackPanel {Orientation:Orientation.Vertical} face)
                {
                    button.Height=on?68:98;((FrameworkElement)face.Children[1]).Margin=new(0,on?5:9,0,0);
                    // The icon gets smaller with the button, so that both keep air at the top and the bottom.
                    ((FrameworkElement)face.Children[0]).LayoutTransform=on?new ScaleTransform(.75,.75):Transform.Identity;
                    // WPF tells the parents only at the next layout, until then Measure answers with the old height.
                    for(DependencyObject? part=button;part is UIElement element&&part!=this;part=VisualTreeHelper.GetParent(part)??LogicalTreeHelper.GetParent(part))element.InvalidateMeasure();
                }
        }
    }
    internal static FrameworkElement ActionGlyph(StartPowerAction action,Button button)
    {
        string icon=action switch{StartPowerAction.Lock=>"lock",StartPowerAction.SignOut=>"sign-out",StartPowerAction.Restart or StartPowerAction.UpdateRestart=>"restart",StartPowerAction.Sleep=>"sleep",_=>"power"};
        var glyph=StartLineIcons.Fixed(icon,18,MayFinderAppearance.Ink);
        if(action is not (StartPowerAction.UpdateShutdown or StartPowerAction.UpdateRestart))return glyph;
        var host=new Grid{Width=18,Height=18};host.Children.Add(glyph);
        var dot=new System.Windows.Shapes.Ellipse{Width=5,Height=5,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,-1,-1,0),IsHitTestVisible=false};
        dot.SetBinding(System.Windows.Shapes.Shape.FillProperty,new System.Windows.Data.Binding("Foreground"){Source=button});host.Children.Add(dot);return host;
    }
    public void Dispose(){if(disposed)return;disposed=true;availabilityTimer.Stop();timer.Changed-=Refresh;ContentChanged=null;}
}
