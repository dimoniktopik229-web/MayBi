using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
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
        if(dropFace!=null)dropFace.Visibility=app.Settings.StartShowGreeting?Visibility.Visible:Visibility.Hidden;ApplyContentCorner();MayFinderAppearance.Apply(content);ApplyEyeColor(dropFace);RefreshStartBackground();
        RefreshActions();
    }
    private void BuildContent()
    {
        // Layered glass needs grayscale glyphs; display metrics and rounded
        // layout keep small labels stable without rasterizing them in a shadow.
        content.UseLayoutRounding=true;content.SnapsToDevicePixels=true;
        TextOptions.SetTextFormattingMode(content,TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(content,TextRenderingMode.Grayscale);
        // Only the middle row scrolls. Greeting, search and personalisation stay reachable.
        content.RowDefinitions.Add(new(){Height=GridLength.Auto});content.RowDefinitions.Add(new(){Height=GridLength.Auto});
        content.RowDefinitions.Add(new(){Height=GridLength.Auto});content.RowDefinitions.Add(new());
        var (header,brand,face)=CornerStartVisual.Header(greeting,mood,headerTilt,headerLid,MayFinderAppearance.Live,ShareThought,RunHeaderAction,button=>powerButton=button,button=>pinStartButton=button);
        startHeader=header;startBrand=brand;dropFace=face;content.Children.Add(header);

        var (searchSurface,placeholder)=CornerStartVisual.Search(search,MayFinderAppearance.Live);
        Grid.SetRow(searchSurface,1);content.Children.Add(searchSurface);
        startSearch=searchSurface;
        void SearchFocus(){searchSurface.BorderBrush=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush(search.IsKeyboardFocusWithin?"#50565F":"#28292C");searchSurface.BorderThickness=new(Accessibility.HighContrast?2:1);}
        search.IsKeyboardFocusWithinChanged+=(_,_)=>SearchFocus();
        search.MaxLength=512;search.PreviewKeyDown+=SearchKey;
        search.TextChanged+=(_,_)=>{placeholder.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Hidden;ShowSearchBox();if(search.Text.Trim()!=renderedQuery){QueueSearch();RenderEntries();}};

        var list=new Grid();var listBody=new StackPanel();startListBody=listBody;listBody.Children.Add(entries);finderStartWidgets=app.FinderWidgets?.BuildStartWidgets();if(finderStartWidgets!=null)listBody.Children.Add(finderStartWidgets);var scroll=UI.Scroll(listBody);searchScroll=scroll;scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;list.Children.Add(scroll);
        empty.Text=Localization.Text("No matches. Try another name.");empty.HorizontalAlignment=HorizontalAlignment.Center;empty.VerticalAlignment=VerticalAlignment.Center;list.Children.Add(empty);Grid.SetRow(list,3);content.Children.Add(list);
        startList=list;
        // The everyday tools stay in reach under the scrolling list.
        startChips=new Grid{Margin=new(0,10,0,0)};Grid.SetRow(startChips,1);list.RowDefinitions.Add(new());list.RowDefinitions.Add(new(){Height=GridLength.Auto});list.Children.Add(startChips);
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
            case "folder":Run(()=>ShortcutService.Open(new(){Name="Documents",Target=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)}));break;
            case "recent":showPinnedHome=false;search.Clear();RenderEntries();searchScroll?.ScrollToTop();break;
            case "star":showPinnedHome=true;search.Clear();RenderEntries();searchScroll?.ScrollToTop();break;
            case "windows":companionRequested=true;SyncCompanion();break;
            case "download":Run(()=>ShortcutService.Open(new(){Name="Downloads",Target=DownloadsLocation.KnownFolder()}));break;
            case "trash":Run(()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe","shell:RecycleBinFolder"){UseShellExecute=true}));break;
        }
    }
    private void ApplyContentCorner()
    {
        if(startHeader==null||startSearch==null||startList==null||startFooter==null||startDock==null)return;
        // StartBackground supplies the contrast scrim. Keep text itself sharp
        // rather than sending brand, greeting and mood through an effect bitmap.
        if(startBrand!=null)startBrand.Effect=null;
        greeting.Effect=null;mood.Effect=null;
        CornerStartVisual.Layout(content,startHeader,startSearch,startFooter,startList);startDock.FlowDirection=FlowDirection.LeftToRight;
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
        foreach(var shortcut in app.Settings.Shortcuts){var saved=shortcut;actions.Add((ShortcutFolders.Caption(saved),"arrow",()=>ShortcutService.Open(saved),true,saved));}
        foreach(var tool in CornerStartVisual.DefaultTools)
            actions.Add((tool.Title,tool.Icon,tool.Feature.Length==0?()=>app.ShowSettings():()=>app.OpenStartFeature(tool.Feature),false,null));
        RenderEntries();
    }
    private void RenderEntries()
    {
        if(!ContentBuilt)return;
        string query=search.Text.Trim();var matcher=new StartSearchQuery(query);string? focused=BeginSearchRender(query);entries.Children.Clear();recentApart.Children.Clear();
        var searchable=actions.AsEnumerable();if(query.Length>0)searchable=searchable.Concat(MayBiTools.Entries.Where(t=>!actions.Any(a=>!a.User&&a.Name==t.Title)).Select(t=>(Name:t.Title,Icon:t.Icon,Open:(Action)(()=>app.OpenStartFeature(t.Id)),User:false,Saved:(Shortcut?)null)));
        var matches=searchable.Where(a=>query.Length==0 || matcher.Match(a.Name) || (!a.User && matcher.Match(Localization.Text(a.Name)))).ToArray();
        visibleEntryCount=matches.Length;double available=Math.Max(64,viewportWidth-87);
        if(query.Length>0){AddCalculation(query);AddCommandAlias(query);}
        bool home=query.Length==0&&!showPinnedHome;
        foreach(bool user in new[]{true,false})
        {
            // Home shows the pinned apps; the star view adds every MayBi tool.
            if(home && !user)continue;
            var groupEntries=matches.Where(a=>a.User==user).ToArray();
            // A hidden or empty section leaves no gap behind.
            if(home&&!StartContent.ShowPinned(app.Settings,groupEntries.Length))continue;
            if(groupEntries.Length==0 && !(user && query.Length==0))continue;
            var group=new StackPanel{Margin=new(0,0,0,8)};
            var title=user?"Pinned apps":"MayBi tools";
            group.Children.Add(SectionHeader(title,user&&query.Length==0?"All apps":null,()=>Run(()=>app.DesktopDock?.OpenLibrary()),MayFinderAppearance.Live));
            if(groupEntries.Length==0){var pin=UI.CaptionButton("Pin your first app",()=>Run(()=>app.ShowSettings("Launch")));pin.Background=TileFill;pin.Margin=new(0,0,0,4);group.Children.Add(pin);}
            int columns=PinnedColumns(viewportWidth);
            double width=user?Math.Floor(available/columns):CornerStartVisual.ToolWidth(available);var items=new WrapPanel();
            // Two or three rows on home, with the last place left for managing the pins.
            // Pins in a folder share one tile; a search lists every pin on its own.
            var folders=user&&query.Length==0?ShortcutFolders.Group(groupEntries.Where(a=>a.Saved!=null).Select(a=>a.Saved!)):null;
            if(folders!=null)groupEntries=groupEntries.Where(a=>folders.Any(t=>ReferenceEquals(t.Items[0],a.Saved))).ToArray();
            var shown=home?groupEntries.Take(columns*PinnedRows(viewportHeight)-1).ToArray():groupEntries;
            foreach(var entry in shown)
            {
                if(folders?.FirstOrDefault(t=>ReferenceEquals(t.Items[0],entry.Saved)) is {IsFolder:true} folder)
                {
                    items.Children.Add(FolderTile(folder,width,Ink,null,true));continue;
                }
                var button=UI.Button(entry.User?entry.Name:Localization.Text(entry.Name),()=>Run(entry.Open));
                button.Width=width-(user?0:6);button.Margin=user?new(0):new(0,0,6,6);button.ToolTip=entry.User?entry.Name:Localization.Text(entry.Name);button.Tag=new CornerRadius(user?14:12);
                var icon=!user?StartLineIcons.Create(entry.Name=="MayBi tools"?"grid":StartLineIcons.Tool(entry.Icon),25,Ink):StartGlyphs.Create(StartGlyphs.Kind(entry.Saved,entry.Icon),28);var iconHost=new Grid();iconHost.Children.Add(icon);
                if(entry.Saved!=null && !StartGlyphs.Custom(entry.Saved)){var savedIcon=new ShortcutIcon(entry.Saved){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};savedIcon.AvailabilityChanged+=loaded=>icon.Visibility=loaded?Visibility.Hidden:Visibility.Visible;iconHost.Children.Add(savedIcon);}
                var name=UI.Text(entry.User?entry.Name:Localization.Text(entry.Name),11);name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;
                if(user){PinnedTile(button,iconHost,name);button.DataContext=entry.Saved;}
                else CornerStartVisual.DressTool(button,iconHost,name);
                if(query.Length>0)RegisterSearchResult(button,entry.Open,entry.User?"pinned:"+entry.Saved?.AppId+"|"+entry.Saved?.Target+"|"+entry.Name:"tool:"+entry.Name);
                items.Children.Add(button);
            }
            if(user&&query.Length==0&&shown.Length>0)
            {
                var more=UI.Button(Localization.Text("Manage pinned apps"),()=>Run(()=>app.ShowSettings("Launch")));more.Width=width;more.Margin=new(0);more.Tag=new CornerRadius(14);more.ToolTip=Localization.Text("Manage pinned apps");
                var plus=new Grid();plus.Children.Add(Icons.Create("plus",20,Ink));
                var name=UI.Text(Localization.Text("More"),11);name.TextWrapping=TextWrapping.NoWrap;PinnedTile(more,plus,name);items.Children.Add(more);
            }
            group.Children.Add(items);entries.Children.Add(group);
        }
        if(home)RenderRecent();
        RenderChips(query.Length==0);
        empty.Visibility=visibleEntryCount==0?Visibility.Visible:Visibility.Collapsed;AppendSearchResults(matcher,matches.Where(a=>!a.User).Select(a=>a.Name));MayFinderAppearance.Apply(entries);if(startDock!=null)CornerStartVisual.SelectRail(startDock,showPinnedHome,MayFinderAppearance.Live,app.Settings);RestoreSearchFocus(focused);
    }
    internal static DockPanel SectionHeader(string title,string? link,Action? follow,MayFinderAppearance.Palette palette)
    {
        var header=new DockPanel{Margin=new(0,4,0,6)};
        if(link!=null)
        {
            var more=UI.CaptionButton(link,()=>follow?.Invoke());more.FontSize=11;more.Padding=new(6,1,6,1);more.MinHeight=20;more.Margin=new(0);
            more.Background=Brushes.Transparent;more.BorderThickness=new(0);more.Foreground=palette.Muted;DockPanel.SetDock(more,Dock.Right);header.Children.Add(more);
        }
        var label=UI.Caption(title,11,palette.Muted);label.FontWeight=FontWeights.SemiBold;label.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(label);
        return header;
    }
    private static void PinnedTile(Button button,Grid iconHost,TextBlock name,Brush? fill=null)
    {
        var stack=new StackPanel();var lift=new TranslateTransform();
        var tile=new Border{Child=iconHost,Width=46,Height=44,CornerRadius=new(13),Background=fill??TileFill,BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#2C2D31"),BorderThickness=new(.7),HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,0,0,5),RenderTransform=lift};
        button.MouseEnter+=(_,_)=>Motion.To(lift,TranslateTransform.YProperty,-3,160);button.MouseLeave+=(_,_)=>Motion.To(lift,TranslateTransform.YProperty,0,180);
        stack.Children.Add(tile);name.TextAlignment=TextAlignment.Center;stack.Children.Add(name);button.Content=stack;button.Padding=new(3,5,3,5);button.Background=Brushes.Transparent;button.BorderThickness=new(0);
    }
    // The settings preview draws the same pinned row from the person's own pins.
    internal static FrameworkElement PinnedPreview(Settings settings,double available,MayFinderAppearance.Palette palette)
    {
        var group=new StackPanel{Margin=new(0,0,0,8)};
        if(!StartContent.ShowPinned(settings,settings.Shortcuts.Count))return group;
        group.Children.Add(SectionHeader("Pinned apps","All apps",null,palette));
        int columns=PinnedColumns(available+87);double width=Math.Floor(available/columns);var items=new WrapPanel();
        foreach(var tile in ShortcutFolders.Group(settings.Shortcuts).Take(columns*PinnedRows(CornerStartVisual.Preferred(settings).Height)-1))
        {
            if(tile.IsFolder){items.Children.Add(FolderTile(tile,width,palette.Ink,palette.Tile,false));continue;}
            var shortcut=tile.Items[0];
            var button=UI.Button(ShortcutFolders.Caption(shortcut),()=>{});button.Width=width;button.Margin=new(0);button.Tag=new CornerRadius(14);
            var glyph=StartGlyphs.Create(StartGlyphs.Kind(shortcut,"arrow"),28);var host=new Grid();host.Children.Add(glyph);
            if(!StartGlyphs.Custom(shortcut)){var icon=new ShortcutIcon(shortcut){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};icon.AvailabilityChanged+=loaded=>glyph.Visibility=loaded?Visibility.Hidden:Visibility.Visible;host.Children.Add(icon);}
            var name=UI.Text(ShortcutFolders.Caption(shortcut),11,palette.Ink);name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;
            PinnedTile(button,host,name,palette.Tile);items.Children.Add(button);
        }
        var more=UI.Button(Localization.Text("Manage pinned apps"),()=>{});more.Width=width;more.Margin=new(0);more.Tag=new CornerRadius(14);
        var plus=new Grid();plus.Children.Add(Icons.Create("plus",20,palette.Ink));
        var label=UI.Text(Localization.Text("More"),11,palette.Ink);label.TextWrapping=TextWrapping.NoWrap;PinnedTile(more,plus,label,palette.Tile);items.Children.Add(more);
        group.Children.Add(items);return group;
    }
    // Four small icons stand for the folder; a click lists what is inside.
    private static Button FolderTile(ShortcutFolders.Tile folder,double width,Brush ink,Brush? fill,bool live)
    {
        var button=UI.Button(folder.Folder,()=>{});button.Width=width;button.Margin=new(0);button.Tag=new CornerRadius(14);button.ToolTip=folder.Folder;
        var small=new System.Windows.Controls.Primitives.UniformGrid{Rows=2,Columns=2,Width=30,Height=30};
        foreach(var item in folder.Items.Take(4))small.Children.Add(StartGlyphs.Create(StartGlyphs.Kind(item,"arrow"),13));
        var host=new Grid();host.Children.Add(small);
        var name=UI.Text(folder.Folder,11,ink);name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;
        PinnedTile(button,host,name,fill);
        if(live)button.Click+=(_,_)=>
        {
            var menu=new ContextMenu{PlacementTarget=button,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
            foreach(var saved in folder.Items)
            {
                var item=new MenuItem{Header=new TextBlock{Text=saved.Name},Icon=StartGlyphs.Create(StartGlyphs.Kind(saved,"arrow"),17)};
                item.Click+=(_,_)=>ShortcutService.Open(saved);menu.Items.Add(item);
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
        (string Title,string Icon,string Feature)[] tools=[("Notes","notes","notes"),("Timer","timer","timer"),("Calendar","calendar","calendar"),("Clips","clipboard","clips"),("All","grid","")];
        foreach(var (title,glyph,feature) in tools)
        {
            var button=UI.Button(Localization.Text(title),()=>open?.Invoke(feature));
            var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
            var icon=StartLineIcons.Create(feature.Length==0?"grid":StartLineIcons.Tool(glyph),15,palette.Ink);icon.Margin=new(0,0,6,0);row.Children.Add(icon);
            var name=UI.Text(Localization.Text(title),11,palette.Ink);name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(name);
            button.Content=row;button.MinWidth=0;button.MinHeight=34;button.Padding=new(4,5,4,5);button.Margin=new(chips.Children.Count==0?0:6,0,0,0);
            button.Background=palette.Tile;button.BorderBrush=palette.Line;button.BorderThickness=new(.7);button.Tag=new CornerRadius(11);
            Grid.SetColumn(button,chips.Children.Count);chips.ColumnDefinitions.Add(new());chips.Children.Add(button);
        }
    }

}
