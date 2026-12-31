using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

internal sealed partial class MayDockLibraryWindow
{
    private readonly Border smartRibbon=new(){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,CornerRadius=new(17),BorderThickness=new(1),Padding=new(4),Height=50};
    private readonly StackPanel ribbonItems=new(){Orientation=Orientation.Horizontal};
    private string ribbonKind="Recommended",ribbonRenderKey="";
    private int? ribbonRankKey;
    private IReadOnlyList<Shortcut> rankedRibbonApps=[];
    private ForegroundUsageBucket[] ribbonForeground=[];
    private readonly List<Button> ribbonAppButtons=[];
    private readonly Canvas widgetLayer=new(){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,ClipToBounds=true};
    private readonly Canvas gridGuides=new(){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,ClipToBounds=true};
    private readonly List<(MayDockLibraryWidget Widget,Border Shell,FrameworkElement Body)> pageWidgets=[];
    private readonly CancellationTokenSource extrasLifetime=new();
    private readonly DispatcherTimer libraryNoteSave=new(){Interval=TimeSpan.FromMilliseconds(500)};
    private bool libraryInstallDatesLoaded,libraryInstallDatesLoading;
    private IReadOnlyDictionary<string,long> libraryInstalled=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
    private string widgetSignature="";
    private bool libraryNoteDirty,updatingLibraryNote;

    internal void DiagnosticAddWidget(string kind){if(!coordinator.Fixture||!Editing)throw new InvalidOperationException();AddPageWidget(kind);}
    internal int DiagnosticWidgetCount=>pageWidgets.Count;
    internal int DiagnosticRibbonCount=>ribbonAppButtons.Count;
    internal string[] DiagnosticRibbonIds=>ribbonAppButtons.Select(b=>(string)b.Tag).ToArray();
    internal bool DiagnosticRibbonHasIcons=>ribbonAppButtons.Count>0&&ribbonAppButtons.All(b=>b.Content is Border { Child:Image });
    internal void DiagnosticRibbonKind(string kind)
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();ribbonKind=kind;RenderSmartRibbon();
    }
    internal void DiagnosticRibbonInstallDates(IReadOnlyDictionary<string,long> installed)
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();libraryInstalled=installed;ribbonRankKey=null;RenderSmartRibbon();
    }
    internal bool DiagnosticRibbonAtBottom
    {
        get
        {
            if(!coordinator.Fixture)throw new InvalidOperationException();UpdateLayout();
            var bounds=new Rect(smartRibbon.TranslatePoint(new(0,0),root),smartRibbon.RenderSize);
            var pagerBounds=new Rect(pages.TranslatePoint(new(0,0),root),pages.RenderSize);
            var boardBounds=new Rect(viewport.TranslatePoint(new(0,0),root),viewport.RenderSize);
            return smartRibbon.IsVisible&&bounds.Width>0&&bounds.Height>0&&bounds.Top>Height*.5&&bounds.Bottom<Height&&bounds.Top>=pagerBounds.Bottom&&bounds.Top>=boardBounds.Bottom&&visibleButtons.All(b=>!bounds.IntersectsWith(new Rect(b.TranslatePoint(new(0,0),root),b.RenderSize)));
        }
    }
    internal string[] DiagnosticWidgetKinds=>pageWidgets.Select(w=>w.Widget.Kind).ToArray();
    internal Point[] DiagnosticGridCenters(){if(!coordinator.Fixture)throw new InvalidOperationException();var fine=MayDockLibraryExtras.FineGrid(columns,rows,CurrentPageSettings?.GridPrecision??3);return MayDockLibraryExtras.GridCenters(fine.Columns,fine.Rows,tiles.Width,tiles.Height,tileWidth,tileHeight);}
    internal bool DiagnosticGridSnap(string id,double x,double y)
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();
        bool changed=MayDockLibraryExtras.PlaceOnGrid(app.Settings,id,x,y,columns,rows,Capacity,tiles.Width,tiles.Height,tileWidth,tileHeight);Render();return changed;
    }

    private void BuildLibraryExtras()
    {
        smartRibbon.Background=Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(SurfaceMaterial.GlassIsland,minimumAlpha:.72);
        smartRibbon.BorderBrush=Line;smartRibbon.Child=ribbonItems;
        smartRibbon.RenderTransform=new TranslateTransform(0,6);
        // Reserve a second footer row below page navigation, above the dock
        // inset. Keep that height during editing, search and drag so the
        // board and page capacity do not jump as the ribbon hides.
        var footer=(Grid)root.Children[2];footer.Height=100;
        footer.RowDefinitions.Add(new(){Height=new GridLength(44)});
        footer.RowDefinitions.Add(new(){Height=new GridLength(56)});
        foreach(var hint in footer.Children.OfType<TextBlock>())hint.Visibility=Visibility.Collapsed;
        pinDrop.Visibility=Visibility.Collapsed;
        Grid.SetRow(smartRibbon,1);Grid.SetColumnSpan(smartRibbon,3);footer.Children.Add(smartRibbon);
        libraryNoteSave.Tick+=(_,_)=>FlushLibraryNote();
        app.Updated+=UpdateLibraryWidgetValues;app.Productivity.Changed+=UpdateLibraryWidgetValues;app.Calendar.Changed+=UpdateLibraryWidgetValues;if(app.Weather!=null)app.Weather.Changed+=UpdateLibraryWidgetValues;
        if(app.FinderWidgets is {} widgets)widgets.Updated+=UpdateLibraryWidgetValues;
        Loaded+=(_,_)=>{UpdateLibraryWidgetValues();UpdateLibraryWidgetDemand();if(!coordinator.Fixture){ribbonForeground=app.Tools?.LibraryForegroundUsage()??[];ribbonRankKey=null;RenderSmartRibbon();}};
    }
    private async Task LoadLibraryInstallDates()
    {
        if(coordinator.Fixture||libraryInstallDatesLoaded||libraryInstallDatesLoading)return;libraryInstallDatesLoading=true;
        try
        {
            var token=extrasLifetime.Token;
            var result=await Task.Run(()=>MayDockLibraryExtras.ReadInstallDates(token),token);
            if(closed||token.IsCancellationRequested)return;libraryInstallDatesLoaded=true;libraryInstalled=result;ribbonRankKey=null;RenderSmartRibbon();
        }
        catch(OperationCanceledException){}
        catch(Exception ex){if(!closed)app.Store.Log(ex);}
        finally{libraryInstallDatesLoading=false;}
    }
    private void DisposeLibraryExtras()
    {
        FlushLibraryNote();libraryNoteSave.Stop();extrasLifetime.Cancel();extrasLifetime.Dispose();
        app.Updated-=UpdateLibraryWidgetValues;app.Productivity.Changed-=UpdateLibraryWidgetValues;app.Calendar.Changed-=UpdateLibraryWidgetValues;if(app.Weather!=null){app.Weather.Changed-=UpdateLibraryWidgetValues;app.Weather.SetVisible(this,false);}
        if(app.FinderWidgets is {} widgets){widgets.Updated-=UpdateLibraryWidgetValues;widgets.RegisterLibraryWidgetDemand(MayFinderEdgeDemand.None);}
        pageWidgets.Clear();widgetLayer.Children.Clear();
    }
    private void FlushLibraryNote()
    {
        libraryNoteSave.Stop();if(!libraryNoteDirty)return;libraryNoteDirty=!app.Productivity.Save();
    }
    private void RenderLibraryExtras()
    {
        RenderSmartRibbon();RenderPageWidgets();RenderGridGuides();RenderPageDecorations();
    }
    private static readonly (string Kind,string Caption,string Glyph)[] ribbonModes=
    [
        ("Recommended","Recommended","nav-launch"),("Frequent","Frequently used","activity"),
        ("Recent","Recently opened","clock"),("Installed","Recently installed","downloads"),("Games","Games","gamepad")
    ];
    internal void RefreshRibbon()=>RenderSmartRibbon();
    private void RenderSmartRibbon()
    {
        if(closed)return;
        smartRibbon.Visibility=Editing||Filtering||dragging?Visibility.Hidden:Visibility.Visible;
        if(smartRibbon.Visibility!=Visibility.Visible)return;
        // Page turns and layout sliders should not repeatedly regroup the
        // catalog or re-decode the same ribbon artwork.
        bool ready=coordinator.Fixture||MayDockCategorization.IsReady;
        var hash=new HashCode();hash.Add(ribbonKind);hash.Add(ready);hash.Add(coordinator.LibraryCatalogRevision);
        foreach(var item in app.Settings.MayDockLibraryApps)hash.Add(MayDockLibraryPolicy.Id(item),StringComparer.OrdinalIgnoreCase);
        foreach(var entry in app.Settings.MayDockLibraryUsage){hash.Add(entry.Key);hash.Add(entry.Value.Count);hash.Add(entry.Value.LastOpened);}
        foreach(var pin in app.Settings.MayDockPins.Concat(app.Settings.MayDockDisplayProfiles.SelectMany(p=>p.MayDockPins)))hash.Add(MayDockLibraryPolicy.Id(pin),StringComparer.OrdinalIgnoreCase);
        foreach(string pin in app.Settings.MayDockLibraryRibbonPins)hash.Add(pin,StringComparer.OrdinalIgnoreCase);
        hash.Add(app.Settings.LocalAppUsageHistory);
        var running=coordinator.LibraryRunningIds();foreach(string id in running)hash.Add(id,StringComparer.OrdinalIgnoreCase);
        foreach(var entry in app.Settings.MayDockCategoryOverrides){hash.Add(entry.Key);hash.Add(entry.Value);}
        int rankingKey=hash.ToHashCode();
        if(ribbonRankKey!=rankingKey){rankedRibbonApps=MayDockLibraryAdvanced.Ribbon(app.Settings,MayDockLibraryExtras.RibbonApps(app.Settings,ribbonKind,libraryInstalled,ready,app.Settings.LocalAppUsageHistory?ribbonForeground:[],runningIds:running));ribbonRankKey=rankingKey;}
        bool groups=app.Settings.MayDockAppGroups.Any(g=>g.ShowInLibrary),compactGroups=groups&&smartRibbon.MaxWidth<240;
        int capacity=MayDockLibraryExtras.RibbonCapacity(smartRibbon.MaxWidth,groups&&!compactGroups);
        string renderKey=string.Join("\n",rankedRibbonApps.Select(item=>
        {
            string id=MayDockLibraryPolicy.Id(item);
            return id+"\0"+DockPersonalization.Name(app.Settings,id,item.Name)+"\0"+DockPersonalization.Icon(app.Settings,id);
        }))+$"\n{ribbonKind}/{capacity}/{groups}/{compactGroups}/{Accessibility.HighContrast}/{GlassTransparency.PaletteKey(app.Settings)}/{app.Settings.GlassOpacity}/{app.Settings.MayDockSharedAppIcons}";
        if(ribbonRenderKey==renderKey)return;
        ribbonRenderKey=renderKey;smartRibbon.BorderBrush=Line;
        smartRibbon.Background=Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(SurfaceMaterial.GlassIsland,minimumAlpha:.72);
        ribbonItems.Children.Clear();ribbonAppButtons.Clear();
        var mode=ribbonModes.FirstOrDefault(m=>m.Kind==ribbonKind);
        var selector=RibbonButton(mode.Caption,mode.Glyph,48);
        var modeContent=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};modeContent.Children.Add(Icons.Create(mode.Glyph,19,Ink));var down=Icons.Create("chevron",9,Muted);down.Margin=new(4,0,0,0);modeContent.Children.Add(down);selector.Content=modeContent;
        selector.Click+=(_,_)=>ShowRibbonModes(selector,compactGroups);ribbonItems.Children.Add(selector);
        RibbonSeparator();
        foreach(var item in rankedRibbonApps.Take(capacity))
        {
            var button=RibbonAppButton(item);ribbonAppButtons.Add(button);ribbonItems.Children.Add(button);
        }
        if(rankedRibbonApps.Count==0)
        {
            var message=new TextBlock{Text=Localization.Text("No applications"),MaxWidth=Math.Max(36,Math.Min(145,smartRibbon.MaxWidth-132)),Foreground=Muted,FontSize=12,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new(6,0,8,0)};
            message.ToolTip=Localization.Text(ribbonKind switch{"Frequent" or "Recent"=>"Apps and games you recently opened or used will appear here.","Installed"=>"No matching installations from the last 30 days.","Games"=>"No games found in your application catalog.",_=>"No applications"});ribbonItems.Children.Add(message);
        }
        if(rankedRibbonApps.Count>capacity)
        {
            var more=RibbonButton("More applications","chevron-right",32);
            more.Click+=(_,_)=>ShowRibbonOverflow(more,capacity);ribbonItems.Children.Add(more);
        }
        if(groups&&!compactGroups)
        {
            RibbonSeparator();var button=RibbonButton("Application groups","folder",34);
            button.Click+=(_,_)=>ShowRibbonGroups(button);ribbonItems.Children.Add(button);
        }
    }
    private void RibbonSeparator()=>ribbonItems.Children.Add(new Border{Width=1,Height=22,Margin=new(5,0,5,0),Background=Line,VerticalAlignment=VerticalAlignment.Center,Opacity=.72});
    private Button RibbonAppButton(Shortcut item)
    {
        string id=MayDockLibraryPolicy.Id(item),name=DockPersonalization.Name(app.Settings,id,item.Name);
        var button=ButtonFrame(name,true);button.Tag=id;button.Width=42;button.Height=40;button.Margin=new(1,0,1,0);button.ToolTip=name;
        var tile=DockIconVisual.Create(32,true,"nav-launch",Muted);button.Content=tile;
        var manualAppearance=DockAppearancePolicy.Get(app.Settings,id) with{SizePercent=100,Alignment="Center"};
        if(manualAppearance.Accent.Length>0||manualAppearance.Background.Length>0)DockAppearancePolicy.ApplyArtwork(tile,manualAppearance);
        bool loadingArtwork=false;
        button.Loaded+=async(_,_)=>{if(loadingArtwork||tile.Child is Image||DockIconVisual.IsShared(tile))return;loadingArtwork=true;try
        {
            const int pixels=256;
            string? custom=DockPersonalization.Icon(app.Settings,id);
            string key=custom!=null||System.IO.Path.GetExtension(item.Target).Equals(".url",StringComparison.OrdinalIgnoreCase)
                ?await Task.Run(()=>MayDockLibraryIcons.ArtworkKey(item,custom,pixels)):id+"|"+pixels;
            if(closed||!button.IsLoaded)return;
            var loaded=await LoadLibraryArtwork(item,custom,key,pixels);
            if(!closed&&button.IsLoaded&&loaded.Source is {} source)
            {
                bool shared=app.Settings.MayDockSharedAppIcons&&DockIconVisual.SharedAppEligible(item,loaded.Custom,manualAppearance);
                DockIconVisual.SetImage(tile,source,32,true,shared);
                if(manualAppearance.Accent.Length>0||manualAppearance.Background.Length>0)DockAppearancePolicy.ApplyArtwork(tile,manualAppearance);
            }
        }catch(Exception ex){if(!closed)app.Store.Log(ex);}finally{loadingArtwork=false;}};
        button.Click+=(_,_)=>Launch(item);
        button.ContextMenu=new ContextMenu();button.ContextMenuOpening+=(_,e)=>
        {
            e.Handled=true;var choice=ExtrasMenu();AddMenu(choice,"Open",()=>Launch(item));AddAppGroupChoices(choice,item);
            AddLibraryRibbonPinChoice(choice,id);
            bool pinned=coordinator.SurfacePreferences(coordinator.LibraryDock).MayDockPins.Any(x=>DockPinPolicy.Identity(x).Equals(id,StringComparison.OrdinalIgnoreCase));
            AddMenu(choice,pinned?"Already pinned to MayDock":"Pin to MayDock",()=>coordinator.AddPin(item,source:coordinator.LibraryDock)).IsEnabled=!pinned;
            if(!app.Settings.MayDockLibraryApps.Any(a=>MayDockLibraryPolicy.Id(a).Equals(id,StringComparison.OrdinalIgnoreCase)))AddMenu(choice,"Add to Mine",()=>AddApplication(item));
            PresentMenu(button,choice);
        };
        return button;
    }
    private void ShowRibbonModes(Button anchor,bool compactGroups)
    {
        var choice=ExtrasMenu();
        foreach(var (kind,caption,_) in ribbonModes)
        {
            var item=new MenuItem{Header=Localization.Text(caption),IsCheckable=true,IsChecked=kind==ribbonKind,Foreground=Ink};
            item.Click+=(_,_)=>{ribbonKind=kind;RenderSmartRibbon();if(kind=="Installed")_=LoadLibraryInstallDates();};choice.Items.Add(item);
        }
        choice.Items.Add(new Separator());
        var usage=new MenuItem{Header=Localization.Text("Keep local app usage totals"),IsCheckable=true,IsChecked=app.Settings.LocalAppUsageHistory,Foreground=Ink,ToolTip=Localization.Text("Optional local daily totals use process names only. No window titles, file paths or page contents. Foreground time can include idle time; background apps are not counted.")};
        usage.Click+=(_,_)=>{app.Settings.LocalAppUsageHistory=usage.IsChecked;app.ChangeSettings();ribbonForeground=app.Tools?.LibraryForegroundUsage()??[];ribbonRankKey=null;RenderSmartRibbon();};choice.Items.Add(usage);
        if(compactGroups)
        {
            choice.Items.Add(new Separator());
            var groupMenu=new MenuItem{Header=Localization.Text("Application groups")};
            foreach(var group in app.Settings.MayDockAppGroups.Where(g=>g.ShowInLibrary))
            {
                string identity=DockAppGroupPolicy.Identity(group);
                var item=new MenuItem{Header=group.Name};item.Click+=(_,_)=>WithLibraryDialog(()=>coordinator.OpenAppGroup(this,identity));groupMenu.Items.Add(item);
            }
            choice.Items.Add(groupMenu);
        }
        PresentMenu(anchor,choice);
    }
    private void ShowRibbonGroups(Button anchor)
    {
        var choice=ExtrasMenu();
        foreach(var group in app.Settings.MayDockAppGroups.Where(g=>g.ShowInLibrary))
        {
            string identity=DockAppGroupPolicy.Identity(group);
            var item=new MenuItem{Header=group.Name,Foreground=Ink};
            item.Click+=(_,_)=>WithLibraryDialog(()=>coordinator.OpenAppGroup(this,identity));choice.Items.Add(item);
        }
        PresentMenu(anchor,choice);
    }
    private void RenderGridGuides()
    {
        gridGuides.Children.Clear();gridGuides.Width=tiles.Width;gridGuides.Height=tiles.Height;
        gridGuides.Visibility=!All&&!Filtering&&(Editing||dragging)&&shown.Count>pageIndex&&CurrentPageSettings?.ShowGrid!=false?Visibility.Visible:Visibility.Collapsed;
        if(gridGuides.Visibility!=Visibility.Visible)return;
        var fine=MayDockLibraryExtras.FineGrid(columns,rows,CurrentPageSettings?.GridPrecision??3);
        var centres=MayDockLibraryExtras.GridCenters(fine.Columns,fine.Rows,tiles.Width,tiles.Height,tileWidth,tileHeight);
        foreach(double x in centres.Select(p=>p.X).Distinct())gridGuides.Children.Add(new System.Windows.Shapes.Line{X1=x,X2=x,Y1=4,Y2=Math.Max(4,tiles.Height-4),Stroke=Line,StrokeThickness=.7,Opacity=.35,StrokeDashArray=new(){3,6}});
        foreach(double y in centres.Select(p=>p.Y).Distinct())gridGuides.Children.Add(new System.Windows.Shapes.Line{X1=4,X2=Math.Max(4,tiles.Width-4),Y1=y,Y2=y,Stroke=Line,StrokeThickness=.7,Opacity=.35,StrokeDashArray=new(){3,6}});
    }
    private Button RibbonButton(string caption,string glyph,double width)
    {
        var button=ButtonFrame(caption,false);button.Width=width;button.Height=38;button.Margin=new(1,0,1,0);button.ToolTip=Localization.Text(caption);
        button.Content=Icons.Create(glyph,20,Muted);return button;
    }
    private static ContextMenu ExtrasMenu()=>new(){Background=Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(UI.Brush("#1D2732"),minimumAlpha:.3),Foreground=Ink,BorderBrush=Line};
    private void ShowRibbonOverflow(Button anchor,int capacity)
    {
        var choice=ExtrasMenu();
        foreach(var item in rankedRibbonApps.Skip(capacity))
        {
            var entry=new MenuItem{Header=DockPersonalization.Name(app.Settings,MayDockLibraryPolicy.Id(item),item.Name),Foreground=Ink};
            entry.Click+=(_,_)=>Launch(item);choice.Items.Add(entry);
        }
        PresentMenu(anchor,choice);
    }
    private void WithLibraryDialog(Action action)
    {
        dialogOpen=true;try{action();}finally{dialogOpen=false;if(!closed){Raise();Render();}}
    }
    private void EditLibraryGroup(MayDockAppGroupKind kind,Shortcut? seed=null)=>WithLibraryDialog(()=>coordinator.EditAppGroup(this,kind,null,seed));
    private void AddAppGroupChoices(ContextMenu menu,Shortcut shortcut)
    {
        var add=new MenuItem{Header=Localization.Text("Add to application group")};
        foreach(var group in app.Settings.MayDockAppGroups)
        {
            string id=DockAppGroupPolicy.Identity(group);var item=new MenuItem{Header=group.Name};
            item.Click+=(_,_)=>{coordinator.AddToAppGroup(id,shortcut);RenderLibraryExtras();};add.Items.Add(item);
        }
        var folder=new MenuItem{Header=Localization.Text("New application folder")};folder.Click+=(_,_)=>EditLibraryGroup(MayDockAppGroupKind.Folder,shortcut);add.Items.Add(folder);
        var set=new MenuItem{Header=Localization.Text("New launch set")};set.Click+=(_,_)=>EditLibraryGroup(MayDockAppGroupKind.LaunchSet,shortcut);add.Items.Add(set);menu.Items.Add(add);
    }
    private void TrackPageEdge(object sender,DragEventArgs e)
    {
        if(All||Filtering||PageId(e)!=null||LibraryId(e)==null&&!e.Data.GetDataPresent(DataFormats.FileDrop))return;
        var point=e.GetPosition(viewport);int destination=point.X<34?pageIndex-1:point.X>viewport.ActualWidth-34?pageIndex+1:-1;
        if(destination<0||destination>=shown.Count||point.Y<0||point.Y>viewport.ActualHeight){hoverPage=-1;pageHover.Stop();return;}
        if(hoverPage!=destination){hoverPage=destination;pageHover.Stop();pageHover.Start();}
    }
    private static string WidgetCaption(string kind)=>kind switch{"Clock"=>"Clock widget","Notes"=>"Notes widget","Calendar"=>"Calendar widget","Monitoring"=>"Monitoring widget","Network"=>"Network widget","Storage"=>"Storage widget","Battery"=>"Battery widget","Uptime"=>"System uptime","Focus"=>"Focus countdown","Weather"=>"Weather","Upcoming"=>"Upcoming events",_=>"Custom widget"};

    private MayDockLibraryWidgetPlacement PlanPageWidget(MayDockLibraryWidget widget)
    {
        if(!Editing||CurrentPageSettings is not {} page||!MayDockLibraryExtras.WidgetKinds.Contains(widget.Kind))return default;
        var occupied=visibleButtons.Select(b=>new Rect(Canvas.GetLeft(b),Canvas.GetTop(b),b.Width,b.Height))
            .Concat(page.Widgets.Select(w=>MayDockLibraryCustomization.WidgetBounds(w,tiles.Width,tiles.Height)))
            .Concat(page.Decorations.Select(d=>MayDockLibraryCustomization.DecorationBounds(d,tiles.Width,tiles.Height)));
        return MayDockLibraryWidgetPlacement.Plan(new(tiles.Width,tiles.Height),new(widget.Width,widget.Height),occupied,
            page.Widgets.Count,app.Settings.MayDockLibraryPages.Count,MayDockLibraryPolicy.MaxApps);
    }
    private void AddPageWidget(string kind)=>AddPageWidget(new MayDockLibraryWidget{Kind=kind});
    private bool AddPageWidget(MayDockLibraryWidget widget)
    {
        var plan=PlanPageWidget(widget);
        if(!plan.CanAdd||CurrentPageSettings is not {} page)return false;
        SavePageName();
        RememberLayout();
        // Preserve every original app and decoration. An Undo rolls back both
        // the addition and its automatically created page as one transaction.
        if(plan.Destination==MayDockWidgetDestination.NewPage)
        {
            int count=app.Settings.MayDockLibraryPages.Count;
            int created=MayDockLibraryPolicy.CreatePage(app.Settings,Capacity);
            if(app.Settings.MayDockLibraryPages.Count==count)return false;
            pageIndex=created;page=app.Settings.MayDockLibraryPages[created];
        }
        widget.X=Math.Clamp((plan.Position.X-4)/Math.Max(1,tiles.Width-plan.DisplaySize.Width-8),0,1);
        widget.Y=Math.Clamp((plan.Position.Y-4)/Math.Max(1,tiles.Height-plan.DisplaySize.Height-8),0,1);
        page.Widgets.Add(widget);
        coordinator.SaveLibrary();Render();
        return true;
    }
    private void RenderPageWidgets()
    {
        var widgets=!All&&!Filtering?CurrentPageSettings?.Widgets: null;
        string signature=widgets==null?"":string.Join("|",widgets.Select(w=>$"{w.Id}:{w.Kind}:{w.Width}:{w.Height}:{w.Presentation}:{w.Tint}:{w.ShowWhen}:{w.ShowLabels}"))+"/"+Editing;
        widgetLayer.Width=tiles.Width;widgetLayer.Height=tiles.Height;
        if(signature!=widgetSignature)
        {
            FlushLibraryNote();widgetSignature=signature;widgetLayer.Children.Clear();pageWidgets.Clear();
            foreach(var widget in widgets??[])BuildPageWidget(widget);
        }
        foreach(var entry in pageWidgets)PlacePageWidget(entry.Widget,entry.Shell);
        if(pageWidgets.Count>0)empty.Visibility=Visibility.Collapsed;
        UpdateLibraryWidgetValues();UpdateLibraryWidgetDemand();
    }
    private void PlacePageWidget(MayDockLibraryWidget widget,Border shell)
    {
        shell.Width=Math.Min(widget.Width,Math.Max(1,widgetLayer.Width-8));shell.Height=Math.Min(widget.Height,Math.Max(1,widgetLayer.Height-8));
        Canvas.SetLeft(shell,4+widget.X*Math.Max(0,widgetLayer.Width-shell.Width-8));Canvas.SetTop(shell,4+widget.Y*Math.Max(0,widgetLayer.Height-shell.Height-8));
    }
    private bool CanPlaceWidget(MayDockLibraryWidget widget,Rect candidate)
    {
        if(!MayDockLibraryPolicy.Snap(app.Settings,shown[pageIndex],pageIndex))return true;
        var occupied=visibleButtons.Select(b=>new Rect(Canvas.GetLeft(b),Canvas.GetTop(b),b.Width,b.Height))
            .Concat(pageWidgets.Where(w=>!ReferenceEquals(w.Widget,widget)).Select(w=>MayDockLibraryCustomization.WidgetBounds(w.Widget,tiles.Width,tiles.Height)))
            .Concat((CurrentPageSettings?.Decorations??[]).Select(d=>MayDockLibraryCustomization.DecorationBounds(d,tiles.Width,tiles.Height)));
        if(MayDockLibraryCustomization.IsUnoccupied(candidate,occupied))return true;
        editorHint.Text=Localization.Text("No free space on this page");return false;
    }
    private void BuildPageWidget(MayDockLibraryWidget widget)
    {
        var body=CreatePageWidgetBody(widget);
        var header=ButtonFrame(WidgetCaption(widget.Kind),false);header.HorizontalContentAlignment=HorizontalAlignment.Stretch;header.Padding=new(0,0,0,8);
        header.Content=PageWidgetTitle(widget);
        var shell=PageWidgetShell(header,body);
        header.Click+=(_,_)=>{if(Editing)ShowPageWidgetMenu(header,widget);};
        header.ContextMenu=new ContextMenu();header.ContextMenuOpening+=(_,e)=>{e.Handled=true;ShowPageWidgetMenu(header,widget);};
        if(body is not TextBox)
        {
            shell.ContextMenu=new ContextMenu();
            shell.ContextMenuOpening+=(_,e)=>{e.Handled=true;ShowPageWidgetMenu(header,widget);};
        }
        Point start=new();double originX=0,originY=0;bool moving=false,armed=false;
        header.PreviewMouseLeftButtonDown+=(_,e)=>{if(!Editing)return;armed=true;start=e.GetPosition(widgetLayer);originX=Canvas.GetLeft(shell);originY=Canvas.GetTop(shell);moving=false;};
        header.PreviewMouseMove+=(_,e)=>
        {
            if(!armed||!Editing||e.LeftButton!=MouseButtonState.Pressed)return;
            var point=e.GetPosition(widgetLayer);var delta=point-start;
            if(!moving&&Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            moving=true;header.CaptureMouse();
            var occupied=visibleButtons.Select(b=>new Rect(Canvas.GetLeft(b),Canvas.GetTop(b),b.Width,b.Height)).Concat(pageWidgets.Where(w=>!ReferenceEquals(w.Widget,widget)).Select(w=>MayDockLibraryCustomization.WidgetBounds(w.Widget,tiles.Width,tiles.Height))).Concat((CurrentPageSettings?.Decorations??[]).Select(d=>MayDockLibraryCustomization.DecorationBounds(d,tiles.Width,tiles.Height)));
            var aligned=AlignPageElement(new Rect(Math.Clamp(originX+delta.X,4,Math.Max(4,widgetLayer.Width-shell.Width-4)),Math.Clamp(originY+delta.Y,4,Math.Max(4,widgetLayer.Height-shell.Height-4)),shell.Width,shell.Height),occupied,true);Canvas.SetLeft(shell,aligned.X);Canvas.SetTop(shell,aligned.Y);e.Handled=true;
        };
        header.PreviewMouseLeftButtonUp+=(_,e)=>
        {
            armed=false;if(!moving)return;moving=false;header.ReleaseMouseCapture();alignmentGuides.Children.Clear();
            var candidate=new Rect(Canvas.GetLeft(shell),Canvas.GetTop(shell),shell.Width,shell.Height);
            if(!CanPlaceWidget(widget,candidate)){PlacePageWidget(widget,shell);e.Handled=true;return;}
            RememberLayout();widget.X=Math.Clamp((Canvas.GetLeft(shell)-4)/Math.Max(1,widgetLayer.Width-shell.Width-8),0,1);widget.Y=Math.Clamp((Canvas.GetTop(shell)-4)/Math.Max(1,widgetLayer.Height-shell.Height-8),0,1);coordinator.SaveLibrary();e.Handled=true;
        };
        header.PreviewKeyDown+=(_,e)=>
        {
            if(!Editing||e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down))return;
            double x=Math.Clamp(widget.X+(e.Key==Key.Left?-.03:e.Key==Key.Right?.03:0),0,1),y=Math.Clamp(widget.Y+(e.Key==Key.Up?-.03:e.Key==Key.Down?.03:0),0,1);
            if(CanPlaceWidget(widget,MayDockLibraryCustomization.WidgetBounds(widget,tiles.Width,tiles.Height,newX:x,newY:y)))
            {RememberLayout();widget.X=x;widget.Y=y;PlacePageWidget(widget,shell);coordinator.SaveLibrary();}e.Handled=true;
        };
        widgetLayer.Children.Add(shell);pageWidgets.Add((widget,shell,body));
        void updateVisibility(){shell.Visibility=widget.ShowWhen=="Editing"&&!Editing?Visibility.Collapsed:Visibility.Visible;body.Visibility=WidgetPresentation.BodyVisible(widget.ShowWhen,shell.IsMouseOver||shell.IsKeyboardFocusWithin,Editing)?Visibility.Visible:Visibility.Collapsed;UpdateLibraryWidgetValues();UpdateLibraryWidgetDemand();}
        shell.MouseEnter+=(_,_)=>updateVisibility();shell.MouseLeave+=(_,_)=>updateVisibility();shell.IsKeyboardFocusWithinChanged+=(_,_)=>updateVisibility();updateVisibility();
    }
    private static TextBlock PageWidgetTitle(MayDockLibraryWidget widget)=>new(){Text=Localization.Text(WidgetCaption(widget.Kind)),Foreground=Muted,FontSize=12,HorizontalAlignment=HorizontalAlignment.Left,TextTrimming=TextTrimming.CharacterEllipsis};
    private static Border PageWidgetShell(FrameworkElement header,FrameworkElement body)
    {
        var shell=new Border{CornerRadius=new(14),BorderBrush=Line,BorderThickness=new(1),Background=Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(SurfaceMaterial.GlassIsland,minimumAlpha:.72),Padding=new(12),ClipToBounds=true};
        var content=new Grid();
        content.RowDefinitions.Add(new(){Height=GridLength.Auto});content.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});
        content.Children.Add(header);Grid.SetRow(body,1);content.Children.Add(body);shell.Child=content;
        return shell;
    }
    internal static Border CreateSettingsWidget(MayDockLibraryWidget widget,Settings settings)
    {
        var title=PageWidgetTitle(widget);title.Margin=new(0,0,0,8);
        var body=CreateWidgetBody(widget,null,settings,false);
        body.Visibility=WidgetPresentation.BodyVisible(widget.ShowWhen,false,false)?Visibility.Visible:Visibility.Collapsed;
        var shell=PageWidgetShell(title,body);shell.IsHitTestVisible=false;
        shell.Visibility=widget.ShowWhen=="Editing"?Visibility.Collapsed:Visibility.Visible;
        return shell;
    }

    private FrameworkElement CreatePageWidgetBody(MayDockLibraryWidget widget,bool sample=false,bool unavailable=false)
    {
        var body=CreateWidgetBody(widget,sample?null:app,app.Settings,unavailable);
        if(!sample&&body is TextBox note)
        {
            note.TextChanged+=(_,_)=>{if(updatingLibraryNote)return;updatingLibraryNote=true;try{app.Productivity.Note=note.Text;libraryNoteDirty=true;libraryNoteSave.Stop();libraryNoteSave.Start();}finally{updatingLibraryNote=false;}};
        }
        return body;
    }

    private static FrameworkElement CreateWidgetBody(MayDockLibraryWidget widget,App? app,Settings settings,bool unavailable)
    {
        if(widget.Kind=="Notes")
        {
            var note=new TextBox{Text=app?.Productivity.Note??(unavailable?"":Localization.Text("Prepare the project materials.")),MaxLength=50000,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Brushes.Transparent,Foreground=Ink,CaretBrush=Ink,BorderThickness=new(0),FontSize=13,ToolTip=Localization.Text("Shared MayBi note"),IsReadOnly=app==null,Focusable=app!=null,IsTabStop=app!=null};
            UI.LocalizedName(note,"Shared MayBi note");
            return note;
        }
        if(LibraryWidgetMetrics.Blocks(widget.Kind).Length>0)
        {
            var metrics=new LibraryWidgetMetrics(app,widget,unavailable);
            if(app==null)metrics.Refresh();
            return metrics;
        }
        var label=new TextBlock{Foreground=Ink,FontSize=widget.Kind=="Clock"?(widget.Width<200?22:30):13,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
        if(app==null)label.Text=WidgetText(widget.Kind,null,settings,unavailable);
        return label;
    }

    private string WidgetText(string kind)=>WidgetText(kind,app,app.Settings,false);

    private static string WidgetText(string kind,App? app,Settings settings,bool unavailable)
    {
        if(kind=="Clock")
        {
            var timestamp=app==null?new DateTime(2026,11,29,12,30,0):DateTime.Now;
            return timestamp.ToString(settings.Clock24Hour?"HH:mm":"h:mm tt",Localization.DisplayCulture)
                +"\n"+timestamp.ToString("ddd, d MMM",Localization.DisplayCulture);
        }
        if(kind!="Calendar")return "";
        string calendar=app==null
            ? (unavailable?"":new DateTime(2026,11,30,10,0,0).ToString("g",Localization.DisplayCulture)+"\n"+Localization.Text("Project review"))
            : string.Join("\n\n",app.Calendar.Events.Where(e=>e.End>DateTimeOffset.Now).OrderBy(e=>e.Start).Take(3)
                .Select(e=>e.Start.LocalDateTime.ToString("g",Localization.DisplayCulture)+"\n"+e.Title));
        return calendar.Length==0?Localization.Text("No upcoming events."):calendar;
    }
    private void ShowPageWidgetMenu(Button anchor,MayDockLibraryWidget widget)
    {
        if(CurrentPageSettings is not {} page)return;
        var choice=ExtrasMenu();
        UI.Named(choice,Localization.Text(WidgetCaption(widget.Kind)));
        string sizeCaption=WidgetPresentation.Sizes.FirstOrDefault(id=>WidgetPresentation.PageSize(id)==(widget.Width,widget.Height)) is {} currentSize
            ? Localization.Text(WidgetPresentation.ChoiceCaption(currentSize))
            : Localization.Format("{0} × {1} DIP",widget.Width,widget.Height);
        var sizes=Category("Widget size",sizeCaption,"screen");
        System.Windows.Automation.AutomationProperties.SetAutomationId(sizes,"LibraryWidgetSizeMenu");
        foreach(var id in WidgetPresentation.Sizes)
        {
            var (width,height)=WidgetPresentation.PageSize(id);
            string caption=WidgetPresentation.ChoiceCaption(id);
            var sizeOption=new MenuItem
            {
                Header=MenuWidgetOptionHeader(caption,Localization.Format("{0} × {1} DIP",width,height),
                    MenuWidgetSample(width,height,widget.Presentation,widget.Tint,widget.ShowLabels)),
                Icon=WidgetMenuVisuals.Icon("Widget size",id),Tag=WidgetMenuVisuals.IllustratedTag,
                IsCheckable=true,IsChecked=widget.Width==width&&widget.Height==height
            };
            UI.LocalizedName(sizeOption,caption);
            sizeOption.Click+=(_,_)=>
            {
                if(widget.Width==width&&widget.Height==height||!CanPlaceWidget(widget,MayDockLibraryCustomization.WidgetBounds(widget,tiles.Width,tiles.Height,width,height)))return;
                RememberLayout();widget.Width=width;widget.Height=height;coordinator.SaveLibrary();RenderLibraryExtras();
            };
            sizes.Items.Add(sizeOption);
        }
        FrameworkElement MenuWidgetSample(int width,int height,string presentation,string tint,bool labels,bool bodyVisible=true)
        {
            var sample=WidgetPickerSample(new MayDockLibraryWidget{Kind=widget.Kind,Width=width,Height=height,Presentation=presentation,Tint=tint,ShowLabels=labels},false,bodyVisible);
            sample.Width=138;sample.Height=86;
            return sample;
        }
        MenuItem Category(string caption,string current,string glyph)
        {
            var item=new MenuItem{Header=MenuWidgetOptionHeader(caption,current),Icon=Icons.Create(glyph,14,MayFinderAppearance.Ink)};
            UI.LocalizedName(item,caption);
            System.Windows.Automation.AutomationProperties.SetHelpText(item,current);
            choice.Items.Add(item);
            return item;
        }
        void Options(string caption,string glyph,string[] values,string current,Action<string> change,bool translated=true)
        {
            string Caption(string id)=>translated?WidgetPresentation.ChoiceCaption(id):id;
            var child=Category(caption,Localization.Text(Caption(current)),glyph);
            foreach(var id in values)
            {
                string optionCaption=Caption(id);
                FrameworkElement example=MenuWidgetSample(widget.Width,widget.Height,caption=="Meter style"?id:widget.Presentation,
                    caption=="Widget tint"?id:widget.Tint,widget.ShowLabels,caption!="Widget visibility"||WidgetPresentation.BodyVisible(id,false));
                if(caption=="Widget visibility"&&id=="Editing")
                    example=new TextBlock{Text=Localization.Text("Hidden outside edit mode"),Width=138,Foreground=MayFinderAppearance.Muted,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
                var entry=new MenuItem{Header=MenuWidgetOptionHeader(optionCaption,null,example),Icon=WidgetMenuVisuals.Icon(caption,id),Tag=WidgetMenuVisuals.IllustratedTag,IsCheckable=true,IsChecked=current==id};
                UI.LocalizedName(entry,optionCaption);
                entry.Click+=(_,_)=>{if(id==current)return;RememberLayout();change(id);coordinator.SaveLibrary();RenderLibraryExtras();};child.Items.Add(entry);
            }
        }
        Options("Widget visibility","eye",WidgetPresentation.LibraryModes,widget.ShowWhen,id=>widget.ShowWhen=id);
        var blocks=LibraryWidgetMetrics.Blocks(widget.Kind);
        if(blocks.Length>0)
        {
            Options("Meter style","widget-meter",WidgetPresentation.Meters,widget.Presentation,id=>widget.Presentation=id);
            Options("Widget tint","widget-tint",CustomWidgetCatalog.Tints,widget.Tint,id=>widget.Tint=id,false);
            var labels=Category("Show widget labels",Localization.Text(widget.ShowLabels?"On":"Off"),"notes");
            foreach(bool enabled in new[]{true,false})
            {
                string caption=enabled?"On":"Off";
                var label=new MenuItem
                {
                    Header=MenuWidgetOptionHeader(caption,null,MenuWidgetSample(widget.Width,widget.Height,widget.Presentation,widget.Tint,enabled)),
                    Icon=WidgetMenuVisuals.Icon("Show widget labels",caption),Tag=WidgetMenuVisuals.IllustratedTag,
                    IsCheckable=true,IsChecked=widget.ShowLabels==enabled
                };
                UI.LocalizedName(label,caption);
                label.Click+=(_,_)=>{if(widget.ShowLabels==enabled)return;RememberLayout();widget.ShowLabels=enabled;coordinator.SaveLibrary();RenderLibraryExtras();};
                labels.Items.Add(label);
            }
        }
        choice.Items.Add(new Separator());
        var remove=AddMenu(choice,"Remove page widget",()=>{FlushLibraryNote();RememberLayout();page.Widgets.Remove(widget);coordinator.SaveLibrary();Render();});
        remove.Icon=Icons.Create("trash",14,MayFinderAppearance.Ink);
        remove.IsEnabled=Editing;
        WidgetMenuDismissal.Attach(app,anchor,choice);
        PresentMenu(anchor,choice);
    }

    private static FrameworkElement MenuWidgetOptionHeader(string caption,string? detail,FrameworkElement? sample=null)
    {
        var labels=new StackPanel{Width=126};
        labels.Children.Add(new TextBlock{Text=Localization.Text(caption),Foreground=MayFinderAppearance.Ink,FontSize=12,TextWrapping=TextWrapping.Wrap});
        if(!string.IsNullOrEmpty(detail))
            labels.Children.Add(new TextBlock{Text=detail,Foreground=MayFinderAppearance.Muted,FontSize=11,Margin=new(0,2,0,0),TextWrapping=TextWrapping.Wrap});
        if(sample==null)return labels;
        sample.IsHitTestVisible=false;
        return SettingWithExample(labels,sample);
    }
    private void UpdateLibraryWidgetValues()
    {
        if(closed||updatingLibraryNote)return;
        updatingLibraryNote=true;
        try
        {
            foreach(var entry in pageWidgets)
            {
                if(entry.Shell.Visibility!=Visibility.Visible||entry.Body.Visibility!=Visibility.Visible)continue;
                if(entry.Body is LibraryWidgetMetrics metrics){metrics.Refresh();continue;}
                if(entry.Body is TextBox note){if(note.Text!=app.Productivity.Note){int caret=note.CaretIndex;note.Text=app.Productivity.Note;note.CaretIndex=Math.Min(caret,note.Text.Length);}continue;}
                if(entry.Body is not TextBlock text)continue;
                string value=WidgetText(entry.Widget.Kind);
                if(text.Text!=value)text.Text=value;
            }
        }
        finally{updatingLibraryNote=false;}
    }
    private void UpdateLibraryWidgetDemand()
    {
        var visible=!closed&&IsVisible&&widgetLayer.Visibility==Visibility.Visible?pageWidgets.Where(w=>w.Shell.Visibility==Visibility.Visible&&w.Body.Visibility==Visibility.Visible).Select(w=>w.Widget.Kind).ToArray():[];
        app.FinderWidgets?.RegisterLibraryWidgetDemand(visible.Aggregate(MayFinderEdgeDemand.None,(d,id)=>d|LibraryWidgetMetrics.Demand(id)));
        app.Weather?.SetVisible(this,visible.Contains("Weather"));
    }
}
