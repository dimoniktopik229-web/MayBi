using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// Running transfers on the island: a thin progress line and "63% · 18 MB/s" while closed,
// and a "Transfers" page first in the hover deck. Nothing here runs while no transfer is active:
// the island only reacts to ProgressActivities.Changed.
public sealed partial class OverlayWindow
{
    internal const string ProgressPeekId="progress";
    private readonly Border progressTrack=new(){Height=2,CornerRadius=new(1),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,Visibility=Visibility.Collapsed,ClipToBounds=true};
    private readonly Border progressFill=new(){Height=2,CornerRadius=new(1),HorizontalAlignment=HorizontalAlignment.Left,RenderTransformOrigin=new(0,.5),RenderTransform=new ScaleTransform(0,1)};
    private FrameworkElement progressIcon=null!;
    private string progressIconName="";
    private bool progressDeckShown;
    private readonly List<ProgressCard> progressCards=new();
    private TextBlock? progressMore;
    internal bool ClosedProgressActive=>app.Progress?.Any==true&&app.Notifications.Current==null&&!FeedbackVisible&&!ClosedVoiceActivity&&ActiveCountdown()==null;
    internal string ClosedProgressText=>ProgressText.Closed(app.Progress?.Operations??Array.Empty<ProgressOperation>());
    internal bool ProgressStripVisible=>progressTrack.Visibility==Visibility.Visible;
    private bool ProgressPeekWanted=>app.Progress?.Any==true;

    private void InitializeProgressIsland(Grid header)
    {
        progressIcon=Icons.Create("downloads",15);progressIcon.Margin=new(0,0,8,0);progressIcon.VerticalAlignment=VerticalAlignment.Center;progressIcon.Visibility=Visibility.Collapsed;progressIcon.IsHitTestVisible=false;
        header.Children.Add(progressIcon);
        progressTrack.Child=progressFill;visuals.Children.Add(progressTrack);
    }
    // Called on the UI thread whenever the list of transfers or their values change.
    internal void RefreshProgress()
    {
        if(!IsLoaded)return;
        bool wanted=ProgressPeekWanted;
        if(wanted!=progressDeckShown){progressDeckShown=wanted;if(peekId==ProgressPeekId&&!wanted)peekId="media";InvalidateHoverDeck();}
        if(peeking&&peekId==ProgressPeekId)UpdateProgressPeek();
        UpdateProgressStrip();
        app.PublishUpdate(RuntimeChange.Clock);
    }
    private void UpdateProgressStrip()
    {
        bool closed=ClosedProgressActive&&!expanded&&!peeking&&!noticeShowing&&!IsTucked&&!userHidden;
        var operations=app.Progress?.Operations??Array.Empty<ProgressOperation>();
        string icon=operations.Count>0?operations[0].Icon:"downloads";
        if(icon!=progressIconName&&progressIcon.Parent is Grid header)
        {
            progressIconName=icon;int index=header.Children.IndexOf(progressIcon);var next=Icons.Create(icon,15);
            next.Margin=progressIcon.Margin;next.VerticalAlignment=VerticalAlignment.Center;next.IsHitTestVisible=false;next.Visibility=progressIcon.Visibility;
            header.Children.RemoveAt(index);header.Children.Insert(index,next);progressIcon=next;
        }
        progressIcon.Visibility=closed?Visibility.Visible:Visibility.Collapsed;
        if(closed&&Math.Abs(progressIcon.Margin.Left-activity.Margin.Left)>.5)progressIcon.Margin=new(activity.Margin.Left,0,8,0);
        progressTrack.Visibility=closed?Visibility.Visible:Visibility.Collapsed;
        if(!closed)return;
        var accent=UI.Brush(app.Settings.Accent);
        progressTrack.Background=UI.Brush("#26FFFFFF");progressFill.Background=accent;
        progressTrack.Width=Math.Max(40,ClosedSurfaceWidth-(surface.Notch?64:40));progressFill.Width=progressTrack.Width;
        progressTrack.Margin=new(0,Math.Max(0,app.Settings.Height-5),0,0);
        var (fraction,_)=ProgressText.Combined(operations);
        // Unknown totals (browser downloads) show a short, quiet segment rather than an animation.
        if(progressFill.RenderTransform is ScaleTransform scale)scale.ScaleX=fraction??.28;
        progressFill.Opacity=fraction.HasValue?1:.55;
        if(noticeEdge!=null)noticeEdge.Visibility=Visibility.Collapsed;
    }

    private FrameworkElement BuildProgressPeek()
    {
        var page=new StackPanel();
        for(int i=0;i<2;i++){var card=new ProgressCard(this);card.Root.Margin=new(0,i==0?0:6,0,0);progressCards.Add(card);page.Children.Add(card.Root);}
        progressMore=UI.Text("",10,UI.Muted);progressMore.Margin=new(2,5,0,0);page.Children.Add(progressMore);
        return page;
    }
    private void UpdateProgressPeek()
    {
        if(progressCards.Count==0)return;
        var operations=app.Progress?.Operations??Array.Empty<ProgressOperation>();
        for(int i=0;i<progressCards.Count;i++)progressCards[i].Show(i<operations.Count?operations[i]:null,app.Settings.Accent);
        if(progressMore!=null){progressMore.Text=operations.Count>2?Localization.Format("+{0} more",operations.Count-2):"";progressMore.Visibility=operations.Count>2?Visibility.Visible:Visibility.Collapsed;}
    }
    private void OpenProgressOperation(ProgressOperation operation)
    {
        if(DiagnosticRun)return;
        try
        {
            if(operation.Source==ProgressSource.Steam)ShortcutService.Open(new Shortcut{Name="Steam",Target="steam://open/downloads"});
            else if(operation.Path is {} path&&File.Exists(path))ExplorerLaunch.TryRevealConfiguredItem(path);
            else if(operation.Source==ProgressSource.Copy&&operation.Id.Split(':') is [_,var handle,..]&&long.TryParse(handle,out long window))SetForegroundWindow(new IntPtr(window));
        }
        catch(Exception ex){app.Store.Log(ex);}
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    // A glass row: source icon, name with percentage, a thin bar and "41.2 of 65 GB · 18 MB/s · 22 min left".
    private sealed class ProgressCard
    {
        internal readonly Border Root;
        private readonly Border iconHost=new(){Width=30,Height=30,CornerRadius=new(9),Background=UI.Brush("#1AFFFFFF"),VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,10,0)};
        private readonly TextBlock name=UI.Text("",12.5),percent=UI.Text("",11,UI.Muted),detail=UI.Text("",10.5,UI.Muted),source=UI.Text("",10,UI.Muted);
        private readonly Border track=new(){Height=3,CornerRadius=new(1.5),Margin=new(0,4,0,4),Background=UI.Brush("#24FFFFFF"),ClipToBounds=true};
        private readonly Border fill=new(){Height=3,CornerRadius=new(1.5),HorizontalAlignment=HorizontalAlignment.Stretch,RenderTransformOrigin=new(0,.5),RenderTransform=new ScaleTransform(0,1)};
        private string icon="";
        private ProgressOperation? current;
        internal ProgressCard(OverlayWindow owner)
        {
            name.FontWeight=FontWeights.SemiBold;name.TextWrapping=detail.TextWrapping=source.TextWrapping=TextWrapping.NoWrap;
            name.TextTrimming=detail.TextTrimming=source.TextTrimming=TextTrimming.CharacterEllipsis;
            System.Windows.Documents.Typography.SetNumeralAlignment(percent,FontNumeralAlignment.Tabular);System.Windows.Documents.Typography.SetNumeralAlignment(detail,FontNumeralAlignment.Tabular);
            var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});grid.ColumnDefinitions.Add(new());
            grid.Children.Add(iconHost);
            var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(text,1);
            var top=new DockPanel();DockPanel.SetDock(percent,Dock.Right);percent.Margin=new(8,0,0,0);top.Children.Add(percent);
            source.Margin=new(6,1,0,0);DockPanel.SetDock(source,Dock.Right);top.Children.Add(source);top.Children.Add(name);
            text.Children.Add(top);track.Child=fill;text.Children.Add(track);text.Children.Add(detail);grid.Children.Add(text);
            Root=new Border{Child=grid,CornerRadius=new(12),Padding=new(9,6,10,6),Background=UI.Brush("#12FFFFFF"),BorderBrush=UI.Brush("#1CFFFFFF"),BorderThickness=new(1),Cursor=Cursors.Hand,Visibility=Visibility.Collapsed};
            Root.MouseLeftButtonUp+=(_,e)=>{if(current!=null){owner.OpenProgressOperation(current);e.Handled=true;}};
            Root.MouseEnter+=(_,_)=>Root.Background=UI.Brush("#1CFFFFFF");Root.MouseLeave+=(_,_)=>Root.Background=UI.Brush("#12FFFFFF");
        }
        internal void Show(ProgressOperation? operation,string accent)
        {
            current=operation;Root.Visibility=operation==null?Visibility.Collapsed:Visibility.Visible;if(operation==null)return;
            if(icon!=operation.Icon){icon=operation.Icon;iconHost.Child=Icons.Create(icon,15);}
            name.Text=operation.Name;
            source.Text=ProgressText.SourceName(operation.Source,operation.Verb);
            percent.Text=operation.Fraction is double f?$"{Math.Floor(f*100):0}%":"";
            detail.Text=ProgressText.Detail(operation);
            fill.Background=UI.Brush(accent);fill.Opacity=operation.Fraction.HasValue&&!operation.Paused?1:.5;
            if(fill.RenderTransform is ScaleTransform scale)scale.ScaleX=operation.Fraction??.28;
            System.Windows.Automation.AutomationProperties.SetName(Root,operation.Name+" · "+detail.Text);
        }
    }
}
