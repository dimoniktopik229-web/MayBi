using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace MayBi;

public sealed partial class OverlayWindow
{
    internal Action<string,FrameworkElement>? DiagnosticQuickAccessOpen {get;set;}
    private QuickAccessInlineHost? quickAccessHost;
    private int quickAccessPickerDepth;
    internal QuickAccessInlineHost? InlineQuickAccess=>quickAccessHost;
    private FrameworkElement BuildQuickAccessPage(bool heading=true)
    {
        quickAccessHost?.Dispose();
        return quickAccessHost=new QuickAccessInlineHost(app,heading,
            ()=>app.Settings.CompactLayout?expanded && activePage==QuickAccessCatalog.PageId:expanded,
            ResizeToolPanel,
            navigation=>
            {
                quickAccessPickerDepth++;
                bool wasVisible=IsVisible;
                // The native file dialog runs a nested message loop. Its clicks
                // must not reach the island's still-active global outside hook.
                // Disposal also invalidates any close already queued by it.
                outside?.Dispose();outside=null;StopHoverTimers();Hide();
                return new ToolPageLease(()=>
                {
                    bool restored=false;
                    try
                    {
                        // Keep deactivation guarded until native focus returns.
                        if(wasVisible && navigation.IsCurrent && !app.Quitting && !userHidden && !gameSuppressed){Show();Position();Activate();restored=true;}
                    }
                    finally{quickAccessPickerDepth=Math.Max(0,quickAccessPickerDepth-1);}
                    if(restored && quickAccessPickerDepth==0)ArmExpandedOutsideClick();
                });
            },(route,source)=>
            {
                if(DiagnosticRun && DiagnosticQuickAccessOpen!=null){DiagnosticQuickAccessOpen(route,source);return true;}return false;
            });
    }
    private bool BackFromQuickAccess()=>quickAccessHost?.Back()==true;
    // The caller is already closing the island or selecting another widget.
    // Do not start a second panel-size animation while restoring its tile state.
    private void ResetQuickAccess(){quickAccessHost?.Reset(false);}
    private void DisposeQuickAccess(){quickAccessHost?.Dispose();quickAccessHost=null;}
}

// This host replaces only the tile body. Island navigation, material and header
// stay in place; every page is the existing shared tool UI with scoped callbacks.
internal sealed class QuickAccessInlineHost : Grid,IDisposable
{
    private readonly App app;
    private readonly bool heading;
    private readonly Func<bool> active;
    private readonly Action changed;
    private readonly Func<ToolPageNavigation,IDisposable> suspend;
    private readonly Func<string,FrameworkElement,bool> observe;
    private readonly List<(string Route,ToolPageState State)> history=new();
    private readonly ToolPageState gridState=new();
    private readonly QuickAccessScrollRestore scrollRestore=new();
    private readonly ContentControl content=new(){HorizontalContentAlignment=HorizontalAlignment.Stretch};
    private readonly StackPanel header=new(){Margin=new(0,0,0,10)};
    private readonly ScrollViewer viewport;
    private ToolPageNavigation? navigation;
    private bool disposed;
    private int pickerDepth;
    private readonly StackPanel contextSuggestions=new(){Margin=new(0,10,0,0)};
    private StackPanel? tileGrid;
    private QuickAccessView? tileView;
    private bool gridDirty,headerDirty;
    private int gridIcons;
    private readonly record struct AppearanceKey(bool Light,bool Glass,bool HighContrast,bool Simplified,double TextScale,double GlassOpacity,string GlassPalette);
    private AppearanceKey gridAppearance,headerAppearance;
    private AppearanceKey CurrentAppearance()=>new(IslandCaptionInk.Light(app.Settings),IslandCaptionInk.Glass(app.Settings),Accessibility.HighContrast,Motion.SimplifyEffects,Accessibility.TextScale,GlassTransparency.Level(app.Settings),GlassTransparency.PaletteKey(app.Settings));
    private string headerRoute="";
    private string contextSignature="";
    internal string CurrentRoute=>history.Count==0?"":history[^1].Route;
    internal ToolPageNavigation? Navigation=>navigation;
    internal bool SettingsMenuOpen=>tileView?.ContextMenu?.IsOpen==true;
    internal QuickAccessInlineHost(App app,bool heading,Func<bool> active,Action changed,Func<ToolPageNavigation,IDisposable> suspend,Func<string,FrameworkElement,bool> observe)
    {
        this.app=app;this.heading=heading;this.active=active;this.changed=changed;this.suspend=suspend;this.observe=observe;
        AutomationProperties.SetAutomationId(this,"quick-access-inline-host");
        RowDefinitions.Add(new(){Height=GridLength.Auto});RowDefinitions.Add(new(){Height=GridLength.Auto});
        viewport=UI.Scroll(content);viewport.Tag="panel-content-scroll";viewport.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;viewport.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;viewport.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        ScrollChrome.SetEnabled(viewport,false);viewport.Loaded+=(_,_)=>UpdateScrollHint();viewport.ScrollChanged+=(_,_)=>UpdateScrollHint();
        Grid.SetRow(viewport,1);Children.Add(header);Children.Add(viewport);SizeViewport();
        IsVisibleChanged+=(_,_)=>
        {
            if(!IsVisible){if(pickerDepth==0 && history.Count>0)Reset(false);return;}
            if(history.Count==0)RefreshVisibleGrid();
        };
        Unloaded+=(_,_)=>Dispose();
        app.Updated+=RefreshContextRuntime;app.SettingsChanged+=RefreshContextSettings;app.Tools.Changed+=RefreshContextSuggestions;
        ShowGrid();
    }
    internal void SizeViewport()
    {
        // The outer island viewport owns overflow. Measuring this host at its
        // natural height lets short pages shrink and long forms use the screen.
        viewport.MaxHeight=double.PositiveInfinity;
    }
    internal void FitTo(double width,double availableHeight)
    {
        header.Measure(new Size(width,double.PositiveInfinity));
        viewport.MaxHeight=Math.Max(1,availableHeight-header.DesiredSize.Height);
    }
    private void UpdateScrollHint()
    {
        // Most tile layouts fit without a gutter. With many enabled tiles or
        // a low screen, show the native scrollbar as well as wheel scrolling.
        if(history.Count==0)
        {
            var visibility=viewport.ScrollableHeight>1?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden;
            if(viewport.VerticalScrollBarVisibility!=visibility)viewport.VerticalScrollBarVisibility=visibility;
        }
        viewport.ApplyTemplate();
        if(viewport.Template?.FindName("PART_VerticalScrollBar",viewport) is System.Windows.Controls.Primitives.ScrollBar bar)bar.Opacity=history.Count>0||viewport.ScrollableHeight>1?.75:0;
    }
    internal void Open(string route)
    {
        if(disposed)return;
        if(CurrentRoute==route){RefreshRoute();return;}
        RememberScroll();navigation?.Close();history.Add((route,new ToolPageState()));NewNavigation();Render();
    }
    private void RememberScroll()=>scrollRestore.Remember(navigation?.State??gridState,viewport.VerticalOffset);
    private void RefreshRoute(){RememberScroll();Render();}
    private void RestoreScroll(ToolPageState state)
    {
        int revision=scrollRestore.Begin(state);viewport.ScrollToTop();
        if(state.ScrollOffset<=0)return;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>
        {
            if(!disposed && active() && scrollRestore.TryTake(revision,state,out double offset))viewport.ScrollToVerticalOffset(offset);
        });
    }
    private void NewNavigation()
    {
        ToolPageNavigation? context=null;
        context=new(()=>!disposed && ReferenceEquals(navigation,context) && history.Count>0 && active(),Open,RefreshRoute,()=>Suspend(context!),history[^1].State);navigation=context;
    }
    private IDisposable Suspend(ToolPageNavigation context)
    {
        pickerDepth++;IDisposable lease;
        try{lease=suspend(context);}catch{pickerDepth--;throw;}
        return new ToolPageLease(()=>{try{lease.Dispose();}finally{pickerDepth=Math.Max(0,pickerDepth-1);}});
    }
    internal bool Back()
    {
        if(disposed || history.Count==0)return false;
        navigation?.Close();navigation=null;history.RemoveAt(history.Count-1);
        if(history.Count==0){ShowGrid();changed();}else{NewNavigation();Render();}return true;
    }
    internal void Reset(bool resize=true)
    {
        if(disposed)return;
        bool leftRoute=history.Count>0;
        navigation?.Close();navigation=null;history.Clear();gridState.ScrollOffset=0;
        if(leftRoute||gridDirty||tileGrid==null||!ReferenceEquals(content.Content,tileGrid))ShowGrid();
        else{scrollRestore.Begin(gridState);viewport.ScrollToTop();}
        if(resize&&leftRoute)changed();
    }
    private void ShowGrid()
    {
        header.Margin=new(0,0,0,10);header.MaxWidth=viewport.MaxWidth=double.PositiveInfinity;viewport.Margin=new(0);viewport.Tag=null;viewport.VerticalScrollBarVisibility=ScrollBarVisibility.Hidden;
        header.Children.Clear();headerRoute="";
        // Navigation only swaps the body. Reuse the existing controls so Back,
        // Collapse and repeated visits do not allocate a whole tile hierarchy.
        if(tileGrid==null||gridDirty)
        {
            gridDirty=false;gridAppearance=CurrentAppearance();gridIcons=FunctionIconCatalog.Signature(app.Settings);
            tileGrid=new StackPanel();
            tileView=new QuickAccessView(app.Settings.QuickAccessTiles,(route,source)=>{if(!observe(route,source))Open(route);},
                ()=>app.ShowSettings("Content"),heading,app.Settings.MayFinderStyle=="Glass" && !IslandPalette.CustomColors(app.Settings),app);
            tileGrid.Children.Add(tileView);
            if(contextSuggestions.Parent is Panel previous)previous.Children.Remove(contextSuggestions);
            tileGrid.Children.Add(contextSuggestions);contextSignature="-";
        }
        if(!ReferenceEquals(content.Content,tileGrid))content.Content=tileGrid;
        RestoreScroll(gridState);RefreshContextSuggestionsCore(false);
    }
    // The suggestions depend on media, timers and the shelf, not the clock,
    // system statistics or waveform. Tool activity has its own Changed event.
    internal static bool ContextRuntimeRelevant(RuntimeChange change)=>
        (change&(RuntimeChange.Media|RuntimeChange.Countdown|RuntimeChange.Productivity|RuntimeChange.Settings))!=0;
    private void RefreshContextRuntime()
    {
        if(app.Settings.ContextSuggestionsEnabled && ContextRuntimeRelevant(app.CurrentUpdate))RefreshContextSuggestions();
    }
    private void RefreshContextSettings()
    {
        if(disposed)return;
        // The overlay's content signature already replaces the host if the
        // configured tiles change. Only invalidate cached controls for actual
        // appearance changes; ordinary tool settings retain them.
        var appearance=CurrentAppearance();gridDirty=gridAppearance!=appearance||gridIcons!=FunctionIconCatalog.Signature(app.Settings);headerDirty=headerAppearance!=appearance;
        if(history.Count==0&&IsVisible&&active())RefreshVisibleGrid();
    }
    private void RefreshVisibleGrid()
    {
        if(disposed)return;
        if(gridDirty){RememberScroll();ShowGrid();if(active())changed();}
        else RefreshContextSuggestions();
    }
    private void RefreshContextSuggestions()=>RefreshContextSuggestionsCore(true);
    private void RefreshContextSuggestionsCore(bool resize)
    {
        if(disposed||history.Count>0)return;
        // Hidden grids receive no runtime UI work. When the grid becomes
        // visible or we return from a tool, it queries the current live state.
        if(resize&&(!IsVisible||!active()))return;
        if(!app.Settings.ContextSuggestionsEnabled && contextSignature.Length==0)return;
        var suggestions=app.Tools.ContextSuggestions();string signature=string.Join("|",suggestions.Select(x=>x.Route+":"+x.Reason));
        if(signature==contextSignature)return;contextSignature=signature;contextSuggestions.Children.Clear();
        if(suggestions.Length>0)
        {
            contextSuggestions.Children.Add(UI.Caption("Suggested actions",11,MayBiTools.InlineInk));
            foreach(var item in suggestions)
            {var suggestion=item;var button=UI.CaptionButton(suggestion.Title,()=>Open(suggestion.Route));button.ToolTip=Localization.Text(suggestion.Reason);button.HorizontalAlignment=HorizontalAlignment.Left;button.Margin=new(0,2,0,2);contextSuggestions.Children.Add(button);}
            MayBiTools.ApplyInlineAppearance(contextSuggestions);
        }
        if(resize)changed();
    }
    private void Render()
    {
        if(disposed || navigation==null || history.Count==0)return;
        SizeViewport();viewport.Tag="panel-content-scroll";viewport.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        header.MaxWidth=viewport.MaxWidth=double.PositiveInfinity;header.Margin=new(0,0,0,8);viewport.Margin=new(0);
        if(headerDirty||headerRoute!=CurrentRoute)
        {
        headerDirty=false;headerAppearance=CurrentAppearance();headerRoute=CurrentRoute;header.Children.Clear();
        var back=UI.CaptionButton("Back",()=>Back());back.Background=Brushes.Transparent;back.HorizontalAlignment=HorizontalAlignment.Left;back.Margin=new(0,0,10,0);back.Padding=new(2,5,6,5);back.MinHeight=28;
        AutomationProperties.SetAutomationId(back,"quick-access-back");
        var backRow=new StackPanel{Orientation=Orientation.Horizontal};var icon=Icons.Create("back",15);icon.Margin=new(0,0,4,0);backRow.Children.Add(icon);backRow.Children.Add(UI.Caption("Back",11));back.Content=backRow;
        string title=CurrentRoute=="tools"?"More tools":CurrentRoute=="tools-context-timers"?"Timers":MayBiTools.Entries.FirstOrDefault(entry=>entry.Id==CurrentRoute).Title??"Quick access";
        var caption=UI.Heading(Localization.Text(title),16);caption.Margin=new(0);caption.VerticalAlignment=VerticalAlignment.Center;
        var titleRow=new DockPanel{LastChildFill=true};DockPanel.SetDock(back,Dock.Left);titleRow.Children.Add(back);titleRow.Children.Add(caption);header.Children.Add(titleRow);
        MayBiTools.ApplyInlineAppearance(header);
        back.Background=Brushes.Transparent;back.BorderThickness=new(0);back.Margin=new(0,0,10,0);back.Padding=new(2,5,6,5);back.MinHeight=28;
        }
        var page=app.Tools.Page(CurrentRoute,navigation);AutomationProperties.SetAutomationId(page,"quick-access-tool-page:"+CurrentRoute);content.Content=page;RestoreScroll(navigation.State);changed();
    }
    public void Dispose(){if(disposed)return;disposed=true;app.Updated-=RefreshContextRuntime;app.SettingsChanged-=RefreshContextSettings;app.Tools.Changed-=RefreshContextSuggestions;navigation?.Close();navigation=null;history.Clear();content.Content=null;tileGrid=null;tileView=null;header.Children.Clear();contextSuggestions.Children.Clear();}
}

// Every visit remembers its own native vertical offset. Delayed layout work
// from a previous visit (or an earlier refresh) must never scroll the new page.
internal sealed class QuickAccessScrollRestore
{
    private int revision;
    private ToolPageState? pending;
    internal void Remember(ToolPageState state,double offset)
    {if(!ReferenceEquals(state,pending))state.ScrollOffset=offset;}
    internal int Begin(ToolPageState state)
    {pending=state.ScrollOffset>0?state:null;return ++revision;}
    internal bool TryTake(int version,ToolPageState state,out double offset)
    {
        offset=0;if(version!=revision || !ReferenceEquals(state,pending))return false;
        pending=null;offset=state.ScrollOffset;return true;
    }
}

internal sealed class QuickAccessView : StackPanel
{
    // A small, shared glyph shadow keeps ink readable over pale Glass without
    // painting text plates. Eco and high contrast retain their native text path.
    internal static readonly DropShadowEffect GlassInk=CreateGlassInk();
    internal static readonly DropShadowEffect InlineGlassInk=CreateGlassInk(2,0,1);
    // Small captions need a denser, slightly downward neutral halo to retain
    // their strokes over the bright ambient band. This is frozen, not animated.
    internal static readonly DropShadowEffect InlineSecondaryGlassInk=CreateSecondaryGlassInk();
    private static DropShadowEffect CreateSecondaryGlassInk()
    {
        var effect=new DropShadowEffect{Color=Colors.Black,BlurRadius=2.5,ShadowDepth=.75,Direction=270,Opacity=1,RenderingBias=RenderingBias.Quality};
        effect.Freeze();return effect;
    }
    private static DropShadowEffect CreateGlassInk(double blur=2,double depth=0,double opacity=1)
    {
        var effect=new DropShadowEffect{Color=Color.FromRgb(18,18,18),BlurRadius=blur,ShadowDepth=depth,Opacity=opacity,RenderingBias=RenderingBias.Performance};
        effect.Freeze();return effect;
    }
    internal QuickAccessTilePanel Tiles {get;}=new(){MaxWidth=400,HorizontalAlignment=HorizontalAlignment.Center};
    internal QuickAccessView(IEnumerable<WidgetSetting> preferences,Action<string,FrameworkElement> open,Action edit,bool heading=true,bool glass=false,App? app=null,Settings? draft=null)
    {
        AutomationProperties.SetAutomationId(this,"quick-access-page");
        MayBiTools.ApplyInlinePalette(this,draft);
        var header=new DockPanel{MaxWidth=Tiles.MaxWidth,Margin=new(0,0,0,8)};
        if(app!=null)AddSettingsButton(header,app,edit);
        var title=UI.Heading(Localization.Text("Quick access"),heading?18:11);
        title.SetResourceReference(TextBlock.ForegroundProperty,"ControlText");
        ApplyGlassInk(title,glass);
        header.Children.Add(title);
        Children.Add(header);
        var entries=preferences.Where(p=>p.Enabled).Select(p=>QuickAccessCatalog.Find(p.Id)).OfType<QuickAccessEntry>().ToArray();
        if(entries.Length==0)
        {
            var empty=UI.Caption("No quick access tiles are enabled.",12,UI.Muted);empty.Margin=new(0,8,0,12);Children.Add(empty);
            var configure=UI.CaptionButton("Edit quick access",edit);configure.HorizontalAlignment=HorizontalAlignment.Left;configure.Margin=new(0,0,0,8);Children.Add(configure);return;
        }
        KeyboardNavigation.SetDirectionalNavigation(Tiles,KeyboardNavigationMode.Contained);
        foreach(var item in entries)
        {
            var entry=item;
            string caption=entry.Id switch{"tools-note"=>"Note","tools-phone"=>"Phone transfer","tools-workspaces"=>"Window sets","tools"=>"More tools",_=>entry.Title};
            var tile=UI.CaptionButton(caption,()=>{});tile.Click+=(_,_)=>open(entry.Route,tile);
            AutomationProperties.SetAutomationId(tile,"quick-access-tile:"+entry.Id);
            if(ContextMenu is {} settingsMenu)
            {
                tile.ContextMenu=settingsMenu;
                ContextMenuService.SetPlacementTarget(tile,settingsMenu.PlacementTarget);
                ContextMenuService.SetPlacement(tile,PlacementMode.Bottom);
                tile.PreviewMouseRightButtonUp+=(_,args)=>{settingsMenu.IsOpen=true;args.Handled=true;};
            }
            tile.ToolTip=Localization.Text(entry.Title);tile.Tag=new CornerRadius(13);tile.Padding=new(3,7,3,6);
            // Match native launcher buttons: the whole cell remains a quiet,
            // transparent hit area with the shared hover, press and focus states.
            tile.Margin=new(0);tile.MinHeight=76;tile.MinWidth=0;tile.Background=Brushes.Transparent;
            tile.BorderThickness=new(Accessibility.HighContrast?1:0);tile.SetResourceReference(Control.BorderBrushProperty,"ControlBorder");
            // The tile remains a full-height hit target. Keep the glyph at the
            // row's top even when the other labels occupy one or two lines.
            tile.HorizontalContentAlignment=HorizontalAlignment.Stretch;tile.VerticalContentAlignment=VerticalAlignment.Top;
            var content=new StackPanel();
            string symbol=FunctionIconCatalog.Resolve(draft??App.Current?.Settings,entry.Id,FunctionIconCatalog.Default(entry));
            var icon=Icons.Create(symbol,19,(Brush)Resources["ControlText"]);
            var iconWell=new Border{Width=32,Height=32,CornerRadius=new(10),HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,0,0,4),Child=icon};
            iconWell.SetResourceReference(Border.BackgroundProperty,"ControlFill");
            iconWell.SetResourceReference(Border.BorderBrushProperty,"ControlBorder");iconWell.BorderThickness=new(Accessibility.HighContrast?1:.7);
            content.Children.Add(iconWell);
            var label=UI.Caption(caption,12,UI.Brush("#F2F3F5"));label.FontWeight=FontWeights.Medium;label.TextAlignment=TextAlignment.Center;label.TextWrapping=TextWrapping.Wrap;label.HorizontalAlignment=HorizontalAlignment.Stretch;
            label.SetResourceReference(TextBlock.ForegroundProperty,"ControlText");
            ApplyGlassInk(label,glass);
            // Caption measurement used to allocate FormattedText for every
            // size notification, including its own font-driven height change.
            double lastWidth=-1,lastScale=-1,lastDpi=-1,longest=0;
            void Fit()
            {
                double width=label.ActualWidth;if(width<=0)return;
                double scale=Accessibility.TextScale,dpi=VisualTreeHelper.GetDpi(label).PixelsPerDip;
                bool metricsChanged=scale!=lastScale||dpi!=lastDpi;
                if(!metricsChanged&&Math.Abs(width-lastWidth)<.01)return;
                if(metricsChanged){longest=LongestCaptionWord(label,scale,dpi);lastScale=scale;lastDpi=dpi;}
                lastWidth=width;
                if(longest>0)
                {
                    double size=Math.Clamp(12*width/longest,11.5,12);
                    if(Math.Abs(label.FontSize-size*scale)>.001)Accessibility.SetFontSize(label,size);
                }
            }
            label.SizeChanged+=(_,e)=>{if(e.WidthChanged)Fit();};label.Loaded+=(_,_)=>Fit();content.Children.Add(label);
            tile.Content=content;Tiles.Children.Add(tile);
        }
        Children.Add(Tiles);
    }

    private void AddSettingsButton(DockPanel header,App app,Action edit)
    {
        var configure=Icons.Button("settings","Edit quick access",()=>{},false,28);
        AutomationProperties.SetAutomationId(configure,"quick-access-configure");
        configure.Content=Icons.Create("settings",15,MayBiTools.InlineInk);
        configure.Background=Brushes.Transparent;
        configure.Padding=new(6);
        configure.Margin=new(8,0,0,0);
        configure.Tag=new CornerRadius(8);
        DockPanel.SetDock(configure,Dock.Right);
        header.Children.Add(configure);

        var menu=new ContextMenu{PlacementTarget=configure,Placement=PlacementMode.Bottom,Padding=new(4),MinWidth=168};
        UI.LocalizedName(menu,"Edit quick access");
        AutomationProperties.SetAutomationId(menu,"quick-access-settings-menu");
        var tiles=SettingsItem("Quick access tiles","quick-access-menu-tiles");
        foreach(var tile in app.Settings.QuickAccessTiles)
        {
            if(QuickAccessCatalog.Find(tile.Id) is not {} entry)continue;
            var choice=SettingsItem(entry.Title,"quick-access-menu-tile:"+entry.Id);
            choice.IsCheckable=true;
            choice.IsChecked=tile.Enabled;
            CheckChange(choice,value=>
            {
                if(tile.Enabled==value)return;
                tile.Enabled=value;
                app.ChangeSettings();
            });
            tiles.Items.Add(choice);
        }
        var suggestions=SettingsItem("Show context suggestions","quick-access-menu-suggestions");
        suggestions.IsCheckable=true;
        CheckChange(suggestions,value=>
        {
            if(app.Settings.ContextSuggestionsEnabled==value)return;
            app.Settings.ContextSuggestionsEnabled=value;
            app.ChangeSettings();
        });
        var fullSettings=SettingsItem("Open Settings","quick-access-menu-full-settings");
        fullSettings.Icon=Icons.Create("settings",14,MayFinderAppearance.Ink);
        fullSettings.Click+=(_,_)=>edit();
        menu.Items.Add(tiles);
        menu.Items.Add(suggestions);
        menu.Items.Add(new Separator());
        menu.Items.Add(fullSettings);
        menu.Opened+=(_,_)=>suggestions.IsChecked=app.Settings.ContextSuggestionsEnabled;

        Background=Brushes.Transparent;
        ContextMenu=menu;
        ContextMenuService.SetPlacementTarget(this,configure);
        ContextMenuService.SetPlacement(this,PlacementMode.Bottom);
        configure.Click+=(_,_)=>menu.IsOpen=true;
        // The native Closed event comes after the popup window finishes closing.
        // Clear the child state on the IsOpen transition before a rapid reopen.
        var openState=DependencyPropertyDescriptor.FromProperty(ContextMenu.IsOpenProperty,typeof(ContextMenu));
        EventHandler closeChild=(_,_)=>{if(!menu.IsOpen)tiles.IsSubmenuOpen=false;};
        Loaded+=(_,_)=>openState.AddValueChanged(menu,closeChild);
        Unloaded+=(_,_)=>
        {
            menu.IsOpen=false;
            openState.RemoveValueChanged(menu,closeChild);
        };
    }

    private static void CheckChange(MenuItem item,Action<bool> changed)
    {
        item.Checked+=(_,args)=>{if(ReferenceEquals(args.OriginalSource,item))changed(true);};
        item.Unchecked+=(_,args)=>{if(ReferenceEquals(args.OriginalSource,item))changed(false);};
    }

    private static MenuItem SettingsItem(string caption,string id)
    {
        var item=new MenuItem{Header=Localization.Text(caption),Padding=new(8,5,8,5),MinHeight=27,FontSize=12*Accessibility.TextScale};
        UI.LocalizedName(item,caption);
        AutomationProperties.SetAutomationId(item,id);
        return item;
    }

    internal static void ApplyGlassInk(TextBlock label,bool glass)
    {if(glass && !Accessibility.HighContrast && !Motion.SimplifyEffects)label.Effect=GlassInk;}
    private static double LongestCaptionWord(TextBlock label,double scale,double dpi)
    {
        var face=new Typeface(label.FontFamily,label.FontStyle,label.FontWeight,label.FontStretch);
        return label.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(word=>new FormattedText(word,Localization.DisplayCulture,label.FlowDirection,face,12*scale,label.Foreground,dpi).WidthIncludingTrailingWhitespace).DefaultIfEmpty(0).Max();
    }
}

// Equal native tiles wrap from four to three or two columns using the actual
// content width, after island padding/scaling. Wide islands keep a compact grid.
internal sealed class QuickAccessTilePanel : Panel
{
    private const double Gap=6;
    private double rowHeight;
    internal int Columns {get;private set;}=4;
    internal static int ColumnsFor(double width){width/=Math.Max(1,Accessibility.TextScale);return width>=296?4:width>=216?3:2;}
    protected override Size MeasureOverride(Size availableSize)
    {
        double width=double.IsFinite(availableSize.Width)?Math.Max(0,availableSize.Width):400;
        Columns=ColumnsFor(width);double tileWidth=Math.Max(0,(width-Gap*(Columns-1))/Columns);rowHeight=0;
        foreach(UIElement child in InternalChildren){child.Measure(new Size(tileWidth,double.PositiveInfinity));rowHeight=Math.Max(rowHeight,child.DesiredSize.Height);}
        int rows=(InternalChildren.Count+Columns-1)/Columns;
        return new Size(width,rows==0?0:rows*rowHeight+(rows-1)*Gap);
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        double width=Math.Max(0,(finalSize.Width-Gap*(Columns-1))/Columns);
        for(int i=0;i<InternalChildren.Count;i++)InternalChildren[i].Arrange(new Rect(i%Columns*(width+Gap),i/Columns*(rowHeight+Gap),width,rowHeight));
        return finalSize;
    }
}
