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
        BuildContent();ContentBuilt=true;ApplyContentCorner();MayFinderAppearance.Apply(content);ApplyEyeColor(dropFace);RefreshStartBackground();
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
        search.TextChanged+=(_,_)=>{placeholder.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Hidden;if(search.Text.Trim()!=renderedQuery){QueueSearch();RenderEntries();}};

        var list=new Grid();var listBody=new StackPanel();listBody.Children.Add(entries);finderStartWidgets=app.FinderWidgets?.BuildStartWidgets();if(finderStartWidgets!=null)listBody.Children.Add(finderStartWidgets);var scroll=UI.Scroll(listBody);searchScroll=scroll;scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;list.Children.Add(scroll);
        empty.Text=Localization.Text("No matches. Try another name.");empty.HorizontalAlignment=HorizontalAlignment.Center;empty.VerticalAlignment=VerticalAlignment.Center;list.Children.Add(empty);Grid.SetRow(list,3);content.Children.Add(list);
        startList=list;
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
            case "download":Run(()=>ShortcutService.Open(new(){Name="Downloads",Target=DownloadArrivals.KnownFolder()}));break;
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
    }
    private void RefreshGreeting()
    {
        greeting.Text=Localization.Text(DateTime.Now.Hour switch{>=5 and <12=>"Good morning.",>=12 and <18=>"Good afternoon.",>=18 and <23=>"Good evening.",_=>"Still awake?"});
        mood.Text=Localization.Text("Work tools, files and a quick way to continue.");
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
        foreach(var shortcut in app.Settings.Shortcuts){var saved=shortcut;actions.Add((saved.Name,"arrow",()=>ShortcutService.Open(saved),true,saved));}
        foreach(var tool in CornerStartVisual.DefaultTools)
            actions.Add((tool.Title,tool.Icon,tool.Feature.Length==0?()=>app.ShowSettings():()=>app.OpenStartFeature(tool.Feature),false,null));
        RenderEntries();
    }
    private void RenderEntries()
    {
        if(!ContentBuilt)return;
        string query=search.Text.Trim();var matcher=new StartSearchQuery(query);string? focused=BeginSearchRender(query);entries.Children.Clear();
        var searchable=actions.AsEnumerable();if(query.Length>0)searchable=searchable.Concat(MayBiTools.Entries.Where(t=>!actions.Any(a=>!a.User&&a.Name==t.Title)).Select(t=>(Name:t.Title,Icon:t.Icon,Open:(Action)(()=>app.OpenStartFeature(t.Id)),User:false,Saved:(Shortcut?)null)));
        var matches=searchable.Where(a=>query.Length==0 || matcher.Match(a.Name) || (!a.User && matcher.Match(Localization.Text(a.Name)))).ToArray();
        visibleEntryCount=matches.Length;double available=Math.Max(64,viewportWidth-99);
        if(query.Length==0){if(!showPinnedHome)RenderRecent();}else{AddCalculation(query);AddCommandAlias(query);}
        foreach(bool user in new[]{true,false})
        {
            if(query.Length==0 && (user?!showPinnedHome:showPinnedHome))continue;
            var groupEntries=matches.Where(a=>a.User==user).ToArray();
            if(query.Length==0&&!user)groupEntries=groupEntries.Take(6).ToArray();
            if(groupEntries.Length==0 && !(user && query.Length==0))continue;
            var group=new StackPanel{Margin=new(0,0,0,8)};
            var header=new DockPanel{Margin=new(0,0,0,5)};
            if(user){var edit=Icons.Button("plus","Manage pinned apps",()=>Run(()=>app.ShowSettings("Launch")),false,24);edit.Background=Brushes.Transparent;edit.Margin=new(0);DockPanel.SetDock(edit,Dock.Right);header.Children.Add(edit);}
            var title=UI.Caption(user?"Pinned apps":"MayBi tools",11,UI.Muted);header.Children.Add(title);group.Children.Add(header);
            if(groupEntries.Length==0){var pin=UI.CaptionButton("Pin your first app",()=>Run(()=>app.ShowSettings("Launch")));pin.Background=TileFill;pin.Margin=new(0);group.Children.Add(pin);}
            double width=user?Math.Floor(available/Math.Clamp((int)(available/86),1,3)):CornerStartVisual.ToolWidth(available);var items=new WrapPanel();
            foreach(var entry in groupEntries)
            {
                var button=UI.Button(entry.User?entry.Name:Localization.Text(entry.Name),()=>Run(entry.Open));
                button.Width=width-6;button.Margin=new(0,0,6,6);button.ToolTip=entry.User?entry.Name:Localization.Text(entry.Name);button.Tag=new CornerRadius(user?16:12);
                var icon=!user?StartLineIcons.Create(entry.Name=="MayBi tools"?"grid":StartLineIcons.Tool(entry.Icon),25,Ink):StartGlyphs.Create(StartGlyphs.Kind(entry.Saved,entry.Icon),30);var iconHost=new Grid();iconHost.Children.Add(icon);
                if(entry.Saved!=null && !StartGlyphs.Custom(entry.Saved)){var savedIcon=new ShortcutIcon(entry.Saved){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};savedIcon.AvailabilityChanged+=loaded=>icon.Visibility=loaded?Visibility.Collapsed:Visibility.Visible;iconHost.Children.Add(savedIcon);}
                var name=UI.Text(entry.User?entry.Name:Localization.Text(entry.Name),11);name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;
                if(user)
                {
                    var stack=new StackPanel();var lift=new TranslateTransform();
                    var tile=new Border{Child=iconHost,Width=48,Height=46,CornerRadius=new(15),Background=TileFill,BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#2C2D31"),BorderThickness=new(.7),HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,0,0,9),RenderTransform=lift};
                    button.MouseEnter+=(_,_)=>Motion.To(lift,TranslateTransform.YProperty,-3,160);button.MouseLeave+=(_,_)=>Motion.To(lift,TranslateTransform.YProperty,0,180);
                    stack.Children.Add(tile);name.TextAlignment=TextAlignment.Center;stack.Children.Add(name);button.Content=stack;button.Padding=new(4,7,4,7);button.Background=Brushes.Transparent;
                }
                else
                {
                    CornerStartVisual.DressTool(button,iconHost,name);
                }
                if(query.Length>0)RegisterSearchResult(button,entry.Open,entry.User?"pinned:"+entry.Saved?.AppId+"|"+entry.Saved?.Target+"|"+entry.Name:"tool:"+entry.Name);
                items.Children.Add(button);
            }
            group.Children.Add(items);entries.Children.Add(group);
        }
        empty.Visibility=visibleEntryCount==0?Visibility.Visible:Visibility.Collapsed;AppendSearchResults(matcher,matches.Where(a=>!a.User).Select(a=>a.Name));MayFinderAppearance.Apply(entries);if(startDock!=null)CornerStartVisual.SelectRail(startDock,showPinnedHome,MayFinderAppearance.Live,app.Settings);RestoreSearchFocus(focused);
    }
}
