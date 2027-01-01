using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MayBi;

// A monitor-local launcher. No keyboard hooks, background discovery or desktop capture.
internal sealed partial class MayDockLibraryWindow:StableWindow
{
    internal const string PinDragFormat="MayBi.LocalDock.LibraryApp";
    private const string PageDragFormat="MayBi.LocalDock.LibraryPage";
    private readonly App app;
    private readonly MayDockCoordinator coordinator;
    private readonly Grid root=new(),body=new();
    private readonly Grid libraryArea=new(),viewport=new();
    private readonly StackPanel categories=new(){VerticalAlignment=VerticalAlignment.Center};
    private readonly ScrollViewer categoryScroll=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    private readonly Canvas tiles=new(){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Background=Brushes.Transparent,ClipToBounds=true,UseLayoutRounding=true};
    private readonly StackPanel pages=new(){Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    private readonly TextBox search=new();
    private readonly CheckBox librarySearchAll=new();
    private int? pageBeforeSearch;
    private readonly TextBlock placeholder,summary,empty;
    private readonly StackPanel emptyMark;
    private readonly Button emptyAdd;
    private readonly Button add,refresh,allMode,mineMode,sort,layout;
    private Button themeButton=null!;
    private readonly Border editor=new(){CornerRadius=new(18),BorderThickness=new(.8),Padding=new(16),Width=332,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Visibility=Visibility.Collapsed};
    private readonly TextBox pageName=new(){MaxLength=80,FontSize=13,Padding=new(8,6,8,6)};
    private readonly TextBlock selectedName=new(){TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
    private readonly TextBlock editorTitle=new(),editorHint=new();
    private readonly StackPanel pageTools=new(),placementTools=new(),selectionTools=new(),selectedControls=new();
    private Button done=null!;
    private Slider pageSize=null!,horizontalSpace=null!,verticalSpace=null!,selectedSize=null!,backgroundBlur=null!,fieldWidth=null!,fieldHeight=null!,gridPrecision=null!;
    private Button pageLeft=null!,pageRight=null!,deletePage=null!,gridMode=null!,freeMode=null!,inheritSize=null!,removeSelected=null!;
    private bool editing,settingsOpen,updatingEditor;
    private string? selectedId,editorPageId;
    private readonly Border pinDrop;
    private readonly DispatcherTimer pageHover;
    private ContextMenu? menu;
    private Window? child;
    private bool closed,dragging,loading,failed,dialogOpen;
    private bool preparingCategories;
    private int renderedCatalogRevision=-1;
    private bool catalogRefreshDeferred;
    private bool renderDeferred;
    private bool pageSnapshotDirty, pageSnapshotCategoryReady;
    private int pageSnapshotCapacity;
    private MayDockLibraryPolicy.BoardLayout baseLayout;
    private double boardWidth,boardHeight;
    private string? selectedCategory;
    private bool All=>app.Settings.MayDockLibraryMode!="Mine";
    private int pageIndex,hoverPage=-1,columns=7,rows=4;
    private double cellX=158,cellY=188,icon=104,tileWidth=128,tileHeight=146;
    private IReadOnlyList<List<Shortcut>> shown=[];
    private readonly List<Button> visibleButtons=[];
    private readonly MayDockLibraryArtworkCache artwork=new();
    private long lastPageTurn;
    private string layoutSignature="";
    private Forms.Screen screen=Forms.Screen.PrimaryScreen??Forms.Screen.AllScreens[0];
    private static Brush Ink=>Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White;
    private static Brush Muted=>Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush(App.Current?.Settings.GlassPalette=="Original"?"#C3CBD3":"#D5D5D5");
    private static Brush Line=>Accessibility.HighContrast?SystemColors.WindowTextBrush:GlassTransparency.Apply(UI.Brush("#39F0F6FF"),minimumAlpha:.3);
    private static Brush Fill=>Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(UI.Brush("#261E2B35"),minimumAlpha:.3);
    internal string Monitor=>screen.DeviceName;
    internal int VisibleAppCount=>visibleButtons.Count;
    internal int PageCount=>shown.Count;
    internal int CurrentPage=>pageIndex;
    internal int? InsertionPage=>!All&&!Filtering&&app.Settings.MayDockLibraryPagesInitialized?pageIndex:null;
    internal void DiagnosticSearch(string query){if(!coordinator.Fixture)throw new InvalidOperationException();search.Text=query;}
    internal void DiagnosticMode(bool all){if(!coordinator.Fixture)throw new InvalidOperationException();SetMode(all);}
    internal void DiagnosticPage(int page){if(!coordinator.Fixture)throw new InvalidOperationException();TurnTo(page,false);}
    internal Size DiagnosticBoardSize(){if(!coordinator.Fixture)throw new InvalidOperationException();return new(tiles.Width,tiles.Height);}
    internal Size DiagnosticFieldResize(int width,int height)
    {
        if(!coordinator.Fixture||!settingsOpen)throw new InvalidOperationException();
        fieldWidth.Value=width;fieldHeight.Value=height;EndLayoutGesture();coordinator.SaveLibrary();UpdateLayout();return DiagnosticBoardSize();
    }
    internal (int Columns,int Rows) DiagnosticDensity(){if(!coordinator.Fixture)throw new InvalidOperationException();return(columns,rows);}
    internal void DiagnosticCategory(string? category){if(!coordinator.Fixture)throw new InvalidOperationException();selectedCategory=category;pageIndex=0;Render();}
    internal void DiagnosticEditing(bool value){if(!coordinator.Fixture)throw new InvalidOperationException();if(editing!=value)ToggleEditing();}
    internal void DiagnosticSettings(){if(!coordinator.Fixture)throw new InvalidOperationException();ToggleSettings();}
    internal bool DiagnosticSettingsOpen=>editor.IsVisible;
    internal double DiagnosticSettingsWidth=>editor.ActualWidth;
    internal void DiagnosticSelect(string id){if(!coordinator.Fixture)throw new InvalidOperationException();SelectItem(id);}
    internal void DiagnosticCreatePage(){if(!coordinator.Fixture)throw new InvalidOperationException();CreatePage();}
    internal bool DiagnosticResizeSelected(int value)
    {
        if(!coordinator.Fixture||!Editing||selectedId==null)throw new InvalidOperationException();
        var before=visibleButtons.ToArray();selectedSize.Value=value;
        return before.SequenceEqual(visibleButtons)&&app.Settings.MayDockLibraryItemSizes.TryGetValue(selectedId,out var size)&&size==value;
    }
    internal bool DiagnosticPlacementRoundTrip()
    {
        if(!coordinator.Fixture||!Editing)throw new InvalidOperationException();
        UpdateLayout();var buttons=visibleButtons.ToArray();var before=buttons.Select(b=>b.TranslatePoint(new(0,0),viewport)).ToArray();
        bool original=MayDockLibraryPolicy.Snap(app.Settings,shown[pageIndex],pageIndex);
        bool Unchanged()=>buttons.SequenceEqual(visibleButtons)&&buttons.Select((b,i)=>(b.TranslatePoint(new(0,0),viewport)-before[i]).Length<.01).All(x=>x);
        SetPageSnap(!original);UpdateLayout();bool first=Unchanged();SetPageSnap(original);UpdateLayout();return first&&Unchanged();
    }
    internal bool DiagnosticAllLayoutReuse()
    {
        if(!coordinator.Fixture||!All)throw new InvalidOperationException();
        var before=visibleButtons.ToArray();
        var images=before.Select(b=>(b.Content as StackPanel)?.Children.OfType<Border>().FirstOrDefault()?.Child).OfType<Image>().ToArray();
        var sources=images.Select(i=>i.Source).ToArray();int original=app.Settings.MayDockLibraryAllIconSize,originalBlur=app.Settings.MayDockLibraryBlur;
        try
        {
            // Exercise a real density change that keeps this page's membership.
            int candidate=Enumerable.Range(52,89).Where(v=>v!=original).OrderBy(v=>Math.Abs(v-original)).First(v=>
            {
                app.Settings.MayDockLibraryAllIconSize=v;var next=MayDockLibraryPolicy.Layout(app.Settings,boardWidth,boardHeight,true);
                return next.Columns*next.Rows==columns*rows;
            });
            ApplyLayoutChange(v=>app.Settings.MayDockLibraryAllIconSize=v,candidate);
            bool retained=before.SequenceEqual(visibleButtons)&&images.Length>0&&images.Select(i=>i.Source).SequenceEqual(sources);
            ApplyLayoutChange(v=>app.Settings.MayDockLibraryBlur=v,originalBlur==100?99:originalBlur+1);
            return retained&&before.SequenceEqual(visibleButtons)&&images.Select(i=>i.Source).SequenceEqual(sources);
        }
        finally{ApplyLayoutChange(v=>{app.Settings.MayDockLibraryAllIconSize=v;app.Settings.MayDockLibraryBlur=originalBlur;},original);}
    }
    internal Point DiagnosticPlace(string id,double x,double y)
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();MayDockLibraryPolicy.Place(app.Settings,id,x,y,columns,rows);Render();
        int index=shown[pageIndex].FindIndex(a=>MayDockLibraryPolicy.Id(a).Equals(id,StringComparison.OrdinalIgnoreCase));
        return index<0?new Point(-1,-1):new(Canvas.GetLeft(visibleButtons[index]),Canvas.GetTop(visibleButtons[index]));
    }
    internal MayDockLibraryWindow(MayDockCoordinator coordinator,App app,string monitor)
    {
        this.coordinator=coordinator;this.app=app;
        Title=Localization.Text("Application library");WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=false;
        ShowInTaskbar=false;Topmost=true;ShowActivated=true;WindowStartupLocation=WindowStartupLocation.Manual;Background=Brushes.Transparent;
        FontFamily=new FontFamily("Segoe UI Variable");Foreground=Ink;
        root.Background=Material();root.RowDefinitions.Add(new(){Height=GridLength.Auto});root.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});root.RowDefinitions.Add(new(){Height=GridLength.Auto});InitializeLibraryBackdrop();
        SourceInitialized+=(_,_)=>{var handle=new WindowInteropHelper(this).Handle;Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x80);Place();};

        var header=new Grid{Margin=new(0,0,0,22)};
        header.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});header.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        var marker=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        marker.Children.Add(new TextBlock{Text="MAYBI  /  MAYDOCK",Foreground=Muted,FontSize=11,FontWeight=FontWeights.SemiBold,Margin=new(0,0,0,5)});
        marker.Children.Add(new TextBlock{Text=Title,Foreground=Ink,FontSize=26,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis});header.Children.Add(marker);

        var searchOuter=new Border{CornerRadius=new(16),Background=Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(UI.Brush("#50131B22"),minimumAlpha:.3),BorderBrush=Line,BorderThickness=new(1),Height=46,MinWidth=180,MaxWidth=440,Width=370,VerticalAlignment=VerticalAlignment.Center};
        var searchGrid=new Grid{Margin=new(13,0,12,0)};
        searchGrid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});searchGrid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        var glyph=Icons.Create("search",19,Muted);glyph.VerticalAlignment=VerticalAlignment.Center;glyph.Margin=new(0,0,10,0);searchGrid.Children.Add(glyph);
        search.Background=Brushes.Transparent;search.Foreground=Ink;search.CaretBrush=Ink;search.BorderThickness=new(0);search.Padding=new(2,0,0,0);search.VerticalContentAlignment=VerticalAlignment.Center;search.FontSize=15;
        UI.LocalizedName(search,"Search applications");Grid.SetColumn(search,1);searchGrid.Children.Add(search);
        placeholder=new TextBlock{Text=Localization.Text("Search applications"),FontSize=15,Foreground=Muted,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false,Margin=new(4,0,0,0)};
        Grid.SetColumn(placeholder,1);searchGrid.Children.Add(placeholder);searchOuter.Child=searchGrid;Grid.SetColumn(searchOuter,1);header.Children.Add(searchOuter);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
        refresh=Tool("Refresh installed apps","↻",()=>Discover(),42);add=Tool("Add application","＋",ShowAdd,42);
        layout=Tool("Library layout","",ToggleSettings,42);layout.Content=Icons.Create("settings",20,Ink);
        sort=Tool("Sort applications","",ShowSort,42);
        sort.Content=Icons.Create("sort-category",20,Ink);
        var closeButton=Tool("Close application library","×",CloseWithLibraryMotion,42);themeButton=Tool("Library theme","",ShowThemes,42);themeButton.Content=Icons.Create("sparkles",20,Ink);actions.Children.Add(BuildViewToggle());actions.Children.Add(themeButton);actions.Children.Add(sort);actions.Children.Add(layout);actions.Children.Add(refresh);actions.Children.Add(add);actions.Children.Add(closeButton);Grid.SetColumn(actions,2);header.Children.Add(actions);root.Children.Add(header);

        body.RowDefinitions.Add(new(){Height=GridLength.Auto});body.RowDefinitions.Add(new(){Height=GridLength.Auto});body.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});body.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var modeRow=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,0,0,13)};
        allMode=ModeButton("All applications","All",()=>SetMode(true));
        mineMode=ModeButton("My applications","Mine",()=>SetMode(false));
        mineMode.AllowDrop=true;
        mineMode.DragOver+=(_,e)=>{e.Effects=LibraryId(e)!=null||e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
        mineMode.Drop+=(_,e)=>{if(LibraryId(e) is {} id){var item=MayDockLibraryPolicy.Find(app.Settings,id);if(item!=null)AddApplication(item);}else if(e.Data.GetData(DataFormats.FileDrop) is string[] paths)coordinator.AddPathsToLibrary(paths);e.Effects=DragDropEffects.Copy;e.Handled=true;};
        modeRow.Children.Add(mineMode);modeRow.Children.Add(allMode);
        summary=new TextBlock{Foreground=Muted,FontSize=13,VerticalAlignment=VerticalAlignment.Center,Margin=new(18,0,0,0)};modeRow.Children.Add(summary);body.Children.Add(modeRow);
        editor.BorderBrush=Line;UI.LocalizedName(editor,"Library layout");
        viewport.Children.Add(alignmentGuides);Panel.SetZIndex(alignmentGuides,8);
        libraryArea.ColumnDefinitions.Add(new(){Width=GridLength.Auto});libraryArea.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        categories.Width=168;categoryScroll.Margin=new(0,0,24,0);categoryScroll.Content=categories;libraryArea.Children.Add(categoryScroll);
        Grid.SetColumn(viewport,1);libraryArea.Children.Add(viewport);Grid.SetRow(libraryArea,2);body.Children.Add(libraryArea);
        var more=BuildMoreResults();Grid.SetRow(more,3);body.Children.Add(more);
        tiles.AllowDrop=true;tiles.DragOver+=(_,e)=>AcceptMove(e);tiles.Drop+=(_,e)=>MoveDrop(e,pageIndex,null);
        viewport.Children.Add(gridGuides);
        viewport.Children.Add(tiles);
        viewport.Children.Add(widgetLayer);
        viewport.Children.Add(decorationLayer);
        viewport.Children.Add(BuildListView());
        viewport.AddHandler(DragOverEvent,new DragEventHandler(TrackPageEdge),true);
        empty=new TextBlock{Foreground=Muted,FontSize=17,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,MaxWidth=440,IsHitTestVisible=false};
        // An empty page says so with a picture and offers the next step right there.
        emptyMark=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var emptyIcon=Icons.Create("widget-builder",44,Muted);emptyIcon.HorizontalAlignment=HorizontalAlignment.Center;emptyIcon.Margin=new(0,0,0,16);emptyIcon.IsHitTestVisible=false;
        emptyAdd=ButtonFrame("Add application",false);emptyAdd.Content=new TextBlock{Text=Localization.Text("Add application"),Foreground=Ink,FontSize=14,Margin=new(20,0,20,0),VerticalAlignment=VerticalAlignment.Center};
        emptyAdd.Height=40;emptyAdd.Margin=new(0,18,0,0);emptyAdd.HorizontalAlignment=HorizontalAlignment.Center;emptyAdd.Background=Fill;emptyAdd.BorderBrush=Line;emptyAdd.BorderThickness=new(1);emptyAdd.Click+=(_,_)=>ShowAdd();
        if(!Accessibility.HighContrast)emptyMark.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=10,ShadowDepth=0,Opacity=.7,Color=Colors.Black};
        emptyMark.Children.Add(emptyIcon);emptyMark.Children.Add(empty);emptyMark.Children.Add(emptyAdd);viewport.Children.Add(emptyMark);
        viewport.SizeChanged+=(_,_)=>{if(UpdateBoardLayout(viewport.ActualWidth,viewport.ActualHeight)&&!dragging)Render();};
        body.Background=Brushes.Transparent;
        Grid.SetRow(body,1);root.Children.Add(body);
        var footer=new Grid{Margin=new(0,14,0,0),Height=44};
        footer.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});footer.ColumnDefinitions.Add(new(){Width=GridLength.Auto});footer.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        var help=new TextBlock{Text=Localization.Text("Scroll or Page Up / Page Down to browse"),Foreground=Muted,FontSize=12,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};footer.Children.Add(help);
        Grid.SetColumn(pages,1);footer.Children.Add(pages);
        pinDrop=new Border{CornerRadius=new(12),Padding=new(12,8,12,8),Background=Fill,BorderBrush=Line,BorderThickness=new(1),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right,AllowDrop=true};
        pinDrop.Child=new TextBlock{Text=Localization.Text("Drop here to pin to MayDock"),Foreground=Muted,FontSize=12,TextTrimming=TextTrimming.CharacterEllipsis};Grid.SetColumn(pinDrop,2);footer.Children.Add(pinDrop);
        pinDrop.DragOver+=(_,e)=>{e.Effects=LibraryId(e)!=null?DragDropEffects.Copy:DragDropEffects.None;pinDrop.Background=Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(UI.Brush("#602E5D69"),minimumAlpha:.3);e.Handled=true;};
        pinDrop.DragLeave+=(_,_)=>pinDrop.Background=Fill;
        pinDrop.Drop+=(_,e)=>{pinDrop.Background=Fill;if(LibraryId(e) is {} id){coordinator.PinLibraryApp(id);e.Effects=DragDropEffects.Copy;e.Handled=true;}};
        Grid.SetRow(footer,2);root.Children.Add(footer);
        BuildLibraryExtras();
        Grid.SetRowSpan(editor,3);Panel.SetZIndex(editor,10);root.Children.Add(editor);
        pageHover=new(DispatcherPriority.Background,Dispatcher){Interval=TimeSpan.FromMilliseconds(650)};
        viewport.DragLeave+=(_,e)=>{var point=e.GetPosition(viewport);if(point.X<0||point.Y<0||point.X>viewport.ActualWidth||point.Y>viewport.ActualHeight){hoverPage=-1;pageHover.Stop();}};
        pageHover.Tick+=(_,_)=>{pageHover.Stop();if(!closed&&hoverPage>=0){int next=hoverPage;hoverPage=-1;TurnTo(next,false);}};
        search.TextChanged+=(_,_)=>SearchChanged();
        PreviewMouseWheel+=(_,e)=>{if(e.Delta==0||ListMode||editor.IsMouseOver||widgetLayer.IsMouseOver||widgetPicker!=null)return;long time=Environment.TickCount64;if(time-lastPageTurn>=150){lastPageTurn=time;TurnTo(pageIndex+(e.Delta<0?1:-1));}e.Handled=true;};
        PreviewKeyDown+=OnKey;PreviewTextInput+=TypeToSearch;
        Deactivated+=(_,_)=>CloseIfExternalFocus();
        Closing+=(_,_)=>{SavePageName();if(settingsOpen)coordinator.SaveLibrary();};
        app.SettingsChanged+=InvalidatePageSnapshot;
        Closed+=(_,_)=>{closed=true;app.SettingsChanged-=InvalidatePageSnapshot;DisposeLibraryBackdrop();DisposeLibraryExtras();artwork.Clear();pageHover.Stop();if(menu!=null)menu.IsOpen=false;if(child!=null){child.Close();child=null;}};
        InitializeLibraryMotion();Configure(monitor);Render();
    }

    private void SearchChanged()
    {
        if(Filtering)
        {
            pageBeforeSearch??=pageIndex;
            if(editing){editing=false;settingsOpen=false;selectedId=null;}
            pageIndex=0;
        }
        else if(pageBeforeSearch is int previousPage)
        {
            pageIndex=previousPage;
            pageBeforeSearch=null;
        }
        placeholder.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        Render();
        QueueMoreResults();
    }

    private void ResetBrowsePage()
    {
        pageIndex=0;
        if(Filtering)pageBeforeSearch=0;
    }

    private bool Editing=>editing&&!All&&!Filtering;
    private MayDockLibraryPageSettings? CurrentPageSettings=>shown.Count>pageIndex?MayDockLibraryPolicy.PageSettings(app.Settings,shown[pageIndex],false,pageIndex):null;
    private void ToggleSettings()
    {
        if(!All){ToggleEditing();return;}
        settingsOpen=!settingsOpen;RefreshEditor();RenderListView(shown.Sum(p=>p.Count));if(settingsOpen)done.Focus();else{coordinator.SaveLibrary();layout.Focus();}
    }
    private void ToggleEditing()
    {
        if(All)return;
        CloseWidgetPicker(false);
        if(!editing){search.Text="";MayDockLibraryPolicy.EnsurePersonalPages(app.Settings,Capacity);coordinator.SaveLibrary();}
        else SavePageName();
        editing=!editing;settingsOpen=editing;selectedId=null;batchIds.Clear();batchPage=null;Render();if(editing)done.Focus();else{coordinator.SaveLibrary();layout.Focus();}
    }
    private void BuildEditor()
    {
        var shell=new Grid();shell.RowDefinitions.Add(new(){Height=GridLength.Auto});shell.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});editor.Child=shell;
        var header=new Grid{Margin=new(0,0,0,14)};header.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});shell.Children.Add(header);
        editorTitle.Foreground=Ink;editorTitle.FontSize=16;editorTitle.FontWeight=FontWeights.SemiBold;editorTitle.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(editorTitle);
        done=Tool("Done editing",Localization.Text("Done editing"),ToggleSettings,74);done.Height=32;if(done.Content is TextBlock doneText)doneText.FontSize=12;Grid.SetColumn(done,1);header.Children.Add(done);
        var content=new StackPanel();var scroll=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};Grid.SetRow(scroll,1);shell.Children.Add(scroll);
        editorHint.Foreground=Muted;editorHint.FontSize=12;editorHint.TextWrapping=TextWrapping.Wrap;editorHint.Margin=new(0,0,0,14);content.Children.Add(editorHint);
        var searchSection=LibrarySection(content,"Library search");
        const string searchCaption="Search the entire library";
        const string searchHelp="When off, Mine searches your collection and All searches the selected category or collection.";
        librarySearchAll.Content=Localization.Text(searchCaption);
        librarySearchAll.Style=(Style)app.FindResource("SettingsSwitch");
        librarySearchAll.Foreground=Ink;
        librarySearchAll.Margin=new(0,0,0,6);
        UI.LocalizedName(librarySearchAll,searchCaption);
        System.Windows.Automation.AutomationProperties.SetHelpText(librarySearchAll,Localization.Text(searchHelp));
        librarySearchAll.Click+=(_,_)=>
        {
            app.Settings.MayDockLibrarySearchAllApps=librarySearchAll.IsChecked==true;
            if(Filtering)pageIndex=0;
            Configure(Monitor,render:false);
            coordinator.SaveLibrary();
            Render();
        };
        searchSection.Children.Add(librarySearchAll);
        searchSection.Children.Add(new TextBlock{Text=Localization.Text(searchHelp),Foreground=Muted,FontSize=12,TextWrapping=TextWrapping.Wrap});
        var pageSection=LibrarySection(content,"Library page",mineOnly:true);pageSection.Children.Add(pageTools);
        pageTools.Children.Add(new TextBlock{Text=Localization.Text("Application page name"),Foreground=Muted,FontSize=12,Margin=new(0,0,0,6)});
        var pageRow=new Grid();pageRow.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});pageRow.ColumnDefinitions.Add(new(){Width=GridLength.Auto});pageRow.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        AddLibraryActionExample(pageTools,pageRow,"Application page name");
        UI.LocalizedName(pageName,"Application page name");pageName.Foreground=Ink;pageName.CaretBrush=Ink;pageName.Background=Fill;pageName.BorderBrush=Line;pageName.Margin=new(0,0,8,0);pageRow.Children.Add(pageName);
        pageName.LostKeyboardFocus+=(_,_)=>SavePageName();pageName.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){SavePageName();done.Focus();e.Handled=true;}};
        Button Action(Panel parent,string caption,Action action,double width=110,string? shortLabel=null,bool showExample=false)
        {
            var button=Tool(caption,shortLabel??Localization.Text(caption),action,width);
            button.Height=32;button.Margin=new(0,0,6,0);
            if(button.Content is TextBlock text)text.FontSize=12;
            if(showExample){button.Height=double.NaN;button.MinHeight=32;AddLibraryActionExample(parent,button,caption);}
            else parent.Children.Add(button);
            return button;
        }
        pageLeft=Action(pageRow,"Move page left",()=>ReorderPage(-1),32);pageLeft.Content=Icons.Create("back",14,Ink);Grid.SetColumn(pageLeft,1);
        pageRight=Action(pageRow,"Move page right",()=>ReorderPage(1),32);pageRight.Content=Icons.Create("chevron-right",14,Ink);pageRight.Margin=new(0);Grid.SetColumn(pageRight,2);
        var pageActions=new StackPanel{Margin=new(0,3,0,6)};pageTools.Children.Add(pageActions);
        Action(pageActions,"New application page",CreatePage,118,"＋ "+Localization.Text("New page"),showExample:true);
        deletePage=Action(pageActions,"Remove empty page",()=>{RememberLayout();if(MayDockLibraryPolicy.RemoveEmptyPage(app.Settings,pageIndex)){pageIndex=Math.Max(0,pageIndex-1);coordinator.SaveLibrary();Render();}},146,Localization.Text("Delete empty"),showExample:true);
        var layoutRow=LibrarySection(content,"Library grid and field");
        bool relayoutQueued=false;
        Slider Scale(Panel parent,string caption,int min,int max,Action<int> change,string? shortCaption=null)
        {
            var block=new StackPanel();
            var label=new TextBlock{Foreground=Muted,FontSize=12};var slider=new Slider{Minimum=min,Maximum=max,TickFrequency=1,IsSnapToTickEnabled=true,Margin=new(0,6,0,0)};UI.LocalizedName(slider,caption);slider.ToolTip=Localization.Text(caption);
            label.TextWrapping=TextWrapping.Wrap;
            void WriteValue(int value)=>label.Text=Localization.Text(shortCaption??caption)+" · "+(caption is "Library field width" or "Library field height" or "Library background blur"?value+"%":caption=="Grid precision"?"×"+value:value.ToString());
            slider.ValueChanged+=(_,e)=>{int value=(int)Math.Round(e.NewValue);WriteValue(value);if(!updatingEditor&&settingsOpen){if(!All&&caption!="Library background blur")RememberLayout(slider);change(value);
                // While the thumb is dragged, coalesce to one relayout per rendered frame.
                if(slider.IsMouseCaptureWithin){if(!relayoutQueued){relayoutQueued=true;Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render,new Action(()=>{relayoutQueued=false;if(closed||!settingsOpen)return;Configure(Monitor,render:false);Render(reuseTiles:true);}));}}
                else{Configure(Monitor,render:false);Render(reuseTiles:true);}}};
            WriteValue((int)slider.Value);block.Children.Add(label);block.Children.Add(slider);
            parent.Children.Add(SettingWithExample(block,LibrarySettingExample(caption,()=>(int)slider.Value)));return slider;
        }
        fieldWidth=Scale(layoutRow,"Library field width",35,100,v=>SetFieldSize(true,v));
        fieldHeight=Scale(layoutRow,"Library field height",35,100,v=>SetFieldSize(false,v));
        BuildPersonalGridEditor(layoutRow,Scale);
        gridPrecision=Scale(personalGridTools,"Grid precision",1,6,v=>{if(CurrentPageSettings is {} page)page.GridPrecision=v;});
        horizontalSpace=Scale(layoutRow,"Horizontal icon spacing",0,200,v=>{if(All)app.Settings.MayDockLibraryAllHorizontalSpacing=v;else if(CurrentPageSettings is {} page)page.HorizontalSpacing=v;},"Horizontal spacing");
        verticalSpace=Scale(layoutRow,"Vertical icon spacing",0,200,v=>{if(All)app.Settings.MayDockLibraryAllVerticalSpacing=v;else if(CurrentPageSettings is {} page)page.VerticalSpacing=v;},"Vertical spacing");
        layoutRow.Children.Add(placementTools);
        var placementRow=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,0,0,8)};placementTools.Children.Add(placementRow);
        var gridChoice=new StackPanel();placementRow.Children.Add(gridChoice);
        gridMode=Action(gridChoice,"Grid placement",()=>SetPageSnap(true),132);gridChoice.Children.Add(LibrarySettingExample("Grid placement",()=>1));
        var freeChoice=new StackPanel();placementRow.Children.Add(freeChoice);
        freeMode=Action(freeChoice,"Free placement",()=>SetPageSnap(false),132);freeMode.Margin=new(0);freeChoice.Children.Add(LibrarySettingExample("Free placement",()=>0));
        Action(placementTools,"Reset positions on this page",()=>{if(!Editing)return;RememberLayout();var ids=shown[pageIndex].Select(MayDockLibraryPolicy.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);app.Settings.MayDockLibraryPositions.RemoveAll(p=>ids.Contains(p.Id)&&!MayDockLibraryCustomization.IsLocked(app.Settings,p.Id));if(CurrentPageSettings is {} page){page.PreservePositions=page.LockedIds.Count>0;page.PrecisePositions=page.LockedIds.Count>0;}coordinator.SaveLibrary();Render();},270,Localization.Text("Reset positions"),showExample:true);
        Action(placementTools,"Align icons to grid",AlignPageToGrid,270,Localization.Text("Align to grid"),showExample:true);
        Action(placementTools,"Use library layout on this page",()=>{if(CurrentPageSettings is not {} page)return;RememberLayout();if(page.AppIds.Count<=app.Settings.MayDockLibraryPageCapacity){page.Columns=null;page.Rows=null;}page.IconSize=null;page.HorizontalSpacing=null;page.VerticalSpacing=null;page.SnapToGrid=null;page.ShowGrid=true;page.FieldWidth=null;page.FieldHeight=null;page.GridPrecision=3;coordinator.SaveLibrary();Render(reuseTiles:true);},270,showExample:true);
        var iconSection=LibrarySection(content,"Library icons and labels");
        pageSize=Scale(iconSection,"Library icon size",52,140,v=>{if(All)app.Settings.MayDockLibraryAllIconSize=v;else if(CurrentPageSettings is {} page)page.IconSize=v;},"Icon size");
        iconSection.Children.Add(selectionTools);selectionTools.Margin=new(0,10,0,0);
        selectedName.Foreground=Ink;selectedName.FontSize=13;selectedName.FontWeight=FontWeights.SemiBold;selectedName.Margin=new(0,0,0,10);selectionTools.Children.Add(selectedName);selectionTools.Children.Add(selectedControls);
        selectedSize=Scale(selectedControls,"Application icon size",52,140,v=>{if(selectedId!=null)app.Settings.MayDockLibraryItemSizes[selectedId]=v;},"Selected icon size");
        BuildLockEditor(selectedControls);
        BuildBatchEditor(selectionTools,Scale);
        inheritSize=Action(selectedControls,"Use page icon size",()=>{if(selectedId!=null){RememberLayout();app.Settings.MayDockLibraryItemSizes.Remove(selectedId);coordinator.SaveLibrary();Render(reuseTiles:true);}},270,showExample:true);
        removeSelected=Action(selectedControls,"Remove from Mine",()=>{RememberLayout();if(selectedId!=null&&MayDockLibraryPolicy.Remove(app.Settings,selectedId)){selectedId=null;coordinator.SaveLibrary();Render();}},270,showExample:true);
        var materialSection=LibrarySection(content,"Library material and background");
        backgroundBlur=Scale(materialSection,"Library background blur",0,100,v=>app.Settings.MayDockLibraryBlur=v);
        BuildDecorationEditor(LibrarySection(content,"Library widgets and elements",mineOnly:true));
        BuildAdvancedEditor(content,iconSection,materialSection);
        foreach(var slider in new[]{pageSize,horizontalSpace,verticalSpace,selectedSize,backgroundBlur,pageColumns,pageRows,fieldWidth,fieldHeight,gridPrecision,batchSize})
        {
            slider.PreviewMouseLeftButtonUp+=(_,_)=>{EndLayoutGesture();coordinator.SaveLibrary();};slider.LostKeyboardFocus+=(_,_)=>{EndLayoutGesture();coordinator.SaveLibrary();};slider.KeyUp+=(_,_)=>{EndLayoutGesture();coordinator.SaveLibrary();};
        }
    }
    private int FieldPercent(bool horizontal)
    {
        double available=horizontal?boardWidth:boardHeight,actual=horizontal?tiles.Width:tiles.Height;
        return available>0&&double.IsFinite(actual)?Math.Clamp((int)Math.Round(actual*100/available),35,100):100;
    }
    private void SetFieldSize(bool horizontal,int value)
    {
        if(All){if(horizontal)app.Settings.MayDockLibraryAllFieldWidth=value;else app.Settings.MayDockLibraryAllFieldHeight=value;return;}
        if(CurrentPageSettings is not {} page)return;
        // The first change preserves the already rendered opposite dimension.
        if(horizontal){page.FieldHeight??=FieldPercent(false);page.FieldWidth=value;}
        else{page.FieldWidth??=FieldPercent(true);page.FieldHeight=value;}
    }
    private void RefreshEditor()
    {
        // Hundreds of controls that most openings never show: made when the editor is first asked for.
        if(settingsOpen&&(All||Editing)&&editor.Child==null)BuildEditor();
        editor.Visibility=settingsOpen&&(All||Editing)?Visibility.Visible:Visibility.Collapsed;
        viewport.Margin=editor.Visibility==Visibility.Visible&&!All?new(0,0,editor.Width+14,0):new(0);
        layout.BorderBrush=settingsOpen?Ink:Line;layout.ToolTip=Localization.Text(!All&&Editing?"Done editing":"Library layout");
        if(editor.Visibility!=Visibility.Visible)return;
        librarySearchAll.IsChecked=app.Settings.MayDockLibrarySearchAllApps;
        editorTitle.Text=Localization.Text(All?"All applications":"This application page");editorHint.Text=Localization.Text("Drag to move; select to resize");editorHint.Visibility=All?Visibility.Collapsed:Visibility.Visible;
        pageTools.Visibility=placementTools.Visibility=selectionTools.Visibility=personalGridTools.Visibility=All?Visibility.Collapsed:Visibility.Visible;
        foreach(var section in libraryMineSections)section.Visibility=All?Visibility.Collapsed:Visibility.Visible;
        foreach(var section in libraryAllSections)section.Visibility=All?Visibility.Visible:Visibility.Collapsed;
        var page=All?null:CurrentPageSettings;
        if(!All&&page==null)return;
        if(selectedId!=null&&!shown[pageIndex].Any(a=>MayDockLibraryPolicy.Id(a).Equals(selectedId,StringComparison.OrdinalIgnoreCase)))selectedId=null;
        updatingEditor=true;
        try
        {
            backgroundBlur.Value=app.Settings.MayDockLibraryBlur;
            fieldWidth.Value=All?app.Settings.MayDockLibraryAllFieldWidth:page?.FieldWidth??FieldPercent(true);
            fieldHeight.Value=All?app.Settings.MayDockLibraryAllFieldHeight:page?.FieldHeight??FieldPercent(false);
            gridPrecision.Value=page?.GridPrecision??3;
            pageSize.Value=page?.IconSize??(All?app.Settings.MayDockLibraryAllIconSize:app.Settings.MayDockLibraryIconSize);horizontalSpace.Value=page?.HorizontalSpacing??(All?app.Settings.MayDockLibraryAllHorizontalSpacing:app.Settings.MayDockLibraryHorizontalSpacing);verticalSpace.Value=page?.VerticalSpacing??(All?app.Settings.MayDockLibraryAllVerticalSpacing:app.Settings.MayDockLibraryVerticalSpacing);
            if(All)return;
            RefreshCustomizationEditor(page!);
            if(editorPageId!=page!.Id||!pageName.IsKeyboardFocusWithin)pageName.Text=page.Name;
            editorPageId=page.Id;
            bool snap=page.SnapToGrid??app.Settings.MayDockLibrarySnapToGrid;gridMode.BorderBrush=snap?Ink:Line;freeMode.BorderBrush=snap?Line:Ink;
            pageLeft.IsEnabled=pageIndex>0;pageRight.IsEnabled=pageIndex+1<shown.Count;deletePage.IsEnabled=shown[pageIndex].Count==0&&page.Widgets.Count==0&&page.Decorations.Count==0&&shown.Count>1;
            var selected=selectedId==null?null:shown[pageIndex].FirstOrDefault(a=>MayDockLibraryPolicy.Id(a).Equals(selectedId,StringComparison.OrdinalIgnoreCase));
            selectedName.Text=selected==null?Localization.Text("Select an icon"):DockPersonalization.Name(app.Settings,selectedId!,selected.Name);
            selectedControls.Visibility=selected==null?Visibility.Collapsed:Visibility.Visible;
            selectedSize.IsEnabled=inheritSize.IsEnabled=removeSelected.IsEnabled=selected!=null;
            selectedSize.Value=selectedId==null?pageSize.Value:MayDockLibraryPolicy.ItemSize(app.Settings,selectedId,(int)pageSize.Value);
            RefreshBatchEditor();
        }
        finally{updatingEditor=false;RefreshLibrarySettingExamples();}
    }
    private void SelectItem(string id,bool additive=false)
    {
        SetBatchSelection(id,additive);PaintBatchSelection();
        RefreshEditor();
    }
    private void SavePageName()
    {
        if(!Editing||updatingEditor||CurrentPageSettings is not {} page||editorPageId!=page.Id||page.Name==pageName.Text.Trim())return;
        RememberLayout();page.Name=pageName.Text.Trim();coordinator.SaveLibrary();RenderPages();
    }
    private void SetPageSnap(bool snap)
    {
        if(!Editing||CurrentPageSettings is not {} page||(page.SnapToGrid??app.Settings.MayDockLibrarySnapToGrid)==snap)return;
        RememberLayout();
        // Normalize the actual visual locations against the full viewport once.
        // The board stays full-sized thereafter, so toggling back is exact and
        // selecting Grid only changes where the next dragged icon may land.
        var positions=visibleButtons.Where(b=>b.Tag is string).ToDictionary(b=>(string)b.Tag,b=>
        {
            var point=b.TranslatePoint(new(0,0),tiles);
            if(page.FieldWidth!=null||page.FieldHeight!=null)return (X:(point.X-4)/Math.Max(1,tiles.Width-b.Width-8),Y:(point.Y-4)/Math.Max(1,tiles.Height-b.Height-8));
            point=b.TranslatePoint(new(0,0),viewport);
            return (X:(point.X-4)/Math.Max(1,boardWidth-b.Width-8),Y:(point.Y-4)/Math.Max(1,boardHeight-b.Height-8));
        },StringComparer.OrdinalIgnoreCase);
        MayDockLibraryPolicy.SetPagePlacement(app.Settings,page,snap,positions);coordinator.SaveLibrary();Render(reuseTiles:true);
    }
    private void ReorderPage(int delta)
    {
        if(!Editing)return;SavePageName();RememberLayout();if(MayDockLibraryPolicy.MovePage(app.Settings,Capacity,pageIndex,pageIndex+delta)){pageIndex+=delta;coordinator.SaveLibrary();Render();}
    }
    private void CreatePage()
    {
        if(All||Filtering)return;SavePageName();MayDockLibraryPolicy.EnsurePersonalPages(app.Settings,Capacity);RememberLayout();editing=true;settingsOpen=true;selectedId=null;pageIndex=MayDockLibraryPolicy.CreatePage(app.Settings,Capacity);coordinator.SaveLibrary();Render();pageName.Focus();
    }
    private Brush Material()=>LibraryMaterial(app.Settings);

    internal static Brush LibraryMaterial(Settings settings)
    {
        if(Accessibility.HighContrast)return SystemColors.WindowBrush;
        // No dimming means no tint at all: the desktop wallpaper shows as it is.
        if(settings.MayDockLibraryDim<=0)return Brushes.Transparent;
        byte dim=(byte)Math.Round(settings.MayDockLibraryDim*2.55);
        if(MonitoringPolicy.SimplifyEffects(settings))return new SolidColorBrush(Color.FromArgb(dim,16,23,29));
        return GlassTransparency.Apply(new LinearGradientBrush(Color.FromArgb(dim,20,29,35),Color.FromArgb((byte)Math.Min(245,dim+26),9,15,20),90),settings);
    }
    internal void Configure(string monitor,bool render=true)
    {
        var next=Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==monitor)??Forms.Screen.PrimaryScreen??Forms.Screen.AllScreens[0];
        var ownerDock=coordinator.LibraryDock??coordinator.Dock;
        double scale=Native.Scale(next);var dockBounds=ownerDock?.DesiredPixels??Rect.Empty;string edge=ownerDock?.SurfaceSettings.MayDockEdge??app.Settings.MayDockEdge;
        string signature=$"{next.DeviceName}/{next.Bounds}/{scale}/{edge}/{dockBounds}/{Accessibility.HighContrast}/{Motion.SimplifyEffects}/{app.Settings.MayDockLibraryColumns}/{app.Settings.MayDockLibraryRows}/{app.Settings.MayDockLibraryIconSize}/{app.Settings.MayDockLibraryDim}/{app.Settings.MayDockLibraryHorizontalSpacing}/{app.Settings.MayDockLibraryVerticalSpacing}/{app.Settings.MayDockLibraryAllIconSize}/{app.Settings.MayDockLibraryAllHorizontalSpacing}/{app.Settings.MayDockLibraryAllVerticalSpacing}/{app.Settings.MayDockLibraryAllFieldWidth}/{app.Settings.MayDockLibraryAllFieldHeight}/{app.Settings.MayDockLibraryBlur}/{app.Settings.MayDockLibraryShowNames}/{app.Settings.MayDockLibrarySearchAllApps}/{app.Settings.GlassOpacity}/{GlassTransparency.PaletteKey(app.Settings)}/{All}/{app.Settings.MayDockLibrarySnapToGrid}/{app.Settings.MayDockSharedAppIcons}";
        ConfigureLibraryBackdrop(next);
        if(signature==layoutSignature)return;layoutSignature=signature;screen=next;
        Width=screen.Bounds.Width/scale;Height=screen.Bounds.Height/scale;
        Left=screen.Bounds.X/scale;Top=screen.Bounds.Y/scale;
        double h=Height,w=Width;
        root.Margin=new(0);ApplyPageAppearance();
        var inset=Math.Clamp(w*.06,24,100);
        double dockInset=dockBounds.IsEmpty?92:Math.Max(80,(DockPlacement.Horizontal(edge)?dockBounds.Height:dockBounds.Width)/scale+18);
        double left=edge=="Left"?Math.Max(inset,dockInset):inset,right=edge=="Right"?Math.Max(inset,dockInset):inset;
        double top=Math.Max(Math.Clamp(h*.055,18,56),edge=="Top"?dockInset:0),bottom=Math.Max(Math.Clamp(h*.06,18,66),edge=="Bottom"?dockInset:0);
        editor.Margin=new(24,top+70,All?right+141:right,bottom+56);editor.MaxHeight=Math.Max(150,h-top-bottom-126);
        smartRibbon.Margin=new(0);smartRibbon.MaxWidth=Math.Max(160,Math.Min(720,w-left-right));
        // An editor sits above detailed icons; retain a dense local backing so
        // their colours cannot show through the control labels at low glass opacity.
        editor.Background=Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(UI.Brush("#FC17242B"),app.Settings,minimumAlpha:.98);editor.BorderBrush=Line;
        root.Children[0].SetValue(FrameworkElement.MarginProperty,new Thickness(left,top,right,22));
        root.Children[2].SetValue(FrameworkElement.MarginProperty,new Thickness(left,12,right,bottom));
        libraryArea.Margin=new(All&&edge!="Left"?Math.Max(16,left*.55):left,0,right,0);categories.Width=w<1100?140:168;
        categories.Visibility=All?Visibility.Visible:Visibility.Collapsed;
        categoryScroll.Visibility=categories.Visibility;
        double availableWidth=Math.Max(80,w-left-right-(All?categories.Width+categoryScroll.Margin.Right:0)),availableHeight=Math.Max(80,h-top-bottom-232);
        UpdateBoardLayout(viewport.ActualWidth>0?viewport.ActualWidth:availableWidth,viewport.ActualHeight>0?viewport.ActualHeight:availableHeight);
        if(root.Children[0] is Grid header&&header.Children[1] is Border box)box.Width=Math.Clamp(w*.34,180,370);
        Place();if(IsVisible){coordinator.RaiseLibraryDock();}if(render&&shown.Count>0&&!dragging)Render();
    }
    private bool UpdateBoardLayout(double width,double height)
    {
        if(width<=0||height<=0)return false;
        var next=MayDockLibraryPolicy.Layout(app.Settings,width,height,All);
        bool changed=baseLayout!=next||Math.Abs(boardWidth-width)>.01||Math.Abs(boardHeight-height)>.01;
        baseLayout=next;boardWidth=width;boardHeight=height;
        columns=next.Columns;rows=next.Rows;icon=next.Icon;cellX=next.CellX;cellY=next.CellY;tileWidth=next.TileWidth;tileHeight=next.TileHeight;tiles.Width=next.Width;tiles.Height=next.Height;return changed;
    }
    private void Place()
    {
        var handle=new WindowInteropHelper(this).Handle;if(handle==IntPtr.Zero)return;
        var p=screen.Bounds;Native.SetWindowPos(handle,new(-1),p.X,p.Y,p.Width,p.Height,0x10);
    }
    internal void Present()
    {
        Place();Activate();search.Focus();coordinator.RaiseLibraryDock();PrepareCategories();Discover(false);
        OpenWithLibraryMotion();
    }
    internal void Raise()
    {
        if(closed||!IsVisible)return;var handle=new WindowInteropHelper(this).Handle;Native.SetWindowPos(handle,new(-1),0,0,0,0,0x13);Activate();coordinator.RaiseLibraryDock();
    }
    private async void Discover(bool force=true)
    {
        if(closed||coordinator.Fixture)return;
        int revision=coordinator.LibraryCatalogRevision;
        // Opening the library reuses an inventory read within the last few minutes.
        bool fresh=!force&&coordinator.LibraryCatalogStamp!=0&&Environment.TickCount64-coordinator.LibraryCatalogStamp<180000&&!coordinator.LibraryCatalogFailed;
        if(!fresh)await coordinator.RefreshLibraryCatalogAsync();
        // A manual refresh also reloads artwork when the inventory's names
        // and identities did not change (for example an edited .url icon).
        // A fresh inventory is already on screen; drawing it again only rebuilt the same tiles.
        if(!fresh&&!closed&&(!All||renderedCatalogRevision==revision))Render();
    }
    private async void PrepareCategories()
    {
        if(closed||preparingCategories||MayDockCategorization.IsReady)return;
        preparingCategories=true;
        try{await MayDockCategorization.PrepareAsync();}
        catch(Exception ex){if(!closed)app.Store.Log(ex);}
        finally{preparingCategories=false;if(!closed)Render();}
    }
    internal void RefreshCatalog()
    {
        if(closed)return;loading=coordinator.LibraryCatalogLoading;failed=coordinator.LibraryCatalogFailed;refresh.IsEnabled=!loading;
        if(!loading){InvalidatePageSnapshot();artwork.Clear();ribbonRenderKey="";}
        // Only the catalog views need a fresh set of tiles after inventory changes.
        // Also never destroy the visual that an active OLE drag is using.
        if(!All&&!GlobalSearch){if(!loading)RenderSmartRibbon();return;}
        if(dragging){catalogRefreshDeferred=true;return;}
        if(!loading&&renderedCatalogRevision!=coordinator.LibraryCatalogRevision)Render();else UpdateSummary(shown.Sum(p=>p.Count));
    }
    internal void InvalidatePageSnapshot()=>pageSnapshotDirty=true;
    private void FinishCatalogRefresh(){if(renderDeferred){renderDeferred=false;Render();}if(catalogRefreshDeferred){catalogRefreshDeferred=false;RefreshCatalog();}}
    private void UpdateSummary(int count)
    {
        bool useCatalog=All||GlobalSearch;
        summary.Text=GlobalSearch?$"{count} · {Localization.Text("Entire library")}"
            :SmartCollection is {} collection?$"{count} · {collection.Name}"
            :useCatalog&&(loading||preparingCategories)?Localization.Text("Loading installed apps…")
            :useCatalog&&failed?Localization.Text("Installed apps could not be refreshed")
            :$"{count} · {Localization.Text(All&&selectedCategory!=null?selectedCategory:"Applications")}";
        empty.Text=count>0?"":useCatalog&&loading?Localization.Text("Loading installed apps…"):Filtering?Localization.Text("No applications match your search."):Localization.Text(All?"No installed applications were found.":"Your collection is empty. Drag apps from All to Mine, or add an application.");
        bool emptyPage=!ListMode&&!All&&!Filtering&&shown.Count>pageIndex&&shown[pageIndex].Count==0;
        if(emptyPage)empty.Text=Localization.Text("This page is empty. Add an application or drag one from another page.");
        empty.Visibility=emptyMark.Visibility=count==0||emptyPage?Visibility.Visible:Visibility.Collapsed;
        emptyAdd.Visibility=!Filtering&&!(useCatalog&&loading)?Visibility.Visible:Visibility.Collapsed;
    }
    private int Capacity=>!All&&app.Settings.MayDockLibraryPagesInitialized?app.Settings.MayDockLibraryPageCapacity:columns*rows;
    private bool Filtering=>!string.IsNullOrWhiteSpace(search.Text);
    private bool GlobalSearch=>Filtering&&app.Settings.MayDockLibrarySearchAllApps;
    private void Render(bool animate=false,bool allowDuringDrag=false,bool reuseTiles=false,bool reusePages=false)
    {
        if(closed)return;if(dragging&&!allowDuringDrag){renderDeferred=true;return;}ResetLibraryPageMotion();if(All||GlobalSearch)renderedCatalogRevision=coordinator.LibraryCatalogRevision;
        bool ready=coordinator.Fixture||MayDockCategorization.IsReady;
        int capacity=Capacity;
        // Page navigation changes neither membership nor category controls.
        // A settings/catalog change or pending drag refresh requires a fresh snapshot.
        bool reuseSnapshot=reusePages&&!pageSnapshotDirty&&!renderDeferred&&!catalogRefreshDeferred&&
            pageSnapshotCapacity==capacity&&pageSnapshotCategoryReady==ready&&SmartCollection is not {UsedOnly:true};
        var allApps=!reuseSnapshot&&All&&!GlobalSearch
            ?SmartCollection is {} collection?MayDockLibraryAdvanced.Collection(app.Settings,collection,search.Text,ready):MayDockLibraryPolicy.AllApps(app.Settings,search.Text,categoriesReady:ready)
            :null;
        // Geometry sliders do not change Mine's membership. Keep its current
        // page snapshot and avoid normalizing the full collection on each tick.
        var anchor=All&&reuseTiles&&shown.Count>pageIndex?shown[pageIndex].FirstOrDefault():null;
        if(!reuseSnapshot&&(!reuseTiles||All||shown.Count==0))
        {
            shown=MayDockLibraryPolicy.Pages(app.Settings,capacity,search.Text,All,selectedCategory,ready,allApps);
            pageSnapshotCapacity=capacity;
            pageSnapshotCategoryReady=ready;
        }
        if(anchor!=null){int target=shown.ToList().FindIndex(p=>p.Any(a=>MayDockLibraryPolicy.Id(a).Equals(MayDockLibraryPolicy.Id(anchor),StringComparison.OrdinalIgnoreCase)));if(target>=0)pageIndex=target;}
        allMode.Background=All&&!Accessibility.HighContrast?GlassTransparency.Apply(UI.Brush("#8054778F"),minimumAlpha:.3):Fill;mineMode.Background=!All&&!Accessibility.HighContrast?GlassTransparency.Apply(UI.Brush("#8054778F"),minimumAlpha:.3):Fill;
        allMode.BorderBrush=All?(Accessibility.HighContrast?SystemColors.HighlightBrush:GlassTransparency.Apply(UI.Brush("#9CC4E9FF"),minimumAlpha:.3)):Line;
        mineMode.BorderBrush=!All?(Accessibility.HighContrast?SystemColors.HighlightBrush:GlassTransparency.Apply(UI.Brush("#9CC4E9FF"),minimumAlpha:.3)):Line;
        pageIndex=Math.Clamp(pageIndex,0,shown.Count-1);
        var pageSettings=!All&&!Filtering?MayDockLibraryPolicy.PageSettings(app.Settings,shown[pageIndex],false,pageIndex):null;
        var geometry=MayDockLibraryPolicy.ResolvePageLayout(app.Settings,baseLayout,pageSettings,boardWidth,boardHeight,shown[pageIndex],All,Filtering);
        columns=geometry.Columns;rows=geometry.Rows;
        icon=geometry.Icon;cellX=geometry.CellX;cellY=geometry.CellY;tileWidth=geometry.TileWidth;tileHeight=geometry.TileHeight;tiles.Width=geometry.Width;tiles.Height=geometry.Height;
        int count=shown.Sum(p=>p.Count);
        string searchScope=app.Settings.MayDockLibrarySearchAllApps?"Search the entire library"
            :!All?"Search in Mine":SmartCollection!=null?"Search this collection":selectedCategory!=null?"Search this category":"Search installed applications";
        placeholder.Text=Localization.Text(searchScope);
        search.ToolTip=placeholder.Text;
        System.Windows.Automation.AutomationProperties.SetHelpText(search,placeholder.Text);
        UpdateSummary(count);
        bool retained=reuseTiles&&visibleButtons.Count==shown[pageIndex].Count&&visibleButtons.Select(b=>b.Tag as string).SequenceEqual(shown[pageIndex].Select(MayDockLibraryPolicy.Id),StringComparer.OrdinalIgnoreCase);
        if(!retained){tiles.Children.Clear();visibleButtons.Clear();}
        sort.Visibility=All?Visibility.Visible:Visibility.Collapsed;
        sort.Background=(app.Settings.MayDockLibrarySortMode!="Original"||app.Settings.MayDockLibrarySortByCategory)&&!Accessibility.HighContrast?GlassTransparency.Apply(UI.Brush("#8054778F"),minimumAlpha:.3):Fill;
        if(!retained&&!reuseSnapshot){RenderCategories(allApps);pageSnapshotDirty=false;}
        int index=0;
        bool snap=MayDockLibraryPolicy.Snap(app.Settings,shown[pageIndex],pageIndex);
        var grid=!All&&!Filtering&&snap?MayDockLibraryPolicy.GridLocations(app.Settings,shown[pageIndex],columns,rows):null;
        var placements=shown[pageIndex].Select((item,position)=>MayDockLibraryPolicy.PlaceTile(app.Settings,geometry,item,position,All,Filtering,snap,grid)).ToArray();
        // Every tile reserves the same artwork slot, so labels share one
        // baseline across a row even when one icon is larger or smaller.
        double slot=placements.Length==0?geometry.Icon:placements.Max(p=>p.Icon);
        foreach(var item in shown[pageIndex])
        {
            var placement=placements[index];
            // A page has one regular lattice. Artwork sizes vary inside a fixed tile.
            var button=retained?visibleButtons[index]:Tile(item,placement.Icon,placement.Bounds.Width,slot);
            button.Width=placement.Bounds.Width;button.Height=placement.Bounds.Height;
            if(retained)ResizeTile(button,placement.Icon,placement.Bounds.Width,slot);
            Canvas.SetLeft(button,placement.Bounds.X);Canvas.SetTop(button,placement.Bounds.Y);
            if(!retained){tiles.Children.Add(button);visibleButtons.Add(button);}index++;
        }
        ApplyPageAppearance();RefreshEditor();if(!retained)RenderPages();RenderLibraryExtras();RefreshOpenWidgetPicker();
        RenderListView(count);
        if(!retained)PrefetchNeighbourArtwork();
        if(animate&&Motion.Enabled&&!dragging){tiles.Opacity=0;Motion.Fade(tiles,1,125);}
        else{tiles.BeginAnimation(OpacityProperty,null);tiles.Opacity=1;}
    }
    private void RenderCategories(IReadOnlyList<Shortcut>? allApps=null)
    {
        categories.Visibility=All?Visibility.Visible:Visibility.Collapsed;
        categories.Children.Clear();
        categoryScroll.Visibility=!All?Visibility.Collapsed:GlobalSearch?Visibility.Hidden:Visibility.Visible;
        if(!All||GlobalSearch)return;
        bool ready=coordinator.Fixture||MayDockCategorization.IsReady;
        var apps=allApps??MayDockLibraryPolicy.AllApps(app.Settings,search.Text,categoriesReady:ready);
        var counts=ready?apps.GroupBy(a=>MayDockCategorization.Category(a,app.Settings)).ToDictionary(g=>g.Key,g=>g.Count()):new Dictionary<string,int>();
        foreach(string key in new[]{"All"}.Concat(MayDockCategorization.Categories))
        {
            string? category=key=="All"?null:key;int count=category==null?apps.Count:counts.GetValueOrDefault(key);
            bool active=smartCollectionId==null&&selectedCategory==category;
            var button=ButtonFrame(key,false);button.Height=46;button.Margin=new(0,4,0,4);button.Padding=new(12,0,12,0);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            var tint=Accessibility.HighContrast?null:MayDockLibraryCategoryLook.Tint(app.Settings,category);
            button.Background=active&&!Accessibility.HighContrast?(tint is {} activeTint?GlassTransparency.Apply(new SolidColorBrush(MayDockLibraryCategoryLook.WithAlpha(activeTint,.34)),minimumAlpha:.3):GlassTransparency.Apply(UI.Brush("#8054778F"),minimumAlpha:.3)):Fill;
            button.BorderBrush=active?(Accessibility.HighContrast?SystemColors.HighlightBrush:tint is {} borderTint?GlassTransparency.Apply(new SolidColorBrush(MayDockLibraryCategoryLook.WithAlpha(borderTint,.75)),minimumAlpha:.3):GlassTransparency.Apply(UI.Brush("#9CC4E9FF"),minimumAlpha:.3)):Line;
            button.IsEnabled=category==null||ready;
            var content=new Grid{Width=categories.Width-26};content.ColumnDefinitions.Add(new(){Width=GridLength.Auto});content.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});content.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            var mark=CategoryMark(category,26);mark.Margin=new(0,0,9,0);content.Children.Add(mark);
            var label=new TextBlock{Text=Localization.Text(key),Foreground=Ink,FontSize=13,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};Grid.SetColumn(label,1);content.Children.Add(label);
            var total=new TextBlock{Text=ready?count.ToString(System.Globalization.CultureInfo.CurrentCulture):"",Foreground=Muted,FontSize=11,VerticalAlignment=VerticalAlignment.Center,Margin=new(8,0,0,0)};Grid.SetColumn(total,2);content.Children.Add(total);button.Content=content;
            button.ToolTip=Localization.Text(key)+(ready?" · "+count.ToString(System.Globalization.CultureInfo.CurrentCulture):"");
            button.Click+=(_,_)=>{if(selectedCategory==category&&smartCollectionId==null)return;smartCollectionId=null;selectedCategory=category;ResetBrowsePage();Render();};
            if(MayDockLibraryCategoryLook.Customizable(category))
            {
                string id=category!;
                System.Windows.Automation.AutomationProperties.SetHelpText(button,Localization.Text("Right-click to choose a colour and icon for this category."));
                button.PreviewMouseRightButtonUp+=(_,e)=>{e.Handled=true;ShowCategoryLook(button,id);};
                button.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Apps||e.Key==Key.F10&&Keyboard.Modifiers==ModifierKeys.Shift){e.Handled=true;ShowCategoryLook(button,id);}};
            }
            categories.Children.Add(button);
        }
        RenderSmartCollectionCategories();
    }
    private void RenderPages()
    {
        pages.Children.Clear();
        var prev=PageControl("‹","Previous application page",pageIndex-1);prev.IsEnabled=pageIndex>0;pages.Children.Add(prev);
        int visiblePages=Width<1280?3:7;
        int start=Math.Max(0,Math.Min(pageIndex-visiblePages/2,shown.Count-visiblePages)),end=Math.Min(shown.Count,start+visiblePages);
        for(int i=start;i<end;i++)
        {
            int p=i;var label=!All&&!Filtering?MayDockLibraryPolicy.PageSettings(app.Settings,shown[p],false,p)?.Name:"";
            if(string.IsNullOrWhiteSpace(label))label=(p+1).ToString(System.Globalization.CultureInfo.CurrentCulture);
            if(!All&&!Filtering&&MayDockLibraryPolicy.PageSettings(app.Settings,shown[p],false,p) is {} identity&&identity.PageIcon.Length>0)label=identity.PageIcon+" "+label;
            var b=PageControl(label,Localization.Text("Application page")+" "+label,p,true);
            if(label.Length>2){b.Width=double.NaN;b.MinWidth=34;b.MaxWidth=112;b.Padding=new(9,0,9,0);if(b.Content is TextBlock text){text.FontSize=12;text.TextTrimming=TextTrimming.CharacterEllipsis;}}
            b.Background=p==pageIndex&&!Accessibility.HighContrast?GlassTransparency.Apply(UI.Brush("#A04A6577"),minimumAlpha:.3):Fill;b.BorderBrush=p==pageIndex?(Accessibility.HighContrast?SystemColors.HighlightBrush:GlassTransparency.Apply(UI.Brush("#9CC4E9FF"),minimumAlpha:.3)):Line;
            pages.Children.Add(b);
        }
        var next=PageControl("›","Next application page",pageIndex+1);next.IsEnabled=pageIndex+1<shown.Count;pages.Children.Add(next);
        if(!Filtering&&!All)
        {
            var create=PageControl("＋","New application page",shown.Count);
            create.Click+=(_,_)=>CreatePage();create.ToolTip=Localization.Text("New application page");
            pages.Children.Add(create);
        }
    }
    private Button PageControl(string content,string caption,int target,bool alreadyLocalized=false)
    {
        var button=Tool(caption,content,()=>{if(target<shown.Count)TurnTo(target);},34,alreadyLocalized);
        button.Margin=new(3,0,3,0);button.Height=34;button.AllowDrop=!Filtering&&!All;
        button.DragEnter+=(_,e)=>{if(target>=0&&target<shown.Count&&target!=pageIndex&&(LibraryId(e)!=null||e.Data.GetDataPresent(DataFormats.FileDrop))){hoverPage=target;pageHover.Stop();pageHover.Start();}};
        button.DragLeave+=(_,_)=>{hoverPage=-1;pageHover.Stop();};
        button.DragOver+=(_,e)=>{if(PageId(e)!=null){e.Effects=target>=0&&target<shown.Count?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;}else AcceptMove(e);};
        button.Drop+=(_,e)=>{if(PageId(e) is {} source){RememberLayout();if(MayDockLibraryPolicy.MovePage(app.Settings,Capacity,source,target)){pageIndex=target;coordinator.SaveLibrary();Render();}e.Effects=DragDropEffects.Move;e.Handled=true;}else MoveDrop(e,target,null,false);};
        if(alreadyLocalized&&target>=0&&target<shown.Count&&Editing)EnablePageDrag(button,target);
        return button;
    }
    private int? PageId(DragEventArgs e)=>!All&&!Filtering&&e.Data.GetDataPresent(PageDragFormat)&&e.Data.GetData(PageDragFormat) is int p&&p>=0&&p<shown.Count?p:null;
    private void EnablePageDrag(Button button,int source)
    {
        Point start=new();bool armed=false;
        button.PreviewMouseLeftButtonDown+=(_,e)=>{start=e.GetPosition(button);armed=true;};
        button.PreviewMouseLeftButtonUp+=(_,_)=>armed=false;
        button.PreviewMouseMove+=(_,e)=>
        {
            if(!armed||dragging||e.LeftButton!=MouseButtonState.Pressed)return;
            var point=e.GetPosition(button);
            if(Math.Abs(point.X-start.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(point.Y-start.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            armed=false;dragging=true;e.Handled=true;coordinator.SetLibraryDragging(true);
            try{DockDragGhost.Run(button,new DataObject(PageDragFormat,source),DragDropEffects.Move);}
            finally{dragging=false;coordinator.SetLibraryDragging(false);FinishCatalogRefresh();}
        };
        button.ContextMenu=new ContextMenu();
        button.ContextMenuOpening+=(_,e)=>
        {
            e.Handled=true;
            var choice=new ContextMenu{Background=Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(UI.Brush("#1D2732"),minimumAlpha:.3),Foreground=Ink,BorderBrush=Line};
            void Reorder(int target){RememberLayout();if(MayDockLibraryPolicy.MovePage(app.Settings,Capacity,source,target)){pageIndex=target;coordinator.SaveLibrary();Render();}}
            AddMenu(choice,"Move page left",()=>Reorder(source-1)).IsEnabled=source>0;
            AddMenu(choice,"Move page right",()=>Reorder(source+1)).IsEnabled=source+1<shown.Count;
            AddMenu(choice,"Rename application page",()=>RenamePage(source));
            AddMenu(choice,"Customize this page",()=>ShowLayout(source));
            PresentMenu(button,choice);
        };
        button.ToolTip=Localization.Text("Drag to reorder pages, or right-click for page actions");
    }
    private void TurnTo(int target,bool animate=true)
    {
        if(target<0||target>=shown.Count||target==pageIndex)return;
        int direction=Math.Sign(target-pageIndex);
        TransitionLibraryPage(direction,animate,()=>{FlushLibraryNote();SavePageName();selectedId=null;pageIndex=target;Render(allowDuringDrag:true,reusePages:true);});
    }
    private void ResizeTile(Button button,double size,double width,double slot)
    {
        if(button.Content is not StackPanel stack||stack.Children.Count==0||stack.Children[0] is not Border icon)return;
        icon.Width=size;icon.Height=size;icon.Margin=ArtworkSlotMargin(size,slot);
        if(!DockIconVisual.ResizeShared(icon,size))
        {
            icon.CornerRadius=new(size*.24);
            if(icon.Child is Image image){image.Width=size;image.Height=size;}
            else if(icon.Child is FrameworkElement placeholder){placeholder.Width=size*.72;placeholder.Height=size*.72;}
        }
        if(stack.Children.Count>1&&stack.Children[1] is TextBlock label)label.Width=Math.Max(1,width-10);
        ApplyLibraryArtwork(icon);
    }
    internal static Thickness ArtworkSlotMargin(double size,double slot)
    {
        double spare=Math.Max(0,slot-size);double top=Math.Floor(spare/2);
        return new(0,top,0,8+spare-top);
    }
    private static StackPanel CreateLibraryTileContent(string caption,double artworkSize,double width,double labelSize,out Border artwork,out TextBlock title,double slot=0)
    {
        var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
        artwork=DockIconVisual.Create(artworkSize,true,"nav-launch",Muted);artwork.Margin=ArtworkSlotMargin(artworkSize,slot);stack.Children.Add(artwork);
        title=new TextBlock{Text=caption,Foreground=Ink,FontSize=labelSize,TextAlignment=TextAlignment.Center,
            TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,Width=width-10,Margin=new(0,0,0,2)};
        return stack;
    }

    internal static FrameworkElement CreateLibrarySampleTile(string caption,string id,MayDockLibraryPolicy.TilePlacement placement,Settings settings,
        MayDockLibraryPageSettings? page,out Border artwork,double slot=0)
    {
        var button=ButtonFrame(caption,true);button.Width=placement.Bounds.Width;button.Height=placement.Bounds.Height;button.Focusable=false;
        var stack=CreateLibraryTileContent(caption,placement.Icon,placement.Bounds.Width,page?.LabelSize??settings.MayDockLibraryLabelSize,out artwork,out var title,slot);
        ApplySettingsTileArtwork(artwork,id,settings,page);
        string mode=page?.LabelMode is {} labelMode&&labelMode!="Inherit"?labelMode:settings.MayDockLibraryLabelMode;
        if((page?.ShowNames??settings.MayDockLibraryShowNames)&&mode!="Hover")stack.Children.Add(title);
        button.Content=stack;
        return button;
    }

    internal static void ApplySettingsTileArtwork(Border artwork,string id,Settings settings,MayDockLibraryPageSettings? page)
    {
        var appearance=DockAppearancePolicy.Get(settings,id) with{SizePercent=100,Alignment="Center"};
        string shape=page?.IconShape is {} custom&&custom!="Inherit"?custom:settings.MayDockLibraryIconShape;
        ShapeLibraryArtwork(artwork,shape,page?.Shadow??settings.MayDockLibraryShadow,appearance.Accent.Length>0||appearance.Background.Length>0);
        // Original may clear the automatic wash, but an explicit accent or
        // background must remain visible after both loading and resizing.
        if(appearance.Accent.Length>0||appearance.Background.Length>0)DockAppearancePolicy.ApplyArtwork(artwork,appearance);
    }

    private async Task<(BitmapSource? Source,bool Custom)> LoadLibraryArtwork(Shortcut item,string? custom,string key,int pixels)
    {
        if(custom!=null)
        {
            var replacement=await artwork.GetAsync(key,()=>DockFiles.Icon(custom,pixels));
            if(replacement!=null)return(replacement,true);
            key+="|fallback";
        }
        return(await artwork.GetAsync(key,()=>MayDockLibraryIcons.GetAsync(item,pixels)),false);
    }

    internal (int Page,Size Board,Size Viewport,string[] Apps,Rect[] Positions,Rect[] Widgets) DiagnosticPreviewContent()
    {
        if(!coordinator.Fixture)return (-1,default,default,[],[],[]);
        return (pageIndex,new(tiles.Width,tiles.Height),new(boardWidth,boardHeight),
            visibleButtons.Select(button=>(string)button.Tag).ToArray(),
            visibleButtons.Select(button=>new Rect(Canvas.GetLeft(button),Canvas.GetTop(button),button.Width,button.Height)).ToArray(),
            pageWidgets.Select(widget=>new Rect(Canvas.GetLeft(widget.Shell),Canvas.GetTop(widget.Shell),widget.Shell.Width,widget.Shell.Height)).ToArray());
    }

    private Button Tile(Shortcut item,double artworkSize,double width,double slot)
    {
        var id=MayDockLibraryPolicy.Id(item);
        var name=DockPersonalization.Name(app.Settings,id,item.Name);
        var button=ButtonFrame(name,true);button.Tag=id;button.Margin=new(0);button.AllowDrop=!Filtering&&!All;button.ToolTip=name;
        bool locked=!All&&!Filtering&&MayDockLibraryCustomization.IsLocked(app.Settings,id);
        if(Editing){button.ToolTip=name+" · "+Localization.Text(locked?"Icon is locked":"Drag to move; select to resize");if(BatchSelected(id)){button.BorderBrush=Ink;button.Background=Fill;}}
        var stack=CreateLibraryTileContent(name,artworkSize,width,ArtworkPage?.LabelSize??app.Settings.MayDockLibraryLabelSize,out var tile,out var title,slot);
        tile.Tag=id;ApplyLibraryArtwork(tile);
        var manualAppearance=DockAppearancePolicy.Get(app.Settings,id) with{SizePercent=100,Alignment="Center"};
        if(Editing&&locked){title.Text+="  🔒";UI.Named(button,name+" · "+Localization.Text("Icon is locked"));}
        if((ArtworkPage?.ShowNames??app.Settings.MayDockLibraryShowNames)||Editing&&locked)stack.Children.Add(title);
        FrameworkElement face=stack;
        if(IsNewApp(id)){face=WithNewDot(stack,tile);button.ToolTip=name+" · "+Localization.Text("New app");}
        ApplySearchHighlight(title,name);AttachTileLift(button,face);
        if(!(Editing&&locked)&&(ArtworkPage?.LabelMode is {} labelMode&&labelMode!="Inherit"?labelMode:app.Settings.MayDockLibraryLabelMode)=="Hover")
        {
            void UpdateLabel()=>title.Opacity=button.IsMouseOver||button.IsKeyboardFocusWithin?1:0;
            title.Opacity=0;button.MouseEnter+=(_,_)=>UpdateLabel();button.MouseLeave+=(_,_)=>UpdateLabel();button.IsKeyboardFocusWithinChanged+=(_,_)=>UpdateLabel();
        }
        button.Content=face;
        bool loadingArtwork=false;
        button.Loaded+=async(_,_)=>{if(loadingArtwork||tile.Child is Image||DockIconVisual.IsShared(tile))return;loadingArtwork=true;try
        {
            // Use one high-resolution cached source even when the user
            // changes the display density. In particular this selects the
            // unplated 256px package artwork rather than a small Shell tile.
            const int pixels=LibraryArtworkPixels;
            string? custom=DockPersonalization.Icon(app.Settings,id);
            string key=await LibraryArtworkKey(item,custom);
            if(closed||!button.IsLoaded)return;
            var loaded=await LoadLibraryArtwork(item,custom,key,pixels);
            if(!closed&&button.IsLoaded&&loaded.Source is {} source)
            {
                bool shared=app.Settings.MayDockSharedAppIcons&&DockIconVisual.SharedAppEligible(item,loaded.Custom,manualAppearance);
                DockIconVisual.SetImage(tile,source,tile.Width,true,shared);ApplyLibraryArtwork(tile);
            }
        }catch(Exception ex){if(!closed)app.Store.Log(ex);}finally{loadingArtwork=false;}};
        bool suppress=false,armed=false,additivePress=false;Point start=new();
        button.Click+=(_,_)=>{if(!suppress){if(Editing)SelectItem(id,additivePress||Keyboard.Modifiers.HasFlag(ModifierKeys.Control));else Launch(item);}suppress=additivePress=false;};
        button.PreviewMouseLeftButtonDown+=(_,e)=>{start=e.GetPosition(button);additivePress=Editing&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control);armed=!additivePress;suppress=false;if(Editing&&!additivePress)SelectItem(id);};
        button.PreviewMouseLeftButtonUp+=(_,_)=>armed=false;
        button.PreviewMouseMove+=(_,e)=>
        {
            if(!armed||dragging||e.LeftButton!=MouseButtonState.Pressed||!All&&MayDockLibraryCustomization.IsLocked(app.Settings,id))return;
            var p=e.GetPosition(button);if(Math.Abs(p.X-start.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(p.Y-start.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            armed=false;suppress=true;dragging=true;e.Handled=true;coordinator.SetLibraryDragging(true);pinDrop.Visibility=Visibility.Visible;smartRibbon.Visibility=Visibility.Collapsed;RenderGridGuides();
            try{DockDragGhost.Run(button,new DataObject(PinDragFormat,id),DragDropEffects.Move|DragDropEffects.Copy,tile);}
            finally{dragging=false;alignmentGuides.Children.Clear();hoverPage=-1;pageHover.Stop();pinDrop.Background=Fill;pinDrop.Visibility=Visibility.Collapsed;coordinator.SetLibraryDragging(false);RenderLibraryExtras();FinishCatalogRefresh();}
        };
        button.DragOver+=(_,e)=>AcceptMove(e);button.Drop+=(_,e)=>MoveDrop(e,pageIndex,id);
        button.ContextMenuOpening+=(_,e)=>{e.Handled=true;ShowItemMenu(button,item);};
        // WPF raises ContextMenuOpening only when a menu is supplied.
        button.ContextMenu=new ContextMenu();
        return button;
    }
    private void Launch(Shortcut item)
    {
        // Ctrl + Shift starts it as administrator, as in the Start menu of Windows.
        bool administrator=(Keyboard.Modifiers&(ModifierKeys.Control|ModifierKeys.Shift))==(ModifierKeys.Control|ModifierKeys.Shift);
        Close();if(administrator)coordinator.OpenAsAdministrator(item);else coordinator.Open(item);
    }
    private string? LibraryId(DragEventArgs e)=>e.Data.GetDataPresent(PinDragFormat)&&e.Data.GetData(PinDragFormat) is string id&&MayDockLibraryPolicy.Find(app.Settings,id)!=null?id:null;
    private void AcceptMove(DragEventArgs e)
    {PreviewAlignment(e);e.Effects=!All&&!Filtering?(LibraryId(e) is {} id&&!MayDockLibraryCustomization.IsLocked(app.Settings,id)?DragDropEffects.Move:e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None):DragDropEffects.None;e.Handled=true;}
    private void MoveDrop(DragEventArgs e,int destination,string? before,bool position=true)
    {
        hoverPage=-1;pageHover.Stop();
        e.Effects=DragDropEffects.None;
        if(!All&&!Filtering&&LibraryId(e) is {} id&&!MayDockLibraryCustomization.IsLocked(app.Settings,id))
        {
            RememberLayout();
            bool samePage=destination>=0&&destination<shown.Count&&shown[destination].Any(a=>MayDockLibraryPolicy.Id(a).Equals(id,StringComparison.OrdinalIgnoreCase));
            if(!position||!samePage){if(!Move(id,destination,before,remember:false)) {e.Handled=true;return;}}
            if(position)
            {
                var point=e.GetPosition(tiles);
                var source=visibleButtons.FirstOrDefault(b=>b.Tag is string itemId&&itemId.Equals(id,StringComparison.OrdinalIgnoreCase));
                double width=source?.Width??tileWidth,height=source?.Height??tileHeight;
                var grip=DockDragGhost.ReadDropGrip(e.Data);
                double x=(point.X-width*grip.X-4)/Math.Max(1,tiles.Width-width-8),y=(point.Y-height*grip.Y-4)/Math.Max(1,tiles.Height-height-8);
                if(MayDockLibraryPolicy.Snap(app.Settings,shown[pageIndex],pageIndex))
                    MayDockLibraryExtras.PlaceOnGrid(app.Settings,id,x,y,columns,rows,Capacity,tiles.Width,tiles.Height,width,height);
                else
                {
                    var next=AlignLibraryDrag(id,new Rect(4+Math.Clamp(x,0,1)*Math.Max(0,tiles.Width-width-8),4+Math.Clamp(y,0,1)*Math.Max(0,tiles.Height-height-8),width,height),false);
                    x=(next.X-4)/Math.Max(1,tiles.Width-width-8);y=(next.Y-4)/Math.Max(1,tiles.Height-height-8);
                    if(!(CurrentPageSettings?.Decorations??[]).Any(d=>MayDockLibraryCustomization.DecorationBounds(d,tiles.Width,tiles.Height).IntersectsWith(next)))
                        MayDockLibraryPolicy.Place(app.Settings,id,x,y,columns,rows,Capacity);
                }
                coordinator.SaveLibrary();Render();
            }
            e.Effects=DragDropEffects.Move;
        }
        else if(!All&&!Filtering&&e.Data.GetData(DataFormats.FileDrop) is string[] paths){coordinator.AddPathsToLibrary(paths,destination);e.Effects=DragDropEffects.Copy;}
        e.Handled=true;
    }
    private bool Move(string id,int destination,string? before,bool remember=true)
    {
        if(MayDockLibraryCustomization.IsLocked(app.Settings,id))return false;
        if(remember)RememberLayout();
        if(!app.Settings.MayDockLibraryApps.Any(a=>MayDockLibraryPolicy.Id(a).Equals(id,StringComparison.OrdinalIgnoreCase)))
        {
            var source=MayDockLibraryPolicy.Find(app.Settings,id);if(source==null||!MayDockLibraryPolicy.Add(app.Settings,source))return false;
        }
        MayDockLibraryPolicy.Move(app.Settings,Capacity,id,destination,before);
        var next=MayDockLibraryPolicy.Pages(app.Settings,Capacity);
        int newPage=next.FindIndex(p=>p.Any(a=>MayDockLibraryPolicy.Id(a).Equals(id,StringComparison.OrdinalIgnoreCase)));
        if(newPage>=0)pageIndex=newPage;coordinator.SaveLibrary();Render();return newPage>=0&&(destination>=shown.Count||newPage==destination);
    }
    private void OnKey(object sender,KeyEventArgs e)
    {
        if(WidgetPickerKey(e))return;
        if(ClearSearchKey(e))return;
        if(ListKey(e))return;
        if(e.Key==Key.Escape){if(settingsOpen)ToggleSettings();else CloseWithLibraryMotion();e.Handled=true;return;}
        if(e.Key==Key.PageDown||e.Key==Key.PageUp||(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)&&e.Key is Key.Left or Key.Right))
        {TurnTo(pageIndex+(e.Key is Key.PageDown or Key.Right?1:-1));e.Handled=true;return;}
        if(Editing&&e.Key==Key.Z&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control)&&Keyboard.FocusedElement is not TextBox){UndoLibraryLayout();e.Handled=true;return;}
        if(e.Key==Key.F&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control)){search.Focus();search.SelectAll();e.Handled=true;return;}
        if(search.IsKeyboardFocusWithin&&visibleButtons.Count>0)
        {
            if(e.Key==Key.Down){visibleButtons[0].Focus();e.Handled=true;}
            else if(e.Key==Key.Enter){Launch(shown[pageIndex][0]);e.Handled=true;}
        }
    }
    private void ShowItemMenu(Button anchor,Shortcut item)
    {
        if(menu!=null)menu.IsOpen=false;var id=MayDockLibraryPolicy.Id(item);
        var choice=new ContextMenu{PlacementTarget=anchor,Background=Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(UI.Brush("#1D2732"),minimumAlpha:.3),Foreground=Ink,BorderBrush=Line};
        AddMenu(choice,"Open",()=>Launch(item));
        AddFileChoices(choice,item);
        AddLibraryRibbonPinChoice(choice,id);
        AddAppGroupChoices(choice,item);
        if((All||GlobalSearch)&&MayDockLibraryCatalog.GroupApps(app.Settings.MayDockLibraryCatalog).FirstOrDefault(g=>MayDockLibraryPolicy.Id(g.Main).Equals(id,StringComparison.OrdinalIgnoreCase)) is {} group&&group.Alternatives.Count>0)
        {
            var related=new MenuItem{Header=Localization.Text("Related shortcuts")};
            foreach(var alt in group.Alternatives)
            {
                var shortcut=new MenuItem{Header=DockPersonalization.Name(app.Settings,MayDockLibraryPolicy.Id(alt),alt.Name)};
                shortcut.Click+=(_,_)=>Launch(alt);related.Items.Add(shortcut);
            }
            choice.Items.Add(related);
        }
        bool pinned=app.Settings.MayDockPins.Any(x=>DockPinPolicy.Identity(x).Equals(id,StringComparison.OrdinalIgnoreCase));
        AddMenu(choice,pinned?"Already pinned to MayDock":"Pin to MayDock",()=>coordinator.PinLibraryApp(id)).IsEnabled=!pinned;
        if(!All&&!Filtering)
        {
            bool locked=MayDockLibraryCustomization.IsLocked(app.Settings,id);
            AddMenu(choice,locked?"Unlock icon":"Lock icon",()=>ToggleIconLock(id));
            var sizes=new MenuItem{Header=Localization.Text("Application icon size")};
            var inherited=new MenuItem{Header=Localization.Text("Use page icon size"),IsCheckable=true,IsChecked=!app.Settings.MayDockLibraryItemSizes.ContainsKey(id)};
            inherited.Click+=(_,_)=>{RememberLayout();app.Settings.MayDockLibraryItemSizes.Remove(id);coordinator.SaveLibrary();Render();};sizes.Items.Add(inherited);
            foreach(int size in new[]{52,64,80,96,104,120,140})
            {
                var option=new MenuItem{Header=size.ToString(System.Globalization.CultureInfo.CurrentCulture),IsCheckable=true,IsChecked=app.Settings.MayDockLibraryItemSizes.TryGetValue(id,out var current)&&current==size};
                option.Click+=(_,_)=>{RememberLayout();app.Settings.MayDockLibraryItemSizes[id]=size;coordinator.SaveLibrary();Render();};sizes.Items.Add(option);
            }
            choice.Items.Add(sizes);
            if(pageIndex>0)AddMenu(choice,"Move to previous application page",()=>Move(id,pageIndex-1,null)).IsEnabled=!locked;
            if(pageIndex+1<shown.Count)AddMenu(choice,"Move to next application page",()=>Move(id,pageIndex+1,null)).IsEnabled=!locked;
            AddMenu(choice,"Move application to a new page",()=>Move(id,shown.Count,null)).IsEnabled=!locked;
        }
        bool mine=app.Settings.MayDockLibraryApps.Any(a=>MayDockLibraryPolicy.Id(a).Equals(id,StringComparison.OrdinalIgnoreCase));
        if(!mine)AddMenu(choice,"Add to Mine",()=>AddApplication(item));
        choice.Items.Add(new Separator());
        var category=new MenuItem{Header=Localization.Text("Category")};
        var automatic=new MenuItem{Header=Localization.Text("Automatic"),IsCheckable=true,IsChecked=!app.Settings.MayDockCategoryOverrides.ContainsKey(id)};
        automatic.Click+=(_,_)=>{app.Settings.MayDockCategoryOverrides.Remove(id);coordinator.SaveLibrary();Render();};category.Items.Add(automatic);
        foreach(var categoryId in MayDockCategorization.Categories)
        {
            var selection=new MenuItem{Header=Localization.Text(categoryId),IsCheckable=true,IsChecked=app.Settings.MayDockCategoryOverrides.TryGetValue(id,out var current)&&current==categoryId};
            selection.Click+=(_,_)=>{app.Settings.MayDockCategoryOverrides[id]=categoryId;coordinator.SaveLibrary();Render();};category.Items.Add(selection);
        }
        choice.Items.Add(category);
        AddMenu(choice,"Rename",()=>{dialogOpen=true;try{DockPersonalization.Rename(this,app,id,item.Name);}finally{dialogOpen=false;if(!closed){Raise();Render();}}});
        AddMenu(choice,"Choose custom icon",()=>{dialogOpen=true;try{DockPersonalization.ChooseIcon(this,app,id);}finally{dialogOpen=false;if(!closed){Raise();Render();}}});
        AddMenu(choice,"Customize icon",()=>WithLibraryDialog(()=>{DockSelectedCustomizationUi.EditAppearance(this,app,app.Settings,id,item.Name,DockPinPolicy.IsFolder(item));ribbonRenderKey="";Render(reuseTiles:false);}));
        AddMenu(choice,"Find icon online",()=>DockPersonalization.SearchIcon(item.Name));
        if(DockPersonalization.Icon(app.Settings,id)!=null)AddMenu(choice,"Reset custom icon",()=>{DockPersonalization.ResetIcon(app,id);Render();});
        if(DockPersonalization.Name(app.Settings,id,item.Name)!=item.Name)AddMenu(choice,"Reset app name",()=>{DockPersonalization.ResetName(app,id);Render();});
        AddAppInfoChoices(choice,item);
        if(mine)AddMenu(choice,"Remove from Mine",()=>{RememberLayout();if(MayDockLibraryPolicy.Remove(app.Settings,id)){coordinator.SaveLibrary();Render();}});
        PresentMenu(anchor,choice);
    }
    private void ShowAdd()
    {
        var choice=new ContextMenu{PlacementTarget=add,Background=Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(UI.Brush("#1D2732"),minimumAlpha:.3),Foreground=Ink,BorderBrush=Line};
        AddMenu(choice,"Add installed app",()=>PickApplication());
        AddMenu(choice,"New application folder",()=>EditLibraryGroup(MayDockAppGroupKind.Folder));
        AddMenu(choice,"New launch set",()=>EditLibraryGroup(MayDockAppGroupKind.LaunchSet));
        if(!All&&app.Settings.MayDockLibraryLegacyApps.Any(a=>!app.Settings.MayDockLibraryApps.Any(b=>MayDockLibraryPolicy.Id(a).Equals(MayDockLibraryPolicy.Id(b),StringComparison.OrdinalIgnoreCase))))
            AddMenu(choice,"Import previous library layout",()=>{if(MayDockLibraryPolicy.ImportLegacy(app.Settings)){coordinator.SaveLibrary();Render();}});
        AddMenu(choice,"Add application file",()=>PickFile());PresentMenu(add,choice);
    }
    private void PresentMenu(Button anchor,ContextMenu choice)
    {
        menu=choice;choice.Placement=PlacementMode.Bottom;choice.PlacementTarget=anchor;
        choice.Closed+=(_,_)=>{if(ReferenceEquals(menu,choice))menu=null;CloseIfExternalFocus();};choice.IsOpen=true;
    }
    private void CloseIfExternalFocus()=>Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>
    {
        if(!coordinator.Fixture&&!closed&&!IsActive&&!dragging&&!dialogOpen&&child==null&&menu?.IsOpen!=true&&Native.IsExternalWindow(Native.GetForegroundWindow()))Close();
    }));
    private static MenuItem AddMenu(ContextMenu menu,string text,Action action)
    {var item=new MenuItem{Header=Localization.Text(text),Foreground=Ink};item.Click+=(_,_)=>action();menu.Items.Add(item);return item;}
    private void PickApplication()
    {
        if(coordinator.Fixture||closed||child!=null)return;
        child=new AppPicker(this,AddApplication);child.Closed+=(_,_)=>{child=null;if(!closed)Raise();};child.Show();
    }
    private void PickFile()
    {
        if(coordinator.Fixture||closed)return;dialogOpen=true;
        try
        {
            var picker=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Add application file"),Filter=Localization.Text("Applications and shortcuts")+"|*.exe;*.lnk;*.url|"+Localization.Text("All files")+"|*.*",Multiselect=true};
            if(picker.ShowDialog(this)==true)coordinator.AddPathsToLibrary(picker.FileNames);
        }
        finally{dialogOpen=false;if(!closed)Raise();}
    }
    private void AddApplication(Shortcut item)
    {
        if(closed)return;
        var destination=InsertionPage;
        RememberLayout();MayDockLibraryPolicy.Add(app.Settings,item,destination);
        app.Settings.MayDockLibraryMode="Mine";
        Configure(Monitor,render:false);
        search.Text="";var next=MayDockLibraryPolicy.Pages(app.Settings,Capacity);pageIndex=destination??Math.Max(0,next.Count-1);coordinator.SaveLibrary();Render();
    }
    internal void RefreshCollection(int? destinationPage=null)
    {
        if(closed)return;layoutHistory.Clear();EndLayoutGesture();var destination=destinationPage??InsertionPage;Configure(Monitor,render:false);search.Text="";pageIndex=destination??Math.Max(0,MayDockLibraryPolicy.Pages(app.Settings,Capacity).Count-1);Render();
    }
    private void ShowThemes()
    {
        var choice=ExtrasMenu();
        foreach(var theme in MayDockLibraryThemes.All)
        {
            var item=AddMenu(choice,theme.Caption,()=>{MayDockLibraryThemes.Apply(app.Settings,theme.Id);coordinator.SaveLibrary();InvalidatePageSnapshot();Render();});
            item.IsCheckable=true;item.IsChecked=app.Settings.MayDockLibraryTheme==theme.Id;
        }
        PresentMenu(themeButton,choice);
    }
    private void ShowSort()=>ShowSort(sort);
    private void ShowSort(Button anchor)
    {
        var choice=new ContextMenu{Background=Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(UI.Brush("#1D2732"),minimumAlpha:.3),Foreground=Ink,BorderBrush=Line};
        string current=app.Settings.MayDockLibrarySortMode=="Original"&&app.Settings.MayDockLibrarySortByCategory?"Category":app.Settings.MayDockLibrarySortMode;
        foreach(var (mode,caption) in new[]{("Original","Original order"),("NameAscending","Name A–Z"),("NameDescending","Name Z–A"),("Category","Category"),("Recent","Recently added"),("MostUsed","Most used")})
        {
            var item=AddMenu(choice,caption,()=>{app.Settings.MayDockLibrarySortMode=mode;app.Settings.MayDockLibrarySortByCategory=mode=="Category";ResetBrowsePage();coordinator.SaveLibrary();Render();});
            item.IsCheckable=true;item.IsChecked=current==mode;
        }
        PresentMenu(anchor,choice);
    }
    private void RenamePage(int index)
    {
        if(All||Filtering||index<0||index>=shown.Count||coordinator.Fixture)return;
        var page=MayDockLibraryPolicy.PageSettings(app.Settings,shown[index],true,index);if(page==null)return;
        var input=new TextBox{Text=page.Name,MaxLength=80,FontSize=15,MinHeight=34};UI.LocalizedName(input,"Application page name");
        var content=new StackPanel{Margin=new(17)};content.Children.Add(UI.Caption("Rename application page",16));content.Children.Add(input);
        var dialog=new StableWindow{Title=Localization.Text("Rename application page"),WindowStyle=WindowStyle.ToolWindow,ResizeMode=ResizeMode.NoResize,Width=345,SizeToContent=SizeToContent.Height,ShowInTaskbar=false,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=MayFinderAppearance.Surface,Content=content};
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,10,0,0)};
        var cancel=new Button{Content=Localization.Text("Cancel"),IsCancel=true,MinWidth=86,Margin=new(0,0,7,0)};var save=new Button{Content=Localization.Text("Save"),IsDefault=true,MinWidth=90};
        cancel.Click+=(_,_)=>dialog.DialogResult=false;save.Click+=(_,_)=>dialog.DialogResult=true;actions.Children.Add(cancel);actions.Children.Add(save);content.Children.Add(actions);
        dialog.Loaded+=(_,_)=>{input.Focus();input.SelectAll();};dialogOpen=true;
        try{if(dialog.ShowDialog()==true){RememberLayout();page.Name=input.Text.Trim();coordinator.SaveLibrary();}}
        finally{dialogOpen=false;if(!closed){Raise();Render();}}
    }
    private void ShowLayout(int? requestedPage=null)
    {
        if(requestedPage is {} target&&target>=0&&target<shown.Count&&target!=pageIndex)TurnTo(target,false);
        if(!All&&!Editing)ToggleEditing();else{settingsOpen=true;RefreshEditor();RenderListView(shown.Sum(p=>p.Count));done.Focus();}
    }
    private void ApplyLayoutChange(Action<int> change,int value)
    {
        change(value);Configure(Monitor,render:false);Render(reuseTiles:true);
    }
    private Button ModeButton(string caption,string label,Action action)
    {
        var button=Tool(caption,Localization.Text(label),action,96);button.Height=36;
        if(button.Content is TextBlock text){text.FontSize=14;text.FontWeight=FontWeights.SemiBold;}
        return button;
    }
    private void SetMode(bool all)
    {
        if(All==all&&smartCollectionId==null)return;
        TransitionLibraryPage(all?1:-1,true,()=>{FlushLibraryNote();SavePageName();smartCollectionId=null;layoutHistory.Clear();EndLayoutGesture();editing=false;settingsOpen=false;selectedId=null;app.Settings.MayDockLibraryMode=all?"All":"Mine";ResetBrowsePage();Configure(Monitor,render:false);if(all)PrepareCategories();coordinator.SaveLibrary();Render();});
    }
    private static Button Tool(string caption,string content,Action action,double size,bool alreadyLocalized=false)
    {
        var button=ButtonFrame(caption,alreadyLocalized);
        // Symbols are drawn as line icons; page numbers stay text.
        string? icon=content switch{"‹"=>"back","›"=>"chevron-right","＋"=>"plus","×"=>"x","↻"=>"reset",_=>null};
        button.Content=icon!=null?Icons.Create(icon,18,Ink):new TextBlock{Text=content,Foreground=Ink,FontSize=20,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        button.Width=size;button.Height=size;button.Margin=new(5,0,0,0);button.Background=Fill;button.BorderBrush=Line;button.BorderThickness=new(1);button.ToolTip=alreadyLocalized?caption:Localization.Text(caption);button.Click+=(_,_)=>action();return button;
    }
    private static Button ButtonFrame(string caption,bool localized)
    {
        var button=new Button{Background=Brushes.Transparent,BorderThickness=new(1),BorderBrush=Brushes.Transparent,Padding=new(0),Foreground=Ink,Cursor=Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,Focusable=true};
        if(localized)UI.Named(button,caption);else UI.LocalizedName(button,caption);
        var frame=new FrameworkElementFactory(typeof(Border));frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(13));
        foreach(var pair in new[]{(Border.BackgroundProperty,"Background"),(Border.BorderBrushProperty,"BorderBrush"),(Border.BorderThicknessProperty,"BorderThickness")})
            frame.SetBinding(pair.Item1,new System.Windows.Data.Binding(pair.Item2){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);frame.AppendChild(presenter);
        var template=new ControlTemplate(typeof(Button)){VisualTree=frame};
        foreach(var property in new[]{IsMouseOverProperty,IsKeyboardFocusedProperty})
        {
            var trigger=new Trigger{Property=property,Value=true};trigger.Setters.Add(new Setter(BackgroundProperty,Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(UI.Brush("#28DCEFFC"),minimumAlpha:.3)));
            trigger.Setters.Add(new Setter(BorderBrushProperty,Accessibility.HighContrast?SystemColors.HighlightBrush:GlassTransparency.Apply(UI.Brush("#8CBDD7E7"),minimumAlpha:.3)));template.Triggers.Add(trigger);
        }
        var disabled=new Trigger{Property=IsEnabledProperty,Value=false};disabled.Setters.Add(new Setter(OpacityProperty,.35));template.Triggers.Add(disabled);button.Template=template;return button;
    }
}







