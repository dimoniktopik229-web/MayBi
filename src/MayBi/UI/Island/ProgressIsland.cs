using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;

// Running transfers on the island: a thin progress line with a short label while closed, and on
// hover only the transfers, as a list or as tiles. Nothing here runs while no transfer exists:
// the island only reacts to ProgressActivities.Changed.
public sealed partial class OverlayWindow
{
    internal const string ProgressPeekId="progress";
    private const double ProgressListLimit=170;
    private readonly Border progressTrack=new(){Height=2,CornerRadius=new(1),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,Visibility=Visibility.Collapsed,ClipToBounds=true};
    private readonly Border progressFill=new(){Height=2,CornerRadius=new(1),HorizontalAlignment=HorizontalAlignment.Left};
    private SmoothFill? progressBar;
    private FrameworkElement progressIcon=null!;
    private string progressIconName="";
    private bool progressDeckShown,progressDeckOnly,progressViewsTiles;
    private StackPanel? progressPage,progressItems;
    private DockPanel? progressHeader;
    private TextBlock? progressCount;
    private ScrollViewer? progressScroll;
    private Button? progressListButton,progressTilesButton;
    private Action? refreshProgressFormats;
    private readonly Dictionary<string,TransferView> progressViews=new(StringComparer.Ordinal);
    private readonly Dictionary<string,ProgressOperationState> progressStates=new(StringComparer.Ordinal);
    // Copying and downloads that the person moved to the capsule, or hid, do not take the island.
    private IReadOnlyList<ProgressOperation> IslandTransfers=>ContentPlaces.Transfers(app.Settings,app.Progress?.Operations??Array.Empty<ProgressOperation>(),ContentPlaces.Island);
    // A recording, an event, the battery: anything sent to the island that it does not draw by itself.
    private MayBiActivity? ClosedContent
    {
        get
        {
            if(app.Tools?.ActivityRegistry is not {} registry||RecordingOnIsland||ClosedProgressActive||app.Notifications.Current!=null||FeedbackVisible||ClosedVoiceActivity||ActiveCountdown()!=null)return null;
            return registry.OnIsland(app.Settings,false)??(ClosedMediaActive?null:registry.OnIsland(app.Settings,true));
        }
    }
    private static string ClosedContentText(MayBiActivity content)=>ContentSymbol.HoldsValue(content.Icon)?"":content.Title.Length==0||content.Title==content.Value||ContentPlaces.Calm(MayBiActivityRegistry.Kind(content.Id))?content.Value:content.Value+" · "+content.Title;
    internal bool ClosedRowActive=>RecordingOnIsland||ClosedProgressActive||ClosedContent!=null;
    internal bool ClosedProgressActive=>!RecordingOnIsland&&IslandTransfers.Count>0&&app.Notifications.Current==null&&!FeedbackVisible&&!ClosedVoiceActivity&&ActiveCountdown()==null;
    internal string ClosedProgressText=>ClosedTransferText(IslandTransfers);
    internal double ProgressStripValue=>progressFill.RenderTransform is ScaleTransform scale?scale.ScaleX:0;
    internal bool ProgressStripVisible=>progressTrack.Visibility==Visibility.Visible||feedbackMeter.Visibility==Visibility.Visible;
    private bool ProgressPeekWanted=>IslandTransfers.Count>0;
    // While something is transferring (or has just ended), hovering shows the transfers alone.
    // A paused list, a file drag or an automatic preview keeps the normal deck.
    private bool ProgressPeekOnly=>IslandTransfers.Any(o=>!o.Paused)&&!fileDragActive&&!shelfDropBrowsing&&previewKind.Length==0;

    private static string StateText(ProgressOperationState state)=>state switch
    {
        ProgressOperationState.Paused=>Localization.Text("Paused"),ProgressOperationState.Cancelled=>Localization.Text("Cancelled"),
        ProgressOperationState.Failed=>Localization.Text("Interrupted"),ProgressOperationState.Completed=>Localization.Text("Done"),_=>""
    };
    private static string StateIcon(ProgressOperation operation)=>operation.State switch
    {
        ProgressOperationState.Paused=>"pause",ProgressOperationState.Cancelled=>"x",ProgressOperationState.Failed=>"warning-triangle",ProgressOperationState.Completed=>"check",_=>operation.Icon
    };
    private Brush StateBrush(ProgressOperationState state)=>state is ProgressOperationState.Running or ProgressOperationState.Completed
        ?ThemePalette.ProgressBrush(app.Settings):UI.Brush(state switch
    {
        ProgressOperationState.Paused=>"#E8C468",ProgressOperationState.Cancelled=>"#A9AFB9",_=>"#E58B8B"
    });
    // What the closed island talks about: a problem first, then whatever is moving.
    private static ProgressOperation? Headline(IReadOnlyList<ProgressOperation> operations)=>
        operations.FirstOrDefault(o=>o.State==ProgressOperationState.Failed)??operations.FirstOrDefault(o=>o.State==ProgressOperationState.Running)??operations.FirstOrDefault();
    private static string ClosedTransferText(IReadOnlyList<ProgressOperation> operations)
    {
        if(Headline(operations) is not {} head)return "";
        if(head.State==ProgressOperationState.Running)return ProgressText.Closed(operations.Where(o=>o.State==ProgressOperationState.Running).ToArray());
        string name=head.Name.Length>22?head.Name[..21].TrimEnd()+"…":head.Name;
        return StateText(head.State)+" · "+name;
    }

    private void InitializeProgressIsland(Grid header)
    {
        progressIcon=Icons.Create("downloads",15);progressIcon.Margin=new(0,0,8,0);progressIcon.VerticalAlignment=VerticalAlignment.Center;progressIcon.Visibility=Visibility.Collapsed;progressIcon.IsHitTestVisible=false;
        header.Children.Add(progressIcon);
        progressTrack.Child=progressFill;visuals.Children.Add(progressTrack);progressBar=new(progressFill);visuals.Children.Insert(0,feedbackMeter);visuals.Children.Add(feedbackDevice);
    }
    // Called on the UI thread whenever the list of transfers or their values change.
    internal void RefreshProgress()
    {
        if(!IsLoaded)return;
        ReactToTransfers();
        bool wanted=ProgressPeekWanted,only=ProgressPeekOnly;
        if(wanted!=progressDeckShown||only!=progressDeckOnly){progressDeckShown=wanted;progressDeckOnly=only;if(peekId==ProgressPeekId&&!wanted)peekId="media";InvalidateHoverDeck();}
        if(peeking&&peekId==ProgressPeekId){UpdateProgressPeek();FitProgressDeck();}
        UpdateProgressStrip();
        app.PublishUpdate(RuntimeChange.Clock);
    }
    // Spark reacts to the one most important change, with the gestures it already knows.
    private void ReactToTransfers()
    {
        var operations=app.Progress?.Operations??Array.Empty<ProgressOperation>();
        bool wasIdle=progressStates.Count==0;PetCue? cue=null;int weight=0;
        void Offer(PetCue next,int priority){if(priority>weight){cue=next;weight=priority;}}
        foreach(var operation in operations)
        {
            if(!progressStates.TryGetValue(operation.Id,out var before)){if(wasIdle&&operation.State==ProgressOperationState.Running)Offer(PetCue.TimerStart,1);}
            else if(before!=operation.State)
                switch(operation.State)
                {
                    case ProgressOperationState.Failed or ProgressOperationState.Cancelled:Offer(PetCue.TimerCancel,5);break;
                    case ProgressOperationState.Completed:Offer(PetCue.TimerFinished,4);break;
                    case ProgressOperationState.Paused:Offer(PetCue.TimerPause,3);break;
                    case ProgressOperationState.Running when before==ProgressOperationState.Paused:Offer(PetCue.TimerResume,2);break;
                }
        }
        progressStates.Clear();foreach(var operation in operations)progressStates[operation.Id]=operation.State;
        if(cue is {} reaction&&!DiagnosticRun)PetCueArrived(reaction);
    }
    private void UpdateProgressStrip()
    {
        if(progressIcon==null)return;
        UpdateRecordingBar();
        bool closed=ClosedProgressActive&&!expanded&&!peeking&&!noticeShowing&&!IsTucked&&!userHidden;
        var operations=IslandTransfers;
        var head=Headline(operations);
        // Volume or brightness takes the row for two seconds and uses the same icon place and line.
        bool feedback=FeedbackVisible&&!noticeShowing&&!IsTucked;closed|=feedback;
        var content=closed||expanded||peeking||noticeShowing||IsTucked||userHidden?null:ClosedContent;closed|=content!=null;
        string icon=feedback?feedbackGlyph:content!=null?ContentSymbol.Glyph(app.Settings,content):head==null?"downloads":StateIcon(head);
        if(icon!=progressIconName&&progressIcon.Parent is Grid header)
        {
            progressIconName=icon;int index=header.Children.IndexOf(progressIcon);var next=content==null?Icons.Create(icon,15):ContentSymbol.Create(icon,15,ContentSymbol.Tint(MayBiActivityRegistry.Kind(content.Id),summary.Foreground),12);
            next.Margin=progressIcon.Margin;next.VerticalAlignment=VerticalAlignment.Center;next.IsHitTestVisible=false;next.Visibility=progressIcon.Visibility;
            header.Children.RemoveAt(index);header.Children.Insert(index,next);progressIcon=next;
        }
        bool device=feedback&&feedbackKind==FeedbackKind.Device;
        feedbackDevice.Visibility=device?Visibility.Visible:Visibility.Collapsed;feedbackDevice.Height=app.Settings.Height;
        string look=feedback&&!device?IslandFeedbackLook.For(app.Settings):IslandFeedbackLook.Line;
        if(look==IslandFeedbackLook.Line)feedbackMeter.Hide();
        // The percentage of the volume stands on the right; any other text follows its icon.
        closedSummaryHost.HorizontalAlignment=feedback?HorizontalAlignment.Right:HorizontalAlignment.Stretch;
        progressIcon.Visibility=closed&&!device?Visibility.Visible:Visibility.Collapsed;
        double lead=activity.Margin.Left+(content!=null&&activity.Margin.Left>0?8:0);
        if(closed&&Math.Abs(progressIcon.Margin.Left-lead)>.5)progressIcon.Margin=new(lead,0,8,0);
        progressTrack.Visibility=closed&&!device&&look==IslandFeedbackLook.Line?Visibility.Visible:Visibility.Collapsed;
        if(device&&noticeEdge!=null)noticeEdge.Visibility=Visibility.Collapsed;
        if(!closed||device||head==null&&!feedback&&content==null)return;
        progressTrack.Background=UI.Brush("#26FFFFFF");progressFill.Background=StateBrush(feedback||content!=null?ProgressOperationState.Running:head!.State);
        // The Spark pet sits at the right edge and covers the full height, so the line stops before it.
        // On the left the line starts under the icon.
        double start=surface.Notch?15:20,inset=surface.Notch?24:20,reserve=assistantCharacterHost.Visibility==Visibility.Visible&&assistantCharacterButton!=null?assistantCharacterButton.Width+assistantCharacterButton.Margin.Right+6:inset;
        reserve=Math.Max(inset,reserve);
        // The number ends where the line ends.
        if(feedback)closedSummaryHost.Margin=new(0,0,Math.Max(0,reserve-compact.Padding.Right),0);
        progressTrack.Width=Math.Max(24,ClosedContentWidth-start-reserve);progressFill.Width=progressTrack.Width;
        progressTrack.Margin=new(0,Math.Max(0,app.Settings.Height-5),reserve-start,0);
        if(look!=IslandFeedbackLook.Line)
        {
            double height=app.Settings.Height;var contour=surface.Contour.Bounds;
            double left=(visuals.ActualWidth-ClosedContentWidth)/2+start+IslandFeedbackMeter.IconGap;
            var place=look==IslandFeedbackLook.Fill?contour:new Rect(left,0,Math.Max(24,ClosedContentWidth-start-IslandFeedbackMeter.IconGap-reserve-IslandFeedbackMeter.NumberPlace),height);
            if(!place.IsEmpty)feedbackMeter.Show(look,place,ThemePalette.ProgressBrush(app.Settings).Color,feedbackLevel);
            if(noticeEdge!=null)noticeEdge.Visibility=Visibility.Collapsed;return;
        }
        if(feedback){progressBar?.Set(feedbackLevel);if(noticeEdge!=null)noticeEdge.Visibility=Visibility.Collapsed;return;}
        if(content!=null)
        {
            if(content.Progress==null)progressTrack.Visibility=Visibility.Collapsed;
            progressBar?.Set(content.Progress??0);if(noticeEdge!=null)noticeEdge.Visibility=Visibility.Collapsed;return;
        }
        var running=operations.Where(o=>o.State==ProgressOperationState.Running).ToArray();
        var (fraction,_)=ProgressText.Combined(head!.State==ProgressOperationState.Running?running:new[]{head});
        // An unknown size has no line at all rather than a pretend one.
        if(fraction==null)progressTrack.Visibility=Visibility.Collapsed;
        progressBar?.Set(fraction??0);
        if(noticeEdge!=null)noticeEdge.Visibility=Visibility.Collapsed;
    }

    private FrameworkElement BuildProgressPeek()
    {
        progressPage=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        progressHeader=new DockPanel{Margin=new(2,0,0,4)};
        Button Format(string icon,string name,bool tiles)
        {
            var button=NoticeAction(icon,name,()=>SetProgressFormat(tiles));button.Width=button.Height=button.MinHeight=22;button.Content=Icons.Create(icon,12);button.Margin=new(2,0,0,0);
            DockPanel.SetDock(button,Dock.Right);return button;
        }
        progressTilesButton=Format("tiles","Show transfers as tiles",true);progressListButton=Format("rows","Show transfers as a list",false);
        progressHeader.Children.Add(progressTilesButton);progressHeader.Children.Add(progressListButton);
        // The two view buttons stay out of the way until the pointer or the keyboard comes to the header.
        void ShowFormats(){double shown=progressHeader.IsMouseOver||progressHeader.IsKeyboardFocusWithin?1:0;progressTilesButton.Opacity=shown*(app.Settings.ProgressTiles?1:.4);progressListButton.Opacity=shown*(app.Settings.ProgressTiles?.4:1);}
        progressHeader.Background=Brushes.Transparent;progressHeader.MouseEnter+=(_,_)=>ShowFormats();progressHeader.MouseLeave+=(_,_)=>ShowFormats();progressHeader.IsKeyboardFocusWithinChanged+=(_,_)=>ShowFormats();
        refreshProgressFormats=ShowFormats;
        progressCount=UI.Text("",11,UI.Muted);progressCount.VerticalAlignment=VerticalAlignment.Center;progressHeader.Children.Add(progressCount);
        progressItems=new StackPanel();
        progressScroll=UI.Scroll(progressItems);progressScroll.MaxHeight=ProgressListLimit;
        // Tiles scroll sideways with the ordinary wheel.
        progressScroll.PreviewMouseWheel+=(_,e)=>{if(!progressViewsTiles)return;progressScroll.ScrollToHorizontalOffset(progressScroll.HorizontalOffset-e.Delta/2d);e.Handled=true;};
        downloadsPanel=new(OpenProgressOperation,()=>{if(!DiagnosticRun)app.ShowSettings("OrganizationTools");},
            path=>{if(!DiagnosticRun&&File.Exists(path))ExplorerLaunch.TryRevealConfiguredItem(path);}){Visibility=Visibility.Collapsed};
        progressPage.Children.Add(downloadsPanel);progressPage.Children.Add(progressHeader);progressPage.Children.Add(progressScroll);
        progressViews.Clear();
        return progressPage;
    }
    private void SetProgressFormat(bool tiles)
    {
        if(app.Settings.ProgressTiles==tiles)return;
        app.Settings.ProgressTiles=tiles;
        if(!DiagnosticRun)try{app.Store.Save("settings",app.Settings);}catch(Exception ex){app.Store.Log(ex);}
        UpdateProgressPeek();FitProgressDeck();
    }
    private void UpdateProgressPeek()
    {
        if(progressItems==null||progressScroll==null||progressHeader==null)return;
        var all=IslandTransfers;
        var single=SingleDownload(all);
        downloadsPanel!.Visibility=single!=null?Visibility.Visible:Visibility.Collapsed;progressScroll.Visibility=single!=null?Visibility.Collapsed:Visibility.Visible;
        if(single!=null)
        {
            progressHeader.Visibility=Visibility.Collapsed;
            downloadsPanel.Show(single,EarlierDownloads(single,app.Tools?.RecentDownloads.Items??[]),StateBrush(single.State));return;
        }
        // What is moving comes first; paused rows wait below.
        var operations=all.OrderBy(o=>o.Paused).Take(12).ToArray();
        bool tiles=app.Settings.ProgressTiles&&all.Count>1;
        if(tiles!=progressViewsTiles){progressViewsTiles=tiles;progressViews.Clear();progressItems.Children.Clear();}
        progressItems.Orientation=tiles?Orientation.Horizontal:Orientation.Vertical;
        progressScroll.HorizontalScrollBarVisibility=tiles?ScrollBarVisibility.Hidden:ScrollBarVisibility.Disabled;
        progressScroll.VerticalScrollBarVisibility=tiles?ScrollBarVisibility.Disabled:ScrollBarVisibility.Hidden;
        progressHeader.Visibility=all.Count>1?Visibility.Visible:Visibility.Collapsed;
        int moving=all.Count(operation=>operation.State==ProgressOperationState.Running);progressCount!.Text=moving>0?Localization.Format("In progress: {0}",moving):"";
        refreshProgressFormats?.Invoke();
        foreach(var gone in progressViews.Keys.Where(id=>operations.All(o=>o.Id!=id)).ToArray()){progressItems.Children.Remove(progressViews[gone].Root);progressViews.Remove(gone);}
        for(int i=0;i<operations.Length;i++)
        {
            var operation=operations[i];
            if(!progressViews.TryGetValue(operation.Id,out var view))progressViews[operation.Id]=view=new(this,tiles);
            view.Show(operation,StateBrush(operation.State));
            if(all.Count==1)
            {
                view.Root.Background=Brushes.Transparent;
                view.Root.BorderBrush=Brushes.Transparent;
                view.Root.Padding=new(1,2,1,2);
            }
            else if(!tiles)view.Root.Padding=new(9,5,10,5);
            view.Root.Margin=tiles?new(i==0?0:6,0,0,0):new(0,i==0?0:5,0,0);
            if(progressItems.Children.IndexOf(view.Root)!=i){progressItems.Children.Remove(view.Root);progressItems.Children.Insert(i,view.Root);}
        }
    }
    // The hover surface is only as tall as the transfers need: one transfer, one small card.
    private double ProgressDeckHeight()
    {
        EnsurePeekView(ProgressPeekId);
        // Fill with the current rows first, so the surface and its page get the same height.
        UpdateProgressPeek();
        double full=app.Settings.HoverHeight;
        var safe=PeekLayout.SafeBounds(PeekSurfaceWidth,full,app.Settings.Radius,surface.Notch);
        // Measure the rows themselves: the scroll viewer has no size before it is first shown.
        if(downloadsPanel is {Visibility:Visibility.Visible} downloads)
        {
            downloads.Measure(new Size(safe.Width,double.PositiveInfinity));
            return Math.Clamp(downloads.DesiredSize.Height+(full-safe.Height)+4,76,Math.Max(full,230));
        }
        progressItems!.Measure(new Size(safe.Width,double.PositiveInfinity));
        double content=Math.Min(ProgressListLimit,progressItems.DesiredSize.Height)+(progressHeader!.Visibility==Visibility.Visible?26:0);
        return Math.Clamp(content+(full-safe.Height)+4,76,Math.Max(full,230));
    }
    private void FitProgressDeck()
    {
        if(!peeking||noticeShowing||assistantPeeking||peekId!=ProgressPeekId)return;
        ApplyPeekGeometry();motion.Go(surface,IslandSurface.SurfaceHeightProperty,PeekTargetHeight,app.Settings.AnimationMs);
    }
    internal void OpenProgressOperation(ProgressOperation operation)
    {
        if(DiagnosticRun)return;
        try
        {
            // ShortcutService only opens files and web links, so the Steam protocol is started directly.
            if(operation.Source==ProgressSource.Steam)System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("steam://open/downloads"){UseShellExecute=true})?.Dispose();
            else if(operation.Path is {} path&&File.Exists(path))ExplorerLaunch.TryRevealConfiguredItem(path);
            else if(operation.Source==ProgressSource.Copy&&operation.Id.Split(':') is [_,var handle,..]&&long.TryParse(handle,out long window))SetForegroundWindow(new IntPtr(window));
        }
        catch(Exception ex){app.Store.Log(ex);}
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);

    // One transfer, as a glass row or as a square tile with a ring. A paused, cancelled or broken
    // transfer changes its icon and tint, so it reads at a glance.
    private sealed class TransferView
    {
        internal readonly Border Root;
        private readonly bool tile;
        private readonly Grid badge=new();
        private readonly Border plate=new();
        private readonly TextBlock name=UI.Text("",12),percent=UI.Text("",11,UI.Muted),detail=UI.Text("",10.5,UI.Muted);
        private readonly Border? track;
        private readonly SmoothFill? bar;
        private readonly ProgressRing? ring;
        private string icon="";
        private ProgressOperation? current;
        internal TransferView(OverlayWindow owner,bool tile)
        {
            this.tile=tile;
            name.FontWeight=FontWeights.SemiBold;name.TextWrapping=detail.TextWrapping=percent.TextWrapping=TextWrapping.NoWrap;
            name.TextTrimming=detail.TextTrimming=percent.TextTrimming=TextTrimming.CharacterEllipsis;
            System.Windows.Documents.Typography.SetNumeralAlignment(percent,FontNumeralAlignment.Tabular);System.Windows.Documents.Typography.SetNumeralAlignment(detail,FontNumeralAlignment.Tabular);
            FrameworkElement content;
            if(tile)
            {
                badge.Width=badge.Height=40;badge.HorizontalAlignment=HorizontalAlignment.Center;
                ring=new ProgressRing{Width=40,Height=40};badge.Children.Add(ring);
                var column=new StackPanel();column.Children.Add(badge);
                name.FontSize=10.5;name.TextAlignment=percent.TextAlignment=TextAlignment.Center;name.Margin=new(0,5,0,0);percent.FontSize=10;
                column.Children.Add(name);column.Children.Add(percent);content=column;
            }
            else
            {
                badge.Width=badge.Height=28;badge.VerticalAlignment=VerticalAlignment.Center;badge.Margin=new(0,0,10,0);
                plate.CornerRadius=new(8);badge.Children.Add(plate);
                var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});grid.ColumnDefinitions.Add(new());grid.Children.Add(badge);
                var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(text,1);
                var top=new DockPanel();DockPanel.SetDock(percent,Dock.Right);percent.Margin=new(8,0,0,0);percent.VerticalAlignment=VerticalAlignment.Center;top.Children.Add(percent);top.Children.Add(name);
                percent.FontSize=12;percent.FontWeight=FontWeights.SemiBold;
                var fill=new Border{Height=2,CornerRadius=new(1),HorizontalAlignment=HorizontalAlignment.Stretch};bar=new(fill);
                track=new Border{Height=2,CornerRadius=new(1),Margin=new(0,5,0,4),Background=UI.Brush("#24FFFFFF"),ClipToBounds=true,Child=fill};
                text.Children.Add(top);text.Children.Add(track);text.Children.Add(detail);grid.Children.Add(text);content=grid;
            }
            Root=new Border{Child=content,CornerRadius=new(12),Padding=tile?new(6,8,6,7):new(9,5,10,5),BorderThickness=new(1),Cursor=Cursors.Hand};
            if(tile)Root.Width=82;
            Root.MouseLeftButtonUp+=(_,e)=>{if(current!=null){owner.OpenProgressOperation(current);e.Handled=true;}};
            Root.MouseEnter+=(_,_)=>Root.Opacity=.88;Root.MouseLeave+=(_,_)=>Root.Opacity=1;
        }
        internal void Show(ProgressOperation operation,Brush tint)
        {
            current=operation;
            bool plain=operation.State is ProgressOperationState.Running or ProgressOperationState.Completed;
            var color=((SolidColorBrush)tint).Color;
            Brush Wash(byte alpha){var brush=new SolidColorBrush(Color.FromArgb(alpha,color.R,color.G,color.B));brush.Freeze();return brush;}
            Root.Background=plain?UI.Brush("#12FFFFFF"):Wash(30);Root.BorderBrush=plain?UI.Brush("#1CFFFFFF"):Wash(96);
            // A moving file has the colour and sign of its type; anything else shows its state.
            var type=TransferBadge.For(operation);
            plate.Background=!plain?Wash(48):operation.State==ProgressOperationState.Running?type.Fill:UI.Brush("#1AFFFFFF");
            string next=operation.State==ProgressOperationState.Running&&!tile?type.Icon:StateIcon(operation);
            if(icon!=next){icon=next;if(badge.Children.Count>1)badge.Children.RemoveAt(1);var image=Icons.Create(next,15);image.HorizontalAlignment=HorizontalAlignment.Center;image.VerticalAlignment=VerticalAlignment.Center;badge.Children.Add(image);}
            name.Text=operation.Name;
            string state=StateText(operation.State),share=ProgressText.Percent(operation.Fraction);
            string line=ProgressText.Detail(operation);
            if(tile)
            {
                percent.Text=state.Length>0?state:share.Length>0?share:ProgressText.Bytes(operation.Done);
                percent.Foreground=plain?UI.Muted:tint;Root.ToolTip=operation.Name+"\n"+line;
                ring!.Brush=tint;ring.Set(operation.State==ProgressOperationState.Completed?1:operation.Fraction??0);
            }
            else
            {
                percent.Text=operation.State==ProgressOperationState.Running?share:state;
                percent.Foreground=plain?name.Foreground:tint;
                if(operation.State==ProgressOperationState.Running){Root.ToolTip=line;line=ProgressText.RowDetail(operation);}else Root.ToolTip=null;
                // The state already stands on the right, so the line underneath keeps the share instead.
                if(operation.Paused)line=line.Replace(Localization.Text("Paused"),share).TrimEnd(' ','·');
                if(operation.Source==ProgressSource.Steam&&operation.State==ProgressOperationState.Running&&operation.Verb=="Installing")line=Localization.Text("Installing")+" · "+line;
                detail.Text=line;
                track!.Visibility=operation.Fraction.HasValue?Visibility.Visible:Visibility.Collapsed;
                bar!.Fill.Background=tint;bar.Set(operation.State==ProgressOperationState.Completed?1:operation.Fraction??0);
            }
            System.Windows.Automation.AutomationProperties.SetName(Root,operation.Name+" · "+(state.Length>0?state+" · ":"")+ProgressText.Detail(operation));
        }
    }

    // A bar fill that glides to each new value when motion is on.
    private sealed class SmoothFill
    {
        // Every step gets a new frozen transform. A change inside the same transform does not mark the border
        // as changed, so a picture of the window kept the old place of the line.
        private static readonly DependencyProperty ShownProperty=DependencyProperty.RegisterAttached("ShownProgress",typeof(double),typeof(SmoothFill),
            new PropertyMetadata(0d,(fill,change)=>((Border)fill).RenderTransform=At((double)change.NewValue)));
        internal readonly Border Fill;
        private double target=-1;
        internal SmoothFill(Border fill){Fill=fill;fill.RenderTransform=At(0);}
        private static ScaleTransform At(double share){var scale=new ScaleTransform(share,1);scale.Freeze();return scale;}
        internal void Set(double value)
        {
            if(value==target)return;
            double from=(double)Fill.GetValue(ShownProperty);target=value;Fill.BeginAnimation(ShownProperty,null);Fill.SetValue(ShownProperty,value);
            if(Fill.IsVisible&&Motion.Enabled)Fill.BeginAnimation(ShownProperty,new DoubleAnimation(from,value,TimeSpan.FromMilliseconds(450)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
        }
    }

    // The tile's circular progress: a faint ring with an arc from the top.
    private sealed class ProgressRing : FrameworkElement
    {
        private static readonly DependencyProperty ValueProperty=DependencyProperty.Register("Value",typeof(double),typeof(ProgressRing),new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
        private double target=-1;
        internal Brush Brush {get;set;}=Brushes.White;
        internal double Thickness {get;init;}=2.5;
        internal void Set(double value)
        {
            InvalidateVisual();if(value==target)return;
            double from=(double)GetValue(ValueProperty);target=value;BeginAnimation(ValueProperty,null);SetValue(ValueProperty,value);
            if(IsVisible&&Motion.Enabled)BeginAnimation(ValueProperty,new DoubleAnimation(from,value,TimeSpan.FromMilliseconds(450)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
        }
        protected override void OnRender(DrawingContext drawing)
        {
            double radius=Math.Min(ActualWidth,ActualHeight)/2-2;if(radius<=0)return;
            var center=new Point(ActualWidth/2,ActualHeight/2);
            drawing.DrawEllipse(null,new Pen(UI.Brush("#24FFFFFF"),Thickness),center,radius,radius);
            double value=Math.Clamp((double)GetValue(ValueProperty),0,1);if(value<=0)return;
            var pen=new Pen(Brush,Thickness){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            if(value>=.999){drawing.DrawEllipse(null,pen,center,radius,radius);return;}
            double angle=value*Math.PI*2-Math.PI/2;
            var arc=new StreamGeometry();
            using(var context=arc.Open())
            {
                context.BeginFigure(new Point(center.X,center.Y-radius),false,false);
                context.ArcTo(new Point(center.X+radius*Math.Cos(angle),center.Y+radius*Math.Sin(angle)),new Size(radius,radius),0,value>.5,SweepDirection.Clockwise,true,false);
            }
            drawing.DrawGeometry(null,pen,arc);
        }
    }
}
