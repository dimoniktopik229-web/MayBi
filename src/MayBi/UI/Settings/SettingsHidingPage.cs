using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MayBi;

// "Show and hide" (mockup v3-02): one choice instead of three cinema switches, programs as chips, keys recorded in place.
public sealed partial class SettingsWindow
{
    private UIElement[] ForcedHidingCards()
    {
        var s=Draft;
        // The old cinema mode hid MayBi over every full screen; it reads as that choice until the person picks another.
        string[] modes=["Off","Media","Fullscreen"];
        bool cinema=s.VideoModeEnabled&&s.VideoHideSurfaces;
        string Mode()=>s.ForcedHideMode=="Off"&&cinema?"Fullscreen":s.ForcedHideMode;
        var mode=new ComboBox{ItemTemplate=Localization.OptionTemplate,ItemsSource=new[]{"Off¦hiding","Video and games","Any full screen"},SelectedIndex=Array.IndexOf(modes,Mode())};
        UI.LocalizedName(mode,"Forced hiding");
        var kinds=new UniformGrid{Columns=4};
        void Repaint(){if(desktopPreviewRows.TryGetValue("Forced hiding",out var show))show();}
        foreach(var (id,title) in new[]{("FullscreenVideo","Video on the whole screen"),("WindowPlayer","Player in a window"),("TabVideo","Video in a tab"),("Games","Games")})
        {
            string kind=id;
            kinds.Children.Add(HideTile(title,title,HideSceneArt.Tile(kind),ForcedHidePolicy.ParseKinds(s.ForcedHideKinds).Contains(kind),on=>
            {
                var chosen=ForcedHidePolicy.ParseKinds(s.ForcedHideKinds);
                if(on)chosen.Add(kind);else chosen.Remove(kind);
                s.ForcedHideKinds=ForcedHidePolicy.JoinKinds(chosen);Repaint();
            }));
        }
        var what=CardBlock("What counts","Outlined cases are chosen. A click turns a case on or off.",kinds);
        void Available()
        {
            // Any full screen needs no list, and nothing is hidden while the choice is off.
            what.IsEnabled=Mode()=="Media";what.Opacity=what.IsEnabled?1:.45;
        }
        mode.SelectionChanged+=(_,_)=>
        {
            if(mode.SelectedIndex<0)return;
            s.ForcedHideMode=modes[mode.SelectedIndex];
            if(cinema){cinema=false;s.VideoModeEnabled=false;}
            Available();Save();
        };
        Available();

        var pass=new UniformGrid{Columns=4};
        foreach(var (id,title) in new[]{("Calls","Calls¦pass"),("Alarms","Alarms and timers"),("Important","Important people"),("Downloads","Downloads¦pass")})
        {
            string kind=id;
            pass.Children.Add(HideTile(title,title,HideSceneArt.Alert(kind),ForcedHidePolicy.ParsePass(s.ForcedHidePass).Contains(kind),on=>
            {
                var chosen=ForcedHidePolicy.ParsePass(s.ForcedHidePass);
                if(on)chosen.Add(kind);else chosen.Remove(kind);
                s.ForcedHidePass=ForcedHidePolicy.JoinPass(chosen);
            }));
        }
        var choice=new StackPanel{Tag=PageCardBody,Children={UI.Caption("Forced hiding",12,UI.Muted),mode}};
        return
        [
            PageCard("When to hide",choice,what),
            PageCard("While MayBi is hidden",
                Check("Hide the dock, MayFinder and capsules",s.ForcedHideSurfaces,v=>s.ForcedHideSurfaces=v),
                CardBlock("Who gets through","These alerts arrive at once, the rest wait until you are back.",pass))
        ];
    }

    // Programs the island always leaves for: a chip with a cross for each, and a dashed button to add one.
    private Border HiddenOverPrograms()
    {
        var s=Draft;
        // Store apps keep their package id as a name; ordinary ones are remembered by their program file.
        return CardBlock("Always hide over programs","Even when the window is not maximized.",ProgramChips("Add a program the island hides over",s.HideOverApps,
            shortcut=>shortcut.AppId!=null?null:WorkspaceService.MatchExecutable(shortcut.Target),program=>(ProgramTitle(program),new Shortcut{Name=ProgramTitle(program),Target=program})));
    }

    private StackPanel ProgramChips(string name,List<string> programs,Func<Shortcut,string?> identify,Func<string,(string Title,Shortcut Icon)> describe,Action? changed=null)
    {
        var chips=new WrapPanel();
        void Fill()
        {
            chips.Children.Clear();
            foreach(string entry in programs.ToArray())
            {
                string program=entry;var (title,shown)=describe(program);
                var icon=new Grid{Width=22,Height=22,Margin=new(0,0,8,0)};
                var letter=UI.Text(title[..Math.Min(2,title.Length)],10,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White);letter.FontWeight=FontWeights.Bold;letter.HorizontalAlignment=HorizontalAlignment.Center;letter.VerticalAlignment=VerticalAlignment.Center;
                // A program without an icon of its own keeps one colour, so the chips read apart as in the mockup.
                string[] colors=["#C24B4B","#2B7FD0","#7A4BD0","#1F9D57","#B7791F","#2B8FA4"];
                var plate=new Border{CornerRadius=new(7),Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(colors[title.Sum(character=>(int)character)%colors.Length]),Child=letter};
                icon.Children.Add(plate);
                if((shown.AppId!=null||System.IO.Path.IsPathFullyQualified(shown.Target))&&!app.DiagnosticMode)
                {
                    var own=new ShortcutIcon(shown){Width=22,Height=22};
                    own.AvailabilityChanged+=known=>plate.Visibility=known?Visibility.Collapsed:Visibility.Visible;
                    icon.Children.Add(own);
                }
                var cross=UI.CaptionButton("×",()=>{programs.Remove(program);Save();Fill();changed?.Invoke();});
                cross.Background=Brushes.Transparent;cross.BorderThickness=new(0);cross.Padding=new(7,0,7,2);cross.Margin=new(4,0,0,0);cross.MinHeight=26;cross.Height=26;cross.MinWidth=28;cross.Foreground=SettingsTheme.Quiet;cross.FontSize=15;cross.Cursor=Cursors.Hand;
                string remove=Localization.Format("Remove {0} from the list",title);
                AutomationProperties.SetName(cross,remove);cross.ToolTip=remove;
                var text=UI.Text(title,13.5,SettingsTheme.Bone);text.FontWeight=FontWeights.Medium;text.VerticalAlignment=VerticalAlignment.Center;text.TextTrimming=TextTrimming.CharacterEllipsis;text.MaxWidth=180;
                var chip=new Border{CornerRadius=new(10),BorderThickness=new(1),BorderBrush=SettingsTheme.ButtonEdge,Background=SettingsTheme.CardRaised,Padding=new(6,2,2,2),Margin=new(0,0,8,8),Height=34,
                    Child=new StackPanel{Orientation=Orientation.Horizontal,Children={icon,text,cross}},ToolTip=program};
                MayFinderAppearance.Preserve(chip);
                chips.Children.Add(chip);
            }
            var add=UI.CaptionButton("Add¦program",()=>
            {
                if(app.DiagnosticMode)return;
                new AppPicker(this,shortcut=>
                {
                    string? program=identify(shortcut);
                    if(program==null){ShowProgramNote();return;}
                    if(programs.Any(item=>string.Equals(item,program,StringComparison.OrdinalIgnoreCase)))return;
                    programs.Add(program);Save();Fill();changed?.Invoke();
                }).Show();
            });
            add.Content=UI.Text("+  "+Localization.Text("Add¦program"),13.5,SettingsTheme.NeutralAccent);
            add.Background=Brushes.Transparent;add.BorderThickness=new(0);add.Padding=new(14,4,14,5);add.MinHeight=34;add.Height=34;add.Margin=new(0);add.Cursor=Cursors.Hand;add.Tag=new CornerRadius(10);
            MayFinderAppearance.Preserve(add);
            UI.LocalizedName(add,name);
            var frame=new Grid{Margin=new(0,0,0,8),Height=34,VerticalAlignment=VerticalAlignment.Top,Children={new Rectangle{Stroke=SettingsTheme.NeutralAccent,StrokeThickness=1,StrokeDashArray=new([3,2.5]),RadiusX=10,RadiusY=10,IsHitTestVisible=false},add}};
            chips.Children.Add(frame);
        }
        var note=UI.Caption("This app cannot be tracked. Choose an ordinary Windows program.",12,SettingsTheme.NeutralAccent);
        note.Visibility=Visibility.Collapsed;note.TextWrapping=TextWrapping.Wrap;Accessibility.Live(note);
        void ShowProgramNote()=>note.Visibility=Visibility.Visible;
        Fill();
        return new StackPanel{Children={chips,note}};
    }

    private static string ProgramTitle(string program)
    {
        string file=System.IO.Path.GetFileNameWithoutExtension(program.Replace('/','\\').Split('\\')[^1]);
        if(System.IO.Path.IsPathFullyQualified(program))
        {
            try{if(System.Diagnostics.FileVersionInfo.GetVersionInfo(program).FileDescription is {Length:>0 and <=40} known)return known.Trim();}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){}
        }
        return file.Length==0?program:char.ToUpper(file[0],System.Globalization.CultureInfo.CurrentCulture)+file[1..];
    }

    // The keys of one shortcut as a button: a click opens a field that listens for the new combination.
    private (Button Change,Border Row) KeyRecorder(string id,string identity,Func<string> current,Action<string,string> set,bool plus=false)
    {
        var holder=new Border{VerticalAlignment=VerticalAlignment.Center};
        var recorder=new Border{Visibility=Visibility.Collapsed,Focusable=true,CornerRadius=new(12),BorderThickness=new(1),BorderBrush=SettingsTheme.NeutralAccent,
            Background=SettingsTheme.Void,Padding=new(16,14,16,14),FocusVisualStyle=null};
        UI.LocalizedName(recorder,"New shortcut");MayFinderAppearance.Preserve(recorder);
        var pressed=new Border{VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,16,0)};
        var state=UI.Text("",13,SettingsTheme.Bone);state.FontWeight=FontWeights.SemiBold;Accessibility.Live(state);
        var next=UI.Caption("Press other keys, or Esc to cancel",12,SettingsTheme.Quiet);next.Margin=new(0,3,0,0);
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={state,next}};
        var recording=new DockPanel();DockPanel.SetDock(pressed,Dock.Left);recording.Children.Add(pressed);recording.Children.Add(words);recorder.Child=recording;
        var recorderRow=CardBlock("New shortcut","Keys appear as you press them.",recorder);recorderRow.Visibility=Visibility.Collapsed;

        Button change=null!;bool listening=false;
        void Shown()
        {
            var caps=KeyCaps(current().Split('+'));
            // The capture page writes the combination as it is said, with a plus between the keys.
            if(plus)for(int i=caps.Children.Count-1;i>0;i--)
            {
                ((Border)caps.Children[i]).Margin=new(0);
                caps.Children.Insert(i,new TextBlock{Text="+",FontSize=12,Foreground=SettingsTheme.Quiet,Margin=new(6,0,6,0),VerticalAlignment=VerticalAlignment.Center});
            }
            holder.Child=caps;
        }
        change=UI.CaptionButton(identity,Record);
        change.Content=holder;change.Background=Brushes.Transparent;change.BorderThickness=new(0);change.Padding=new(4);change.MinHeight=36;change.Tag=new CornerRadius(12);change.Cursor=Cursors.Hand;
        change.ToolTip=Localization.Text("Click, then press the new keys.");
        MayFinderAppearance.Preserve(change);

        // A registered shortcut never reaches the window as a key press, so the message itself is read while
        // recording: the taken combination is shown here and the island does not react to it.
        void Listen(bool on)
        {
            if(listening==on)return;
            listening=on;
            if(on)ComponentDispatcher.ThreadFilterMessage+=Filter;else ComponentDispatcher.ThreadFilterMessage-=Filter;
        }
        void Filter(ref MSG message,ref bool handled)
        {
            if(message.message!=0x0312||handled||!IsActive)return;
            handled=true;
            long data=message.lParam.ToInt64();
            var held=(ModifierKeys)(int)(data&0xFFFF);
            var key=KeyInterop.KeyFromVirtualKey((int)((data>>16)&0xFFFF));
            Dispatcher.BeginInvoke(DispatcherPriority.Input,()=>{if(listening)Take(held,key);});
        }
        void Record()
        {
            recorder.Visibility=recorderRow.Visibility=Visibility.Visible;
            Show(ModifierKeys.None,"",false);
            state.Text=Localization.Text("Press the new keys");state.Foreground=SettingsTheme.Bone;
            Listen(true);
            Dispatcher.BeginInvoke(DispatcherPriority.Input,()=>{recorder.Focus();recorder.BringIntoView();});
        }
        void Finish(bool focus)
        {
            Listen(false);
            recorder.Visibility=recorderRow.Visibility=Visibility.Collapsed;
            Shown();
            if(focus)change.Focus();
        }
        void Show(ModifierKeys held,string key,bool taken)
        {
            var keys=new List<string>();
            if(held.HasFlag(ModifierKeys.Control))keys.Add("Ctrl");
            if(held.HasFlag(ModifierKeys.Alt))keys.Add("Alt");
            if(held.HasFlag(ModifierKeys.Shift))keys.Add("Shift");
            if(key.Length>0)keys.Add(key);
            if(keys.Count==0)keys.Add("…");
            pressed.Child=KeyCaps(keys,taken);
        }
        void Take(ModifierKeys held,Key key)
        {
            string letter=key is >=Key.A and <=Key.Z?key.ToString():"";
            string? modifiers=held switch
            {
                ModifierKeys.Control|ModifierKeys.Alt=>"Ctrl+Alt",ModifierKeys.Control|ModifierKeys.Shift=>"Ctrl+Shift",ModifierKeys.Alt|ModifierKeys.Shift=>"Alt+Shift",_=>null
            };
            if(letter.Length==0||modifiers==null)
            {
                Show(held,letter,false);
                state.Text=Localization.Text("Two of Ctrl, Alt and Shift plus a letter");state.Foreground=SettingsTheme.Bone;
                return;
            }
            string? owner=ShortcutOwner(id,modifiers,letter);
            Show(held,letter,owner!=null);
            if(owner!=null)
            {
                state.Text=Localization.Format("Already taken: “{0}”",owner);
                state.Foreground=Accessibility.HighContrast?SettingsTheme.Bone:UI.Brush(MayFinderAppearance.Light?"#A83A30":"#FFAA96");
                return;
            }
            set(modifiers,letter);Finish(true);
        }
        recorder.PreviewKeyDown+=(_,e)=>
        {
            var key=e.Key==Key.System?e.SystemKey:e.Key;
            if(key==Key.Tab&&Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift&&key==Key.Tab)return;
            e.Handled=true;
            if(e.IsRepeat)return;
            if(key==Key.Escape){Finish(true);return;}
            if(key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift){Show(Keyboard.Modifiers,"",false);return;}
            Take(Keyboard.Modifiers,key);
        };
        recorder.LostKeyboardFocus+=(_,_)=>{if(recorder.Visibility==Visibility.Visible)Finish(false);};
        recorder.Unloaded+=(_,_)=>Listen(false);
        Shown();
        return (change,recorderRow);
    }

    // A shortcut card of this page: the switch, the keys, and a line only when something is wrong with them.
    private Border HideShortcutCard(string title,string id,string toggle,bool enabled,Action<bool> change,string identity,string keysTitle,string keysHelp,Func<string> current,Action<string,string> set)
    {
        var (keys,recorder)=KeyRecorder(id,identity,current,set);
        var row=CardRow(keysTitle,keysHelp,keys);
        void Available(bool on){row.IsEnabled=on;row.Opacity=on?1:.45;}
        Available(enabled);
        return PageCard(title,Check(toggle,enabled,v=>{change(v);Available(v);}),row,recorder,ShortcutPreview(id,true));
    }
}
