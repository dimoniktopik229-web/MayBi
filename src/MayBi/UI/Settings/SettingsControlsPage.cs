using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// The Controls page of mockup v2-03: seven short tabs without a preview, because gestures change what the island
// does and not how it looks. Each gesture is a card: what you do, then what happens, with a small drawing.
public sealed partial class SettingsWindow
{
    private bool shortcutListRequested;

    private void ControlsPage()
    {
        if(shortcutListRequested){shortcutListRequested=false;ShortcutListPage();return;}
        var s=Draft;
        AddTab("Notch gestures","Mouse¦tab",MouseCards());
        AddTab("Hover & swipe","Hover¦tab",HoverCards());
        AddTab("Global hotkey","Keys¦tab",KeyCards());
        AddTab("Panel navigation","Panels¦tab",PageCard(null,
            CardBlock("Panel switching","",GestureGrid(
                GestureCard(SettingsGestureArt.Motion.Swipe,"Swipe sideways","the next panel",GestureSwitch("Swipe between open panels",s.PanelSwipe,v=>s.PanelSwipe=v)),
                GestureCard(SettingsGestureArt.Motion.ShiftWheel,"Shift + wheel","the next panel"))),
            CardNote("Long lists inside a panel still scroll up and down. On the keyboard: Ctrl + Tab.")));
        AddTab("Drag to Island","Files¦tab",PageCard(null,
            CardBlock("Dragging files to the island","",GestureGrid(
                GestureCard(SettingsGestureArt.Motion.DropFile,"Drag a file","the shelf on the island",GestureSwitch("Reveal shelf when dragging files",s.DropReveal,v=>s.DropReveal=v)))),
            CardNote("Files stay where they are, the shelf keeps only links. Several files from the shelf can be dragged together.")));
        AddTab("Detachable previews","Windows¦tab",PageCard(null,
            CardBlock("Separate windows","",GestureGrid(
                GestureCard(SettingsGestureArt.Motion.Detach,"Pull the grip","a mini window with the same data",GestureSwitch("Allow detachable previews",s.DetachablePreviews,v=>s.DetachablePreviews=v)))),
            CardNote("Works for music, timer, focus, calendar, notes, shelf and system. Closing the window does not stop the music.")));
        AddTab("Closed cover gestures","Cover¦tab",PageCard(null,
            CardBlock("Gestures on the album cover","",GestureGrid(
                GestureCard(SettingsGestureArt.Motion.CoverClick,"Click the cover","pause or play",GestureSwitch("Control playback from album cover",s.CoverGestures,v=>s.CoverGestures=v)),
                GestureCard(SettingsGestureArt.Motion.CoverHold,"Hold for 0.5 s","choose the player"))),
            CardNote("The closed island must show the album cover: Music & sound. On the keyboard: Ctrl + Space to pause, Ctrl + M to choose the player.")));

        void AddTab(string section,string title,params UIElement[] cards)
        {
            var body=new StackPanel();
            foreach(var card in cards)body.Children.Add(card);
            page.Children.Add(SectionFrame(section,title,SectionHints.GetValueOrDefault(section),body,out _));
        }
    }

    // ---- Mouse

    private UIElement[] MouseCards()
    {
        var s=Draft;
        var wheel=GestureCard(SettingsGestureArt.Motion.Wheel,"Mouse wheel","");
        var middle=GestureCard(SettingsGestureArt.Motion.MiddleClick,"Middle button","");
        var step=new StackPanel();
        AddSlider(step,"Volume step",s.VolumeStep,1,10,v=>{s.VolumeStep=(int)v;Results();},"%");
        void Results()
        {
            wheel.Result.Text="→ "+(s.WheelAction switch{"volume"=>Localization.Format("volume ±{0} %",s.VolumeStep),"pages"=>Localization.Text("the next tab¦gesture"),_=>Localization.Text("nothing¦gesture")});
            middle.Result.Text="→ "+Localization.Text(s.MiddleAction switch{"toggle"=>"pause or play","microphone"=>"microphone on or off",_=>"nothing¦gesture"});
            // The step matters only while the wheel turns the volume.
            bool live=s.WheelAction=="volume";
            step.IsEnabled=live;step.Opacity=live?1:.45;
        }
        wheel.Line.Children.Add(GestureChoice("Wheel action",["Volume","Switch tabs","Off"],["volume","pages","none"],s.WheelAction,v=>{s.WheelAction=v;Results();}));
        middle.Line.Children.Add(GestureChoice("Middle-click action",["Play / pause","Mute microphone","Off"],["toggle","microphone","none"],s.MiddleAction,v=>{s.MiddleAction=v;Results();}));
        Results();
        return
        [
            PageCard("Wheel and buttons",
                CardBlock("What the mouse does over the island","Each action in full: what you do and what happens.",GestureGrid(wheel,middle)),
                CardRow(step)),
            PageCard("Right button and Alt",
                CardBlock("Right-click menu","The main settings of an element right on the screen, without the window.",QuickMenuPicture(s)),
                CardRow("Alt + click opens settings","Alt + click on the island, the dock or a capsule opens its settings page.",GestureSwitch("Alt + click opens settings",s.AltClickSettings,v=>s.AltClickSettings=v))),
            PageCard("Try it¦card",CardBlock("Try a gesture","A gesture here changes nothing, it only shows what will happen.",GestureTester()))
        ];
    }

    // The island's right-click menu with the current values, and how a change in it is kept.
    private static FrameworkElement QuickMenuPicture(Settings s)
    {
        TextBlock Words(string text,Brush ink,double size=13){var words=UI.Text(text,size,ink);words.TextWrapping=TextWrapping.NoWrap;words.VerticalAlignment=VerticalAlignment.Center;return words;}
        DockPanel Line(string name,string value,bool pointed)
        {
            var label=Words(Localization.Text(name),SettingsTheme.Bone);label.FontWeight=FontWeights.SemiBold;
            var state=Words(value,pointed?SettingsTheme.NeutralAccent:SettingsTheme.Quiet);DockPanel.SetDock(state,Dock.Right);
            return new DockPanel{Margin=new(12,8,12,8),Children={state,label}};
        }
        string width=Math.Round(s.Width).ToString("0",System.Globalization.CultureInfo.CurrentCulture),wider=Math.Round(Math.Min(Settings.ClosedWidthMax,s.Width+20)).ToString("0",System.Globalization.CultureInfo.CurrentCulture);
        var rows=new StackPanel{Children=
        {
            new Border{CornerRadius=new(10),Background=SettingsTheme.CardRaised,Child=Line("Width",Localization.Format("{0} px¦menu picture",width),true)},
            Line("Clock",Localization.Text(s.ClosedClockPosition=="Automatic"?"Auto":s.ClosedClockPosition),false),
            Line("Tuck away to the edge",Localization.Text(s.AlwaysTucked?"On":"Off"),false),
            new Border{Height=1,Background=SettingsTheme.LineSoft,Margin=new(12,4,12,4)}
        }};
        var all=Words(Localization.Text("All island settings…"),SettingsTheme.Quiet);all.Margin=new(12,7,12,8);rows.Children.Add(all);
        var menu=new Border{Width=300,CornerRadius=new(16),Padding=new(6),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#1B1B1A"),VerticalAlignment=VerticalAlignment.Top,Child=rows};
        var where=UI.Caption("The MayBi menu opens with the right button on the island, the dock or a capsule.",13,SettingsTheme.Bone);where.TextWrapping=TextWrapping.Wrap;
        var how=UI.Caption("A change is kept with one button:",12,SettingsTheme.Quiet);how.TextWrapping=TextWrapping.Wrap;how.Margin=new(0,10,0,8);
        var changed=Words(Localization.Text("Width")+" "+width+" → "+wider,SettingsTheme.Bone);
        var apply=Words(Localization.Text("Apply"),SettingsTheme.NeutralAccent);apply.FontWeight=FontWeights.SemiBold;apply.Margin=new(26,0,0,0);
        var pill=new Border{CornerRadius=new(17),Padding=new(16,7,16,8),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.CardRaised,HorizontalAlignment=HorizontalAlignment.Left,
            Child=new StackPanel{Orientation=Orientation.Horizontal,Children={changed,apply}}};
        var side=new StackPanel{Margin=new(22,10,0,0),MaxWidth=330,HorizontalAlignment=HorizontalAlignment.Left,Children={where,how,pill}};
        var picture=new Grid{IsHitTestVisible=false};
        picture.ColumnDefinitions.Add(new(){Width=GridLength.Auto});picture.ColumnDefinitions.Add(new());
        Grid.SetColumn(side,1);picture.Children.Add(menu);picture.Children.Add(side);
        MayFinderAppearance.Preserve(picture);
        return picture;
    }

    // ---- Hover

    private UIElement[] HoverCards()
    {
        var s=Draft;
        var timing=new StackPanel{Margin=new(0,4,0,0)};
        AddSlider(timing,"Hover delay",s.HoverDelayMs,80,900,v=>s.HoverDelayMs=(int)v,"ms",10);
        AddSlider(timing,"Detail delay",s.HoverDetailDelayMs,200,1200,v=>s.HoverDetailDelayMs=(int)v,"ms",10);
        AddSlider(timing,"Swipe distance",s.SwipeDistance,24,100,v=>s.SwipeDistance=v,"px");
        foreach(var row in timing.Children.OfType<FrameworkElement>())row.Margin=new(0,8,0,8);
        var header=new StackPanel{Orientation=Orientation.Horizontal};
        header.Children.Add(UI.Caption("More¦timing",13,SettingsTheme.Bone));
        var hint=UI.Text("",12,SettingsTheme.Quiet);hint.Margin=new(10,0,0,0);header.Children.Add(hint);
        void Hint()=>hint.Text=Localization.Format("hover time {0} ms",Draft.HoverDelayMs);
        Hint();
        var more=new Expander{Header=header,Content=timing,Foreground=SettingsTheme.Bone,Margin=new(0,2,0,2)};
        UI.LocalizedName(more,"Hover timing");
        // The simple view keeps rare rows behind one quiet line; search still opens them.
        var rare=UI.CaptionButton("3 rare settings are hidden · Show",()=>more.IsExpanded=true);
        rare.Background=Brushes.Transparent;rare.BorderThickness=new(0);rare.Padding=new(2,4,8,4);rare.HorizontalAlignment=HorizontalAlignment.Left;rare.Foreground=SettingsTheme.Quiet;
        void Rare(bool hidden){rare.Visibility=hidden?Visibility.Visible:Visibility.Collapsed;more.Visibility=hidden?Visibility.Collapsed:Visibility.Visible;}
        Rare(!s.SettingsShowAll);
        more.Expanded+=(_,args)=>{if(ReferenceEquals(args.Source,more))Rare(false);};
        foreach(var slider in SettingTree(timing).OfType<Slider>())slider.ValueChanged+=(_,_)=>Hint();
        var card=PageCard(null,
            CardBlock("Hovering","",GestureGrid(
                GestureCard(SettingsGestureArt.Motion.Hover,"Point at the island","a short look without opening",GestureSwitch("Preview on hover",s.HoverPeek,v=>s.HoverPeek=v)),
                GestureCard(SettingsGestureArt.Motion.Dwell,"Keep the pointer there","first in short, then in detail",GestureSwitch("Two-stage reveal",s.TwoStageHover,v=>s.TwoStageHover=v)))),
            CardRow(new StackPanel{Children={rare,more}}));
        return [card];
    }

    // ---- Shortcuts

    private static string ShortcutText(string modifiers,string key)=>modifiers.Replace("+"," + ")+" + "+key;

    private static StackPanel KeyCaps(IEnumerable<string> keys,bool taken=false)
    {
        var line=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        var all=keys.ToArray();
        for(int i=0;i<all.Length;i++)
        {
            bool bad=taken&&i==all.Length-1&&!Accessibility.HighContrast;
            var name=UI.Text(all[i],12,bad?UI.Brush(MayFinderAppearance.Light?"#8C2F27":"#FFC8BE"):SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.HorizontalAlignment=HorizontalAlignment.Center;
            var cap=new Border{Child=name,MinWidth=30,MinHeight=28,Padding=new(9,3,9,4),CornerRadius=new(8),Margin=new(i==0?0:6,0,0,0),BorderThickness=new(1,1,1,2),
                Background=bad?UI.Brush(MayFinderAppearance.Light?"#F6D9D5":"#5A2824"):SettingsTheme.CardRaised,BorderBrush=bad?UI.Brush("#E86058"):SettingsTheme.Line};
            MayFinderAppearance.Preserve(cap);MayFinderAppearance.Preserve(name);
            line.Children.Add(cap);
        }
        return line;
    }

    // Who already uses a combination; the settings shortcut counts too, although it would give way.
    private string? ShortcutOwner(string own,string modifiers,string key)
    {
        if(modifiers==SettingsHotkey.Modifiers&&key==SettingsHotkey.Key)return Localization.Text("Open settings");
        var other=HotkeyPolicy.Bindings(Draft).FirstOrDefault(item=>item.Id!=own&&item.Enabled&&item.Modifiers==modifiers&&item.Key==key);
        return other.Id==null?null:Localization.Text(ShortcutSetting(other.Id).Title);
    }

    private UIElement[] KeyCards()
    {
        var s=Draft;
        var conflicts=new StackPanel();
        Border keys=null!;
        void Greyed()=>Depend(keys,s.HotkeyEnabled,"Shortcut that opens the island","Controls","Global hotkey","Enable open / close hotkey");
        var enabled=GestureSwitch("Enable open / close hotkey",s.HotkeyEnabled,v=>{s.HotkeyEnabled=v;Conflicts();Greyed();});
        var (change,recorderRow)=KeyRecorder("Panel","Hotkey key",()=>s.HotkeyModifiers+"+"+s.HotkeyKey,(modifiers,key)=>{s.HotkeyModifiers=modifiers;s.HotkeyKey=key;Save();Conflicts();});

        void Conflicts()
        {
            conflicts.Children.Clear();
            var clashes=HotkeyPolicy.Bindings(Draft).Where(item=>item.Enabled).GroupBy(item=>(item.Modifiers,item.Key)).Where(group=>group.Count()>1).ToArray();
            if(clashes.Length==0)
            {
                var calm=UI.Caption("Every MayBi shortcut is different.",13,SettingsTheme.Quiet);calm.Margin=new(0,2,0,2);
                conflicts.Children.Add(calm);return;
            }
            foreach(var clash in clashes)
            {
                var ids=clash.Select(item=>item.Id).ToArray();
                string target=ids.First(id=>id!="Panel");
                var place=ShortcutSetting(target);
                var title=UI.Text(Localization.Format("{0} is already taken",ShortcutText(clash.Key.Modifiers,clash.Key.Key)),13,Accessibility.HighContrast?SettingsTheme.Bone:UI.Brush(MayFinderAppearance.Light?"#8A3E14":"#FFC4A0"));title.FontWeight=FontWeights.SemiBold;
                var where=UI.Text(Localization.Format("“{0}” → “{1}”. Only one of them will work.",CategoryTitle(place.Category),Localization.Text(place.Title)),12,SettingsTheme.Quiet);where.Margin=new(0,3,0,0);
                var fix=PagePill("Change¦shortcut",()=>OpenSettingsSearchResult(place));
                var line=new DockPanel();DockPanel.SetDock(fix,Dock.Right);line.Children.Add(fix);line.Children.Add(new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={title,where}});
                var frame=new Border{Child=line,CornerRadius=new(12),BorderThickness=new(1),Padding=new(16,10,12,10),Margin=new(0,0,0,6),
                    BorderBrush=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#E68C5A"),Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(MayFinderAppearance.Light?"#FBE8DC":"#3A281E")};
                MayFinderAppearance.Preserve(frame);MayFinderAppearance.Preserve(title);
                conflicts.Children.Add(frame);
            }
        }
        Conflicts();
        keys=CardRow("Shortcut keys","Click the keys, then press the new ones.",change);Greyed();
        return
        [
            PageCard("Open the island",
                CardRow("Shortcut that opens the island","Opens or closes the panel from any program.",enabled),
                keys,
                recorderRow),
            PageCard("Settings window",
                CardRow("Open settings",SettingsHotkey.GivesWay(s)?"Your own shortcut uses these keys, so this one is off.":"From anywhere, with the cursor in the search field.",KeyCaps(["Ctrl","Alt","S"])),
                CardRow("All MayBi shortcuts","One page with every key and a search; combinations taken by Windows are marked.",PagePill("Open",()=>{shortcutListRequested=true;Navigate("Controls");settingsScroll.ScrollToTop();}))),
            PageCard("Conflicts",CardBlock("Shortcut check","One combination on two actions.",conflicts))
        ];
    }

    // One page with every MayBi key, its search and a mark on combinations that Windows did not give us.
    private void ShortcutListPage()
    {
        var back=PagePill("Back to Controls",()=>Navigate("Controls"));back.Margin=new(0,8,0,0);back.HorizontalAlignment=HorizontalAlignment.Left;
        var search=UI.Input("Find a shortcut","");search.MinHeight=36;
        var hint=UI.Caption("Find a shortcut",13,SettingsTheme.Quiet);hint.IsHitTestVisible=false;hint.Margin=new(14,0,0,0);hint.VerticalAlignment=VerticalAlignment.Center;
        search.TextChanged+=(_,_)=>hint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        var searchField=new Grid{Margin=new(0,2,0,8),Children={search,hint}};
        var lists=new StackPanel();
        bool Refused(string id)=>!app.DiagnosticMode&&id switch
        {
            "Panel"=>app.Settings.HotkeyEnabled&&!app.HotkeyStatus.StartsWith("Active",StringComparison.Ordinal),
            "Visibility"=>app.Settings.VisibilityHotkeyEnabled&&!app.VisibilityHotkeyStatus.StartsWith("Hide / show ·",StringComparison.Ordinal),
            "Tuck"=>app.Settings.TuckHotkeyEnabled&&!app.TuckHotkeyStatus.StartsWith("Tuck / return",StringComparison.Ordinal),
            "WindowsTaskbar"=>app.Settings.WindowsTaskbarHideEnabled&&app.WindowsShell?.ShortcutRegistered!=true,
            "Library"=>app.Settings.MayDockLibraryHotkeyEnabled&&app.LibraryHotkey?.Registered!=true,
            "FocusDim"=>app.Settings.FocusDimHotkeyEnabled&&app.FocusDim?.HotkeyStatus!="Windows registered this shortcut.",
            _=>app.OpenSettingsHotkey?.Registered!=true&&!SettingsHotkey.GivesWay(app.Settings)
        };
        void Fill()
        {
            lists.Children.Clear();
            string query=search.Text.Trim();
            void Card(string title,IEnumerable<(string Name,string Keys,string Id,bool On)> items)
            {
                var rows=items.Where(item=>query.Length==0||(Localization.Text(item.Name)+" "+item.Keys+" "+item.Keys.Replace(" ","")).Contains(query,StringComparison.CurrentCultureIgnoreCase)).Select(item=>
                {
                    var right=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
                    var keys=KeyCaps(item.Keys.Split(" + "),item.On&&Refused(item.Id)&&item.Id.Length>0);keys.Opacity=item.On?1:.45;right.Children.Add(keys);
                    if(item.Id.Length>0&&item.Id!="Settings")
                    {
                        var open=PagePill("Change¦shortcut",()=>OpenSettingsSearchResult(ShortcutSetting(item.Id)));open.Margin=new(12,0,0,0);right.Children.Add(open);
                    }
                    string note=item.Id.Length==0?"":!item.On?"Shortcut is off.":Refused(item.Id)?"Windows or another program already uses this combination.":"";
                    return (UIElement)CardRow(item.Name,note,right,false);
                }).ToArray();
                if(rows.Length>0)lists.Children.Add(PageCard(title,rows));
            }
            Card("From anywhere",HotkeyPolicy.Bindings(Draft).Select(item=>(ShortcutSetting(item.Id).Title,ShortcutText(item.Modifiers,item.Key),item.Id,item.Enabled))
                .Append(("Open settings","Ctrl + Alt + S","Settings",!SettingsHotkey.GivesWay(Draft))));
            Card("In the open island",[("Commands","Ctrl + K","",true),("Next panel","Ctrl + Tab","",true),("Pause or play","Ctrl + Space","",true),("Choose the player","Ctrl + M","",true),("Back or close","Esc","",true)]);
            Card("In this window",[("Find a setting","Ctrl + K","",true),("Open a tab by its number","Ctrl + 1…9","",true)]);
            if(lists.Children.Count==0){var none=UI.Caption("Nothing found.",13,SettingsTheme.Quiet);none.Margin=new(4,10,0,0);lists.Children.Add(none);}
        }
        search.TextChanged+=(_,_)=>Fill();
        Fill();
        page.Children.Add(back);
        var heading=UI.Caption("All MayBi shortcuts",17,SettingsTheme.Bone);heading.FontWeight=FontWeights.SemiBold;heading.Margin=new(2,14,0,10);
        AutomationProperties.SetHeadingLevel(heading,AutomationHeadingLevel.Level2);
        page.Children.Add(heading);page.Children.Add(searchField);page.Children.Add(lists);
    }

    // ---- Try a gesture

    private FrameworkElement GestureTester()
    {
        var s=Draft;
        double width=Math.Clamp(s.Width,150,260),height=Math.Clamp(s.Height,26,44);
        var time=UI.Text(DateTime.Now.ToString(s.Clock24Hour?"HH:mm":"h:mm"),12,SettingEffectPreview.CapsuleInk(s,true));
        time.FontWeight=FontWeights.SemiBold;time.HorizontalAlignment=HorizontalAlignment.Left;time.Margin=new(28,0,0,0);
        var pet=new AssistantOrb{PreviewSettings=s,Character=s.PetCharacter,PreviewMode=true,Width=height*.72,Height=height*.72,ReduceMotion=true,IsHitTestVisible=false,
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,26,0)};
        var fill=Accessibility.HighContrast?SystemColors.WindowTextBrush:IslandPalette.CustomColors(s)?IslandPalette.Fill(s,true):MayFinderAppearance.Island;
        var island=new Grid{Width=width,Height=height,Background=fill,Clip=IslandGeometry.Create(width,height,Math.Min(s.Radius,height/2),true),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Cursor=Cursors.Hand,AllowDrop=true,Children={time,pet}};
        // The island is as dark as the field, so its real outline is drawn over it.
        island.Children.Add(new System.Windows.Shapes.Path{Data=IslandGeometry.Create(width,height,Math.Min(s.Radius,height/2),true),IsHitTestVisible=false,
            Stroke=Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.NeutralAccent,StrokeThickness=2,Opacity=.75});
        MayFinderAppearance.Preserve(island);MayFinderAppearance.Preserve(time);
        AutomationProperties.SetAutomationId(island,"gesture-tester-island");
        var ask=UI.Caption("Make a gesture over the island above: turn the wheel, press, point at it",12,SettingsTheme.Quiet);
        ask.HorizontalAlignment=HorizontalAlignment.Center;ask.TextAlignment=TextAlignment.Center;ask.Margin=new(0,12,0,8);
        var fired=UI.Caption("Waiting for a gesture",12,SettingsTheme.NeutralAccent);fired.FontWeight=FontWeights.SemiBold;fired.HorizontalAlignment=HorizontalAlignment.Center;Accessibility.Live(fired);
        MayFinderAppearance.Preserve(fired);
        var pill=new Border{Child=fired,CornerRadius=new(12),Padding=new(18,4,18,5),MinWidth=300,HorizontalAlignment=HorizontalAlignment.Center,Background=SettingsTheme.SelectionSurface};
        MayFinderAppearance.Preserve(pill);
        int volume=40;
        void Fired(string gesture,string result)=>fired.Text=Localization.Format("Worked: {0} → {1}",Localization.Text(gesture),result);

        var hover=new DispatcherTimer();var detail=new DispatcherTimer();
        hover.Tick+=(_,_)=>
        {
            hover.Stop();
            Fired("pointed at it",Localization.Text(s.HoverPeek?"a short look":"nothing¦gesture"));
            if(s.HoverPeek&&s.TwoStageHover){detail.Interval=TimeSpan.FromMilliseconds(s.HoverDetailDelayMs);detail.Start();}
        };
        detail.Tick+=(_,_)=>{detail.Stop();Fired("kept the pointer there",Localization.Text("the detailed look"));};
        void Still(){hover.Stop();detail.Stop();}
        island.MouseEnter+=(_,_)=>{hover.Interval=TimeSpan.FromMilliseconds(s.HoverDelayMs);hover.Start();};
        island.Unloaded+=(_,_)=>Still();
        island.PreviewMouseWheel+=(_,e)=>
        {
            e.Handled=true;Still();
            if(e.Delta==0)return;
            string turn=e.Delta>0?"wheel up":"wheel down";
            if(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)){Fired("Shift + wheel",Localization.Text(s.PanelSwipe?"the next panel":"nothing¦gesture"));return;}
            switch(s.WheelAction)
            {
                case "volume":volume=Math.Clamp(volume+Math.Sign(e.Delta)*s.VolumeStep,0,100);Fired(turn,Localization.Format("volume {0} %",volume));break;
                case "pages":Fired(turn,Localization.Text("the next tab¦gesture"));break;
                default:Fired(turn,Localization.Text("nothing¦gesture"));break;
            }
        };
        Point? grabbed=null;
        island.MouseDown+=(_,e)=>
        {
            Still();
            if(e.ChangedButton==MouseButton.Middle)
            {
                e.Handled=true;
                Fired("middle button",Localization.Text(s.MiddleAction switch{"toggle"=>"pause or play","microphone"=>"microphone on or off",_=>"nothing¦gesture"}));
            }
            else if(e.ChangedButton==MouseButton.Left){e.Handled=true;grabbed=e.GetPosition(island);island.CaptureMouse();}
        };
        island.MouseUp+=(_,e)=>
        {
            if(e.ChangedButton!=MouseButton.Left||grabbed is not {} from)return;
            e.Handled=true;grabbed=null;island.ReleaseMouseCapture();
            bool swiped=Math.Abs(e.GetPosition(island).X-from.X)>=s.SwipeDistance;
            if(swiped)Fired("swiped sideways",Localization.Text(s.PanelSwipe?"the next panel":"nothing¦gesture"));
            else Fired("clicked",Localization.Text("the island opens"));
        };
        island.LostMouseCapture+=(_,_)=>grabbed=null;
        // Files are only looked at, never taken.
        void Dragged(object _,DragEventArgs e)
        {
            e.Effects=DragDropEffects.None;e.Handled=true;Still();
            if(e.Data.GetDataPresent(DataFormats.FileDrop))Fired("dragged a file",Localization.Text(s.DropReveal?"the shelf on the island":"nothing¦gesture"));
        }
        island.DragEnter+=Dragged;island.DragOver+=Dragged;
        var field=new Border{Child=new StackPanel{Children={island,ask,pill}},CornerRadius=new(12),BorderThickness=new(1),BorderBrush=SettingsTheme.NeutralAccent,
            Background=SettingsTheme.Void,Padding=new(12,0,12,14)};
        MayFinderAppearance.Preserve(field);
        UI.LocalizedName(field,"Try a gesture");
        return field;
    }

    // ---- Parts of a page made of cards

    private sealed class GestureTile:Border
    {
        internal TextBlock Result=null!;
        internal StackPanel Line=null!;
    }

    private static GestureTile GestureCard(SettingsGestureArt.Motion motion,string action,string result,CheckBox? toggle=null)
    {
        var title=UI.Caption(action,14,SettingsTheme.Bone);title.FontWeight=FontWeights.SemiBold;
        var outcome=UI.Text(result.Length==0?"":"→ "+Localization.Text(result),12.5,SettingsTheme.NeutralAccent);outcome.FontWeight=FontWeights.Medium;outcome.Margin=new(0,4,0,0);
        MayFinderAppearance.Preserve(outcome);
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(14,0,0,0),Children={title,outcome}};
        var content=new DockPanel();
        var art=new SettingsGestureArt(motion);DockPanel.SetDock(art,Dock.Left);content.Children.Add(art);
        if(toggle!=null){toggle.VerticalAlignment=VerticalAlignment.Top;toggle.Margin=new(10,-4,0,0);DockPanel.SetDock(toggle,Dock.Right);content.Children.Add(toggle);}
        content.Children.Add(words);
        var tile=new GestureTile{Child=content,Result=outcome,Line=words,CornerRadius=new(18),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.CardRaised,Padding=new(14),MinHeight=102};
        MayFinderAppearance.Preserve(tile);
        return tile;
    }

    // Two cards side by side; one card keeps half the width, and a narrow window stacks them.
    private static Grid GestureGrid(params GestureTile[] tiles)
    {
        var grid=new Grid();
        bool? wide=null;
        void Arrange()
        {
            bool next=grid.ActualWidth<=0||grid.ActualWidth>=600*Accessibility.TextScale;
            if(wide==next)return;
            wide=next;
            grid.ColumnDefinitions.Clear();grid.RowDefinitions.Clear();
            grid.ColumnDefinitions.Add(new());if(next)grid.ColumnDefinitions.Add(new());
            for(int i=0;i<tiles.Length;i++)
            {
                int column=next?i%2:0,row=next?i/2:i;
                while(grid.RowDefinitions.Count<=row)grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
                Grid.SetColumn(tiles[i],column);Grid.SetRow(tiles[i],row);
                tiles[i].Margin=new(column==0?0:6,row==0?0:12,next&&column==0?6:0,0);
            }
        }
        foreach(var tile in tiles)grid.Children.Add(tile);
        Arrange();grid.SizeChanged+=(_,args)=>{if(args.WidthChanged)Arrange();};
        return grid;
    }

    // A bare switch: the card or row beside it carries the name.
    private CheckBox GestureSwitch(string name,bool value,Action<bool> change)
    {
        var toggle=new CheckBox{IsChecked=value,VerticalAlignment=VerticalAlignment.Center,MinHeight=32};
        UI.LocalizedName(toggle,name);
        string help=SettingDescription(name);if(help.Length>0)toggle.ToolTip=Localization.Text(help);
        void Changed(object _,RoutedEventArgs args){change(toggle.IsChecked==true);Save();}
        toggle.Checked+=Changed;toggle.Unchecked+=Changed;
        return toggle;
    }

    private ComboBox GestureChoice(string name,string[] labels,string[] values,string selected,Action<string> change)
    {
        var choice=new ComboBox{ItemTemplate=Localization.OptionTemplate,ItemsSource=labels,SelectedIndex=Math.Max(0,Array.IndexOf(values,selected)),
            HorizontalAlignment=HorizontalAlignment.Left,MinWidth=150,MinHeight=30,FontSize=12,Margin=new(0,8,0,0)};
        UI.LocalizedName(choice,name);
        choice.SelectionChanged+=(_,_)=>{if(choice.SelectedIndex<0)return;change(values[choice.SelectedIndex]);Save();};
        return choice;
    }

    // A pill that reads as a button on a card of the same tone.
    private static Button Faced(Button button)
    {
        button.Background=SettingsTheme.ButtonFace;button.BorderBrush=SettingsTheme.ButtonEdge;button.HorizontalAlignment=HorizontalAlignment.Left;button.Margin=new(0,6,0,0);
        return button;
    }

    private static Button PagePill(string caption,Action action)
    {
        var button=UI.CaptionButton(caption,action);
        button.Padding=new(16,6,16,7);button.MinHeight=34;button.Tag=new CornerRadius(10);button.VerticalAlignment=VerticalAlignment.Center;
        button.Background=SettingsTheme.CardRaised;button.BorderBrush=SettingsTheme.Line;button.BorderThickness=new(1);button.Foreground=SettingsTheme.Bone;button.FontWeight=FontWeights.SemiBold;button.Cursor=Cursors.Hand;
        MayFinderAppearance.Preserve(button);
        return button;
    }

    // A card groups rows by meaning under a short heading in the accent colour; a hairline parts the rows.
    private static readonly object PageCardBody=new();
    // The mockups space these capitals out; WPF has no tracking, so each letter is nudged.
    // Call it again after the words change: the nudges are tied to the letters they were made for.
    private static void SpaceCapitals(TextBlock heading)
    {
        var spacing=new TextEffectCollection();
        for(int letter=1;letter<heading.Text.Length;letter++)spacing.Add(new TextEffect(new TranslateTransform(letter*.7,0),null,null,letter,1));
        heading.TextEffects=spacing;
    }
    internal static Border PageCard(string? title,params UIElement[] rows)
    {
        var body=new StackPanel{Tag=PageCardBody};
        if(title!=null)
        {
            var heading=UI.Text(Localization.Text(title).ToUpper(System.Globalization.CultureInfo.CurrentCulture),11,SettingsTheme.NeutralAccent);
            heading.FontWeight=FontWeights.SemiBold;heading.Margin=new(2,2,0,6);
            AutomationProperties.SetName(heading,Localization.Text(title));AutomationProperties.SetHeadingLevel(heading,AutomationHeadingLevel.Level2);
            MayFinderAppearance.Preserve(heading);
            SpaceCapitals(heading);
            body.Children.Add(heading);
        }
        for(int i=0;i<rows.Length;i++)
        {
            if(i>0&&rows[i] is FrameworkElement row)
            {
                var line=new Border{Height=1,Margin=new(RowTextInset+2,2,0,2),Background=SettingsTheme.LineSoft,IsHitTestVisible=false};
                MayFinderAppearance.Preserve(line);
                line.SetBinding(VisibilityProperty,new System.Windows.Data.Binding(nameof(Visibility)){Source=row});
                // A note belongs to the row above it.
                if(row is not TextBlock)body.Children.Add(line);
            }
            body.Children.Add(rows[i]);
        }
        var card=new Border{Child=body,CornerRadius=new(18),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.Card,Padding=new(16,12,16,12),Margin=new(0,8,0,8)};
        MayFinderAppearance.Preserve(card);
        return card;
    }

    // Loose rows gathered in a panel move into a card of their own. The card parts them with its
    // hairlines, so the line a loose row draws under itself is put away, and a note stays with its row.
    private static Border RowsCard(Panel rows)
    {
        var all=new UIElement[rows.Children.Count];rows.Children.CopyTo(all,0);rows.Children.Clear();
        var card=PageCard(null,all);
        static void Put(DependencyObject node)
        {
            if(node is Border {Height:1,VerticalAlignment:VerticalAlignment.Bottom} line)line.Visibility=Visibility.Collapsed;
            foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())Put(child);
        }
        card.Loaded+=(_,_)=>card.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle,()=>Put(card));
        return card;
    }

    internal static Border CardRow(UIElement content)=>new(){Child=content,Padding=new(2,10,0,10),Background=Brushes.Transparent};

    private static Border CardRow(string name,string help,FrameworkElement control,bool badge=true)
    {
        var heading=RowHeading(badge?RowBadge(name):new Border(),RowTitle(name),help);
        if(!badge)heading.ColumnDefinitions[0].Width=new GridLength(2);
        return CardRow(RowLayout(heading,control));
    }

    // A named row whose content takes the width under the name.
    private static Border CardBlock(string name,string help,FrameworkElement content)
    {
        content.Margin=new(RowTextInset,12,0,2);
        return CardRow(new StackPanel{Children={RowHeading(RowBadge(name),RowTitle(name),help),content}});
    }

    private static TextBlock CardNote(string text)
    {
        var note=UI.Caption(text,12,SettingsTheme.Quiet);
        note.TextWrapping=TextWrapping.Wrap;note.Margin=new(RowTextInset+2,2,0,8);note.MaxWidth=680;note.HorizontalAlignment=HorizontalAlignment.Left;
        return note;
    }
}
