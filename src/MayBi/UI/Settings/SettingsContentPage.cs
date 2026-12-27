using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MayBi;

// The page "Widgets & tools" of mockup v3-18 (mk28-18-widgets): the tabs of the island as pictures in their own
// order, the buttons of Quick access and the focus session. The preview opens the tab under the pointer.
public sealed partial class SettingsWindow
{
    private ContentStage? contentStage;
    private readonly Dictionary<string,CheckBox> contentTabSwitches=new();
    // Set while a switch only repeats what another one has already changed.
    private bool contentSyncing;

    private void ContentPage()
    {
        var s=Draft;contentStage=null;contentTabSwitches.Clear();
        var parts=TabParts(s,out var refreshParts);
        var rare=new List<UIElement>{parts,
            TaggedCard("Function icons",PageCard("Function icons",CardRow(FunctionIconEditor()))),
            TaggedCard("Hover pages",HoverPagesCard(s)),
            TaggedCard("Focus dimming",PageCard(null,CardRow(FocusDimSettings()))),
            TaggedCard("Stopwatch",PageCard("Stopwatch",CardRow("The stopwatch keeps counting¦content","Also while the computer sleeps and after a restart.",
                StartPill("Preview stopwatch","Show¦stage",()=>ShowContentTab("stopwatch"))))),
            TaggedCard("Feature usage",PageCard("Feature usage",
                CardRow("Only the essentials¦content","Music, clock, timer and focus stay on. Everything you saved is kept.",StartPill("Use essentials","Turn on¦content",UseEssentials)),
                CardRow("Connect to music apps¦content","Switched off, MayBi lets go of the player. The music keeps playing.",GestureSwitch("Connect to music apps",s.MediaIntegrationEnabled,value=>s.MediaIntegrationEnabled=value)))),
            PageCard("Suggestions¦content",CardRow(LazyToolSettings("tools-context")))};

        Border focus=TaggedCard("Focus sessions",PageCard("Focus¦content",
            CardRow("Focus length¦content","",TrackNumber("Focus duration","content-focus",s.FocusMinutes,1,240,25," min",value=>s.FocusMinutes=(int)value)),
            CardRow("Break length¦content","",TrackNumber("Break duration","content-break",s.BreakMinutes,1,120,5," min",value=>s.BreakMinutes=(int)value)),
            CardRow("Dim the rest of the screen¦content","While you focus.",FocusDimSwitch(s))));
        Border quick=TaggedCard("Quick access tiles",PageCard("Quick access",
            CardBlock("Buttons on the last tab¦content","The order is the same as in the island.",QuickButtons(s))));
        page.Children.Add(TaggedCard("Enabled widgets & order",PageCard("Island tabs¦content",
            CardBlock("Left to right, like the dots in the island","Drag a card to change the order. Point at it and the tab opens in the preview.",TabCards(s,refreshParts,
                tab=>tab=="focus"?focus:tab==QuickAccessCatalog.PageId?quick:null)))));
        page.Children.Add(quick);
        page.Children.Add(focus);
        page.Children.Add(RareSettings("Rare widget settings","Rare settings: inside the tabs, function icons, hover pages, dimming",rare.ToArray()));
    }

    private CheckBox FocusDimSwitch(Settings s)
    {
        var toggle=GestureSwitch("Dim automatically during focus sessions",s.FocusDimWithTimer,value=>s.FocusDimWithTimer=value);
        AutomationProperties.SetAutomationId(toggle,nameof(Settings.FocusDimWithTimer));
        return toggle;
    }

    private void UseEssentials()
    {
        string[] keep=["media","clock","timer","focus"];
        foreach(var item in Draft.Widgets.Concat(Draft.HoverViews))item.Enabled=keep.Contains(item.Id);
        Draft.HoverFollowsWidgets=true;Save();Navigate("Content");
        SetSaveFeedback("Essentials selected · music, clock, timer and focus. Saved content and running sessions are preserved.");
    }

    private Border HoverPagesCard(Settings s)
    {
        var views=new StackPanel{Margin=new(RowTextInset,4,0,4),Visibility=s.HoverFollowsWidgets?Visibility.Collapsed:Visibility.Visible};
        views.Children.Add(WidgetOrder(s.HoverViews,"hover"));
        return PageCard("Hover pages",CardRow("The same tabs on hover¦content","Switch it off to choose separate pages for hovering.",
            GestureSwitch("Show all active widgets in hover",s.HoverFollowsWidgets,value=>
            {
                s.HoverFollowsWidgets=value;views.Visibility=value?Visibility.Collapsed:Visibility.Visible;
            })),views);
    }

    // ---- Tabs of the island

    private static string TabTitle(string tab)=>tab switch
    {
        "media"=>"Music","focus"=>"Timer","files"=>"Shelf¦content","access"=>"Launch","voice"=>"Voice¦content","power"=>"Power¦content",_=>Settings.ToolNames.GetValueOrDefault(tab)??tab switch
        {
            "stopwatch"=>"Stopwatch","status"=>"Status","tools"=>"Tools",_=>"Quick access"
        }
    };

    // The page with the settings of a tab; tabs without settings of their own have no button.
    private static string? TabSettings(string tab)=>tab switch
    {
        "media"=>"Audio","weather"=>"Weather","clips"=>"Clipboard","status"=>"System","voice"=>"AI","access"=>"Launch","files"=>"Controls","notes"=>"DesktopTools",_=>null
    };

    private static WidgetSetting[] TabWidgets(Settings s,string tab)=>s.Widgets.Where(item=>IslandPanelPresentation.PageFor(item.Id)==tab).ToArray();
    // The clock and the battery also live outside their tab, so Status has a switch of its own.
    private static bool TabOn(Settings s,string tab)=>tab=="status"?s.StatusTabEnabled:TabWidgets(s,tab).Any(item=>item.Enabled);

    private FrameworkElement TabCards(Settings s,Action refreshParts,Func<string,FrameworkElement?> onThisPage)
    {
        // A tab stands where its first enabled widget stands, exactly as in the island.
        string[] tabs=s.Widgets.Select(item=>IslandPanelPresentation.PageFor(item.Id)).Distinct()
            .OrderBy(tab=>s.Widgets.FindIndex(item=>IslandPanelPresentation.PageFor(item.Id)==tab&&(item.Enabled||!TabOn(s,tab)||tab=="status"))).ToArray();
        var numbers=new Dictionary<string,TextBlock>();
        var cells=new List<OrderCell>();
        foreach(string item in tabs)
        {
            string tab=item,title=TabTitle(tab);
            var widgets=TabWidgets(s,tab);
            var picture=TabPicture(tab);
            var grip=RowGrip(title);grip.Margin=new(0,0,6,0);grip.Height=26;grip.MinHeight=0;grip.Cursor=Cursors.SizeAll;
            var name=UI.Caption(title,13.5,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.VerticalAlignment=VerticalAlignment.Center;
            var number=UI.Caption("",12,SettingsTheme.Quiet);number.VerticalAlignment=VerticalAlignment.Center;number.Margin=new(6,0,4,0);numbers[tab]=number;
            var heading=new DockPanel{Margin=new(8,8,8,0)};
            DockPanel.SetDock(grip,Dock.Left);DockPanel.SetDock(number,Dock.Right);
            heading.Children.Add(grip);heading.Children.Add(number);heading.Children.Add(name);

            var toggle=OrderSwitch(widgets.Length>1?"widget-tab:"+tab:WidgetOrderPrefix+"widgets:"+widgets[0].Id,title,TabOn(s,tab));
            if(tab=="status")UI.LocalizedName(toggle,"Show Status tab");
            contentTabSwitches[tab]=toggle;
            void Shade(){bool on=toggle.IsChecked==true;picture.Opacity=on?1:.34;name.Foreground=on?SettingsTheme.Bone:SettingsTheme.Quiet;}
            void Change()
            {
                Shade();
                if(contentSyncing)return;
                bool on=toggle.IsChecked==true;
                if(tab=="status")Draft.StatusTabEnabled=on;
                if(tab!="status"||on&&!TabWidgets(Draft,tab).Any(part=>part.Enabled))foreach(var part in TabWidgets(Draft,tab))part.Enabled=on;
                refreshParts();Save();
            }
            toggle.Checked+=(_,_)=>Change();toggle.Unchecked+=(_,_)=>Change();
            Shade();
            var bottom=new DockPanel{Margin=new(10,6,10,10),LastChildFill=false,MinHeight=34};
            DockPanel.SetDock(toggle,Dock.Right);bottom.Children.Add(toggle);
            var here=onThisPage(tab);string? there=TabSettings(tab);
            if(here!=null||there!=null)
            {
                var open=StartPill("Customize","Customize",()=>{if(here!=null)here.BringIntoView();else Navigate(there!);});
                AutomationProperties.SetName(open,Localization.Text("Customize")+": "+Localization.Text(title));
                open.Padding=new(14,5,14,6);open.MinHeight=32;
                bottom.Children.Add(open);
            }
            var card=OrderCard(new StackPanel{Children={picture,heading,bottom}},14);
            card.MouseEnter+=(_,_)=>PointAtTab(tab,card);
            card.IsKeyboardFocusWithinChanged+=(_,_)=>PointAtTab(tab,card);
            cells.Add(new(tab,card,grip));
        }
        void Number(string[] order){for(int i=0;i<order.Length;i++)numbers[order[i]].Text=(i+1).ToString(System.Globalization.CultureInfo.InvariantCulture);}
        Number(tabs);
        return OrderGrid("widgets",cells,4,205,order=>
        {
            Draft.Widgets=Draft.Widgets.OrderBy(item=>Array.IndexOf(order,IslandPanelPresentation.PageFor(item.Id))).ToList();
            Number(order);
        });
    }

    // The tab as it looks in the island. It is drawn when the page has settled, one picture at a time.
    private Border TabPicture(string tab)
    {
        const double height=122;
        var desk=new Canvas{IsHitTestVisible=false};
        var picture=new Border{Child=desk,Height=height,ClipToBounds=true,CornerRadius=new(13,13,0,0),Background=PreviewCardWallpaper,IsHitTestVisible=false};
        FrameworkElement? island=null;Size size=default;bool waiting=false;
        void Place()
        {
            if(island==null)return;
            double scale=Math.Min(.72,picture.ActualWidth*.87/size.Width);
            island.LayoutTransform=new ScaleTransform(scale,scale);
            Canvas.SetLeft(island,(picture.ActualWidth-size.Width*scale)/2);
        }
        void Draw()
        {
            if(waiting||picture.ActualWidth<=0)return;
            waiting=true;
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,()=>
            {
                waiting=false;
                if(!picture.IsLoaded||island!=null)return;
                (island,size)=OpenTab(app,Draft,tab);
                desk.Children.Add(island);Place();
            });
        }
        // The size can be known before the card is on the page, so both events may start the drawing.
        picture.Loaded+=(_,_)=>{if(island==null)Draw();};
        picture.SizeChanged+=(_,_)=>
        {
            picture.Clip=new RectangleGeometry(new Rect(0,0,picture.ActualWidth,height+14),13,13);
            if(island!=null)Place();else Draw();
        };
        return picture;
    }

    // The open island with one tab, built from the same parts as the island itself.
    private static (Grid Island,Size Size) OpenTab(App app,Settings settings,string tab,bool played=false,Brush? sleeve=null)
    {
        var s=settings.CopyForPreview();
        s.CompactLayout=s.StatusTabEnabled=true;s.DockEdge="Top";
        s.Widgets=settings.Widgets.Select(item=>new WidgetSetting{Id=item.Id,Enabled=item.Enabled}).ToList();
        if(!s.Widgets.Any(item=>item.Enabled&&IslandPanelPresentation.PageFor(item.Id)==tab))
            foreach(var item in TabWidgets(s,tab))item.Enabled=true;
        var profile=new IslandProfilePreview(s,true,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter,sleeve){PlayLyrics=played};
        double width=profile.PanelWidth(tab,960,true);
        var body=profile.Panel(width,tab,null,(w,h,slender)=>
        {
            var wave=new ActivityVisual{Width=w,Height=h,WaveOnly=true,Slender=slender};wave.Sample(.45,.1,0,false,false,true,.3);return wave;
        });
        body.LayoutTransform=new ScaleTransform(s.PanelScale,s.PanelScale);body.VerticalAlignment=VerticalAlignment.Top;
        var host=new Border{Child=body,Padding=new(s.PanelPadding,IslandPanelPresentation.Top(true),s.PanelPadding,14),VerticalAlignment=VerticalAlignment.Top};
        host.Measure(new(width,double.PositiveInfinity));
        var size=new Size(width,Math.Clamp(host.DesiredSize.Height,130,560));
        var island=OpenWeatherIsland(s,size,host);
        AutomationProperties.SetAutomationId(island,"content-tab:"+tab);
        return (island,size);
    }

    // The widgets inside the tabs that hold several of them.
    private StackPanel TabParts(Settings s,out Action refresh)
    {
        var switches=new Dictionary<string,CheckBox>();
        var rows=new List<UIElement>();
        foreach(var group in s.Widgets.GroupBy(item=>IslandPanelPresentation.PageFor(item.Id)).Where(group=>group.Count()>1))
        {
            string tab=group.Key;
            rows.Add(PageCard(tab=="status"?"Inside the Status tab":tab=="media"?"Inside the Music tab":"Inside the Timer tab",SortableRows("tab-"+tab,group.Select(item=>
            {
                string id=item.Id,title=PartTitle(id);
                var toggle=switches[id]=OrderSwitch(WidgetOrderPrefix+"widgets:"+id,title,item.Enabled);
                void Change()
                {
                    if(contentSyncing)return;
                    if(Draft.Widgets.Find(part=>part.Id==id) is {} live)live.Enabled=toggle.IsChecked==true;
                    Save();
                    if(tab!="status")SyncTab(tab);
                }
                toggle.Checked+=(_,_)=>Change();toggle.Unchecked+=(_,_)=>Change();
                var grip=RowGrip(title);
                var row=CardRow(title,"",WithGrip(grip,toggle));
                row.MouseEnter+=(_,_)=>PointAtTab(tab,row);
                row.IsKeyboardFocusWithinChanged+=(_,_)=>PointAtTab(tab,row);
                return new SortableRow(id,row,grip);
            }),ids=>
            {
                // The parts change places among themselves; the other tabs stay where they are.
                var ordered=new Queue<WidgetSetting>(ids.Select(id=>Draft.Widgets.First(item=>item.Id==id)));
                Draft.Widgets=Draft.Widgets.Select(item=>ids.Contains(item.Id)?ordered.Dequeue():item).ToList();
            })));
        }
        refresh=()=>
        {
            contentSyncing=true;
            foreach(var (id,toggle) in switches)toggle.IsChecked=Draft.Widgets.Find(item=>item.Id==id)?.Enabled==true;
            contentSyncing=false;
        };
        var body=new StackPanel();foreach(var row in rows)body.Children.Add(row);
        return body;
    }

    // A tab whose last part went off is off itself, and comes back with the first one.
    private void SyncTab(string tab)
    {
        if(!contentTabSwitches.TryGetValue(tab,out var toggle))return;
        contentSyncing=true;toggle.IsChecked=TabOn(Draft,tab);contentSyncing=false;
    }

    private static string PartTitle(string id)=>id switch
    {
        "media"=>"Player and lyrics¦content","volume"=>"Volume¦content","timer"=>"Timer¦content","focus"=>"Focus session¦content",
        "clock"=>"Clock and date¦content","system"=>"Computer load¦content",_=>"Battery¦content"
    };

    // ---- Buttons of Quick access

    private static string QuickNote(string id)=>id switch
    {
        "tools-record"=>"Video to the recordings folder","tools-ocr"=>"Copy words from a picture","tools-workspaces"=>"Open and arrange windows","tools-note"=>"Write down a thought",
        "tools-event"=>"How long until the date","tools-phone"=>"Send a file with a code","tools-ducking"=>"Music is quieter while you talk","tools"=>"The list of all tools",
        "tools-warnings"=>"Memory, disk and frozen programs","tools-activities"=>"What the capsules show","tools-screenshot"=>"Crop and draw on a picture","tools-pin"=>"A picture above all windows",
        "tools-mini-player"=>"Video in a small window","tools-downloads"=>"Download by a link","tools-history"=>"What you did today","tools-pc-health"=>"Heat, memory and disks",
        "tools-world-hours"=>"Who is at work now","tools-daily-plan"=>"The main things of the day","tools-resource-budget"=>"How much MayBi itself uses","tools-contrast"=>"Text stays readable",
        "tools-profiles"=>"A set of settings in one click","tools-context"=>"Tips for the current program","tools-audio-profiles"=>"Sound for work and games","tools-video"=>"Nothing distracts from a film",
        "tools-rules"=>"If this happens, do that","tools-pet-editor"=>"Colour, hat and mood",_=>"Your own tile on the desktop"
    };

    private FrameworkElement QuickButtons(Settings s)
    {
        var cells=new List<OrderCell>();var extra=new List<Border>();
        foreach(var item in s.QuickAccessTiles)
        {
            if(QuickAccessCatalog.Find(item.Id) is not {} entry)continue;
            string id=item.Id,title=entry.Id switch{"tools-note"=>"Note","tools-workspaces"=>"Window sets","tools"=>"More tools",_=>entry.Title};
            var grip=RowGrip(title);grip.Margin=new(0,0,8,0);grip.Cursor=Cursors.SizeAll;
            var glyph=Icons.Create(FunctionIconCatalog.Resolve(Draft,id,FunctionIconCatalog.Default(entry)),18,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White);
            var well=new Border{Width=40,Height=40,CornerRadius=new(12),Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#FF14161A"),Child=glyph,Margin=new(0,0,12,0)};
            MayFinderAppearance.Preserve(well);
            var toggle=OrderSwitch(WidgetOrderPrefix+"quick-access:"+id,title,item.Enabled);
            var name=UI.Caption(title,13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;
            var note=UI.Caption(QuickNote(id),12,SettingsTheme.Quiet);note.Margin=new(0,2,0,0);note.TextWrapping=TextWrapping.NoWrap;note.TextTrimming=TextTrimming.CharacterEllipsis;
            var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={name,note}};
            var row=new DockPanel{Margin=new(12,8,12,8)};
            DockPanel.SetDock(grip,Dock.Left);DockPanel.SetDock(well,Dock.Left);DockPanel.SetDock(toggle,Dock.Right);
            row.Children.Add(grip);row.Children.Add(well);row.Children.Add(toggle);row.Children.Add(words);
            void Shade()=>well.Opacity=words.Opacity=toggle.IsChecked==true?1:.55;
            void Change()
            {
                if(Draft.QuickAccessTiles.Find(tile=>tile.Id==id) is {} live)live.Enabled=toggle.IsChecked==true;
                Shade();ShowContentTab(QuickAccessCatalog.PageId);Save();
            }
            toggle.Checked+=(_,_)=>Change();toggle.Unchecked+=(_,_)=>Change();
            Shade();
            var card=OrderCard(row,12);
            if(!item.Enabled){card.Visibility=Visibility.Collapsed;extra.Add(card);}
            cells.Add(new(id,card,grip));
        }
        var tail=new Grid{MinHeight=58,Margin=new(0,0,8,8)};
        if(extra.Count==0)tail.Visibility=Visibility.Collapsed;
        var add=UI.CaptionButton("Add a button¦content",()=>{});
        void Caption(bool open)
        {
            var words=UI.Caption(open?"Hide the switched-off ones¦content":"Add a button¦content",13,SettingsTheme.Bone);
            var line=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
            var sign=Icons.Create(open?"minus":"plus",14,SettingsTheme.Bone);sign.Margin=new(0,0,9,0);sign.VerticalAlignment=words.VerticalAlignment=VerticalAlignment.Center;
            line.Children.Add(sign);line.Children.Add(words);add.Content=line;
        }
        bool shown=false;Caption(false);
        add.Click+=(_,_)=>
        {
            shown=!shown;Caption(shown);
            foreach(var card in extra)card.Visibility=shown||SettingTree(card).OfType<CheckBox>().Any(box=>box.IsChecked==true)?Visibility.Visible:Visibility.Collapsed;
        };
        add.Background=Brushes.Transparent;add.BorderThickness=new(0);add.Tag=new CornerRadius(12);add.HorizontalContentAlignment=HorizontalAlignment.Center;add.Cursor=Cursors.Hand;
        AutomationProperties.SetAutomationId(add,"quick-access-add");
        tail.Children.Add(new Rectangle{RadiusX=12,RadiusY=12,Stroke=SettingsTheme.Line,StrokeThickness=1,StrokeDashArray=new([4,3]),IsHitTestVisible=false});
        tail.Children.Add(add);MayFinderAppearance.Preserve(add);
        return OrderGrid("quick-access",cells,2,300,order=>
            Draft.QuickAccessTiles=Draft.QuickAccessTiles.OrderBy(item=>Array.IndexOf(order,item.Id)).ToList(),tail);
    }

    // ---- Cards in a grid that change places by dragging or with Alt and the arrows

    private sealed record OrderCell(string Id,Border Card,Button Grip);

    private CheckBox OrderSwitch(string identity,string title,bool on)
    {
        var toggle=new CheckBox{IsChecked=on,Style=(Style)FindResource("SettingsSwitch"),VerticalAlignment=VerticalAlignment.Center,Margin=new(8,0,0,0)};
        UI.Named(toggle,Localization.Text("Enable ")+Localization.Text(title));
        AutomationProperties.SetAutomationId(toggle,identity);
        return toggle;
    }

    private static Border OrderCard(FrameworkElement content,double radius)
    {
        var card=new Border{Child=content,CornerRadius=new(radius),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.CardRaised,Margin=new(0,0,8,8),AllowDrop=true};
        MayFinderAppearance.Preserve(card);
        return card;
    }

    private UniformGrid OrderGrid(string scope,List<OrderCell> cells,int columns,double least,Action<string[]> store,UIElement? tail=null)
    {
        string format="MayBi.Order."+scope;
        var grid=new UniformGrid{Columns=columns};
        foreach(var cell in cells)grid.Children.Add(cell.Card);
        if(tail!=null)grid.Children.Add(tail);
        // The cells carry the gap on their right, so the grid gives the last one back.
        grid.SizeChanged+=(_,args)=>{if(args.WidthChanged)grid.Columns=Math.Clamp((int)(grid.ActualWidth/(least*Accessibility.TextScale)),1,columns);};
        void Move(OrderCell cell,int position)
        {
            int old=cells.IndexOf(cell);position=Math.Clamp(position,0,cells.Count-1);
            if(old<0||old==position)return;
            cells.RemoveAt(old);cells.Insert(position,cell);
            grid.Children.Remove(cell.Card);grid.Children.Insert(position,cell.Card);
            store(cells.Select(item=>item.Id).ToArray());Save();
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>cell.Grip.Focus());
        }
        // Hidden cards are skipped: one press always moves the card by one visible place.
        void Step(OrderCell cell,int by)
        {
            int next=cells.IndexOf(cell)+by;
            while(next>=0&&next<cells.Count&&cells[next].Card.Visibility!=Visibility.Visible)next+=by;
            if(next>=0&&next<cells.Count)Move(cell,next);
        }
        foreach(var item in cells.ToArray())
        {
            var cell=item;var (id,card,grip)=cell;
            Point start=default;
            void Pressed(object _,MouseButtonEventArgs e)=>start=e.GetPosition(card);
            void Dragged(object _,MouseEventArgs e)
            {
                if(e.LeftButton!=MouseButtonState.Pressed||(e.GetPosition(card)-start).Length<SystemParameters.MinimumHorizontalDragDistance)return;
                if(!grip.IsMouseCaptured&&e.OriginalSource is DependencyObject source&&InsideControl(source,card))return;
                grip.ReleaseMouseCapture();card.Opacity=.45;
                try{DragDrop.DoDragDrop(card,new DataObject(format,id),DragDropEffects.Move);}
                finally{card.Opacity=1;}
            }
            card.PreviewMouseLeftButtonDown+=Pressed;card.PreviewMouseMove+=Dragged;
            void Mark(bool over){card.BorderBrush=over?Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.NeutralAccent:SettingsTheme.LineSoft;}
            card.DragOver+=(_,e)=>
            {
                bool ours=e.Data.GetDataPresent(format);
                e.Effects=ours?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;
                if(!ours)return;
                Mark(true);
                double edge=e.GetPosition(settingsScroll).Y;
                if(edge<40)settingsScroll.LineUp();else if(edge>settingsScroll.ActualHeight-40)settingsScroll.LineDown();
            };
            card.DragLeave+=(_,_)=>Mark(false);
            card.Drop+=(_,e)=>
            {
                Mark(false);
                if(e.Data.GetData(format) is not string dragged||cells.Find(other=>other.Id==dragged) is not {} moving)return;
                int index=cells.IndexOf(cell)+(e.GetPosition(card).X>card.ActualWidth/2?1:0);
                if(cells.IndexOf(moving)<index)index--;
                Move(moving,index);e.Handled=true;
            };
            grip.CommandBindings.Add(new(WidgetOrderMoveUp,(_,e)=>{Step(cell,-1);e.Handled=true;}));
            grip.CommandBindings.Add(new(WidgetOrderMoveDown,(_,e)=>{Step(cell,1);e.Handled=true;}));
            grip.PreviewKeyDown+=(_,e)=>
            {
                var key=e.Key==Key.System?e.SystemKey:e.Key;
                if(Keyboard.Modifiers!=ModifierKeys.Alt||key is not (Key.Up or Key.Down or Key.Left or Key.Right))return;
                int by=key is Key.Left or Key.Right?1:Math.Max(1,grid.Columns);
                if(key is Key.Up or Key.Left)by=-by;
                for(int step=0;step<Math.Abs(by);step++)Step(cell,Math.Sign(by));
                e.Handled=true;
            };
            grip.ToolTip=Localization.Text("Drag to reorder · Alt+arrows with keyboard");
        }
        return grid;
    }

    private static bool InsideControl(DependencyObject source,DependencyObject until)
    {
        for(DependencyObject? node=source;node!=null&&!ReferenceEquals(node,until);node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))
            if(node is ButtonBase and not Button{Content:"⠿"})return true;
        return false;
    }

    // ---- Preview

    private DispatcherTimer? contentPointer;
    private string contentTab=QuickAccessCatalog.PageId;

    // The tab opens a moment later, so a pointer that only crosses the cards does not redraw the island.
    private void PointAtTab(string tab,Border card)
    {
        contentPointer?.Stop();
        contentPointer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(140)};
        contentPointer.Tick+=(sender,_)=>
        {
            ((DispatcherTimer)sender!).Stop();
            if(current=="Content"&&(card.IsMouseOver||card.IsKeyboardFocusWithin))ShowContentTab(tab);
        };
        contentPointer.Start();
    }

    private void ShowContentTab(string tab){if(contentTab==tab&&contentStage!=null)return;contentTab=tab;if(current=="Content")ShowContentStage();}

    private void ShowContentStage()
    {
        if(contentStage==null){contentStage=new(app);contentTab=QuickAccessCatalog.PageId;}
        contentStage.Scene.Height=CardSceneHeight;
        contentStage.Show(Draft,contentTab);
        desktopOverviewScene=contentStage.Scene;
        appearancePreviewBody.Child=contentStage.Scene;
        appearancePreviewName.Text=desktopOverviewTitle=Localization.Text(TabTitle(contentTab));
        appearancePreviewValue.Text="";
    }

    private sealed class ContentStage
    {
        private readonly App app;
        private readonly Canvas desk=new();
        private Settings shown=new();
        private string tab=QuickAccessCatalog.PageId;
        internal CardScene Scene {get;}

        internal ContentStage(App app,string id="settings-content-preview")
        {
            this.app=app;
            Scene=new CardScene(desk){Background=Brushes.Transparent,OwnCaption=true};
            AutomationProperties.SetAutomationId(Scene,id);
            Scene.Stage.SizeChanged+=(_,e)=>{if(e.WidthChanged)Draw();};
        }

        internal void Show(Settings settings,string tab){shown=settings;this.tab=tab;Draw();}

        private void Draw()
        {
            double width=Scene.Stage.ActualWidth;if(width<100)return;
            desk.Children.Clear();
            var (island,size)=OpenTab(app,shown,tab);
            // Never larger than life; the corner buttons of the preview and the lower edge stay free.
            double life=Scene.Stage.ActualHeight/Math.Max(1,Scene.ActualHeight);
            double scale=Math.Min(life,Math.Min((CardScene.DesignHeight-14)/size.Height,(width-190)/size.Width));
            island.LayoutTransform=new ScaleTransform(scale,scale);
            Put(desk,island,(width-size.Width*scale)/2,0);
            var pointer=new Image{Source=CursorArt.Render("Arrow",CursorArt.ShapeFor("Classic"),CursorArt.PaletteFor("Glass"),64,true,Colors.White),Width=20,Height=20,IsHitTestVisible=false,Visibility=Visibility.Collapsed};
            desk.Children.Add(pointer);
            // The pointer stands on the dot of the open tab once the island has been laid out.
            desk.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>
            {
                var dot=SettingTree(island).OfType<Button>().FirstOrDefault(button=>AutomationProperties.GetAutomationId(button)=="IslandProfilePanel:"+tab);
                if(dot==null||!desk.Children.Contains(pointer)||!dot.IsDescendantOf(desk))return;
                var place=dot.TransformToAncestor(desk).Transform(new(dot.ActualWidth/2,dot.ActualHeight/2));
                Canvas.SetLeft(pointer,place.X-2);Canvas.SetTop(pointer,place.Y);pointer.Visibility=Visibility.Visible;
            });
        }
    }
}
