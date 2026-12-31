using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace MayBi;

// The MayBi Start page of mockup v3-05: four tabs of cards under one large menu. A row under the pointer, or
// with the keyboard in it, outlines its part of that menu. Rare settings wait behind one quiet line.
public sealed partial class SettingsWindow
{
    private string startStageSection="";
    private (string Part,string Title)? startHighlight;
    private PanelSettingPreviewScene.StartStage? startStage;

    private void StartMenuSettings()
    {
        startHighlight=null;startStage=null;
        AddStartTab("MayBi Start","Menu¦tab",StartMenuCards());
        AddStartTab("Start sections","Sections¦tab",StartSectionCards());
        AddStartTab("Start position","Position¦tab",StartPositionCards());
        AddStartTab("Start search","Search¦tab",StartSearchCards());

        void AddStartTab(string section,string title,params UIElement[] cards)
        {
            var body=new StackPanel();
            foreach(var card in cards)body.Children.Add(card);
            page.Children.Add(SectionFrame(section,title,SectionHints.GetValueOrDefault(section),body,out _));
        }
    }

    // ---- Menu

    private UIElement[] StartMenuCards()
    {
        var s=Draft;
        return
        [
            PageCard("Menu¦tab",
                CardRow("MayBi Start¦row","A menu in the corner of the screen with search and apps.",GestureSwitch("Enable MayBi Start",s.StartMenuEnabled,v=>s.StartMenuEnabled=v)),
                CardRow("Win key opens MayBi","Ctrl + Win opens Windows Start.",GestureSwitch("Win key opens MayBi",s.StartMenuWinKey,v=>s.StartMenuWinKey=v)),
                CardRow("Phone panel beside","Phone Link at the side of the menu.",GestureSwitch("Show Phone Link beside Start",s.StartMenuPhonePanel,v=>s.StartMenuPhonePanel=v)),
                CardRow("Ask before turning off","A second click is needed.",GestureSwitch("Ask for a second click before shutting down",s.StartPowerConfirm,v=>s.StartPowerConfirm=v))),
            RareSettings("Rare Start menu settings","3 rare settings: opening the menu and phone buttons",
                PageCard(null,
                    CardRow("Try MayBi Start","Opens the menu with the settings you have applied.",StartPill("Try MayBi Start","Open",app.OpenStartMenu)),
                    CardRow("Phone Link button","In the phone panel.",GestureSwitch("Phone panel: open Phone Link button",s.StartPhoneOpenApp,v=>s.StartPhoneOpenApp=v)),
                    CardRow("Phone settings button","In the phone panel, opens Windows settings.",GestureSwitch("Phone panel: Windows phone settings button",s.StartPhoneWindowsSettings,v=>s.StartPhoneWindowsSettings=v))))
        ];
    }

    // ---- Sections

    private UIElement[] StartSectionCards()
    {
        var s=Draft;
        SortableRow Section(string id)
        {
            var (part,title,name,value,change)=id switch
            {
                "Greeting"=>("greeting","Greeting and date","Show greeting and date",s.StartShowGreeting,(Action<bool>)(v=>s.StartShowGreeting=v)),
                "Search"=>("search","Search¦start","Show search in the menu",s.StartShowSearch,v=>s.StartShowSearch=v),
                "Pinned"=>("pinned","Pinned apps¦row","Show pinned apps",s.StartShowPinned,v=>s.StartShowPinned=v),
                "Recent"=>("recent","Recent¦start","Show menu content section",s.StartContentEnabled,v=>s.StartContentEnabled=v),
                "Monitoring"=>("monitoring","Monitoring¦start","Show monitoring in the menu",s.StartShowMonitoring,v=>s.StartShowMonitoring=v),
                _=>("tools","Tool row¦start","Show tool row",s.StartShowTools,v=>s.StartShowTools=v)
            };
            var grip=RowGrip(title);
            return new(id,StartRow(part,CardRow(title,"",WithGrip(grip,GestureSwitch(name,value,change)))),grip);
        }
        var included=StartChoice("Show apps in menu content",["Programs and files","Programs","Files"],s.StartRecommendedApps==s.StartRecommendedFiles?s.StartRecommendedApps?0:-1:s.StartRecommendedApps?1:2,index=>
        {
            s.StartRecommendedApps=index is 0 or 1;s.StartRecommendedFiles=index is 0 or 2;
        });
        var rare=RareSettings("Rare Start section settings","4 rare settings: monitoring, pinned apps and empty sections",
            StartMonitoringCard(),
            PageCard(null,
                StartRow("pinned",CardRow("Manage pinned apps","Names, icons and order of the pinned apps.",StartPill("Manage pinned apps","Open",()=>Navigate("Launch")))),
                CardRow("Hide empty sections","A section without apps or files takes no space.",GestureSwitch("Hide empty sections",s.StartHideEmpty,v=>s.StartHideEmpty=v))));
        return
        [
            PageCard("In the menu",SortableRows("start-sections",StartSections.Parse(s.StartSectionOrder).Select(Section),ids=>s.StartSectionOrder=StartSections.Join(ids))),
            // Mockup mk48-names.
            PageCard("Shortcut captions¦card",CardRow("Long names","In one line the whole name shows under the pointer.",StartChoice("Long names",["One line¦names","Two lines¦names"],s.StartNameLines=="Two"?1:0,
                index=>s.StartNameLines=index==1?"Two":"One"))),
            PageCard("What Recent shows",
                StartRow("recent",CardRow("Content¦recent","Opened last or opened often.",
                    StartChoice("Menu content",["Recent¦start","Recommended¦start"],s.StartContentMode=="Recommended"?1:0,index=>s.StartContentMode=index==1?"Recommended":"Recent")),"Recent¦start"),
                StartRow("recent",CardRow("Included¦recent","",included),"Recent¦start"),
                StartRow("recent",CardRow("How many rows","",StartChoice("Recommended rows",["1","2","3"],Math.Clamp(s.StartRecommendedRows,1,3)-1,index=>s.StartRecommendedRows=index+1)),"Recent¦start")),
            rare
        ];
    }

    private UIElement StartMonitoringCard()
    {
        var s=Draft;
        Border Meter(string name,string identity,bool value,Action<bool> change)=>StartRow("monitoring",CardRow(name,"",GestureSwitch(identity,value,change)),"Monitoring¦start");
        return TaggedCard("Start monitoring",PageCard("Monitoring in the menu",
            Meter("Processor¦start","Show CPU widget",s.MayFinderCpuEnabled,v=>s.MayFinderCpuEnabled=v),
            Meter("Memory¦start","Show RAM widget",s.MayFinderRamEnabled,v=>s.MayFinderRamEnabled=v),
            Meter("Graphics card¦start","Show GPU widget",s.MayFinderGpuEnabled,v=>s.MayFinderGpuEnabled=v),
            Meter("Network¦start","Show network widget",s.MayFinderNetworkEnabled,v=>s.MayFinderNetworkEnabled=v),
            Meter("Disk activity¦start","Show disk activity widget",s.MayFinderDiskActivityEnabled,v=>s.MayFinderDiskActivityEnabled=v),
            CardRow("Disk details¦start","Active time, reading and writing speed.",StartPill("Open disk activity","Open",()=>app.MayFinder?.ShowPanel("widget-disk-activity")))));
    }

    // ---- Position

    private UIElement[] StartPositionCards()
    {
        var s=Draft;
        var screens=Forms.Screen.AllScreens;
        var monitor=new ComboBox{ItemTemplate=Localization.OptionTemplate,Tag=Array.FindIndex(screens,screen=>screen.Primary)+1,Width=230};
        monitor.Items.Add("Main, automatic¦screen");
        for(int index=0;index<screens.Length;index++)
            monitor.Items.Add(Localization.Format("Screen {0} · {1} × {2}",index+1,screens[index].Bounds.Width,screens[index].Bounds.Height));
        monitor.SelectedIndex=Array.FindIndex(screens,item=>item.DeviceName==s.StartMenuMonitor)+1;
        UI.LocalizedName(monitor,"MayBi Start display");
        AppearanceOptions.Decorate(monitor,"desktop-display",s);
        monitor.SelectionChanged+=(_,_)=>
        {
            if(monitor.SelectedIndex<0)return;
            s.StartMenuMonitor=monitor.SelectedIndex==0?"":screens[monitor.SelectedIndex-1].DeviceName;Save();
        };
        // Mockup mk61-start: two pictures for the place; the corner waits while Start comes from the dock.
        var places=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};UI.LocalizedName(places,"Where Start opens");
        var corner=CardBlock("Screen corner¦start","If “In the corner” is chosen.¦start",StartCornerTiles());
        var beside=SearchBesideRow(s,"The magnifier stands in the dock or on the strip.");
        var placeTiles=new List<(Button Tile,string Place)>();
        void PaintPlace()
        {
            foreach(var (tile,place) in placeTiles){MarkTile(tile,place==s.StartPlace);AutomationProperties.SetItemStatus(tile,place==s.StartPlace?Localization.Text("Selected"):"");}
            corner.IsEnabled=s.StartPlace=="Corner"||s.StartPlace=="Finder"&&!MayFinderLayout.Strip(s);corner.Opacity=corner.IsEnabled?1:.45;
            beside.Visibility=StartDockLayout.Active(s)?Visibility.Visible:Visibility.Collapsed;
        }
        foreach(var (place,label,note) in new[]{("Corner","In the corner¦startplace","The menu stands in the chosen corner¦startplace"),("Dock","From the dock¦startplace","Grows from the dock icon, in the middle¦startplace"),
            ("Finder","In MayFinder¦startplace",MayFinderLayout.Strip(s)?"The icon stands on the strip¦startplace":"Needs the Line, Wings or Plates style¦startplace")})
        {
            var tile=PetTile(StartPlacePicture(place),label,note,false,()=>{s.StartPlace=place;PaintPlace();Save();},captionLeft:true);
            AutomationProperties.SetAutomationId(tile,"start-place-"+place);
            if(place=="Finder"&&!MayFinderLayout.Strip(s)&&s.StartPlace!="Finder"){
                // Only the picture goes pale: the caption says what this place needs.
                tile.IsEnabled=false;tile.Template=UnfadedTile;
                var parts=((StackPanel)tile.Content).Children;
                for(int i=0;i<parts.Count;i++)parts[i].Opacity=i==0?.2:.85;
            }
            placeTiles.Add((tile,place));places.Children.Add(tile);
        }
        PaintPlace();
        return
        [
            PageCard("Where it opens",
                CardBlock("Where Start opens","",places),
                corner,
                beside,
                CardRow("Screen¦start","",monitor),
                CardRow("Menu size","Drag the free edges of the open menu.",StartPill("Reset Start size","Reset",()=>{s.StartMenuWidth=s.StartMenuHeight=0;Save();})))
        ];
    }

    // A small menu in the corner, or a larger one growing from the dock.
    // The little dark menu of mockup mk61: a search line and two rows of programs.
    private static Border StartMenuSketch(double width,double square)
    {
        var apps=new System.Windows.Controls.Primitives.UniformGrid{Columns=4,HorizontalAlignment=HorizontalAlignment.Center};
        foreach(string color in new[]{"#E0A93E","#2F80D8","#5563D6","#22A055","#8A4FD1","#D9534A","#3FB0C0","#DB8A2B"})
            apps.Children.Add(new Border{Width=square,Height=square,CornerRadius=new(square*.24),Background=UI.Brush(color),Margin=new(2)});
        var search=new Border{Height=7,CornerRadius=new(3.5),Background=UI.Brush("#2EFFFFFF"),Margin=new(2,0,2,6)};
        return new Border{Width=width,Padding=new(7,8,7,8),CornerRadius=new(9),Background=UI.Brush("#F01A1C22"),BorderBrush=UI.Brush("#30FFFFFF"),BorderThickness=new(1),
            Child=new StackPanel{Children={search,apps}}};
    }

    private static Border StartPlacePicture(string place)
    {
        bool dock=place=="Dock";
                Border Square(double size,string color,bool ringed=false)=>new(){Width=size,Height=size,CornerRadius=new(size*.24),Background=UI.Brush(color),Margin=new(2),
            BorderBrush=SettingsTheme.NeutralAccent,BorderThickness=new(ringed?1.5:0)};
        Border Menu(double width,double square)=>StartMenuSketch(width,square);
        var scene=new Grid{Height=116};
        if(dock)
        {
            var menu=Menu(108,19);menu.HorizontalAlignment=HorizontalAlignment.Center;menu.VerticalAlignment=VerticalAlignment.Top;menu.Margin=new(0,6,0,0);
            var icons=new StackPanel{Orientation=Orientation.Horizontal};
            foreach(var (color,ringed) in new[]{("#E0A93E",false),("#2F80D8",false),("#F4EFE8",true),("#22A055",false),("#8A4FD1",false)})icons.Children.Add(Square(12,color,ringed));
            var bar=new Border{Child=icons,Padding=new(4,2,4,2),CornerRadius=new(8),Background=UI.Brush("#E016181D"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,0,4)};
            scene.Children.Add(menu);scene.Children.Add(bar);
        }
        else if(place=="Finder")
        {
            var strip=new Border{Height=13,VerticalAlignment=VerticalAlignment.Top,Background=UI.Brush("#E016181D")};
            var icon=Square(8,"#F4EFE8",true);icon.HorizontalAlignment=HorizontalAlignment.Left;icon.VerticalAlignment=VerticalAlignment.Top;icon.Margin=new(10,2.5,0,0);
            var menu=Menu(82,11);menu.HorizontalAlignment=HorizontalAlignment.Left;menu.VerticalAlignment=VerticalAlignment.Top;menu.Margin=new(8,19,0,0);
            scene.Children.Add(strip);scene.Children.Add(icon);scene.Children.Add(menu);
        }
        else
        {
            var menu=Menu(82,11);menu.HorizontalAlignment=HorizontalAlignment.Right;menu.VerticalAlignment=VerticalAlignment.Bottom;menu.Margin=new(0,0,12,10);
            scene.Children.Add(menu);
        }
        var picture=new Border{Child=scene,CornerRadius=new(14),ClipToBounds=true,IsHitTestVisible=false,Background=PreviewCardWallpaper};
        MayFinderAppearance.Preserve(picture);
        return picture;
    }

    private void PickStartCorner(string corner)
    {
        if(SettingTree(page).OfType<CheckBox>().FirstOrDefault(tile=>AutomationProperties.GetAutomationId(tile)=="StartCornerOption."+corner) is {} choice)
            choice.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    }

    // ---- Search

    private UIElement[] StartSearchCards()
    {
        var s=Draft;
        var engine=new ComboBox{ItemTemplate=Localization.OptionTemplate,ItemsSource=StartWebSearch.Engines,SelectedItem=s.StartSearchEngine};
        UI.LocalizedName(engine,"Start search engine");
        engine.SelectionChanged+=(_,_)=>{if(engine.SelectedItem is string selected){s.StartSearchEngine=selected;Save();}};
        var browser=new ComboBox{ItemTemplate=Localization.OptionTemplate,ItemsSource=new[]{"System default"}.Concat(s.StartBrowsers.Select(b=>b.Name)).ToArray(),
            SelectedIndex=s.StartBrowsers.FindIndex(b=>b.Path==s.StartSearchBrowser)+1,Width=230};
        UI.LocalizedName(browser,"Start search browser");
        browser.SelectionChanged+=(_,_)=>{if(browser.SelectedIndex>=0){s.StartSearchBrowser=browser.SelectedIndex==0?"":s.StartBrowsers[browser.SelectedIndex-1].Path;Save();}};
        return
        [
            PageCard("Where to look",
                StartRow("apps",CardRow("Programs¦start","",GestureSwitch("Search installed programs",s.StartSearchApps,v=>s.StartSearchApps=v))),
                StartRow("files",CardRow("Files¦start","Through Everything, which must be running.",GestureSwitch("Search files with Everything",s.StartSearchEverything,v=>s.StartSearchEverything=v))),
                StartRow("web",CardRow("The web¦start","Ctrl + Enter searches in the browser.",GestureSwitch("Search the web",s.StartSearchWeb,v=>s.StartSearchWeb=v)),"Internet¦start")),
            PageCard("Search beside Start",
                CardRow("Copied texts¦find","Pressed, the text goes back into your window. Needs the clipboard history.",GestureSwitch("Find copied texts",s.StartSearchClips,v=>s.StartSearchClips=v)),
                CardRow("Question to May Ai¦find","The answer comes right into the search.",GestureSwitch("Ask May Ai from the search",s.StartSearchAi,v=>s.StartSearchAi=v))),
            PageCard("Internet¦start",
                StartRow("web",CardRow("Search engine¦start","",engine),"Internet¦start"),
                StartRow("web",CardRow("Browser¦start","",browser),"Internet¦start")),
            RareSettings("Rare Start search settings","6 rare settings: your phrases, Everything and other browsers",
                StartPhrasesCard(),
                PageCard("Everything",
                    CardRow("Everything program",s.StartEverythingPath.Length>0?s.StartEverythingPath:"Everything.exe not selected",StartPill("Choose Everything.exe…","Choose…",ChooseEverything)),
                    CardRow("Run Everything","It finds files only while it is running.",StartPill("Start Everything","Run¦everything",RunEverything)),
                    CardRow("Get Everything","From voidtools.com, free.",StartPill("Download Everything","Download¦everything",()=>Process.Start(new ProcessStartInfo("https://www.voidtools.com/downloads/"){UseShellExecute=true})))),
                PageCard("Browsers",
                    CardRow("Another browser","Adds a program to the browser list.",StartPill("Add browser…","Choose…",AddStartBrowser)),
                    CardRow("Remove the browser","The selected one leaves the list and stays on the PC.",StartPill("Remove selected browser","Remove",()=>
                    {
                        if(browser.SelectedIndex<=0)return;
                        s.StartBrowsers.RemoveAt(browser.SelectedIndex-1);s.StartSearchBrowser="";Save();Navigate("StartMenu");
                    }))))
        ];
    }

    private void ChooseEverything()
    {
        var picker=new Microsoft.Win32.OpenFileDialog{Filter="Everything|Everything.exe|Applications|*.exe"};
        if(picker.ShowDialog(this)!=true)return;
        Draft.StartEverythingPath=picker.FileName;Save();Navigate("StartMenu");
    }

    private void RunEverything()
    {
        if(!File.Exists(Draft.StartEverythingPath)){MessageBox.Show(this,Localization.Text("Choose Everything.exe first."),Localization.Text("Everything"));return;}
        try
        {
            var info=new ProcessStartInfo(Draft.StartEverythingPath){UseShellExecute=true};info.ArgumentList.Add("-startup");Process.Start(info);
        }
        catch(Exception ex)
        {
            app.Store.Log(ex);MessageBox.Show(this,Localization.Text("Everything search unavailable.")+"\n"+ex.Message,Localization.Text("Everything"));
        }
    }

    private void AddStartBrowser()
    {
        var picker=new Microsoft.Win32.OpenFileDialog{Filter="Applications|*.exe",Title=Localization.Text("Choose your browser")};
        if(picker.ShowDialog(this)!=true)return;
        if(!Draft.StartBrowsers.Any(b=>b.Path.Equals(picker.FileName,StringComparison.OrdinalIgnoreCase)))
            Draft.StartBrowsers.Add(new(){Name=Path.GetFileNameWithoutExtension(picker.FileName),Path=picker.FileName});
        Draft.StartSearchBrowser=picker.FileName;Save();Navigate("StartMenu");
    }

    // ---- Parts of the page

    private ComboBox StartChoice(string name,string[] labels,int selected,Action<int> change)
    {
        var choice=new ComboBox{ItemTemplate=Localization.OptionTemplate,ItemsSource=labels,SelectedIndex=selected};
        UI.LocalizedName(choice,name);
        choice.SelectionChanged+=(_,_)=>{if(choice.SelectedIndex<0)return;change(choice.SelectedIndex);Save();};
        return choice;
    }

    // The button keeps the full name for search and screen readers; the row beside it lets the label be short.
    // The button's look without the fading of a disabled one.
    private static readonly ControlTemplate UnfadedTile=XamlTemplates.Control("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Button">
          <Border Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="{Binding Tag, RelativeSource={RelativeSource TemplatedParent}, TargetNullValue=8}">
            <ContentPresenter Margin="{TemplateBinding Padding}" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="{TemplateBinding VerticalContentAlignment}"/>
          </Border>
        </ControlTemplate>
        """);

    private static Button StartPill(string identity,string caption,Action action)
    {
        var pill=PagePill(identity,action);pill.Content=Localization.Text(caption);
        return pill;
    }

    private static Border TaggedCard(string section,Border card)
    {
        var frame=new Border{Tag=section,Child=card,Background=Brushes.Transparent};
        MayFinderAppearance.Preserve(frame);
        return frame;
    }

    // A caption that already begins with "more" is not given the word twice.
    private static string MoreTitle(string count)
        =>count.StartsWith("ещё ",StringComparison.OrdinalIgnoreCase)||count.StartsWith("more ",StringComparison.OrdinalIgnoreCase)
            ?char.ToUpper(count[0],Localization.DisplayCulture)+count[1..]:Localization.Format("More {0}¦rare",count);

    // Rare settings stay one line high until they are asked for; search opens them by itself.
    internal static FrameworkElement RareSettings(string name,string caption,params UIElement[] cards)
    {
        var body=new StackPanel();
        foreach(var card in cards)body.Children.Add(card);
        var more=new Expander{Content=body,Visibility=Visibility.Collapsed,Template=SectionBodyTemplate(),Margin=new(0)};
        UI.LocalizedName(more,name);
        // Mockup v3 (mk53-rare): a card of its own that says how many settings wait and which.
        var line=PagePill(name,()=>more.IsExpanded=!more.IsExpanded);
        line.Background=SettingsTheme.ButtonFace;line.BorderBrush=SettingsTheme.ButtonEdge;
        UI.LocalizedName(line,name);
        string[] said=Localization.Text(caption).Split(':',2);
        string count=said[0].Length>0?char.ToLower(said[0][0],Localization.DisplayCulture)+said[0][1..]:"";
        string which=said.Length>1?said[1].Trim():"";
        if(which.Length>0)which=char.ToUpper(which[0],Localization.DisplayCulture)+which[1..]+".";
        void Show()
        {
            more.Visibility=more.IsExpanded?Visibility.Visible:Visibility.Collapsed;
            var words=UI.Text(Localization.Text(more.IsExpanded?"Hide¦rare":"Show¦rare"),13,SettingsTheme.Bone);words.FontWeight=FontWeights.SemiBold;words.VerticalAlignment=VerticalAlignment.Center;
            var arrow=Icons.Create("chevron",10,SettingsTheme.Bone);arrow.Margin=new(8,1,0,0);arrow.VerticalAlignment=VerticalAlignment.Center;
            if(more.IsExpanded){arrow.RenderTransformOrigin=new(.5,.5);arrow.RenderTransform=new RotateTransform(180);}
            line.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={words,arrow}};
        }
        more.Expanded+=(_,args)=>{if(ReferenceEquals(args.OriginalSource,more))Show();};
        more.Collapsed+=(_,args)=>{if(ReferenceEquals(args.OriginalSource,more))Show();};
        Show();
        var rareCard=PageCard(null,CardRow(RowLayout(RowHeading(RowBadge("Rare settings¦rare"),RowTitle(MoreTitle(count)),which),line)));
        return new StackPanel{Children={rareCard,more}};
    }

    private Border StartRow(string part,Border row,string? title=null)
    {
        string name=title??part switch
        {
            "greeting"=>"Greeting and date","search"=>"Search¦start","apps"=>"Programs¦start","pinned"=>"Pinned apps¦row","recent"=>"Recent¦start","monitoring"=>"Monitoring¦start",
            "tools"=>"Tool row¦start","files"=>"Files¦start",_=>"Internet¦start"
        };
        row.CornerRadius=new(10);
        void Update()
        {
            bool on=row.IsMouseOver||row.IsKeyboardFocusWithin;
            row.Background=on&&!Accessibility.HighContrast?UI.Brush(MayFinderAppearance.Light?"#0C000000":"#0CFFFFFF"):Brushes.Transparent;
            if(on)startHighlight=(part,name);
            else if(startHighlight?.Part==part)startHighlight=null;
            startStage?.Highlight(startHighlight?.Part??DefaultStartPart);
            if(inspectedSetting==null&&current=="StartMenu")StartStageCaption();
        }
        row.MouseEnter+=(_,_)=>Update();row.MouseLeave+=(_,_)=>Update();
        row.IsKeyboardFocusWithinChanged+=(_,_)=>Update();
        MayFinderAppearance.Preserve(row);
        return row;
    }

    // ---- Preview

    // Pages whose preview is the one large menu.
    // Pages laid out in cards of their own under one large steady preview: nothing on them is regrouped or decorated.
    private static bool UsesOwnCards(string category)=>UsesStartStage(category)||category is "MayStage" or "System" or "MayFinder" or "Motion" or "Ambience" or "Weather" or "FrameGlow" or "Content" or "Clipboard" or "CaptureTools" or "DesktopTools" or "OrganizationTools" or "Effects" or "Wallpapers" or "Cursors" or "WidgetBuilder" or "Audio" or "Notifications" or "SmartWarnings" or "ActivityCapsules" or "Updates" or "Application" or "Performance" or "ModeFeatures" or WindowsIntegrationCategory;
    private static bool UsesStartStage(string category)=>category is "StartMenu" or StartMenuAppearanceCategory or StartPetCategory or "Launch";

    // Nothing is outlined until a row is pointed at: the search field has its own ring.
    private static string? DefaultStartPart=>null;

    private void ShowStartStage()
    {
        string section=current switch{StartPetCategory=>PanelSettingPreviewScene.StartPetSection,"Launch"=>PanelSettingPreviewScene.StartPinsSection,_=>openSections.GetValueOrDefault("StartMenu","MayBi Start")};
        if(desktopOverviewScene==null||startStageSection!=section)
        {
            if(startStageSection!=section)startHighlight=null;
            startStageSection=section;
            double height=CardDesktopHeight;
            var desk=CardDesktopScene(height);desk.Height=height;desk.Bare=true;
            desk.Decorate=(layer,s)=>
            {
                startStage=PanelSettingPreviewScene.DrawStartStage(layer,s,section,PickStartCorner);
                startStage.Highlight(startHighlight?.Part??DefaultStartPart);
            };
            desk.Paint(Draft);
            desktopOverviewScene=Framed(desk);
        }
        appearancePreviewBody.Child=desktopOverviewScene;
        StartStageCaption();
    }

    private void StartStageCaption()
    {
        appearancePreviewValue.Text="";
        appearancePreviewName.Text=desktopOverviewTitle=startHighlight is {} row?Localization.Format("Highlighted: {0}",Localization.Text(row.Title))
            :Localization.Text(!Draft.StartMenuEnabled?"Start is off¦preview":startStageSection switch
            {
                "Start position"=>"Click a corner¦preview",PanelSettingPreviewScene.StartPetSection=>"Sits in the same corner as Start¦preview",PanelSettingPreviewScene.StartPinsSection=>"How it looks in Start¦preview","Start search"=>"What search finds¦preview","Start sections"=>"Point at a row¦preview",_=>"Start is on¦preview"
            });
    }
}
