using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;
namespace MayBi;

// Setup window: language, folder and startup choice, then live progress and a clear finish screen.
internal static class InstallerWindow
{
    private enum Page { Setup, Installing, Done }
    private sealed class State
    {
        internal Page Page=Page.Setup;
        internal string Language="en";
        internal string Folder="";
        internal bool Startup;
        internal string Status="";
        internal string Error="";
        internal string? Installed;
        internal string[] Args=Array.Empty<string>();
    }
    internal static readonly (string Code,string Name)[] Languages={("en","English"),("ru","Русский"),("es","Español"),("id","Bahasa Indonesia")};
    private static readonly Brush Lime=UI.Brush("#C7FF91"),Ink=UI.Brush("#F2F3F5"),Soft=UI.Brush("#A6ABB4"),Hairline=UI.Brush("#22FFFFFF"),Glass=UI.Brush("#10FFFFFF"),Danger=UI.Brush("#FFA3A3");
    private const string GlobeIcon="M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18zM3 12h18M12 3c3.2 3.2 3.2 14.8 0 18M12 3c-3.2 3.2-3.2 14.8 0 18";
    private const string ChevronIcon="M7 10l5 5 5-5";
    private const string CloseIcon="M7 7l10 10M17 7 7 17";
    private const string FolderIcon="M3 7.5h6.5l2 2H21V19H3z";
    private const string PowerIcon="M12 3.5v7M7.2 6.6a7 7 0 1 0 9.6 0";
    private const string PackageIcon="M12 3l8 4.2v9.6L12 21l-8-4.2V7.2zM4 7.2l8 4.3 8-4.3M12 11.5V21";
    private const string IslandIcon="M7 9h10a3 3 0 0 1 0 6H7a3 3 0 0 1 0-6zM8.5 12h.01M12 11v2M14.5 10.5v3";
    private const string WallpaperIcon="M3.5 5h17v14h-17zM3.5 15.5l4.5-4.5 4 4 3-3 5.5 5.5M15.5 8.5h.01";
    private const string RefreshIcon="M19.5 12a7.5 7.5 0 1 1-2.2-5.3M19.5 4.5v4.5H15";
    private const string CheckIcon="M5.5 12.5l4 4 9-9";
    private const string ShieldIcon="M12 3l7.5 3v5.6c0 4.6-3.2 7.8-7.5 9.4-4.3-1.6-7.5-4.8-7.5-9.4V6z";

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
        var window=new Window{Width=800,Height=520,ResizeMode=ResizeMode.NoResize,WindowStyle=WindowStyle.None,WindowStartupLocation=WindowStartupLocation.CenterScreen,
            Background=UI.Brush("#15161A"),Foreground=Ink,FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI"),UseLayoutRounding=true};
        WindowChrome.SetWindowChrome(window,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(0),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
        try{window.Icon=System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/island.ico"));}catch(Exception){ /* The window still works without its icon. */ }
        window.SourceInitialized+=(_,_)=>{Native.DarkTitleBar(window);RoundCorners(window);};
        window.MouseLeftButtonDown+=(_,e)=>{if(e.ButtonState==MouseButtonState.Pressed)try{window.DragMove();}catch(InvalidOperationException){}};
        void Render()
        {
            window.Title=Localization.Text("Install MayBi · ")+RuntimePlatform.Rid;
            var root=new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(300)});
            root.ColumnDefinitions.Add(new ColumnDefinition());
            root.Children.Add(Hero());
            var side=new Grid{Margin=new Thickness(36,18,20,28)};
            side.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            side.RowDefinitions.Add(new RowDefinition());
            side.Children.Add(TopBar(window,state,Render));
            var content=state.Page switch{Page.Installing=>InstallingPage(state),Page.Done=>DonePage(window,state),_=>SetupPage(window,state,Render)};
            content.Margin=new Thickness(0,8,16,0);
            Grid.SetRow(content,1);side.Children.Add(content);
            Grid.SetColumn(side,1);root.Children.Add(side);
            window.Content=root;
        }
        Render();
        return window;
    }

    private static FrameworkElement Hero()
    {
        var hero=new Grid{ClipToBounds=true,Background=new LinearGradientBrush(Color.FromRgb(0x2A,0x20,0x52),Color.FromRgb(0x0D,0x29,0x2C),new Point(0,0),new Point(1,1))};
        hero.Children.Add(Glow(Color.FromArgb(0x5C,0xC7,0xFF,0x91),280,HorizontalAlignment.Left,VerticalAlignment.Top,new Thickness(-120,-110,0,0)));
        hero.Children.Add(Glow(Color.FromArgb(0x66,0x9D,0x7B,0xFF),340,HorizontalAlignment.Right,VerticalAlignment.Bottom,new Thickness(0,0,-170,-150)));
        var stack=new StackPanel{Margin=new Thickness(34,46,30,0)};
        stack.Children.Add(IslandArt());
        stack.Children.Add(new TextBlock{Text="MayBi",FontSize=42,FontWeight=FontWeights.SemiBold,Foreground=Ink,Margin=new Thickness(0,30,0,2)});
        stack.Children.Add(Words(Localization.Text("A little space. More possibilities."),14,Soft));
        var features=new StackPanel{Margin=new Thickness(0,30,0,0)};
        features.Children.Add(Feature(IslandIcon,"Island, dock and widgets"));
        features.Children.Add(Feature(WallpaperIcon,"Live wallpapers and effects"));
        features.Children.Add(Feature(RefreshIcon,"Updates itself"));
        stack.Children.Add(features);
        hero.Children.Add(stack);
        var version=Words(Localization.Format("Version {0} · {1}",OfficialUpdates.InstalledVersion,RuntimePlatform.Rid),11,Soft);
        version.VerticalAlignment=VerticalAlignment.Bottom;version.Margin=new Thickness(34,0,30,24);
        hero.Children.Add(version);
        return hero;
    }
    private static Ellipse Glow(Color color,double size,HorizontalAlignment horizontal,VerticalAlignment vertical,Thickness margin)
        =>new Ellipse{Width=size,Height=size,Fill=new RadialGradientBrush(color,Colors.Transparent),HorizontalAlignment=horizontal,VerticalAlignment=vertical,Margin=margin,IsHitTestVisible=false};
    // A small Dynamic-island style capsule: album dot on the left, a live waveform on the right.
    private static FrameworkElement IslandArt()
    {
        var row=new DockPanel{Margin=new Thickness(12,0,14,0)};
        var album=new Ellipse{Width=18,Height=18,Fill=new LinearGradientBrush(Color.FromRgb(0xC7,0xFF,0x91),Color.FromRgb(0x8F,0x7B,0xFF),45),VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(album,Dock.Left);row.Children.Add(album);
        var wave=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
        foreach(double height in new[]{6.0,12,8,15,10,5})wave.Children.Add(new Rectangle{Width=3,Height=height,RadiusX=1.5,RadiusY=1.5,Fill=Lime,Margin=new Thickness(1.5,0,1.5,0),VerticalAlignment=VerticalAlignment.Center});
        row.Children.Add(wave);
        return new Border{Width=176,Height=40,CornerRadius=new CornerRadius(20),Background=UI.Brush("#0B0B0E"),BorderBrush=UI.Brush("#30FFFFFF"),BorderThickness=new Thickness(1),HorizontalAlignment=HorizontalAlignment.Left,Child=row,
            Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=24,ShadowDepth=6,Opacity=.45,Color=Colors.Black}};
    }
    private static FrameworkElement Feature(string icon,string english)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,12)};
        row.Children.Add(Icon(icon,18,Lime));
        var text=Words(Localization.Text(english),13,Ink);text.Margin=new Thickness(12,0,0,0);row.Children.Add(text);
        return row;
    }

    private static FrameworkElement TopBar(Window window,State state,Action render)
    {
        var bar=new DockPanel{LastChildFill=false};
        var close=IconButton(CloseIcon,"Close",()=>window.Close());
        DockPanel.SetDock(close,Dock.Right);bar.Children.Add(close);
        var label=new StackPanel{Orientation=Orientation.Horizontal};
        label.Children.Add(Icon(GlobeIcon,16,Soft));
        label.Children.Add(new TextBlock{Text=Languages.First(l=>l.Code==state.Language).Name,FontSize=12,Foreground=Ink,Margin=new Thickness(8,0,6,0),VerticalAlignment=VerticalAlignment.Center});
        label.Children.Add(Icon(ChevronIcon,14,Soft));
        var language=new Button{Content=label,Height=34,Padding=new Thickness(12,0,10,0),Tag=new CornerRadius(17),Margin=new Thickness(0,0,8,0),IsEnabled=state.Page!=Page.Installing};
        UI.LocalizedName(language,"Language");
        language.Click+=(_,_)=>
        {
            var menu=new ContextMenu{PlacementTarget=language,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
            foreach(var (code,name) in Languages)
            {
                var item=new MenuItem{Header=name,IsCheckable=true,IsChecked=code==state.Language};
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
        DockPanel.SetDock(language,Dock.Right);bar.Children.Add(language);
        return bar;
    }

    private static FrameworkElement SetupPage(Window window,State state,Action render)
    {
        var page=new StackPanel{VerticalAlignment=VerticalAlignment.Top};
        page.Children.Add(new TextBlock{Text=Localization.Text("WELCOME"),FontSize=11,FontWeight=FontWeights.SemiBold,Foreground=Lime,Margin=new Thickness(0,4,0,6)});
        page.Children.Add(new TextBlock{Text=Localization.Text("Install MayBi"),FontSize=28,FontWeight=FontWeights.SemiBold,Foreground=Ink});
        var intro=Words(Localization.Text("Your desktop, island and tools in one app. Choose where to install and press Install."),13,Soft);intro.Margin=new Thickness(0,6,0,20);page.Children.Add(intro);

        var folder=new TextBox{Text=state.Folder,MinHeight=34,VerticalContentAlignment=VerticalAlignment.Center};
        UI.LocalizedName(folder,"Installation folder");
        folder.TextChanged+=(_,_)=>state.Folder=folder.Text;
        var browse=UI.CaptionButton("Browse…",()=>
        {
            var picker=new Microsoft.Win32.OpenFolderDialog{Title=Localization.Text("Choose where to install MayBi")};
            if(picker.ShowDialog(window)==true)folder.Text=string.Equals(System.IO.Path.GetFileName(picker.FolderName),"MayBi",StringComparison.OrdinalIgnoreCase)?picker.FolderName:System.IO.Path.Combine(picker.FolderName,"MayBi");
        });
        browse.Margin=new Thickness(10,0,0,0);browse.MinHeight=34;
        var folderRow=new DockPanel();DockPanel.SetDock(browse,Dock.Right);folderRow.Children.Add(browse);folderRow.Children.Add(folder);
        var folderBody=new StackPanel();
        folderBody.Children.Add(new TextBlock{Text=Localization.Text("Install folder"),FontSize=11,Foreground=Soft,Margin=new Thickness(0,0,0,6)});
        folderBody.Children.Add(folderRow);
        page.Children.Add(Card(FolderIcon,folderBody));

        var startup=new CheckBox{Content=Localization.Text("Start MayBi with Windows"),IsChecked=state.Startup,Foreground=Ink,VerticalAlignment=VerticalAlignment.Center};
        startup.Checked+=(_,_)=>state.Startup=true;startup.Unchecked+=(_,_)=>state.Startup=false;
        var startupBody=new StackPanel();startupBody.Children.Add(startup);
        var startupHint=Words(Localization.Text("Opens quietly in the tray when you sign in."),11,Soft);startupHint.Margin=new Thickness(0,4,0,0);startupBody.Children.Add(startupHint);
        page.Children.Add(Card(PowerIcon,startupBody));

        var components=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(4,4,0,0)};
        components.Children.Add(Icon(PackageIcon,15,Soft));
        var componentsText=Words(Localization.Text("Visual C++ and WebView2 are added automatically if they are missing."),11,Soft);componentsText.Margin=new Thickness(10,0,0,0);componentsText.MaxWidth=380;components.Children.Add(componentsText);
        page.Children.Add(components);

        if(state.Error.Length>0){var error=Words(state.Error,12,Danger);error.Margin=new Thickness(4,14,0,0);page.Children.Add(error);}

        var install=UI.CaptionButton("Install MayBi",()=>{},true);
        install.MinWidth=180;install.Height=42;install.Background=Lime;install.Foreground=Brushes.Black;install.Tag=new CornerRadius(21);
        install.Click+=async (_,_)=>await RunInstall(state,render);
        var cancel=UI.CaptionButton("Cancel",()=>window.Close());cancel.Height=42;cancel.MinWidth=110;cancel.Margin=new Thickness(10,0,0,0);cancel.Tag=new CornerRadius(21);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,22,0,0)};
        actions.Children.Add(install);actions.Children.Add(cancel);
        page.Children.Add(actions);
        install.Loaded+=(_,_)=>install.Focus();
        return page;
    }

    private static async Task RunInstall(State state,Action render)
    {
        string target;string? scene;bool startup=state.Startup;
        try{target=InstallPaths.Validate(state.Folder.Trim());scene=Installer.SceneHostPackage(state.Args);}
        catch(Exception ex){state.Error=Localization.Text("Installation failed: ")+ex.Message;render();return;}
        state.Error="";state.Page=Page.Installing;
        void Status(string english){state.Status=english;render();}
        try
        {
            if(InstallPaths.NeedsElevation(target))
            {
                // The Windows approval prompt can open behind this window, so say what is happening.
                Status("Waiting for Windows administrator approval… Look for the shield icon on the taskbar, then press Yes.");
                await Task.Run(()=>Installer.InstallElevated(target,startup,scene));
            }
            else
            {
                Status("Checking the Windows components MayBi needs…");
                await Task.Run(()=>InstallPrerequisites.Ensure());
                Status("Installing MayBi…");
                await Task.Delay(50);
                Installer.Install(target,startup,scene);
            }
            state.Installed=target;state.Page=Page.Done;render();
        }
        catch(Exception ex){state.Error=Localization.Text("Installation failed: ")+ex.Message;state.Page=Page.Setup;render();}
    }

    private static FrameworkElement InstallingPage(State state)
    {
        var page=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,0,40)};
        page.Children.Add(Badge(state.Status.StartsWith("Waiting",StringComparison.Ordinal)?ShieldIcon:PackageIcon,UI.Brush("#1FC7FF91"),Lime));
        page.Children.Add(new TextBlock{Text=Localization.Text("Installing MayBi…"),FontSize=24,FontWeight=FontWeights.SemiBold,Foreground=Ink,Margin=new Thickness(0,20,0,8)});
        page.Children.Add(Words(Localization.Text(state.Status),13,Soft));
        page.Children.Add(new ProgressBar{IsIndeterminate=true,Height=4,Margin=new Thickness(0,22,40,0),Foreground=Lime,Background=Hairline,BorderThickness=new Thickness(0)});
        return page;
    }

    private static FrameworkElement DonePage(Window window,State state)
    {
        string folder=state.Installed??state.Folder;
        var page=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,0,40)};
        page.Children.Add(Badge(CheckIcon,Lime,UI.Brush("#101114")));
        page.Children.Add(new TextBlock{Text=Localization.Text("MayBi is ready"),FontSize=28,FontWeight=FontWeights.SemiBold,Foreground=Ink,Margin=new Thickness(0,20,0,8)});
        page.Children.Add(Words(Localization.Format("Installed in {0}",folder),13,Soft));
        string executable=System.IO.Path.Combine(folder,"MayBi.exe");
        if(OtherCopyRunning(executable))
        {
            var note=Words(Localization.Text("Another copy of MayBi is running. It will be closed when you open the installed one."),12,Soft);
            note.Margin=new Thickness(0,12,40,0);page.Children.Add(note);
        }
        var open=UI.CaptionButton("Open MayBi",()=>{},true);
        open.MinWidth=180;open.Height=42;open.Background=Lime;open.Foreground=Brushes.Black;open.Tag=new CornerRadius(21);
        open.Click+=async (_,_)=>
        {
            open.IsEnabled=false;
            await CloseOtherCopies(executable);
            try{Installer.Launch(folder,state.Language);}catch(Exception){ /* Windows shows its own error for a missing file. */ }
            window.Close();
        };
        var close=UI.CaptionButton("Close",()=>window.Close());close.Height=42;close.MinWidth=110;close.Margin=new Thickness(10,0,0,0);close.Tag=new CornerRadius(21);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,26,0,0)};
        actions.Children.Add(open);actions.Children.Add(close);
        page.Children.Add(actions);
        open.Loaded+=(_,_)=>open.Focus();
        return page;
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

    private static Border Card(string icon,UIElement body)
    {
        var row=new DockPanel();
        var glyph=Icon(icon,20,Lime);glyph.VerticalAlignment=VerticalAlignment.Top;glyph.Margin=new Thickness(0,2,14,0);
        DockPanel.SetDock(glyph,Dock.Left);row.Children.Add(glyph);row.Children.Add(body);
        return new Border{Background=Glass,BorderBrush=Hairline,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(16),Padding=new Thickness(16,14,16,14),Margin=new Thickness(0,0,0,10),Child=row};
    }
    private static Border Badge(string icon,Brush fill,Brush ink)
        =>new Border{Width=56,Height=56,CornerRadius=new CornerRadius(28),Background=fill,HorizontalAlignment=HorizontalAlignment.Left,Child=Icon(icon,26,ink,2.2)};
    private static Button IconButton(string icon,string english,Action action)
    {
        var button=new Button{Content=Icon(icon,16,Soft),Width=34,Height=34,Padding=new Thickness(0),Tag=new CornerRadius(17)};
        UI.LocalizedName(button,english);button.ToolTip=Localization.Text(english);button.Click+=(_,_)=>action();
        return button;
    }
    private static FrameworkElement Icon(string data,double size,Brush color,double stroke=1.7)
    {
        var path=new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Stroke=color,StrokeThickness=stroke,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
        var canvas=new Canvas{Width=24,Height=24};canvas.Children.Add(path);
        return new Viewbox{Width=size,Height=size,Child=canvas,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
    }
    private static TextBlock Words(string text,double size,Brush color)
        =>new TextBlock{Text=text,FontSize=size,Foreground=color,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    private static void RoundCorners(Window window)
    {
        var handle=new WindowInteropHelper(window).Handle;int round=2;
        _=DwmSetWindowAttribute(handle,33,ref round,sizeof(int));
    }
    [DllImport("dwmapi.dll")]private static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
}
