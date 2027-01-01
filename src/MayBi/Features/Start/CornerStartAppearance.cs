using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;

internal sealed partial class CornerStartWindow
{
    private readonly TextBlock greeting=UI.Caption("Everything within reach.",21);
    private readonly TextBlock mood=UI.Caption("Your corner. Your rules.",12,UI.Muted);
    private readonly RotateTransform headerTilt=new();
    private readonly ScaleTransform headerLid=new(1,1);
    private Button dropFace=null!;
    private int thought;
    private FrameworkElement? startHeader,startSearch,startList,startFooter;
    private TextBlock? startBrand;
    private Grid? startChips;
    private FrameworkElement? finderStartWidgets;
    private bool showPinnedHome;
    private System.Windows.Controls.Primitives.UniformGrid? startDock;
    private static readonly string[] Thoughts={"Small drop. Big plans.","This corner is occupied. By coziness.","All buttons accounted for. You can relax.","I brought the menu. You bring the ideas."};
    internal string MoodText=>mood.Text;
    internal int VisibleGroupCount=>entries.Children.OfType<StackPanel>().Count();
    internal bool ContentBuilt {get;private set;}
    internal int ContentSectionCount=>content.Children.Count;
    private static Brush Ink=>MayFinderAppearance.Ink;
    private static Brush TileFill=>MayFinderAppearance.Tile;

    private void EnsureContent()
    {
        if(ContentBuilt)return;
        // The corner trigger is always available, but the four sections, tool
        // buttons and nested widgets aren't needed until somebody opens Start.
        BuildContent();ContentBuilt=true;EnsureResizeGrips();RefreshPinButton();
        if(dropFace!=null)dropFace.Visibility=app.Settings.StartShowGreeting?Visibility.Visible:Visibility.Hidden;ApplyContentCorner();DressPlace();ColorHeaderButtons();MayFinderAppearance.Apply(content);ApplyEyeColor(dropFace);RefreshStartBackground();
        RefreshActions();
    }
    private void BuildContent()
    {
        // Layered glass needs grayscale glyphs; display metrics and rounded
        // layout keep small labels stable without rasterizing them in a shadow.
        content.UseLayoutRounding=true;content.SnapsToDevicePixels=true;
        TextOptions.SetTextFormattingMode(content,TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(content,TextRenderingMode.Grayscale);
        // Only the middle row scrolls. Greeting, search and personalisation stay reachable.
        content.RowDefinitions.Add(new(){Height=GridLength.Auto});content.RowDefinitions.Add(new(){Height=GridLength.Auto});
        content.RowDefinitions.Add(new(){Height=GridLength.Auto});content.RowDefinitions.Add(new());
        var (header,brand,face)=CornerStartVisual.Header(greeting,mood,headerTilt,headerLid,MayFinderAppearance.Live,ShareThought,RunHeaderAction,button=>powerButton=button,button=>pinStartButton=button);
        startHeader=header;startBrand=brand;dropFace=face;content.Children.Add(header);

        var (searchSurface,placeholder)=CornerStartVisual.Search(search,MayFinderAppearance.Live);
        Grid.SetRow(searchSurface,1);content.Children.Add(searchSurface);
        startSearch=searchSurface;
        search.MaxLength=512;search.PreviewKeyDown+=SearchKey;
        search.TextChanged+=(_,_)=>{placeholder.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Hidden;ShowSearchBox();if(search.Text.Trim()!=renderedQuery||resultsQueued){QueueSearch();RenderResults();}};

        var list=new Grid();var listBody=new StackPanel();startListBody=listBody;listBody.Children.Add(entries);finderStartWidgets=app.FinderWidgets?.BuildStartWidgets();if(finderStartWidgets!=null)listBody.Children.Add(finderStartWidgets);var scroll=UI.Scroll(listBody);scroll.Margin=new(0,0,-StartCards.ScrollGutter,0);searchScroll=scroll;scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;list.Children.Add(scroll);
        empty.Text=Localization.Text("No matches. Try another name.");empty.HorizontalAlignment=HorizontalAlignment.Center;empty.VerticalAlignment=VerticalAlignment.Center;list.Children.Add(empty);Grid.SetRow(list,3);content.Children.Add(list);
        startList=list;
        // The everyday tools stay in reach under the scrolling list.
        startChips=new Grid{Margin=new(0,StartCards.Gap,0,0)};Grid.SetRow(startChips,1);list.RowDefinitions.Add(new());list.RowDefinitions.Add(new(){Height=GridLength.Auto});list.Children.Add(startChips);
        var (footer,dock,power)=CornerStartVisual.Footer(MayFinderAppearance.Live,RunFooterAction,app.Settings);
        startFooter=footer;startDock=dock;Grid.SetRow(footer,2);content.Children.Add(footer);BuildStartBackgroundMenu();
    }
    private void RunHeaderAction(string id)
    {
        switch(id)
        {
            case "pin":ToggleStartPin();break;
            case "settings":Run(()=>app.ShowSettings("StartMenu"));break;
            case "power":ShowPower();break;
            case "close":Collapse();break;
        }
    }
    private void RunFooterAction(string id)
    {
        switch(id)
        {
            case "home":showPinnedHome=false;search.Clear();RenderEntries();searchScroll?.ScrollToTop();break;
            case "grid":Run(()=>app.DesktopDock?.OpenLibrary());break;
            case "folder":Run(()=>app.Open(new(){Name="Documents",Target=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)}));break;
            case "recent":showPinnedHome=false;search.Clear();RenderEntries();searchScroll?.ScrollToTop();break;
            case "star":showPinnedHome=true;search.Clear();RenderEntries();searchScroll?.ScrollToTop();break;
            case "download":Run(()=>app.Open(new(){Name="Downloads",Target=DownloadsLocation.KnownFolder()}));break;
            case "trash":Run(()=>app.Launch(()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe","shell:RecycleBinFolder"){UseShellExecute=true})?.Dispose()));break;
        }
    }
    private void ApplyContentCorner()
    {
        if(startHeader==null||startSearch==null||startList==null||startFooter==null||startDock==null)return;
        // StartBackground supplies the contrast scrim. Keep text itself sharp
        // rather than sending brand, greeting and mood through an effect bitmap.
        if(startBrand!=null)startBrand.Effect=null;
        greeting.Effect=null;mood.Effect=null;
        CornerStartVisual.Layout(content,startHeader,startSearch,startFooter,startList,Side);startDock.FlowDirection=FlowDirection.LeftToRight;
        ArrangeSections();
    }
    private void RefreshGreeting()
    {
        greeting.Text=Localization.Text(DateTime.Now.Hour switch{>=5 and <12=>"Good morning.",>=12 and <18=>"Good afternoon.",>=18 and <23=>"Good evening.",_=>"Still awake?"});
        greeting.Text=greeting.Text.TrimEnd('.');mood.Text=DateTime.Now.ToString("dddd, d MMMM",Localization.DisplayCulture);
        dropFace.IsHitTestVisible=dropFace.Focusable=app.Settings.StartMenuPlayful;
        dropFace.Cursor=app.Settings.StartMenuPlayful?Cursors.Hand:Cursors.Arrow;
    }
    internal void ShareThought()
    {
        if(!app.Settings.StartMenuPlayful)return;
        mood.Text=Localization.Text(Thoughts[thought++%Thoughts.Length]);
        if(Motion.Enabled){Blink(headerLid);Tilt(headerTilt,0);}
    }
    internal static void Blink(ScaleTransform eye)
    {
        var animation=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromMilliseconds(330),FillBehavior=FillBehavior.Stop};
        StartMotion.Pace(animation);
        animation.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromPercent(0)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(.12,KeyTime.FromPercent(.28)));
        animation.KeyFrames.Add(new LinearDoubleKeyFrame(.12,KeyTime.FromPercent(.48)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(1,KeyTime.FromPercent(1)));eye.BeginAnimation(ScaleTransform.ScaleYProperty,animation);
    }
    internal static void Tilt(RotateTransform tilt,double resting)
    {
        var animation=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromMilliseconds(460),FillBehavior=FillBehavior.Stop};
        StartMotion.Pace(animation);
        animation.KeyFrames.Add(new LinearDoubleKeyFrame(resting,KeyTime.FromPercent(0)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(resting-10,KeyTime.FromPercent(.35)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(resting+5,KeyTime.FromPercent(.7)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(resting,KeyTime.FromPercent(1)));tilt.BeginAnimation(RotateTransform.AngleProperty,animation);
    }
    private void RefreshActions()
    {
        actions.Clear();
        foreach(var shortcut in app.Settings.Shortcuts){var saved=shortcut;actions.Add((ShortcutFolders.Caption(saved),"arrow",()=>app.Open(saved),true,saved));}
        foreach(var tool in CornerStartVisual.DefaultTools)
            actions.Add((tool.Title,tool.Icon,tool.Feature.Length==0?()=>app.ShowSettings():()=>app.OpenStartFeature(tool.Feature),false,null));
        RenderEntries();
    }
    // The letter shows at once and the found rows follow it; several quick letters need only one list.
    private bool resultsQueued;
    private void RenderResults()
    {
        if(diagnostic){RenderEntries();return;}
        if(resultsQueued)return;resultsQueued=true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,FinishResults);
    }
    // Enter and the arrows act on the list of what is typed, not on the one before it.
    private void FinishResults(){if(!resultsQueued)return;resultsQueued=false;if(!disposed)RenderEntries();}
    private void RenderEntries()
    {
        if(!ContentBuilt)return;resultsQueued=false;
        var palette=MayFinderAppearance.Live;string query=search.Text.Trim();var matcher=new StartSearchQuery(query);string? focused=BeginSearchRender(query);entries.Children.Clear();recentApart.Children.Clear();
        var searchable=actions.AsEnumerable();if(query.Length>0)searchable=searchable.Concat(MayBiTools.Entries.Where(t=>!actions.Any(a=>!a.User&&a.Name==t.Title)).Select(t=>(Name:t.Title,Icon:t.Icon,Open:(Action)(()=>app.OpenStartFeature(t.Id)),User:false,Saved:(Shortcut?)null)));
        var matches=searchable.Where(a=>query.Length==0 || matcher.Match(a.Name) || a.Saved!=null && MayDockLibrarySearch.Score(app.Settings,a.Saved,query)>0 || (!a.User && matcher.Match(Localization.Text(a.Name)))).ToArray();
        visibleEntryCount=matches.Length;
        if(query.Length>0){RenderSearch();return;}
        double available=CornerStartVisual.CardWidth(viewportWidth,Side);
                bool home=!showPinnedHome;
        foreach(bool user in new[]{true,false})
        {
            // Home shows the pinned apps; the star view adds every MayBi tool.
            if(home && !user)continue;
            var groupEntries=matches.Where(a=>a.User==user).ToArray();
            // A hidden or empty section leaves no gap behind.
            if(home&&!StartContent.ShowPinned(app.Settings,groupEntries.Length))continue;
            if(groupEntries.Length==0 && !user)continue;
            var group=new StackPanel();
            var title=user?"Pinned":"MayBi tools";
            group.Children.Add(StartCards.Heading(title,user?"All apps":null,()=>Run(()=>app.DesktopDock?.OpenLibrary()),palette));
            if(groupEntries.Length==0){var pin=UI.CaptionButton("Pin your first app",()=>Run(()=>app.ShowSettings("Launch")));pin.Background=StartCards.Chip(palette);pin.Margin=new(0);group.Children.Add(pin);}
            int columns=user?Columns:Math.Max(1,(int)Math.Round(available/CornerStartVisual.ToolWidth(available)));
            Panel items=user?new UniformGrid{Columns=columns,Margin=new(-4,-4,-4,-6)}:new UniformGrid{Columns=columns,Margin=new(-3)};
            // Two or three rows on home; the star on the rail lists every pin.
            // Pins in a folder share one tile.
            var folders=user?ShortcutFolders.Group(groupEntries.Where(a=>a.Saved!=null).Select(a=>a.Saved!)):null;
            if(folders!=null)groupEntries=groupEntries.Where(a=>folders.Any(t=>ReferenceEquals(t.Items[0],a.Saved))).ToArray();
            var shown=home?groupEntries.Take(columns*Rows).ToArray():groupEntries;
            foreach(var entry in shown)
            {
                if(folders?.FirstOrDefault(t=>ReferenceEquals(t.Items[0],entry.Saved)) is {IsFolder:true} folder)
                {
                    items.Children.Add(FolderTile(folder,palette,app.Settings,true,PinSize));continue;
                }
                string caption=entry.User?entry.Name:Localization.Text(entry.Name);
                var button=UI.Button(caption,()=>Run(entry.Open));button.ToolTip=caption;
                if(user){PinnedTile(button,StartCards.AppTile(entry.Saved!,PinSize,true,palette),caption,palette,app.Settings);button.DataContext=entry.Saved;}
                else
                {
                    button.Margin=new(3);var name=UI.Text(caption,12,palette.Ink);
                    CornerStartVisual.DressTool(button,StartLineIcons.Create(entry.Name=="MayBi tools"?"grid":StartLineIcons.Tool(entry.Icon),25,palette.Ink),name);button.Background=StartCards.Chip(palette);button.BorderBrush=StartCards.Line(palette);
                }
                items.Children.Add(button);
            }
            group.Children.Add(items);entries.Children.Add(StartCards.Card(group,palette));
        }
        if(home)RenderRecent();
        BalanceDockPair();
        RenderChips(true);
        empty.Visibility=visibleEntryCount==0?Visibility.Visible:Visibility.Collapsed;SearchExtraCount=0;MayFinderAppearance.Apply(entries);if(startDock!=null)CornerStartVisual.SelectRail(startDock,showPinnedHome,MayFinderAppearance.Live,app.Settings);RestoreSearchFocus(focused);

        void RenderSearch()
        {
            RenderChips(false);AddCalculation(query);AddCommandAlias(query);
            AppendSearchResults(matcher,matches.Where(a=>a.Saved!=null).Select(a=>a.Saved!).ToArray(),matches.Where(a=>!a.User).Select(a=>(a.Name,a.Icon,a.Open)).ToArray());
            MayFinderAppearance.Apply(entries);RestoreSearchFocus(focused);SelectSearchRow();BalanceDockPair();
        }
    }
    internal const double PinnedSize=48;
    private double PinSize=>FromDock?StartDockLayout.PinnedSize:PinnedSize;
    private int Columns=>FromDock?StartDockLayout.PinnedColumns:PinnedColumns(viewportWidth);
    private int Rows=>FromDock?1:PinnedRows(viewportHeight-(app.Settings.StartMenuHeight>0?0:CornerStartLayout.Extra(app.Settings)));
    private static void PinnedTile(Button button,FrameworkElement tile,string caption,MayFinderAppearance.Palette palette,Settings settings)
    {
        var lift=new TranslateTransform();tile.RenderTransform=lift;tile.HorizontalAlignment=HorizontalAlignment.Center;
        button.MouseEnter+=(_,_)=>Motion.To(lift,TranslateTransform.YProperty,-3,160);button.MouseLeave+=(_,_)=>Motion.To(lift,TranslateTransform.YProperty,0,180);
        // The name itself opens under the pointer, so no tip with its own background comes on top.
        var name=new StartPinnedName(caption,settings,palette.Ink){Margin=new(0,8,0,0)};name.Attach(button);button.ToolTip=null;
        button.Content=new StackPanel{Children={tile,name}};button.Padding=new(0,4,0,6);button.Margin=new(0);button.MinWidth=button.MinHeight=0;button.Tag=new CornerRadius(14);
        button.Background=Brushes.Transparent;button.BorderThickness=new(0);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    }
    // The settings preview draws the same pinned card from the person's own pins.
    internal static FrameworkElement PinnedPreview(Settings settings,double available,MayFinderAppearance.Palette palette)
    {
        if(!StartContent.ShowPinned(settings,settings.Shortcuts.Count))return new StackPanel();
        var group=new StackPanel();group.Children.Add(StartCards.Heading("Pinned","All apps",null,palette));
        int columns=PinnedColumns(available+87);var items=new UniformGrid{Columns=columns,Margin=new(-4,-4,-4,-6)};
        foreach(var tile in ShortcutFolders.Group(settings.Shortcuts).Take(columns*PinnedRows(CornerStartVisual.Preferred(settings).Height)))
        {
            if(tile.IsFolder){items.Children.Add(FolderTile(tile,palette,settings,false));continue;}
            var caption=ShortcutFolders.Caption(tile.Items[0]);var button=UI.Button(caption,()=>{});PinnedTile(button,StartCards.AppTile(tile.Items[0],PinnedSize,true,palette),caption,palette,settings);items.Children.Add(button);
        }
        group.Children.Add(items);return StartCards.Card(group,palette);
    }
    // Four small icons stand for the folder; a click lists what is inside.
    private static Button FolderTile(ShortcutFolders.Tile folder,MayFinderAppearance.Palette palette,Settings settings,bool live,double size=PinnedSize)
    {
        var button=UI.Button(folder.Folder,()=>{});
        var small=new UniformGrid{Rows=2,Columns=2,Width=size*.7,Height=size*.7};
        foreach(var item in folder.Items.Take(4))small.Children.Add(StartCards.AppTile(item,size*.31,true,palette));
        var host=new Grid{Width=size,Height=size};
        host.Children.Add(new Border{CornerRadius=new(13),Background=StartCards.Raised(palette),BorderBrush=StartCards.Line(palette),BorderThickness=new(1)});host.Children.Add(small);
        PinnedTile(button,host,folder.Folder,palette,settings);
        if(live)button.Click+=(_,_)=>
        {
            var menu=new ContextMenu{PlacementTarget=button,Placement=PlacementMode.Bottom};
            foreach(var saved in folder.Items)
            {
                var item=new MenuItem{Header=new TextBlock{Text=saved.Name},Icon=StartGlyphs.Create(StartGlyphs.Kind(saved,"arrow"),17)};
                item.Click+=(_,_)=>App.Current?.Open(saved);menu.Items.Add(item);
            }
            menu.IsOpen=true;
        };
        return button;
    }
    private void RenderChips(bool visible)
    {
        if(startChips==null)return;
        startChips.Children.Clear();startChips.ColumnDefinitions.Clear();
        visible&=app.Settings.StartShowTools;
        startChips.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        if(!visible)return;
        FillChips(startChips,MayFinderAppearance.Live,id=>
        {
            if(id.Length>0){Run(()=>app.OpenStartFeature(id));return;}
            showPinnedHome=true;RenderEntries();searchScroll?.ScrollToTop();
        });
    }
    internal static void FillChips(Grid chips,MayFinderAppearance.Palette palette,Action<string>? open)
    {
        // Notes, timer and clipboard are one press away; the last chip lists every MayBi tool.
        (string Title,string Icon,string Feature)[] tools=[("Notes","notes","notes"),("Timer","timer","timer"),("Clips","clipboard","clips"),("Every tool","grid","")];
        foreach(var (title,glyph,feature) in tools)
        {
            var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            var icon=StartLineIcons.Create(glyph,17,palette.Ink);icon.Margin=new(0,0,8,0);icon.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(icon);
            row.Children.Add(StartCards.Text(Localization.Text(title),14,palette.Ink));
            var button=StartCards.Plain(Localization.Text(title),()=>open?.Invoke(feature),
                // In the smallest Start the words step down rather than lose their end.
                new Viewbox{Child=row,StretchDirection=StretchDirection.DownOnly,Margin=new(6,0,6,0)},19);
            button.Height=38;button.HorizontalContentAlignment=HorizontalAlignment.Center;button.Margin=new(chips.Children.Count==0?0:9,0,0,0);
            button.Background=StartCards.Chip(palette);button.BorderBrush=StartCards.Line(palette);button.BorderThickness=new(Accessibility.HighContrast?1:0);MayFinderAppearance.Preserve(button);
            Grid.SetColumn(button,chips.Children.Count);chips.ColumnDefinitions.Add(new());chips.Children.Add(button);
        }
        StartCards.TextElementFont(chips);
    }

}
