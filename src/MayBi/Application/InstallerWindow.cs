using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
namespace MayBi;

// Setup window (approved mockups mk42-inst and mk56-inst): folder and startup, what is missing on this PC,
// the permission of Windows, three steps with a ring, and Spark at the end.
internal static class InstallerWindow
{
    internal enum Page { Setup, Missing, Permission, Installing, Done }
    internal sealed class State
    {
        internal Page Page=Page.Setup;
        internal string Language="en";
        internal string Folder="";
        internal bool Startup;
        internal int Step;
        internal double Shown;
        internal string Error="";
        internal string? Installed;
        internal string[] Args=Array.Empty<string>();
        internal string[] Missing=[];
        internal readonly HashSet<string> Chosen=[];
        internal string[] Failed=[];
        internal bool? OtherCopy;
    }
    internal static readonly (string Code,string Name)[] Languages={("en","English"),("ru","Русский"),("es","Español"),("id","Bahasa Indonesia")};
    // Drawn for MayBi by a program (approved mockup mk57-inst), no photo of anybody else.
    private const string SidePicture="Setup/side.jpg";
    private const double PaneWidth=860,PaneHeight=540,Around=36;
    private static readonly Brush Accent=UI.Brush("#F2A07C"),OnAccent=UI.Brush("#2B160C"),Ink=UI.Brush("#F7F2EC"),Soft=UI.Brush("#CFC7BF"),Pane=UI.Brush("#1B1A19"),Field=UI.Brush("#12FFFFFF"),Hairline=UI.Brush("#1AFFFFFF"),Raised=UI.Brush("#1FFFFFFF"),Danger=UI.Brush("#FFA3A3");
    private static readonly FontFamily Font=MayDockMenuLook.CardFont;
    private const string FolderIcon="F1 M 2 5.5 A 2.5 2.5 0 0 1 4.5 3 h 2.48 c .47 0 .91 .18 1.24 .51 L 9.5 4.8 7.44 6.85 a .5 .5 0 0 1 -.35 .15 H 2 z M 2 8 v 6.5 A 2.5 2.5 0 0 0 4.5 17 h 11 a 2.5 2.5 0 0 0 2.5 -2.5 v -7 A 2.5 2.5 0 0 0 15.5 5 h -4.8 L 8.16 7.56 A 1.5 1.5 0 0 1 7.09 8 z";
    private const string PowerIcon="F1 M 10.75 2.5 a .75 .75 0 0 0 -1.5 0 v 6 a .75 .75 0 0 0 1.5 0 z m 3 1.5 a .75 .75 0 1 0 -.76 1.3 A 6 6 0 1 1 7 5.3 .75 .75 0 1 0 6.25 4 a 7.5 7.5 0 1 0 7.5 0";
    private const string ShieldIcon="F1 M 9.72 2.08 a .5 .5 0 0 1 .56 0 q 2.9 1.94 6.3 2.43 A .5 .5 0 0 1 17 5 v 4.5 c 0 3.9 -2.3 6.73 -6.82 8.47 a .5 .5 0 0 1 -.36 0 C 5.31 16.23 3 13.39 3 9.5 V 5 a .5 .5 0 0 1 .43 -.5 15 15 0 0 0 6.3 -2.42";
    private const string GlobeIcon="F1 M 7.99 4.18 q -.42 1 -.67 2.32 h 5.36 q -.26 -1.32 -.67 -2.32 -.46 -1.1 -1 -1.66 Q 10.46 1.98 10 2 q -.46 -.02 -1 .52 -.55 .56 -1.01 1.66 m -.1 -1.9 q -.47 .65 -.83 1.52 -.49 1.19 -.76 2.7 H 2.8 c 1 -2.05 2.85 -3.6 5.1 -4.22 m 4.22 0 q .47 .65 .83 1.52 .48 1.19 .76 2.7 h 3.5 a 8 8 0 0 0 -5.09 -4.22 m 5.5 5.22 h -3.76 a 21 21 0 0 1 0 5 h 3.75 a 8 8 0 0 0 0 -5 m -.41 6 h -3.5 q -.27 1.52 -.76 2.7 -.36 .88 -.83 1.52 a 8 8 0 0 0 5.09 -4.22 M 10 18 q .46 .02 1 -.52 .55 -.56 1.01 -1.66 .42 -1 .67 -2.32 H 7.32 q .26 1.32 .67 2.32 .46 1.1 1 1.66 .54 .54 1.01 .52 m -2.1 -.28 a 8 8 0 0 1 -5.1 -4.22 h 3.5 q .28 1.52 .76 2.7 .36 .88 .83 1.52 M 2.4 12.5 h 3.75 a 21 21 0 0 1 0 -5 H 2.4 a 8 8 0 0 0 0 5 M 7 10 q 0 -1.31 .16 -2.5 h 5.68 a 19 19 0 0 1 0 5 H 7.16 Q 7 11.31 7 10";
    private const string CloseIcon="F1 m 3.9 4.05 .07 -.08 a .75 .75 0 0 1 .98 -.07 l .08 .07 L 10 8.94 l 4.97 -4.97 a .75 .75 0 0 1 .98 -.07 l .08 .07 c .27 .27 .3 .68 .07 .98 l -.07 .08 L 11.06 10 l 4.97 4.97 c .27 .27 .3 .68 .07 .98 l -.07 .08 a .75 .75 0 0 1 -.98 .07 l -.08 -.07 L 10 11.06 l -4.97 4.97 a .75 .75 0 0 1 -.98 .07 l -.08 -.07 a .75 .75 0 0 1 -.07 -.98 l .07 -.08 L 8.94 10 3.97 5.03 a .75 .75 0 0 1 -.07 -.98 l .07 -.08 z";
    private const string CheckIcon="F1 M 7.03 13.9 3.56 10 a .75 .75 0 0 0 -1.12 1 l 4 4.5 c .29 .32 .79 .34 1.09 .03 l 10.5 -10.5 a .75 .75 0 0 0 -1.06 -1.06 z";
    private const string InfoIcon="F1 M 18 10 a 8 8 0 1 0 -16 0 8 8 0 0 0 16 0 M 9.5 8.91 a .5 .5 0 0 1 1 0 v 4.69 a .5 .5 0 0 1 -1 0 V 8.9 m -.25 -2.16 a .75 .75 0 1 1 1.5 0 .75 .75 0 0 1 -1.5 0";
    private const string VideoIcon="F1 M 2 7 a 3 3 0 0 1 3 -3 h 5 a 3 3 0 0 1 3 3 v 6 a 3 3 0 0 1 -3 3 H 5 a 3 3 0 0 1 -3 -3 z m 14.04 7.78 L 14 13.37 V 6.63 l 2.04 -1.4 c .83 -.58 1.96 .01 1.96 1.02 v 7.5 c 0 1 -1.13 1.6 -1.96 1.03";
    private const string SearchIcon="F1 M 13.54 14.6 a 6.5 6.5 0 1 1 1.06 -1.06 l 3.43 3.43 a .75 .75 0 0 1 -.98 1.13 l -.08 -.07 z m .96 -5.1 a 5 5 0 1 0 -10 0 5 5 0 0 0 10 0";

    internal static string InitialLanguage()
    {
        try
        {
            if(Installer.HasSavedPreferences)
            {
                string saved=new Store().Load<Settings>("settings").UiLanguage;
                if(Languages.Any(language=>language.Code==saved))return saved;
            }
        }
        catch(Exception){ /* An unreadable profile falls back to the Windows language. */ }
        string system=System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return Languages.Any(language=>language.Code==system)?system:"en";
    }

    internal static Window Create(string[] args)
    {
        // Inside the running app (diagnostics) the app's own language is kept; the standalone setup follows its picker.
        bool standalone=Application.Current is not App;
        var state=new State{Args=args,Language=standalone?InitialLanguage():Localization.Language,
            Folder=InstallPaths.FromArguments(args,InstallPaths.Default),
            Startup=Installer.HasSavedPreferences?StartupService.Enabled():FactoryDefaults.Create().AutoStart};
        if(standalone)Localization.Configure(new Settings{UiLanguage=state.Language});
        return Create(state);
    }
    internal static Window Create(State state)
    {
        var window=new Window{Width=PaneWidth+Around*2,Height=PaneHeight+Around*2,ResizeMode=ResizeMode.NoResize,WindowStyle=WindowStyle.None,AllowsTransparency=true,WindowStartupLocation=WindowStartupLocation.CenterScreen,
            Background=Brushes.Transparent,Foreground=Ink,FontFamily=Font,UseLayoutRounding=true};
        TextOptions.SetTextFormattingMode(window,TextFormattingMode.Ideal);
        try{window.Icon=BitmapFrame.Create(new Uri("pack://application:,,,/Assets/island.ico"));}catch(Exception){ /* The window still works without its icon. */ }
        window.MouseLeftButtonDown+=(_,e)=>{if(e.ButtonState==MouseButtonState.Pressed)try{window.DragMove();}catch(InvalidOperationException){}};
        void Render()
        {
            window.Title=Localization.Text("Install MayBi · ")+RuntimePlatform.Rid;
            var root=new Grid{Clip=new RectangleGeometry(new Rect(0,0,PaneWidth,PaneHeight),28,28)};
            root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(300)});root.ColumnDefinitions.Add(new ColumnDefinition());
            root.Children.Add(Side());
            var side=new Grid{Margin=new Thickness(34,18,20,30)};side.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});side.RowDefinitions.Add(new RowDefinition());
            side.Children.Add(TopBar(window,state,Render));
            var content=state.Page switch{Page.Missing=>MissingPage(state,Render),Page.Permission=>PermissionPage(state),Page.Installing=>InstallingPage(state),Page.Done=>DonePage(window,state),_=>SetupPage(window,state,Render)};
            Grid.SetRow(content,1);side.Children.Add(content);Grid.SetColumn(side,1);root.Children.Add(side);
            var pane=new Border{Width=PaneWidth,Height=PaneHeight,CornerRadius=new CornerRadius(28),Background=Pane,Child=root};
            var edge=new Border{Width=PaneWidth,Height=PaneHeight,CornerRadius=new CornerRadius(28),BorderBrush=UI.Brush("#1CFFFFFF"),BorderThickness=new Thickness(1),IsHitTestVisible=false};
            var shadow=new Border{Width=PaneWidth,Height=PaneHeight,CornerRadius=new CornerRadius(28),Background=Pane,Effect=new DropShadowEffect{BlurRadius=34,ShadowDepth=9,Direction=270,Opacity=.55},CacheMode=new BitmapCache()};
            window.Content=new Grid{Children={shadow,pane,edge}};
        }
        Render();
        return window;
    }

    private static FrameworkElement Side()
    {
        var side=new Grid{ClipToBounds=true};
        side.Children.Add(new Border{Background=new ImageBrush(Picture(SidePicture)){Stretch=Stretch.UniformToFill,AlignmentX=AlignmentX.Center}});
        side.Children.Add(new Border{Background=new LinearGradientBrush(new GradientStopCollection{new(Color.FromArgb(0,0x12,0x0D,0x0B),.3),new(Color.FromArgb(0xD9,0x12,0x0D,0x0B),1)},90)});
        var mark=Mark(66);mark.HorizontalAlignment=HorizontalAlignment.Left;mark.VerticalAlignment=VerticalAlignment.Top;mark.Margin=new Thickness(30,40,0,0);side.Children.Add(mark);
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(30,0,30,38)};
        words.Children.Add(Words("MayBi",40,Ink,true));
        var line=Words(Localization.Text("A little space. More possibilities.").Replace(". ",".\n"),16,UI.Brush("#E6DDD5"));line.LineHeight=22.5;line.MaxWidth=200;line.HorizontalAlignment=HorizontalAlignment.Left;words.Children.Add(line);
        var version=Words(Localization.Format("Version {0}",OfficialUpdates.InstalledVersion),14,Soft);version.Margin=new Thickness(0,16,0,0);words.Children.Add(version);
        side.Children.Add(words);return side;
    }

    private static FrameworkElement TopBar(Window window,State state,Action render)
    {
        var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Height=38};
        if(state.Page==Page.Setup)
        {
            var name=Words(Languages.First(l=>l.Code==state.Language).Name,15,Ink,true);name.Margin=new Thickness(8,0,0,0);
            var language=Pill("Language",new StackPanel{Orientation=Orientation.Horizontal,Children={Icon(GlobeIcon,17,Ink),name}},()=>{},38,16);language.Margin=new Thickness(0,0,10,0);
            language.Click+=(_,_)=>
            {
                var menu=new ContextMenu{PlacementTarget=language,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
                foreach(var (code,caption) in Languages)
                {
                    var item=new MenuItem{Header=caption,IsCheckable=true,IsChecked=code==state.Language};
                    item.Click+=(_,_)=>
                    {
                        if(code==state.Language)return;
                        state.Language=code;
                        if(Application.Current is not App)Localization.Configure(new Settings{UiLanguage=code});
                        render();
                    };
                    menu.Items.Add(item);
                }
                menu.IsOpen=true;
            };
            bar.Children.Add(language);
        }
        var close=Pill("Close",Icon(CloseIcon,17,Ink),()=>window.Close(),38,0);close.Width=38;close.ToolTip=Localization.Text("Close");bar.Children.Add(close);
        return bar;
    }

    private static StackPanel Head(string title,string text)
    {
        var words=Words(text,16,Soft);words.LineHeight=23;words.Margin=new Thickness(0,7,20,0);
        return new StackPanel{Margin=new Thickness(0,14,0,0),Children={Words(title,30,Ink,true),words}};
    }
    private static DockPanel Layout(FrameworkElement actions,params UIElement[] parts)
    {
        var page=new DockPanel();DockPanel.SetDock(actions,Dock.Bottom);page.Children.Add(actions);
        var body=new StackPanel();foreach(var part in parts)body.Children.Add(part);page.Children.Add(body);return page;
    }
    private static StackPanel Actions(params Button[] buttons)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var button in buttons){if(row.Children.Count>0)button.Margin=new Thickness(10,0,0,0);row.Children.Add(button);}
        return row;
    }

    private static FrameworkElement SetupPage(Window window,State state,Action render)
    {
        var folder=new TextBox{Text=state.Folder,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=Ink,CaretBrush=Ink,FontSize=16,FontWeight=FontWeights.Medium,Padding=new Thickness(0),VerticalContentAlignment=VerticalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)};
        UI.LocalizedName(folder,"Installation folder");folder.TextChanged+=(_,_)=>state.Folder=folder.Text;
        var browse=Pill("Browse",Words(Localization.Text("Browse"),16,Ink,true),()=>
        {
            var picker=new Microsoft.Win32.OpenFolderDialog{Title=Localization.Text("Choose where to install MayBi")};
            if(picker.ShowDialog(window)==true)folder.Text=string.Equals(System.IO.Path.GetFileName(picker.FolderName),"MayBi",StringComparison.OrdinalIgnoreCase)?picker.FolderName:System.IO.Path.Combine(picker.FolderName,"MayBi");
        },52,20,16);
        browse.Margin=new Thickness(10,0,0,0);
        var inside=new DockPanel();var glyph=Icon(FolderIcon,19,Accent);DockPanel.SetDock(glyph,Dock.Left);inside.Children.Add(glyph);inside.Children.Add(folder);
        var row=new DockPanel{Margin=new Thickness(0,0,14,0)};DockPanel.SetDock(browse,Dock.Right);row.Children.Add(browse);
        row.Children.Add(new Border{Height=52,CornerRadius=new CornerRadius(16),Background=Field,BorderBrush=Hairline,BorderThickness=new Thickness(1),Padding=new Thickness(15,0,10,0),Child=inside});
        var label=Words(Localization.Text("Install folder"),15,Soft);label.Margin=new Thickness(0,22,0,8);
        var startup=Row(PowerIcon,"Open together with Windows","Opens quietly in the tray",state.Startup,false,on=>state.Startup=on);startup.Margin=new Thickness(0,12,14,0);

        var install=Main("Install",()=>{},40);install.IsDefault=true;
        install.Click+=(_,_)=>
        {
            try{InstallPaths.Validate(state.Folder.Trim());Installer.SceneHostPackage(state.Args);}
            catch(Exception ex){state.Error=Localization.Text("Installation failed: ")+ex.Message;render();return;}
            state.Error="";state.Missing=InstallPrerequisites.Missing();state.Chosen.Clear();state.Chosen.UnionWith(state.Missing);
            if(state.Missing.Length==0){_=RunInstall(state,render);return;}
            state.Page=Page.Missing;render();
        };
        install.Loaded+=(_,_)=>install.Focus();
        var parts=new List<UIElement>{Head(Localization.Text("Install MayBi"),Localization.Text("Choose a folder and press Install.")),label,row,startup};
        if(state.Error.Length>0){var error=Words(state.Error,14,Danger);error.Margin=new Thickness(0,14,14,0);error.MaxHeight=76;error.TextTrimming=TextTrimming.CharacterEllipsis;error.ToolTip=state.Error;parts.Add(error);}
        return Layout(Actions(install,Second("Cancel",()=>window.Close())),parts.ToArray());
    }

    // Asked once, right after the folder, and only about what this PC does not have.
    private static FrameworkElement MissingPage(State state,Action render)
    {
        var download=Main("Download and install",()=>_=RunInstall(state,render),34);download.IsDefault=true;download.Loaded+=(_,_)=>download.Focus();
        var skip=Second("Do not download",()=>{state.Chosen.Clear();_=RunInstall(state,render);});
        var parts=new List<UIElement>{Head(Localization.Text("Download what is missing?"),Localization.Text(state.Missing.Length switch
        {
            1=>"This PC does not have one program. MayBi starts without it, but not everything will work.",
            2=>"This PC does not have two programs. MayBi starts without them, but not everything will work.",
            _=>"This PC does not have three programs. MayBi starts without them, but not everything will work."
        }))};
        foreach(string component in state.Missing)
        {
            var (icon,why)=component switch
            {
                InstallPrerequisites.VisualC=>(VideoIcon,"Needed for screen recording and the local voice of May Ai."),
                InstallPrerequisites.WebView2=>(GlobeIcon,"Needed for wallpapers that show a website."),
                _=>(SearchIcon,"Finds files in the search of Start.")
            };
            var row=Row(icon,InstallPrerequisites.Name(component),why,state.Chosen.Contains(component),true,on=>{if(on)state.Chosen.Add(component);else state.Chosen.Remove(component);});
            row.Margin=new Thickness(0,parts.Count==1?20:10,14,0);parts.Add(row);
        }
        return Layout(Actions(download,skip),parts.ToArray());
    }

    private static async Task RunInstall(State state,Action render)
    {
        string target;string? scene;bool startup=state.Startup;var chosen=state.Chosen.ToArray();
        try{target=InstallPaths.Validate(state.Folder.Trim());scene=Installer.SceneHostPackage(state.Args);}
        catch(Exception ex){state.Error=Localization.Text("Installation failed: ")+ex.Message;state.Page=Page.Setup;render();return;}
        var window=System.Windows.Threading.Dispatcher.CurrentDispatcher;
        void Step(int step)=>window.BeginInvoke(()=>{if(state.Page is not (Page.Permission or Page.Installing))return;state.Page=Page.Installing;state.Step=step;render();});
        state.Error="";state.Failed=[];state.Shown=0;state.Step=chosen.Length>0?1:2;
        bool elevate=InstallPaths.NeedsElevation(target);state.Page=elevate?Page.Permission:Page.Installing;render();
        try
        {
            // A thread of its own keeps the ring moving; it is not a background one, so closing this window does not cut the copying in half.
            await OnOwnThread(()=>
            {
                if(elevate)Installer.InstallElevated(target,startup,scene,chosen,Step);
                else Installer.Install(target,startup,scene,chosen,Step);
            });
            state.Failed=chosen.Where(component=>!InstallPrerequisites.Installed(component)).ToArray();
            if(chosen.Contains(InstallPrerequisites.Everything)&&!state.Failed.Contains(InstallPrerequisites.Everything))StartEverything();
            state.Installed=target;state.OtherCopy=null;state.Page=Page.Done;render();
        }
        catch(Exception ex){state.Error=Localization.Text("Installation failed: ")+ex.Message;state.Page=Page.Setup;render();}
    }
    private static Task OnOwnThread(Action work)
    {
        var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>{try{work();done.SetResult();}catch(Exception error){done.SetException(error);}}){Name="MayBi setup"};
        thread.SetApartmentState(ApartmentState.STA);thread.Start();return done.Task;
    }
    // Its quiet setup does not open it, and the search in Start needs it running. It stays in the tray.
    private static void StartEverything()
    {
        try{using var process=Process.Start(new ProcessStartInfo(EverythingLocator.Resolve("")){UseShellExecute=false,ArgumentList={"-startup"}});}
        catch(Exception error)when(error is System.ComponentModel.Win32Exception or InvalidOperationException or IOException){ /* It starts with Windows next time. */ }
    }

    private static FrameworkElement PermissionPage(State state)
    {
        bool programs=state.Folder.Trim().StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),StringComparison.OrdinalIgnoreCase);
        var badge=new Border{Width=112,Height=112,CornerRadius=new CornerRadius(56),Background=UI.Brush("#14FFFFFF"),HorizontalAlignment=HorizontalAlignment.Center,Child=Icon(ShieldIcon,56,Accent)};
        var text=Words(Localization.Text("Press Yes in the window of Windows.")+"\n"+Localization.Text(programs?"Without it nothing can be written to Program Files.":"Without it nothing can be written to this folder."),16,Soft);
        text.LineHeight=24;text.TextAlignment=TextAlignment.Center;text.Margin=new Thickness(0,8,0,0);
        return Middle(74,badge,Title("Waiting for the permission of Windows",26,24),text);
    }
    private static FrameworkElement InstallingPage(State state)
    {
        var mark=Mark(76);mark.HorizontalAlignment=HorizontalAlignment.Center;mark.VerticalAlignment=VerticalAlignment.Center;
        var ring=new SetupRing{Width=180,Height=180,Track=UI.Brush("#1CFFFFFF"),Line=Accent};double part=state.Step switch{1=>.24,2=>.62,_=>.92};
        ring.Go(state.Shown,part);state.Shown=part;
        var step=Words(Localization.Format("Step {0} of {1}",state.Step,3),16,Soft);step.TextAlignment=TextAlignment.Center;step.Margin=new Thickness(0,6,0,0);
        var list=new StackPanel{Margin=new Thickness(84,26,0,0)};
        string[] names=["Windows components","MayBi files","Shortcut and start with Windows"];
        for(int i=0;i<names.Length;i++)
        {
            bool done=i+1<state.Step,now=i+1==state.Step;
            var dot=new Border{Width=26,Height=26,CornerRadius=new CornerRadius(13),Background=done?Accent:null,BorderBrush=done?null:now?Accent:UI.Brush("#38FFFFFF"),BorderThickness=new Thickness(done?0:now?2.5:2),
                Child=done?Icon(CheckIcon,15,OnAccent):now?new Ellipse{Width=9,Height=9,Fill=Accent}:null};
            var name=Words(Localization.Text(names[i]),17,now?Ink:Soft,now);name.Margin=new Thickness(13,0,0,0);
            list.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,i==0?0:13,0,0),Children={dot,name}});
        }
        var title=Title(state.Step switch{1=>"Downloading what is missing",2=>"Copying the files",_=>"Making the shortcut"},26,20);AutomationProperties.SetLiveSetting(title,AutomationLiveSetting.Polite);
        return new StackPanel{Children={Middle(14,new Grid{Width=180,Height=180,Children={ring,mark}},title,step),list}};
    }

    private static FrameworkElement DonePage(Window window,State state)
    {
        string folder=state.Installed??state.Folder,executable=System.IO.Path.Combine(folder,"MayBi.exe");
        var path=Words(folder,16,Soft);path.TextAlignment=TextAlignment.Center;path.TextWrapping=TextWrapping.NoWrap;path.TextTrimming=TextTrimming.CharacterEllipsis;path.ToolTip=folder;path.Margin=new Thickness(0,7,0,0);
        var notes=new List<string>();
        if(state.Failed.Length>0)notes.Add(Localization.Format("Could not add: {0}. The rest of MayBi works.",string.Join(", ",state.Failed.Select(InstallPrerequisites.Name))));
        if(state.OtherCopy??=OtherCopyRunning(executable))notes.Add(Localization.Text("Another copy of MayBi is running. It closes when you open the new one."));
        var open=Main("Open MayBi",()=>{},34);open.IsDefault=true;
        open.Click+=async (_,_)=>
        {
            open.IsEnabled=false;
            await CloseOtherCopies(executable);
            try{Installer.Launch(folder,state.Language);}catch(Exception){ /* Windows shows its own error for a missing file. */ }
            window.Close();
        };
        open.Loaded+=(_,_)=>open.Focus();
        var buttons=Actions(open,Second("Close",()=>window.Close()));buttons.HorizontalAlignment=HorizontalAlignment.Center;
        var bottom=new StackPanel{Margin=new Thickness(0,0,14,0)};
        if(notes.Count>0)
        {
            var text=Words(string.Join("\n",notes),15,Ink);text.LineHeight=21;text.Margin=new Thickness(12,0,0,0);
            var note=new DockPanel();var info=Icon(InfoIcon,20,Accent);DockPanel.SetDock(info,Dock.Left);note.Children.Add(info);note.Children.Add(text);
            bottom.Children.Add(new Border{CornerRadius=new CornerRadius(16),Background=Field,BorderBrush=Hairline,BorderThickness=new Thickness(1),Padding=new Thickness(15,10,15,10),Margin=new Thickness(0,0,0,12),Child=note});
        }
        bottom.Children.Add(buttons);
        return Layout(bottom,Middle(notes.Count>1?6:34,Pet(notes.Count>1?140:170),Title("MayBi is ready",30,22),path));
    }
    private static FrameworkElement Pet(double size)
    {
        // Setup has to end well even when the drawing does not.
        try{return new AssistantOrb{Width=size,Height=size,Presentation=PetPresentation.FullCharacter,Character="Spark",PreviewMode=true,PreviewSettings=new Settings{PetCharacter="Spark"},StaticAvatar=true,ReduceMotion=true,TrackPointerLocally=false,IsHitTestVisible=false,HorizontalAlignment=HorizontalAlignment.Center};}
        catch(Exception){var mark=Mark(size*.7);mark.HorizontalAlignment=HorizontalAlignment.Center;return mark;}
    }

    // Another MayBi (a test build or an older install) would swallow the launch as "open settings", so it is closed first.
    private static bool OtherCopyRunning(string executable)
    {
        foreach(var process in Process.GetProcessesByName("MayBi"))
            using(process)
            {
                try{if(!string.Equals(process.MainModule?.FileName,executable,StringComparison.OrdinalIgnoreCase))return true;}
                catch(System.ComponentModel.Win32Exception){return true;}
                catch(InvalidOperationException){ /* Already exited. */ }
            }
        return false;
    }
    private static async Task CloseOtherCopies(string executable)
    {
        if(!OtherCopyRunning(executable))return;
        try{using var signal=EventWaitHandle.OpenExisting("Local\\MayBi.Exit");signal.Set();}
        catch(WaitHandleCannotBeOpenedException){return;}
        for(int attempt=0;attempt<40 && OtherCopyRunning(executable);attempt++)await Task.Delay(250);
    }

    // ---------- parts ----------
    private static StackPanel Middle(double top,params UIElement[] parts){var stack=new StackPanel{Margin=new Thickness(0,top,14,0)};foreach(var part in parts)stack.Children.Add(part);return stack;}
    private static TextBlock Title(string english,double size,double above){var title=Words(Localization.Text(english),size,Ink,true);title.TextAlignment=TextAlignment.Center;title.Margin=new Thickness(0,above,0,0);return title;}
    private static Button Main(string english,Action action,double side){var button=Pill(english,Words(Localization.Text(english),17,OnAccent,true),action,48,side);button.Background=Accent;return button;}
    private static Button Second(string english,Action action){var button=Pill(english,Words(Localization.Text(english),17,Ink,true),action,48,26);button.IsCancel=english=="Cancel";return button;}
    private static Button Pill(string english,UIElement content,Action action,double height,double side,double radius=0)
    {
        var button=UI.CaptionButton(english,action);button.Content=content;button.Height=height;button.MinHeight=button.MinWidth=0;button.Padding=new Thickness(side,0,side,0);button.Margin=new Thickness(0);button.Background=Raised;button.BorderThickness=new Thickness(0);
        button.Tag=new CornerRadius(radius>0?radius:height/2);button.HorizontalContentAlignment=HorizontalAlignment.Center;button.VerticalContentAlignment=VerticalAlignment.Center;return button;
    }
    // The whole card is the switch.
    private static CheckBox Row(string icon,string english,string why,bool on,bool bold,Action<bool> changed)
    {
        var name=Words(Localization.Text(english),16,Ink,bold);var reason=Words(Localization.Text(why),14,Soft);reason.Margin=new Thickness(0,2,0,0);
        var words=new StackPanel{Margin=new Thickness(14,0,12,0),VerticalAlignment=VerticalAlignment.Center,Children={name,reason}};
        var body=new DockPanel();var glyph=Icon(icon,21,Accent);DockPanel.SetDock(glyph,Dock.Left);body.Children.Add(glyph);body.Children.Add(words);
        var row=new CheckBox{Content=body,IsChecked=on,MinHeight=70,Template=RowTemplate.Value,Cursor=Cursors.Hand};UI.LocalizedName(row,english);AutomationProperties.SetHelpText(row,Localization.Text(why));
        row.Checked+=(_,_)=>changed(true);row.Unchecked+=(_,_)=>changed(false);return row;
    }
    private static readonly Lazy<ControlTemplate> RowTemplate=new(()=>(ControlTemplate)XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="CheckBox">
          <Border x:Name="Card" CornerRadius="16" Background="#12FFFFFF" BorderBrush="#1AFFFFFF" BorderThickness="1" Padding="15,10">
            <Grid><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
              <ContentPresenter VerticalAlignment="Center"/>
              <Border x:Name="Track" Grid.Column="1" Width="46" Height="27" CornerRadius="13.5" Background="#2BFFFFFF" VerticalAlignment="Center">
                <Ellipse x:Name="Knob" Width="21" Height="21" Fill="White" HorizontalAlignment="Left" Margin="3,0"/></Border></Grid></Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Card" Property="Background" Value="#1BFFFFFF"/></Trigger>
            <Trigger Property="IsChecked" Value="True"><Setter TargetName="Track" Property="Background" Value="#F2A07C"/><Setter TargetName="Knob" Property="HorizontalAlignment" Value="Right"/></Trigger>
            <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Card" Property="BorderBrush" Value="#F2A07C"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
        """));
    private static FrameworkElement Mark(double size)
    {
        double height=size*.962;var image=new Border{Width=size,Height=height,CornerRadius=new CornerRadius(size*.26),Background=new ImageBrush(Picture("SettingsHome/maybi-mark.png")){Stretch=Stretch.Fill},Effect=new DropShadowEffect{BlurRadius=18,ShadowDepth=7,Direction=270,Opacity=.5}};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);return image;
    }
    private static BitmapImage Picture(string asset){var image=new BitmapImage();image.BeginInit();image.UriSource=new Uri("pack://application:,,,/MayBi;component/Assets/"+asset);image.CacheOption=BitmapCacheOption.OnLoad;image.EndInit();image.Freeze();return image;}
    private static FrameworkElement Icon(string data,double size,Brush color)
    {
        var canvas=new Canvas{Width=20,Height=20,Children={new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Fill=color}}};
        return new Viewbox{Width=size,Height=size,Child=canvas,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,IsHitTestVisible=false};
    }
    private static TextBlock Words(string text,double size,Brush color,bool bold=false)
        =>new(){Text=text,FontFamily=Font,FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Medium,Foreground=color,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
}

internal sealed class SetupRing:FrameworkElement
{
    private static readonly DependencyProperty PartProperty=DependencyProperty.Register("Part",typeof(double),typeof(SetupRing),new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    internal Brush Track=Brushes.Gray,Line=Brushes.White;
    internal void Go(double from,double to)
    {
        SetValue(PartProperty,to);
        if(SystemParameters.ClientAreaAnimation)BeginAnimation(PartProperty,new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(700)){EasingFunction=new QuarticEase{EasingMode=EasingMode.EaseOut}});
    }
    protected override void OnRender(DrawingContext drawing)
    {
        const double thickness=10;double radius=74*Math.Min(ActualWidth,ActualHeight)/180,part=Math.Clamp((double)GetValue(PartProperty),0,1);var center=new Point(ActualWidth/2,ActualHeight/2);
        drawing.DrawEllipse(null,new Pen(Track,thickness),center,radius,radius);if(part<=0)return;
        double angle=Math.Min(part,.9999)*Math.PI*2;var arc=new StreamGeometry();
        using(var path=arc.Open()){path.BeginFigure(new Point(center.X,center.Y-radius),false,false);path.ArcTo(new Point(center.X+radius*Math.Sin(angle),center.Y-radius*Math.Cos(angle)),new Size(radius,radius),0,part>.5,SweepDirection.Clockwise,true,false);}
        drawing.DrawGeometry(null,new Pen(Line,thickness){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},arc);
    }
}
