using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class SettingsWindow
{
    // Focus dimming: a small desktop where the light moves from window to window the way it will
    // on the real screen, then ordinary rows in cards.
    private FrameworkElement FocusDimSettings()
    {
        var s=Draft;
        var intro=CardNote("Everything except the window you work in fades into a soft shade. The taskbar, the island and menus stay bright. Turn it on with a shortcut, from the Focus page on the island, or let it follow your focus sessions.");
        var stage=new FocusDimPreview{Height=230};
        UI.LocalizedName(stage,"Focus dimming preview");
        var pill=new Border
        {
            CornerRadius=new(12),Padding=new(12,5,12,6),Margin=new(12),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,IsHitTestVisible=false,
            Background=new SolidColorBrush(Color.FromArgb(90,0,0,0)),BorderBrush=new SolidColorBrush(Color.FromArgb(46,255,255,255)),BorderThickness=new(.8),
            Child=new TextBlock{Text=SpacedTitle(Localization.Text("Focus")),FontFamily=SettingsTheme.Display,FontWeight=FontWeights.Bold,
                FontSize=10.5*Accessibility.TextScale,Foreground=Brushes.White}
        };
        var desktop=new Border
        {
            CornerRadius=new(14),Background=PreviewCardWallpaper,ClipToBounds=true,Margin=new(0,4,0,4),Child=new Grid{Children={stage,pill}}
        };

        // A border does not cut what is inside to its corners.
        desktop.SizeChanged+=(_,_)=>desktop.Clip=new RectangleGeometry(new Rect(0,0,desktop.ActualWidth,desktop.ActualHeight),14,14);
        void Preview()
        {
            stage.Shade=FocusDimPolicy.ShadeColor(s.FocusDimStyle,CursorController.Accent(s));
            stage.Strength=s.FocusDimStrength/100.0;
            stage.FadeMs=Math.Max(s.FocusDimFadeMs,120);
            stage.Opacity=s.FocusDimEnabled||s.FocusDimWithTimer?1:.7;
        }
        Border Switch(string name,bool value,Action<bool> change)=>CardRow(name,SettingDescription(name),GestureSwitch(name,value,change));
        var toggle=GestureSwitch("Dim everything except the active window",s.FocusDimEnabled,v=>{s.FocusDimEnabled=v;Preview();});
        AutomationProperties.SetAutomationId(toggle,nameof(Settings.FocusDimEnabled));

        // Shade color: chips with a dot of the real shade.
        var styles=new WrapPanel();UI.LocalizedName(styles,"Shade color");
        var styleChips=new List<(Button Button,string Id)>();
        void PaintStyles()
        {
            foreach(var (button,id) in styleChips)
            {
                bool on=id==s.FocusDimStyle;
                button.BorderBrush=on?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.NeutralAccent):SettingsTheme.Line;
                button.BorderThickness=new(on?1.6:.7);
                button.Background=on&&!Accessibility.HighContrast?SettingsTheme.CardRaised:Brushes.Transparent;
                AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
            }
        }
        foreach(var (id,title) in FocusDimPolicy.StyleTitles)
        {
            var shade=FocusDimPolicy.ShadeColor(id,CursorController.Accent(s));
            var dot=new Border{Width=14,Height=14,CornerRadius=new(7),Background=new SolidColorBrush(shade),BorderBrush=UI.Brush("#66FFFFFF"),BorderThickness=new(.8),Margin=new(0,0,7,0),VerticalAlignment=VerticalAlignment.Center};
            var text=UI.Caption(title,12,SettingsTheme.Quiet);MayFinderAppearance.Preserve(text);text.VerticalAlignment=VerticalAlignment.Center;
            var button=UI.CaptionButton(title,()=>{s.FocusDimStyle=id;PaintStyles();Preview();Save();});
            button.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={dot,text}};
            button.Padding=new(10,4,12,5);button.MinHeight=30;button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(15);
            AutomationProperties.SetAutomationId(button,"focus-dim-style-"+id);MayFinderAppearance.Preserve(button);
            styleChips.Add((button,id));styles.Children.Add(button);
        }
        var usual=new Settings();
        ComboBox Choice(string name,IEnumerable<string> values,string selected,Action<string> change)
        {
            var all=values.ToArray();var choice=GestureChoice(name,all,all,selected,change);
            choice.Margin=new(0);return choice;
        }

        var dim=new List<UIElement>
        {
            CardRow(desktop),intro,
            CardRow("Dim everything except the active window",SettingDescription("Dim everything except the active window"),toggle),
            CardBlock("Shade color","",styles),
            CardRow("Dimming strength","",TrackNumber("Dimming strength",nameof(Settings.FocusDimStrength),s.FocusDimStrength,10,90,usual.FocusDimStrength,"%",v=>{s.FocusDimStrength=(int)v;Preview();},5)),
            CardRow("Fade duration","",TrackNumber("Fade duration",nameof(Settings.FocusDimFadeMs),s.FocusDimFadeMs,0,800,usual.FocusDimFadeMs," ms",v=>{s.FocusDimFadeMs=(int)v;Preview();},20)),
            Switch("Dim other displays too",s.FocusDimAllDisplays,v=>s.FocusDimAllDisplays=v)
        };
        string reason=app.FocusDim?.PauseReason??"";
        if(app.FocusDim?.IsOn==true&&reason is "Game" or "Fullscreen")
            dim.Add(CardNote(reason=="Game"?"Paused now: a game is running.":"Paused now: an app fills the screen."));

        var root=new StackPanel{Children=
        {
            PageCard("Focus dimming",dim.ToArray()),
            PageCard("Keyboard shortcut¦dim",
                Switch("Switch dimming with a shortcut",s.FocusDimHotkeyEnabled,v=>s.FocusDimHotkeyEnabled=v),
                CardRow("Focus dimming shortcut modifiers","",Choice("Focus dimming shortcut modifiers",["Ctrl+Alt","Ctrl+Shift","Alt+Shift"],s.FocusDimHotkeyModifiers,v=>s.FocusDimHotkeyModifiers=v)),
                CardRow("Focus dimming shortcut key","",Choice("Focus dimming shortcut key",Enumerable.Range('A',26).Select(letter=>((char)letter).ToString()),s.FocusDimHotkeyKey,v=>s.FocusDimHotkeyKey=v)),
                CardRow(ShortcutPreview("FocusDim")),
                CardNote("Default: Ctrl+Alt+F. Pressing it during a focus session lifts the shade until the next session.")),
            PageCard("When to step aside",
                Switch("Pause dimming in full-screen apps",s.FocusDimPauseFullscreen,v=>s.FocusDimPauseFullscreen=v),
                Switch("Pause dimming during games and in Gaming mode",s.FocusDimPauseGames,v=>s.FocusDimPauseGames=v),
                Switch("Hide the shade from screenshots and screen sharing",s.FocusDimHideFromCapture,v=>s.FocusDimHideFromCapture=v))
        }};
        AutomationProperties.SetAutomationId(root,"focus-dim");
        PaintStyles();Preview();
        // The switch that follows the focus session stands on the page itself.
        stage.Loaded+=(_,_)=>Preview();
        return root;
    }
}

// A small desktop with three windows. The light moves between them every few seconds:
// a new shade fades in under the window that becomes active while the old one fades out,
// just like the real shade does.
internal sealed class FocusDimPreview:Canvas
{
    private readonly Border[] windows=new Border[3];
    private readonly Border[] shades=new Border[2];
    private readonly DispatcherTimer cycle=new(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(2.6)};
    private int active,shade;
    private Color color=Colors.Black;
    private double strength=.55;

    internal FocusDimPreview()
    {
        ClipToBounds=true;IsHitTestVisible=false;
        string[] tints=["#E6F4F6FA","#E61E2430","#E6EEF1F6"];
        string[] titles=["Notes","Music","Browser"];
        for(int i=0;i<windows.Length;i++)
        {
            var bar=new Border{Height=16,CornerRadius=new(8,8,0,0),Background=UI.Brush(i==1?"#FF2A3140":"#FFDDE2EA")};
            var dots=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(7,5,0,0)};
            foreach(string dotColor in new[]{"#FFFF5F57","#FFFEBC2E","#FF28C840"})dots.Children.Add(new Border{Width=6,Height=6,CornerRadius=new(3),Margin=new(0,0,4,0),Background=UI.Brush(dotColor)});
            bar.Child=dots;
            var lines=new StackPanel{Margin=new(10,8,10,8)};
            var label=UI.Caption(titles[i],10,i==1?Brushes.White:UI.Brush("#FF2A2F38"));label.FontWeight=FontWeights.SemiBold;lines.Children.Add(label);
            for(int line=0;line<4;line++)lines.Children.Add(new Border{Height=5,CornerRadius=new(2.5),Margin=new(0,6,line%2==0?18:44,0),Background=UI.Brush(i==1?"#40FFFFFF":"#262A3140")});
            var body=new DockPanel();DockPanel.SetDock(bar,Dock.Top);body.Children.Add(bar);body.Children.Add(lines);
            windows[i]=new Border{CornerRadius=new(8),Background=UI.Brush(tints[i]),Child=body,
                Effect=Accessibility.HighContrast?null:new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=14,ShadowDepth=3,Direction=270,Opacity=.35,Color=Colors.Black}};
            Children.Add(windows[i]);
        }
        for(int i=0;i<shades.Length;i++){shades[i]=new Border{Opacity=0};Children.Add(shades[i]);}
        SizeChanged+=(_,_)=>PlaceWindows();
        cycle.Tick+=(_,_)=>Move((active+1)%windows.Length);
        Loaded+=(_,_)=>{Move(0,true);cycle.Start();};
        Unloaded+=(_,_)=>cycle.Stop();
    }

    internal int FadeMs {get;set;}=260;
    internal Color Shade{set{color=value;Paint();}}
    internal double Strength{set{strength=value;Paint();}}

    private void Paint()
    {
        foreach(var item in shades)item.Background=new SolidColorBrush(color);
        var current=shades[shade];
        current.BeginAnimation(OpacityProperty,null);current.Opacity=strength;
    }

    private void PlaceWindows()
    {
        double w=ActualWidth,h=ActualHeight;
        if(w<20||h<20)return;
        (double X,double Y,double W,double H)[] frames=[(.07,.12,.46,.52),(.38,.30,.44,.50),(.18,.46,.52,.44)];
        for(int i=0;i<windows.Length;i++)
        {
            SetLeft(windows[i],w*frames[i].X);SetTop(windows[i],h*frames[i].Y);
            windows[i].Width=w*frames[i].W;windows[i].Height=h*frames[i].H;
        }
        foreach(var item in shades){item.Width=w;item.Height=h;}
    }

    private void Move(int next,bool instant=false)
    {
        int previous=active;active=next;
        var old=shades[shade];shade^=1;var fresh=shades[shade];
        // The old pair keeps its place; the new window goes on top with the new shade right under it.
        int z=0;
        for(int i=0;i<windows.Length;i++)if(i!=next&&i!=previous)SetZIndex(windows[i],z++);
        SetZIndex(old,z++);SetZIndex(windows[previous],z++);
        SetZIndex(fresh,z++);SetZIndex(windows[next],z++);
        var duration=new Duration(TimeSpan.FromMilliseconds(instant||!Motion.Enabled?1:FadeMs));
        var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
        fresh.BeginAnimation(OpacityProperty,new DoubleAnimation(instant?strength:fresh.Opacity,strength,duration){EasingFunction=ease});
        old.BeginAnimation(OpacityProperty,new DoubleAnimation(old.Opacity,0,duration){EasingFunction=ease});
    }
}
