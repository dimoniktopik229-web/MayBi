using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Windows.Devices.Radios;
using Forms=System.Windows.Forms;

namespace MayBi;

// The search beside Start, in a window of its own. It grows from its icon exactly as Start does and is as tall as its answers.
internal sealed class QuickFindWindow:StableWindow
{
    internal const double PaneWidth=480,Tallest=700,Radius=26,Pad=14,FooterHeight=36;
    private readonly App app;
    private readonly bool diagnostic;
    private readonly RunDialogHistory past;
    private readonly MayFinderSystem system;
    private readonly Grid root=new();
    private readonly System.Windows.Shapes.Path skin=new(){IsHitTestVisible=false};
    private readonly Border body=new(){HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Width=PaneWidth};
    private readonly MatrixTransform growth=new();
    private readonly TextBox field;
    private readonly StackPanel answers=new(){Margin=new(Pad,8,Pad,10)};
    private readonly List<(Button Button,Border Plate,FrameworkElement? Key,FindRow Row,Action Run)> rows=[];
    private TextBlock hint=null!;
    private Button clear=null!;
    private StartDockLayout.Frame frame;
    private string edge="Bottom",monitor="",filter=QuickFind.All,filesFor="",filesNote="",drawnFor="";
    private Rect work,icon=Rect.Empty;
    private double scale=1;
    private Geometry contour=Geometry.Empty;
    private OutsideClick? outside;
    private CancellationTokenSource? request;
    private StartSearchSources sources;
    private IReadOnlyList<DockWindow> windows=[];
    private IReadOnlyList<InstalledApp> installed=[];
    private string[] files=[];
    private ClipItem[] copied=[];
    // The question put to May Ai here; its answer takes the place of the found rows until the text changes.
    private Answer? answer;
    private sealed record Answer(string Question,string? Text=null,bool Failed=false);
    private int selected=-1,opening;
    // Files and programs answer a moment later. A row the person chose stays chosen then; otherwise the first one is, as in Start.
    private bool chosen;
    private bool opened,disposed,fromDock;
    private string lookBefore="Glass";
    private IntPtr hwnd,previous;

    private static readonly DependencyProperty ProgressProperty=DependencyProperty.Register("FindProgress",typeof(double),typeof(QuickFindWindow),new PropertyMetadata(0d,(d,_)=>((QuickFindWindow)d).Paint()));
    private static readonly DependencyProperty TallProperty=DependencyProperty.Register("FindTall",typeof(double),typeof(QuickFindWindow),new PropertyMetadata(200d,(d,_)=>((QuickFindWindow)d).Paint()));
    internal bool IsOpen=>opened;
    // The magnifier it grew from is marked while the search is open.
    internal event Action? OpenChanged;
    internal Geometry Contour=>contour;
    internal TextBox Field=>field;
    internal IEnumerable<FindRow> Shown=>rows.Select(r=>r.Row);
    internal int Chosen=>selected;
    // Rows appear and slide under a resting pointer. Only a pointer that really moved may take the mark from the first answer.
    private Point? pointer;
    private bool PointerMoved(Point at){bool moved=pointer is {} last&&last!=at;pointer=at;return moved;}
    internal bool HoldsDock(string screen)=>opened&&fromDock&&monitor==screen;

    internal QuickFindWindow(App app,bool diagnostic=false)
    {
        this.app=app;this.diagnostic=diagnostic;system=new(diagnostic,app.Settings);past=new(diagnostic?null:app.Store.DirectoryPath,file:"find-history.local.json");
        Title=Localization.Text("Search");AutomationProperties.SetAutomationId(this,"quick-find-window");
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;
        WindowStartupLocation=WindowStartupLocation.Manual;FontFamily=StartCards.Font;
        MayFinderGlass.Attach(this,0,()=>contour,scaleBackdropWithThemeOpacity:false);MayFinderGlass.Blur(this,app.Settings.StartBackdropBlur);
        field=new TextBox{MaxLength=200,Background=Brushes.Transparent,BorderThickness=new(0),Padding=new(0),FocusVisualStyle=null,VerticalContentAlignment=VerticalAlignment.Center,FontFamily=StartCards.Font,FontSize=15.5,FontWeight=FontWeights.Medium};
        UI.LocalizedName(field,"What to find?¦find");AutomationProperties.SetAutomationId(field,"quick-find-text");
        field.TextChanged+=(_,_)=>{answer=null;chosen=false;Render();Ask();};
        body.RenderTransform=growth;root.Children.Add(skin);root.Children.Add(body);Content=root;
        PreviewKeyDown+=Keys;
        Deactivated+=(_,_)=>{if(!diagnostic&&opened)Collapse(false);};
        Closing+=(_,e)=>{if(!disposed&&!app.Quitting){e.Cancel=true;Collapse(true);}};
        SourceInitialized+=(_,_)=>{hwnd=new WindowInteropHelper(this).Handle;Native.SetWindowLong(hwnd,-20,Native.GetWindowLong(hwnd,-20)|0x80);HwndSource.FromHwnd(hwnd)?.AddHook(Message);};
        app.SettingsChanged+=Restyle;
    }
    private IntPtr Message(IntPtr window,int message,IntPtr wparam,IntPtr lparam,ref bool handled)
    {
        if(message==0x84){long packed=lparam.ToInt64();if(!contour.FillContains(PointFromScreen(new((short)(packed&0xffff),(short)((packed>>16)&0xffff))))){handled=true;return new(-1);}}
        return IntPtr.Zero;
    }

    // ---- Opening and closing

    internal void Toggle(StartDockAnchor? anchor){if(opened)Collapse(true);else Open(anchor);}
    internal void Open(StartDockAnchor? anchor,bool activate=true)
    {
        if(disposed||opened)return;pointer=null;app.StartMenu?.Collapse();app.MayFinder?.HidePanel();
        bool finder=MayFinderLayout.StartHere(app.Settings);
        var screen=Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==anchor?.Monitor)??Native.ChooseScreen(app.Settings);
        fromDock=!finder;edge=anchor?.Edge??(finder?"Top":app.Settings.MayDockEdge);monitor=screen.DeviceName;icon=anchor?.Icon??Rect.Empty;
        var area=screen.WorkingArea;work=new(area.X,area.Y,area.Width,area.Height);scale=Native.Scale(screen);
        frame=StartDockLayout.Place(work,scale,anchor,edge,size:new(PaneWidth,Tallest),lead:finder?68:null);
        previous=activate?VisibilityCoordinator.For(app).WindowInFront():IntPtr.Zero;opened=true;answer=null;filter=QuickFind.All;filesFor=filesNote="";files=[];
        Width=frame.Window.Width;Height=frame.Window.Height;body.Width=frame.Pane.Width;
        Dress();if(field.Text.Length>0)field.Clear();else Render();
        Left=work.X/scale+frame.Window.X;Top=work.Y/scale+frame.Window.Y;
        if(!IsVisible)Show();Place();
        outside?.Dispose();outside=diagnostic?null:new OutsideClick(this,()=>Collapse(false),p=>contour.FillContains(p),additionalScreenArea:p=>!icon.IsEmpty&&icon.Contains(p));
        if(activate){Activate();if(!diagnostic&&Native.GetForegroundWindow()!=hwnd)RunKeyHook.BringForward(hwnd);field.Focus();}
        app.DesktopDock?.RefreshAfterAction();OpenChanged?.Invoke();int round=++opening;
        Run(ProgressProperty,1,StartDockLayout.OpenMs);
        if(!diagnostic){sources=StartSearchSources.Of(app.Settings);_=ReadWindows(round);_=ReadApps(round);_=ReadSettings(round);}
    }
    internal void Collapse(bool restore)
    {
        if(!opened)return;opened=false;opening++;Cancel();outside?.Dispose();outside=null;body.IsHitTestVisible=false;
        Run(ProgressProperty,0,220,()=>{if(!opened&&IsVisible)Hide();});
        // Only return the focus when it is still ours, never after the person went elsewhere.
        if(restore&&hwnd!=IntPtr.Zero&&Native.GetForegroundWindow()==hwnd&&previous!=IntPtr.Zero&&Native.IsWindowVisible(previous))RunKeyHook.BringForward(previous);
        previous=IntPtr.Zero;app.DesktopDock?.RefreshAfterAction();OpenChanged?.Invoke();
    }
    internal void DisposeWindow(){if(disposed)return;disposed=true;opened=false;Cancel();outside?.Dispose();app.SettingsChanged-=Restyle;BeginAnimation(ProgressProperty,null);BeginAnimation(TallProperty,null);Close();}
    private void Place()
    {
        if(hwnd!=IntPtr.Zero)Native.SetWindowPos(hwnd,new IntPtr(-1),(int)Math.Round(work.X+frame.Window.X*scale),(int)Math.Round(work.Y+frame.Window.Y*scale),(int)Math.Ceiling(frame.Window.Width*scale),(int)Math.Ceiling(frame.Window.Height*scale),0x10);
    }
    private void Run(DependencyProperty property,double value,double ms,Action? done=null)
    {
        double now=(double)GetValue(property);SetValue(property,value);BeginAnimation(property,null);
        if(!Motion.Enabled||Math.Abs(now-value)<.001){done?.Invoke();return;}
        var animation=new DoubleAnimation(now,value,TimeSpan.FromMilliseconds(ms)){EasingFunction=new QuarticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
        StartMotion.Pace(animation);if(done!=null)animation.Completed+=(_,_)=>done();BeginAnimation(property,animation);
    }
    // The pane keeps to the side of its icon, so it is the far edge that moves as the answers change.
    private void Paint()
    {
        if(disposed||frame.Pane.Width<1)return;double p=(double)GetValue(ProgressProperty),tall=Math.Min((double)GetValue(TallProperty),frame.Pane.Height);
        var pane=new Rect(frame.Pane.X-frame.Window.X,frame.Pane.Y-frame.Window.Y+(edge=="Bottom"?frame.Pane.Height-tall:0),frame.Pane.Width,tall);
        var move=StartDockLayout.Growth(new(frame.Origin.X-frame.Window.X,frame.Origin.Y-frame.Window.Y),p,edge);
        Geometry shape=p<=0?new RectangleGeometry(new Rect(-20,-20,1,1)):new RectangleGeometry(pane,Radius,Radius,new MatrixTransform(move));shape.Freeze();
        skin.Data=shape;root.Clip=shape;contour=shape;MayFinderGlass.SetMaterialContour(this,shape);
        skin.Opacity=body.Opacity=Math.Clamp(p*1.7,0,1);MayFinderGlass.Opacity(this,skin.Opacity);MayFinderGlass.Shape(this);
        body.Margin=new(pane.X,pane.Y,0,0);body.Height=tall;
        var around=Matrix.Identity;around.Translate(pane.X,pane.Y);around.Append(move);around.Translate(-pane.X,-pane.Y);growth.Matrix=around;
        body.IsHitTestVisible=opened&&p>.9;
    }

    // ---- The pane

    private void Restyle()
    {
        if(disposed)return;MayFinderGlass.Blur(this,app.Settings.StartBackdropBlur);if(!opened)return;Dress();
        var now=StartSearchSources.Of(app.Settings);
        if(sources!=now&&!diagnostic){bool programs=now.Apps&&!sources.Apps;sources=now;Ask();if(programs)_=ReadApps(opening);}
        Render();
    }
    private void Dress()
    {
        var palette=MayFinderAppearance.Live;CornerStartVisual.Color(skin,palette);
        field.Foreground=palette.Ink;field.CaretBrush=StartCards.AccentInk(palette);field.SelectionBrush=StartCards.Accent();field.SelectionOpacity=.35;
        (field.Parent as Panel)?.Children.Remove(field);(answers.Parent as ContentControl)?.SetCurrentValue(ContentControl.ContentProperty,null);
        var line=new DockPanel();var glass=StartLineIcons.Fixed("search",19,palette.Ink);glass.Margin=new(13,0,10,0);glass.VerticalAlignment=VerticalAlignment.Center;glass.IsHitTestVisible=false;line.Children.Add(glass);
        clear=UI.CaptionButton("Clear search",()=>{field.Clear();field.Focus();});clear.Content=StartLineIcons.Fixed("close",15,StartCards.Muted(palette));clear.Background=Brushes.Transparent;clear.BorderThickness=new(0);
        clear.Width=clear.Height=34;clear.MinWidth=clear.MinHeight=0;clear.Padding=new(0);clear.Margin=new(0,0,5,0);clear.Tag=new CornerRadius(17);DockPanel.SetDock(clear,Dock.Right);line.Children.Add(clear);
        hint=StartCards.Text(Localization.Text("What to find?¦find"),15.5,StartCards.Muted(palette));hint.IsHitTestVisible=false;hint.VerticalAlignment=VerticalAlignment.Center;hint.Margin=new(3,0,0,0);
        line.Children.Add(new Grid{Children={field,hint}});
        var pill=new Border{Child=line,Height=42,CornerRadius=new(21),Margin=new(Pad,Pad,Pad,0),Background=StartCards.Chip(palette),BorderBrush=StartCards.Line(palette),BorderThickness=new(1),Cursor=Cursors.IBeam};
        pill.MouseLeftButtonDown+=(_,_)=>field.Focus();
        var pane=new DockPanel();DockPanel.SetDock(pill,Dock.Top);pane.Children.Add(pill);
        var footer=Footer(palette);DockPanel.SetDock(footer,Dock.Bottom);pane.Children.Add(footer);
        pane.Children.Add(new ScrollViewer{Content=answers,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false});
        body.Child=pane;StartCards.TextElementFont(body);MayFinderAppearance.Preserve(body);
    }
    private Border Footer(MayFinderAppearance.Palette palette)
    {
        var line=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
        void Hint(string key,string words)
        {
            var cap=KeyCap(key,palette);cap.Margin=new(0,0,6,0);line.Children.Add(cap);
            var label=StartCards.Text(Localization.Text(words),11.5,StartCards.Muted(palette));label.Margin=new(0,0,13,0);label.VerticalAlignment=VerticalAlignment.Center;line.Children.Add(label);
        }
        Hint("↑↓","choose");Hint("Enter","open it");if(app.Settings.StartSearchWeb)Hint("Ctrl+Enter","on the internet¦find");Hint("Esc","close it");
        return new(){Height=FooterHeight,Padding=new(Pad+4,0,Pad,0),Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(palette.Light?"#121B2430":"#2E000000"),
            Child=new Viewbox{Child=line,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left}};
    }
    private static Border KeyCap(string text,MayFinderAppearance.Palette palette)=>new()
    {
        Height=19,Padding=new(5.5,0,5.5,0),CornerRadius=new(6),Background=StartCards.Raised(palette),VerticalAlignment=VerticalAlignment.Center,
        Child=new TextBlock{Text=text,FontSize=11.5,FontWeight=FontWeights.SemiBold,Foreground=palette.Ink,VerticalAlignment=VerticalAlignment.Center}
    };

    private IReadOnlyList<ClipItem> Clips=>!app.Settings.StartSearchClips?[]:diagnostic?copied:app.Productivity.ClipboardEnabled?app.Productivity.Clips:[];
    private void Render()
    {
        if(answer!=null){ShowAnswer();return;}
        if(body.Child==null)return;var palette=MayFinderAppearance.Live;string text=field.Text.Trim();
        hint.Visibility=field.Text.Length==0?Visibility.Visible:Visibility.Collapsed;clear.Visibility=field.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
        // Late answers to the same words keep the marked row; new words begin at the first answer again.
        var held=chosen&&text==drawnFor&&selected>=0&&selected<rows.Count?rows[selected].Row:null;drawnFor=text;
        answers.Children.Clear();rows.Clear();
        if(text.Length==0)
        {
            if(past.Entries.Count>0)
            {
                Heading("You searched for¦find");var chips=Chips();
                foreach(var entry in past.Entries.Take(QuickFind.Remembered)){string words=entry.Text;var chip=Chip(words,false,()=>{field.Text=words;field.CaretIndex=words.Length;field.Focus();},palette);
                    var forget=new MenuItem{Header=Localization.Text("Clear history")};forget.Click+=(_,_)=>{past.Update(null);Render();};chip.ContextMenu=new(){Items={forget}};chips.Children.Add(chip);}
            }
            var open=QuickFind.Open(windows);if(open.Length>0){Heading("Open now¦find");foreach(var row in open)Add(row,"");}
            var copied=QuickFind.Copied(Clips);if(copied.Length>0){Heading("You copied¦find");foreach(var row in copied)Add(row,"");}
        }
        else
        {
            var chips=Chips();
            foreach(string id in QuickFind.Filters)
            {
                string chosen=id;var chip=Chip(Localization.Text(id),filter==id,()=>{filter=chosen;Render();field.Focus();},palette);
                AutomationProperties.SetAutomationId(chip,"quick-find-"+id);AutomationProperties.SetItemStatus(chip,filter==id?Localization.Text("Selected"):"");chips.Children.Add(chip);
            }
            var groups=QuickFind.Find(text,filter,app.Settings,windows,installed,!app.Settings.StartSearchEverything?[]:filesFor==text?files:diagnostic?[]:StartFileSearch.Near(text),Clips,diagnostic?null:most=>WindowsSettingsSearch.Find(text,most),diagnostic?null:RunSuggestions.Where);
            foreach(var group in groups){Heading(group.Title);foreach(var row in group.Rows)Add(row,text);}
            if(filter==QuickFind.Files&&groups.Length==0&&(!app.Settings.StartSearchEverything||filesNote.Length>0))Note(app.Settings.StartSearchEverything?Localization.Text(filesNote):Localization.Text("File search needs Everything. Apps, settings and MayBi actions remain available."));
            else if(groups.Length==0)Note(Localization.Text("Nothing here. Look in “All”¦find"));
        }
        int keep=held==null?-1:rows.FindIndex(r=>r.Row.Kind==held.Kind&&r.Row.Name==held.Name&&r.Row.Note==held.Note);
        Select(text.Length==0?-1:keep>=0?keep:rows.FindIndex(r=>r.Row.Target is not ("volume" or "brightness")));
        Fit();

        void Heading(string words)
        {
            var label=StartCards.Text(Localization.Text(words),12,StartCards.Muted(palette),FontWeights.SemiBold);label.Height=25;label.Padding=new(6,5,0,0);
            AutomationProperties.SetHeadingLevel(label,AutomationHeadingLevel.Level2);answers.Children.Add(label);
        }
        StackPanel Chips(){var line=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(2,3,0,9),ClipToBounds=true};answers.Children.Add(line);return line;}
        void Note(string words){var note=StartCards.Text(words,13,StartCards.Muted(palette));note.TextWrapping=TextWrapping.Wrap;note.Margin=new(6,10,6,12);answers.Children.Add(note);}
        void Add(FindRow row,string query)
        {
            var (button,plate,key)=row.Kind==FindKind.Action?ActionRow(row,palette):Row(row,query,palette);
            int index=rows.Count;rows.Add((button,plate,key,row,()=>Start(row)));button.MouseMove+=(_,e)=>{if(PointerMoved(button.PointToScreen(e.GetPosition(button)))&&index<rows.Count&&ReferenceEquals(rows[index].Button,button)){chosen=true;Select(index);}};
            answers.Children.Add(button);
        }
    }
    private static Button Chip(string words,bool on,Action press,MayFinderAppearance.Palette palette)
    {
        var label=StartCards.Text(words,12.5,on?StartCards.OnAccent():palette.Ink);label.MaxWidth=130;label.TextTrimming=TextTrimming.CharacterEllipsis;label.VerticalAlignment=VerticalAlignment.Center;
        var chip=StartCards.Plain(words,press,label,15);chip.Height=30;chip.Padding=new(12,0,12,0);chip.Margin=new(0,0,7,0);chip.Background=on?StartCards.Accent():StartCards.Chip(palette);MayFinderAppearance.Preserve(chip);return chip;
    }
    private (Button,Border,FrameworkElement?) Row(FindRow row,string query,MayFinderAppearance.Palette palette)
    {
        var tile=row.Kind switch
        {
            FindKind.Window=>StartCards.AppTile(((DockWindow)row.Target!).Shortcut,30,!diagnostic,palette),
            FindKind.App=>StartCards.AppTile((Shortcut)row.Target!,30,!diagnostic,palette),
            FindKind.WindowsSetting=>StartCards.AppTile(((WindowsSetting)row.Target!).Face,30,!diagnostic,palette),
            FindKind.File=>CornerStartWindow.SearchFileTile((string)row.Target!,30,!diagnostic,palette),
            FindKind.Clip=>StartCards.Tile("clipboard",StartCards.Gradient("#5FC0A8","#2B8A74"),30),
            FindKind.Ask=>StartCards.Tile("messages",StartCards.Gradient("#A08BFF","#6A4FD8"),30),
            FindKind.Web=>StartCards.Tile("search",StartCards.Gradient("#4AA3FF","#1F6FD6"),30),
            FindKind.Tool=>StartCards.Tile("grid",StartCards.Gradient("#AE8BFF","#7B55E0"),30),
            _=>StartCards.Tile("settings",StartCards.Gradient("#F79A63","#E0663A"),30)
        };
        tile.Margin=new(10,0,12,0);tile.VerticalAlignment=VerticalAlignment.Center;
        var key=KeyCap("Enter",palette);key.Margin=new(10,0,10,0);key.Visibility=Visibility.Hidden;DockPanel.SetDock(key,Dock.Right);
        var name=CornerStartWindow.Highlighted(row.Name,query,13.8,palette.Ink,StartCards.AccentInk(palette));var note=StartCards.Text(row.Note,12,StartCards.Muted(palette));
        foreach(var words in new[]{name,note}){words.TextWrapping=TextWrapping.NoWrap;words.TextTrimming=TextTrimming.CharacterEllipsis;}
        var words2=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={name}};if(row.Note.Length>0)words2.Children.Add(note);
        var plate=new Border{CornerRadius=new(14),Child=new DockPanel{Children={tile,key,words2}}};
        var button=StartCards.Plain(row.Name,()=>Start(row),plate,14);button.Template=StripChip.Bare();button.Height=46;button.Margin=new(0,0,0,1);button.FocusVisualStyle=null;AutomationProperties.SetHelpText(button,row.Note);if(row.Kind==FindKind.File)button.ToolTip=(string)row.Target!;
        button.GotKeyboardFocus+=(_,_)=>Select(rows.FindIndex(r=>ReferenceEquals(r.Button,button)));MayFinderAppearance.Preserve(button);return(button,plate,key);
    }

    // ---- "Do it now"

    private (Button,Border,FrameworkElement?) ActionRow(FindRow row,MayFinderAppearance.Palette palette)
    {
        string id=(string)row.Target!;var tile=new Border{Width=30,Height=30,CornerRadius=new(9),Background=StartCards.Accent(),Margin=new(10,0,12,0),VerticalAlignment=VerticalAlignment.Center,
            Child=MayFinderPanels.Symbol(id switch{"volume"=>"volume","brightness"=>"sun","bluetooth"=>"bluetooth","wifi"=>"wifi",_=>"moon"},18,StartCards.OnAccent())};
        var name=StartCards.Text(Localization.Text(row.Name),14,palette.Ink,FontWeights.SemiBold);name.VerticalAlignment=VerticalAlignment.Center;
        var control=new ContentControl{Focusable=false,VerticalAlignment=VerticalAlignment.Center,Margin=new(14,0,14,0)};bool slide=id is "volume" or "brightness";DockPanel.SetDock(control,Dock.Right);
        if(slide)control.Width=PaneWidth-2*Pad-160;
        var plate=new Border{CornerRadius=new(14),Child=new DockPanel{Children={tile,control,name}}};
        // A slider needs the pointer for itself, so its row is only a place to stand on; the row of a switch turns it.
        CheckBox? turn=null;
        var button=StartCards.Plain(Localization.Text(row.Name),()=>{if(turn is {IsEnabled:true}){turn.IsChecked=turn.IsChecked!=true;Turn(id,turn.IsChecked==true,turn);}},plate,14);button.Template=StripChip.Bare();button.Height=50;button.FocusVisualStyle=null;MayFinderAppearance.Preserve(button);
        if(id=="volume")Slide(app.Audio.Volume*100,app.Audio.Available||diagnostic,v=>{if(!diagnostic)app.Audio.SetVolume(v/100);});
        else if(id=="brightness")Later(()=>system.ReadBrightness(),r=>Slide(r.Value??0,r is {Supported:true,Value:not null},v=>_=system.SetBrightness(v,r.Display)));
        else if(id=="dark")Switch(app.Settings.MayFinderStyle=="Dark",true);
        else Later(()=>system.RadioInfo(id=="wifi"?RadioKind.WiFi:RadioKind.Bluetooth),r=>Switch(r.Enabled,r.CanChange));
        return(button,plate,null);

        void Slide(double value,bool can,Action<double> write)
        {
            if(!can){Missing();return;}
            var slider=MayFinderPanels.ControlSlider(value,write,new TextBlock(),Localization.Text(row.Name));
            // Louder at once, while the hand still moves; the screen follows when it lets go.
            if(id=="volume")slider.ValueChanged+=(_,e)=>write(e.NewValue);
            control.Content=slider;
        }
        void Switch(bool on,bool can)
        {
            if(!can){Missing();return;}
            turn=MayFinderPanels.CompactToggle(Localization.Text(row.Name),on,next=>Turn(id,next,turn!));turn.Resources["MayFinderSwitchOn"]=StartCards.Accent();control.Content=turn;
        }
        void Missing(){var words=StartCards.Text(Localization.Text("Unavailable"),12.5,StartCards.Muted(palette));words.HorizontalAlignment=HorizontalAlignment.Right;control.Content=words;}
        async void Later<T>(Func<Task<T>> read,Action<T> show){try{var value=await read();if(!disposed)show(value);}catch(Exception ex){app.Store.Log(ex);if(!disposed)Missing();}}
    }
    private async void Turn(string id,bool on,CheckBox turn)
    {
        if(id=="dark"){if(on)lookBefore=app.Settings.MayFinderStyle;app.Settings.MayFinderStyle=on?"Dark":lookBefore;app.ChangeSettings();return;}
        turn.IsEnabled=false;
        try
        {
            var kind=id=="wifi"?RadioKind.WiFi:RadioKind.Bluetooth;var result=await system.SetRadio(kind,on);
            if(!result.Success)app.Notify(Localization.Text(id=="wifi"?"Wi-Fi":"Bluetooth"),result.Message);
            // The switch shows what the adapter says, not what was asked.
            turn.IsChecked=(await system.RadioInfo(kind)).Enabled;
        }
        catch(Exception ex){app.Store.Log(ex);turn.IsChecked=!on;}
        finally{turn.IsEnabled=true;}
    }

    // ---- Choosing and starting

    private void Select(int index)
    {
        selected=index;var palette=MayFinderAppearance.Live;
        for(int i=0;i<rows.Count;i++){bool on=i==index;rows[i].Plate.Background=on?StartCards.Raised(palette):Brushes.Transparent;if(rows[i].Key is {} key)key.Visibility=on?Visibility.Visible:Visibility.Hidden;}
    }
    private void Keys(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Escape){e.Handled=true;Collapse(true);return;}
        if(!field.IsKeyboardFocusWithin)return;
        if(e.Key is Key.Down or Key.Up&&Keyboard.Modifiers==ModifierKeys.None&&rows.Count>0){e.Handled=chosen=true;Select(e.Key==Key.Down?Math.Min(selected+1,rows.Count-1):Math.Max(selected-1,0));rows[selected].Button.BringIntoView();}
        else if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control&&field.Text.Trim().Length>0&&app.Settings.StartSearchWeb){e.Handled=true;Start(new(FindKind.Web,field.Text.Trim(),""));}
        else if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;if(selected<0||selected>=rows.Count)return;if(rows[selected].Row.Kind==FindKind.Action)rows[selected].Button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));else rows[selected].Run();}
    }
    private void Start(FindRow row)
    {
        if(row.Kind==FindKind.Action)return;if(row.Kind==FindKind.Ask){past.Update(row.Name);AskMayAi(row.Name);return;}string text=field.Text.Trim();if(text.Length>0)past.Update(text);
        // A copied text goes back into the window the person came from.
        var home=previous;Collapse(row.Kind==FindKind.Clip);if(diagnostic)return;
        // Our window lets go of the focus first, then the chosen thing takes it.
        Dispatcher.BeginInvoke(async()=>
        {
            try
            {
                switch(row.Kind)
                {
                    case FindKind.Window:await DockWindowCatalog.SelectAsync((DockWindow)row.Target!,false,default);break;
                    case FindKind.App:await app.Open((Shortcut)row.Target!);break;
                    case FindKind.Clip:await Paste((ClipItem)row.Target!,home);break;
                    case FindKind.File:await app.Open(new(){Name=row.Name,Target=(string)row.Target!});break;
                    case FindKind.Setting:var found=(SettingsSearchItem)row.Target!;app.ShowSettings(found.Category);app.ActiveSettingsWindow?.OpenSettingsSearchResult(found);break;
                    case FindKind.WindowsSetting:await app.Launch(((WindowsSetting)row.Target!).Open);break;
                    case FindKind.Tool:if((string)row.Target! is "notifications")app.OpenNotifications();else app.OpenStartFeature((string)row.Target!);break;
                    default:await app.Launch(()=>StartWebSearch.Open(app.Settings,row.Name));break;
                }
            }
            catch(Exception ex){app.Store.Log(ex);app.Notify(Localization.Text("Could not open item"),ex.Message);}
        });
    }

    private async Task Paste(ClipItem clip,IntPtr home)
    {
        if(!app.Productivity.TryCopyClip(clip)){app.Notify(Localization.Text("Search"),Localization.Text("Could not copy. The clipboard may be busy; try again."));return;}
        for(int wait=0;wait<10&&home!=IntPtr.Zero&&Native.GetForegroundWindow()!=home;wait++)await Task.Delay(40);
        // Nowhere to put it: it stays copied, ready for the person's own Ctrl+V.
        if(home==IntPtr.Zero||Native.GetForegroundWindow()!=home||DockWindowCatalog.Desktop(home)){app.Notify(Localization.Text("Search"),Localization.Text("Copied."));return;}
        KeyChord.Press(0x11,0x56);
    }

    // ---- May Ai

    private async void AskMayAi(string question)
    {
        if(diagnostic)return;
        if(!app.Assistant.Options.Enabled||!app.Assistant.Setup.Chat.Configured){Collapse(false);app.ShowAssistantProviders();return;}
        answer=new(question);Render();
        var mine=answer;bool sent=false;string text="";
        try{sent=await app.Assistant.Send(question);text=sent?app.Assistant.Conversation.Messages.LastOrDefault(m=>m.Role=="assistant"&&!string.IsNullOrWhiteSpace(m.Text))?.Text??"":Localization.Text(app.Assistant.Status);}
        catch(Exception ex){app.Store.Log(ex);text=ex.Message;}
        if(disposed||!ReferenceEquals(answer,mine))return;answer=new(question,text,!sent);if(opened)Render();
    }
    private void ShowAnswer()
    {
        var palette=MayFinderAppearance.Live;var (question,text,failed)=answer!;answers.Children.Clear();rows.Clear();selected=-1;
        hint.Visibility=Visibility.Collapsed;clear.Visibility=Visibility.Visible;
        var asked=StartCards.Text(question,13,StartCards.Muted(palette));asked.TextWrapping=TextWrapping.Wrap;asked.Margin=new(6,8,6,8);answers.Children.Add(asked);
        var name=StartCards.Text(AssistantChatPresentation.AssistantName,13.5,palette.Ink,FontWeights.SemiBold);name.VerticalAlignment=VerticalAlignment.Center;name.Margin=new(8,0,0,0);
        answers.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Margin=new(4,0,0,0),Children={StartCards.Tile("messages",StartCards.Gradient("#A08BFF","#6A4FD8"),24),name}});
        if(text==null)
        {
            var dots=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(38,12,0,14),Height=8};UI.LocalizedName(dots,"Thinking…");
            for(int i=0;i<3;i++)
            {
                var dot=new System.Windows.Shapes.Ellipse{Width=6,Height=6,Fill=palette.Ink,Opacity=.5,Margin=new(0,0,5,0)};dots.Children.Add(dot);if(!Motion.Enabled)continue;
                var pulse=new DoubleAnimation(.3,.95,TimeSpan.FromMilliseconds(420)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,BeginTime=TimeSpan.FromMilliseconds(i*160)};StartMotion.Pace(pulse);dot.BeginAnimation(OpacityProperty,pulse);
            }
            answers.Children.Add(dots);
        }
        else
        {
            var words=StartCards.Text(text,14,palette.Ink);words.TextWrapping=TextWrapping.Wrap;words.TextTrimming=TextTrimming.None;words.LineHeight=22;words.Margin=new(36,6,8,12);AutomationProperties.SetLiveSetting(words,AutomationLiveSetting.Polite);answers.Children.Add(words);
            var line=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(34,0,0,8)};
            if(!failed)line.Children.Add(Pill("Copy",()=>{try{Clipboard.SetText(text);}catch(System.Runtime.InteropServices.COMException ex){app.Store.Log(ex);}}));
            line.Children.Add(Pill("Continue in the chat¦find",()=>{Collapse(false);app.ShowAssistant();}));answers.Children.Add(line);
        }
        Fit();
        Button Pill(string caption,Action press){var pill=Chip(Localization.Text(caption),false,press,palette);pill.Height=34;pill.Tag=new CornerRadius(12);pill.Padding=new(14,0,14,0);((TextBlock)pill.Content).MaxWidth=220;return pill;}
    }

    // ---- What there is to find

    private async Task ReadWindows(int round)
    {
        try
        {
            var found=await Task.Run(DockWindowCatalog.Read);if(round!=opening)return;windows=found;Render();
        }
        catch(Exception ex){if(!disposed)app.Store.Log(ex);}
    }
    private async Task ReadApps(int round)
    {
        try
        {
            await StartAppSearch.Load(SharedAppCatalog.Current,()=>app.Settings.StartSearchApps,
                found=>{if(round!=opening||SharedAppCatalog.Same(installed,found))return;installed=found;Render();},CancellationToken.None);
        }
        catch(Exception ex){if(!disposed)app.Store.Log(ex);}
    }
    private async Task ReadSettings(int round)
    {
        if(WindowsSettingsSearch.Warm() is not {IsCompleted:false} read)return;
        await read;if(round==opening&&opened&&!disposed&&field.Text.Trim().Length>0)Render();
    }
    private void Cancel(){var old=request;request=null;old?.Cancel();old?.Dispose();}
    private void Ask()
    {
        Cancel();string text=field.Text.Trim();if(!opened||diagnostic||text.Length<2||!app.Settings.StartSearchEverything)return;
        request=new();_=ReadFiles(text,request.Token);
    }
    private async Task ReadFiles(string text,CancellationToken token)
    {
        try
        {
            await Task.Delay(180,token);var found=await StartFileSearch.Find(app.Store.DirectoryPath,text,token);
            if(token.IsCancellationRequested||!opened||field.Text.Trim()!=text)return;filesFor=text;files=found.Paths;filesNote=found.Status;Render();
        }
        catch(OperationCanceledException){}
        catch(Exception ex){if(!disposed)app.Store.Log(ex);}
    }
    private void Fit()
    {
        if(frame.Pane.Width<1)return;answers.Measure(new(frame.Pane.Width,double.PositiveInfinity));
        double tall=Math.Min(frame.Pane.Height,Pad+42+answers.DesiredSize.Height+FooterHeight);
        if((double)GetValue(ProgressProperty)<.05){BeginAnimation(TallProperty,null);SetValue(TallProperty,tall);Paint();}else Run(TallProperty,tall,200);
    }
    internal void Fixture(DockWindow[] open,InstalledApp[] apps,string[] paths,params string[] searched)
    {
        if(!diagnostic)throw new InvalidOperationException("Search fixtures require isolated diagnostics.");
        windows=open;installed=apps;files=paths;filesFor=field.Text.Trim();foreach(string text in searched.Reverse())past.Update(text);Render();
    }
    internal void FixtureClips(params ClipItem[] clips){if(!diagnostic)throw new InvalidOperationException("Search fixtures require isolated diagnostics.");copied=clips;Render();}
    internal void FixtureAnswer(string question,string? text){if(!diagnostic)throw new InvalidOperationException("Search fixtures require isolated diagnostics.");answer=new(question,text);Render();}
    internal void FixtureType(string text,string kind=QuickFind.All){if(!diagnostic)throw new InvalidOperationException("Search fixtures require isolated diagnostics.");filter=kind;filesFor=text;field.Text=text;Render();}
}
