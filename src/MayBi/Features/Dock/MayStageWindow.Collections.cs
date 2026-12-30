using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal sealed partial class MayStageWindow
{
    private readonly Dictionary<DockWindowIdentity,string> liveGroups=[];
    private readonly Dictionary<IntPtr,StageWindowCollection> collections=[];
    private readonly HashSet<string> expandedCollections=[];
    private DispatcherTimer? collectionHover;
    private string pendingCollection="";
    private Point groupDragOrigin;
    private IntPtr groupDragSurface;
    private StageDragPresentation? groupDragGhost;
    private Point groupDragGrip;
    private double groupDragScaleX=1,groupDragScaleY=1;
    private int groupDragGeneration;
    internal bool DiagnosticDragPresentation=>coordinator.Fixture&&groupDragGhost!=null;
    internal bool DiagnosticDragUsesLivePreview=>coordinator.Fixture&&groupDragGhost?.Live==true;
    internal bool NativeDragging=>Dragging;
    internal bool KeepNativePressOnLeave=>Dragging||groupDragSurface!=IntPtr.Zero&&GetCapture()==groupDragSurface;
    internal int DiagnosticGroupCount=>collections.Values.DistinctBy(g=>g.Id).Count(g=>g.Windows.Length>1);
    internal bool DiagnosticPrivatePreview(IntPtr source)=>visual.TryGetValue(source,out var card)&&MayStagePolicy.Private(app.Settings,card.Window)&&!thumbnails.ContainsKey(source);
    internal void DiagnosticGroupWindows(DockWindow source,DockWindow target){if(coordinator.Fixture)GroupTogether(source,target);}
    internal void DiagnosticExpandGroup(IntPtr source){if(coordinator.Fixture&&entries.FirstOrDefault(w=>w.Handle==source) is {} window)ToggleCollection(window);}

    private void InitializeCollections()
    {
        collectionHover=new(DispatcherPriority.Background,Dispatcher){Interval=TimeSpan.FromMilliseconds(400)};
        collectionHover.Tick+=(_,_)=>
        {
            collectionHover.Stop();if(closed||Dragging||Pressing||MenuOpen)return;
            if(pendingCollection.Length>0&&collections.Values.Any(g=>g.Id==pendingCollection)&&IsMouseOver)
            {expandedCollections.Add(pendingCollection);Rebuild();}
            else if(!IsMouseOver&&expandedCollections.Count>0){expandedCollections.Clear();Rebuild();}
        };
        MouseLeave+=(_,_)=>{if(MayStagePolicy.Stacks(app.Settings,SurfaceSettings)){pendingCollection="";collectionHover.Stop();collectionHover.Start();}};
    }
    private DockWindow[] PresentCollections(DockWindow[] windows)
    {
        var identities=entries.Select(w=>new DockWindowIdentity(w.Handle,w.Pid)).ToHashSet();
        foreach(var stale in liveGroups.Keys.Where(k=>!identities.Contains(k)).ToArray())liveGroups.Remove(stale);
        collections.Clear();var result=new List<DockWindow>();
        foreach(var group in MayStagePolicy.Collections(app.Settings,windows,liveGroups,MayStagePolicy.Stacks(app.Settings,SurfaceSettings)))
        {
            foreach(var window in group.Windows)collections[window.Handle]=group;
            result.AddRange(IsCollapsed(group)?group.Windows.Take(1):group.Windows);
        }
        return result.ToArray();
    }
    private bool IsCollapsed(StageWindowCollection group)=>MayStagePolicy.Stacks(app.Settings,SurfaceSettings)&&MayStagePolicy.OneApp(group)&&!expandedCollections.Contains(group.Id);
    private bool Collapsed(DockWindow window)=>collections.TryGetValue(window.Handle,out var group)&&IsCollapsed(group);
    private StageWindowCollection? VisibleCollection(DockWindow window)
        =>collections.TryGetValue(window.Handle,out var group)&&(group.Manual||group.Windows.Length>1)&&!IsCollapsed(group)?group:null;
    // Under the picture: the app, or the window's own title where the person asked for titles or the frame already names the app.
    private string CardName(DockWindow window)
    {
        if(collections.TryGetValue(window.Handle,out var group)&&IsCollapsed(group))return group.Name;
        bool title=SurfaceSettings.MayStageShowWindowTitle||look.TitlesOnHover||VisibleCollection(window)!=null;
        return title?CardCaption(window):window.Name;
    }
    private string CardCaption(DockWindow window)
    {
        if(collections.TryGetValue(window.Handle,out var group)&&IsCollapsed(group))
            return $"{group.Name} · {group.Windows.Length}";
        return MayStagePolicy.Private(app.Settings,window)?window.Name:string.IsNullOrWhiteSpace(window.Title)?window.Name:window.Title;
    }
    private string CollectionPresentationKey(IEnumerable<DockWindow> shown)=>string.Join("|",shown.Select(w=>$"{(Collapsed(w)?CardCaption(w):"")}/{MayStagePolicy.Private(app.Settings,w)}"));
    private bool ToggleCollection(DockWindow window)
    {
        if(!Collapsed(window)||!collections.TryGetValue(window.Handle,out var group))return false;
        expandedCollections.Add(group.Id);collectionHover?.Stop();Rebuild();return true;
    }
    private void HoverCollection(DockWindow window)
    {
        if(!MayStagePolicy.Stacks(app.Settings,SurfaceSettings)||!Collapsed(window)||collectionHover==null||Dragging||Pressing)return;
        pendingCollection=collections[window.Handle].Id;collectionHover.Stop();collectionHover.Start();
    }
    private static Point ClientPoint(IntPtr position)
    {long packed=position.ToInt64();return new((short)(packed&0xffff),(short)((packed>>16)&0xffff));}
    private void BeginNativeDrag(IntPtr surface,IntPtr position)
    {
        groupDragSurface=surface;groupDragOrigin=ClientPoint(position);
        var dpi=VisualTreeHelper.GetDpi(this);groupDragScaleX=dpi.DpiScaleX;groupDragScaleY=dpi.DpiScaleY;
        if(visual.TryGetValue(nativeTarget.Handle,out var card))
        {
            var origin=card.Preview.TranslatePoint(new(0,0),this);
            groupDragGrip=DockDragGeometry.Grip(groupDragOrigin.X/groupDragScaleX,groupDragOrigin.Y/groupDragScaleY,origin.X,origin.Y,card.Preview.ActualWidth,card.Preview.ActualHeight);
        }
        // Capture is owned by this physical gesture only, including transparent
        // gaps between shaped cards. No global hook or idle pointer polling.
        if(!nativeTargetIsChip)SetCapture(surface);
    }
    private bool TrackGroupDrag(IntPtr position,bool leftDown)
    {
        if(nativeTarget.Handle==IntPtr.Zero||nativeTargetIsChip)return false;
        if(!leftDown){CancelNativePress();return true;}
        var delta=ClientPoint(position)-groupDragOrigin;
        if(!Dragging&&(Math.Abs(delta.X)/groupDragScaleX>SystemParameters.MinimumHorizontalDragDistance||Math.Abs(delta.Y)/groupDragScaleY>SystemParameters.MinimumVerticalDragDistance))
        {Dragging=true;Cursor=Cursors.Hand;collectionHover?.Stop();StartDragPresentation(position);}
        return KeepNativePressOnLeave;
    }
    private void StartDragPresentation(IntPtr position)
    {
        if(!visual.TryGetValue(nativeTarget.Handle,out var card)||!DockWindowCatalog.Valid(card.Window))return;
        try
        {
            double width=card.Preview.ActualWidth,height=card.Preview.ActualHeight;if(width<1||height<1)return;
            var point=ClientPoint(position);var physical=PointToScreen(new(point.X/groupDragScaleX,point.Y/groupDragScaleY));
            var initial=new Native.Point{X=(int)Math.Round(physical.X),Y=(int)Math.Round(physical.Y)};
            bool battery=System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus==System.Windows.Forms.PowerLineStatus.Offline;
            var screens=System.Windows.Forms.Screen.AllScreens.Select(screen=>new DockDragScreen(screen.Bounds,Native.Scale(screen),
                DockDragGeometry.FrameRate(app.Settings.Performance,(int)Native.RefreshRate(screen),battery,app.Usage.cpu))).ToArray();
            int generation=++groupDragGeneration;
            void Cancel()=>Dispatcher.BeginInvoke(new Action(()=>{if(generation==groupDragGeneration&&Dragging)CancelNativePress();}));
            bool live=SurfaceSettings.MayStageLivePreviews&&!MayStagePolicy.Private(app.Settings,card.Window)&&MayStageLiveSource(card.Window);
            var preview=live?NativeStageDragGhost.Start(card.Window,width,height,groupDragGrip,screens,initial,coordinator.Fixture?null:Cancel):null;
            groupDragGhost=new(preview,preview?.Ready,change=>Dispatcher.BeginInvoke(change));
            if(!groupDragGhost.Live)
            {
                // Only authored shell and cached app icon are rasterized here.
                // Never render a source window, card caption or user content.
                var artwork=card.DragFallback(width,height);artwork.Measure(new(width,height));artwork.Arrange(new Rect(0,0,width,height));artwork.UpdateLayout();
                int pw=Math.Clamp((int)Math.Ceiling(width*Math.Max(2,groupDragScaleX)),1,768),ph=Math.Clamp((int)Math.Ceiling(height*Math.Max(2,groupDragScaleY)),1,768);
                var bitmap=new RenderTargetBitmap(pw,ph,pw*96/width,ph*96/height,PixelFormats.Pbgra32);bitmap.Render(artwork);bitmap.Freeze();
                var pixels=new byte[pw*ph*4];bitmap.CopyPixels(pixels,pw*4,0);
                groupDragGhost.ShowSimple(()=>NativeDockDragGhost.Start(pixels,pw,ph,width,height,groupDragGrip,screens,initial,cancelled:coordinator.Fixture?null:Cancel) is {} simple?simple.Release:null);
            }
        }
        catch{groupDragGhost?.Dispose();groupDragGhost=null;}
    }
    private bool CompleteNativeDrag(DockWindow? target)
    {
        if(!Dragging)return false;
        if(target!=null&&target.Handle!=nativeTarget.Handle&&entries.FirstOrDefault(w=>nativeTarget.Matches(w)) is {} source)
            Dispatcher.BeginInvoke(new Action(()=>{if(!closed)GroupTogether(source,target);}));
        return true; // A released drag never becomes an accidental window click.
    }
    private void EndNativeDrag()
    {
        var surface=groupDragSurface;groupDragSurface=IntPtr.Zero;Dragging=false;Cursor=Cursors.Arrow;
        groupDragGeneration++;groupDragGhost?.Dispose();groupDragGhost=null;
        if(surface!=IntPtr.Zero&&GetCapture()==surface)ReleaseCapture();
    }
    private void GroupTogether(DockWindow source,DockWindow target)
    {
        if(MayStagePolicy.AppIdentity(source).Length==0||MayStagePolicy.AppIdentity(target).Length==0)return;
        var destination=collections.TryGetValue(target.Handle,out var collection)&&collection.Manual?app.Settings.MayStageGroups.FirstOrDefault(g=>g.Id==collection.Id):null;
        bool created=destination==null;
        if(destination==null)
        {
            if(app.Settings.MayStageGroups.Count>=64)return;
            destination=new(){Name=Localization.Text("Window group")+" "+(app.Settings.MayStageGroups.Count+1)};app.Settings.MayStageGroups.Add(destination);
            AddGroupWindow(destination,target);
        }
        AddGroupWindow(destination,source);expandedCollections.Remove(destination.Id);page=0;SaveCollections();
        if(created&&!coordinator.Fixture)RenameGroup(destination);
    }
    private void AddGroupWindow(MayStageWindowGroup destination,DockWindow window)
    {
        var identity=new DockWindowIdentity(window.Handle,window.Pid);
        if(liveGroups.TryGetValue(identity,out var old)&&old!=destination.Id&&app.Settings.MayStageGroups.FirstOrDefault(g=>g.Id==old) is {} former)
            RemoveGroupWindow(former,window);
        var member=new MayStageGroupMember(MayStagePolicy.AppIdentity(window),window.Title);
        foreach(var group in app.Settings.MayStageGroups.Where(g=>g.Id!=destination.Id))group.Members.RemoveAll(m=>m==member);
        if(!destination.Members.Contains(member))destination.Members.Add(member);
        liveGroups[identity]=destination.Id;
    }
    private void RemoveGroupWindow(MayStageWindowGroup group,DockWindow window)
    {
        string id=MayStagePolicy.AppIdentity(window);
        var member=group.Members.FirstOrDefault(m=>m.App.Equals(id,StringComparison.OrdinalIgnoreCase)&&m.Caption==window.Title)
            ??group.Members.FirstOrDefault(m=>m.App.Equals(id,StringComparison.OrdinalIgnoreCase));
        if(member!=null)group.Members.Remove(member);liveGroups.Remove(new(window.Handle,window.Pid));
    }
    private void SaveCollections()
    {
        app.Settings.MayStageGroups.RemoveAll(g=>g.Members.Count==0);
        foreach(var source in thumbnails.Keys.Where(h=>visual.TryGetValue(h,out var card)&&MayStagePolicy.Private(app.Settings,card.Window)).ToArray())
        {thumbnails[source].Dispose();thumbnails.Remove(source);}
        signature="";Rebuild();if(!coordinator.Fixture)app.ChangeSettings();
    }
    private void RenameGroup(MayStageWindowGroup group)
    {
        if(coordinator.Fixture)return;
        var panel=new StackPanel{Margin=new(18)};
        panel.Children.Add(UI.Caption("Stage group name",12,MayFinderAppearance.Muted));
        var name=new TextBox{Text=group.Name,MaxLength=120,MinHeight=34,Margin=new(0,8,0,12)};panel.Children.Add(name);
        var dialog=DockAppGroupArtwork.Window(this,"Rename Stage group",390,185,panel);
        var save=new Button{Content=Localization.Text("Save"),IsDefault=true,MinHeight=32,HorizontalAlignment=HorizontalAlignment.Right,MinWidth=90};
        save.Click+=(_,_)=>{if(!DockPersonalization.ValidName(name.Text))return;group.Name=name.Text.Trim();SaveCollections();dialog.Close();};panel.Children.Add(save);
        dialog.Loaded+=(_,_)=>{name.Focus();name.SelectAll();};dialog.ShowDialog();
    }
    private void AppendCollectionMenu(ContextMenu menu,DockWindow window)
    {
        void Item(string caption,Action action){var item=new MenuItem{Header=Localization.Text(caption)};item.Click+=(_,_)=>{CloseStageMenu();action();};menu.Items.Add(item);}
        if(MayStagePolicy.AppIdentity(window).Length>0)
        {
            bool value=MayStagePolicy.Private(app.Settings,window);
            var privacy=new MenuItem{Header=Localization.Text("Private preview for this app"),IsCheckable=true,IsChecked=value};
            privacy.Click+=(_,_)=>{CloseStageMenu();MayStagePolicy.SetPrivate(app.Settings,window,!value);SaveCollections();};menu.Items.Add(privacy);
        }
        if(collections.TryGetValue(window.Handle,out var collection)&&(collection.Manual||collection.Windows.Length>1))
        {
            if(MayStagePolicy.Stacks(app.Settings,SurfaceSettings)&&MayStagePolicy.OneApp(collection))
                Item(Collapsed(window)?"Expand Stage group":"Collapse Stage group",()=>
                {if(!expandedCollections.Remove(collection.Id))expandedCollections.Add(collection.Id);Rebuild();});
            if(collection.Manual&&app.Settings.MayStageGroups.FirstOrDefault(g=>g.Id==collection.Id) is {} group)
            {
                Item("Rename Stage group",()=>RenameGroup(group));
                Item("Remove window from Stage group",()=>{RemoveGroupWindow(group,window);SaveCollections();});
                Item("Ungroup Stage windows",()=>
                {app.Settings.MayStageGroups.Remove(group);foreach(var key in liveGroups.Where(p=>p.Value==group.Id).Select(p=>p.Key).ToArray())liveGroups.Remove(key);expandedCollections.Remove(group.Id);SaveCollections();});
            }
        }
        var add=new MenuItem{Header=Localization.Text("Add window to Stage group")};
        foreach(var group in app.Settings.MayStageGroups)
        {var entry=new MenuItem{Header=group.Name};entry.Click+=(_,_)=>{CloseStageMenu();AddGroupWindow(group,window);SaveCollections();};add.Items.Add(entry);}
        var create=new MenuItem{Header=Localization.Text("New Stage group")};create.Click+=(_,_)=>
        {
            CloseStageMenu();
            if(app.Settings.MayStageGroups.Count>=64||MayStagePolicy.AppIdentity(window).Length==0)return;
            var group=new MayStageWindowGroup{Name=Localization.Text("Window group")+" "+(app.Settings.MayStageGroups.Count+1)};
            app.Settings.MayStageGroups.Add(group);AddGroupWindow(group,window);SaveCollections();RenameGroup(group);
        };add.Items.Add(create);menu.Items.Add(add);
    }
    [DllImport("user32.dll")]private static extern IntPtr SetCapture(IntPtr window);
    [DllImport("user32.dll")]private static extern IntPtr GetCapture();
    [DllImport("user32.dll")]private static extern bool ReleaseCapture();
}
