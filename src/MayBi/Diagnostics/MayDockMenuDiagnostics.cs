using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Renders the MayDock right-click menus (mockup A) with synthetic apps in every
// theme, so the real menu can be compared with the approved mockup. Pictures
// go to diagnostics\dock-menu: "*-alpha.png" keeps the menu's own transparency,
// "*.png" shows it over a soft synthetic backdrop.
internal static class MayDockMenuDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        check("MayDock menu styles load",MayDockMenuLook.StylesLoad());
        string folder=Path.Combine(directory,"dock-menu");Directory.CreateDirectory(folder);
        var s=app.Settings;
        string oldStyle=s.MayFinderStyle,oldLanguage=s.UiLanguage;bool oldHigh=s.AccessibilityHighContrast,oldEco=s.EcoMode,oldMotion=s.ReduceMotion;
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];double scale=Native.Scale(screen);var area=screen.WorkingArea;
        var backdrop=new LinearGradientBrush(Color.FromRgb(0x5B,0x6E,0x8C),Color.FromRgb(0xC9,0x8E,0x6A),new Point(0,0),new Point(1,1));
        var anchor=new Border{Width=44,Height=44,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(40,30,0,0),Background=Brushes.Transparent};
        var grid=new Grid{Background=backdrop};grid.Children.Add(anchor);
        var fixture=new StableWindow{Title="MayBi synthetic dock menu fixture",Width=Math.Min(760,(area.Width-64)/scale),Height=Math.Min(900,(area.Height-64)/scale),Left=(area.Left+32)/scale,Top=(area.Top+32)/scale,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,ShowActivated=false,Topmost=true,Content=grid};
        try
        {
            s.UiLanguage="ru";s.ReduceMotion=true;s.EcoMode=false;Localization.Configure(s);Motion.Configure(s);
            fixture.Show();await Task.Delay(150);
            using var coordinator=new MayDockCoordinator(app,fixture:true,headless:true);
            coordinator.SetFixture([]);
            var dock=coordinator.Dock??throw new InvalidOperationException("Synthetic MayDock failed to initialize.");
            var cover=Cover();
            dock.DiagnosticMedia=entry=>entry.Id=="fixture-music"
                ?new MayDockMenuLook.MediaView{Title="Ночной город",Artist="Исполнитель",Cover=cover,Playing=true,CanPrevious=true,CanNext=true,CanToggle=true}
                :null;
            string firefox=@"C:\Program Files\Mozilla Firefox\firefox.exe",explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
            string notepad=Path.Combine(Environment.SystemDirectory,"notepad.exe");
            DockWindow Window(long handle,string path,string title)=>new((IntPtr)handle,(uint)Environment.ProcessId,path,Path.GetFileName(path),title,screen.DeviceName,false,ProcessCreated:1);
            var cases=new (string Name,DockEntry Entry)[]
            {
                ("firefox",new("fixture-firefox",new(){Name="Firefox",Target=firefox},true,[Window(0x1001,firefox,"GitHub — MayBi — Mozilla Firefox"),Window(0x1002,firefox,"Новая вкладка — Mozilla Firefox")])),
                ("explorer",new("fixture-explorer",new(){Name="Проводник",Target="explorer.exe"},true,[Window(0x2001,explorer,"Загрузки")])),
                ("music",new("fixture-music",new(){Name="Музыка",Target=@"C:\Fixture\Music.exe"},true,[Window(0x3001,@"C:\Fixture\Music.exe","Музыка")])),
                ("not-running",new("fixture-notepad",new(){Name="Блокнот",Target=notepad},true,[]))
            };
            foreach(var (theme,style,high) in new[]{("glass","Glass",false),("dark","Dark",false),("light","Light",false),("high-contrast","Dark",true)})
            {
                s.MayFinderStyle=style;s.AccessibilityHighContrast=high;Accessibility.Configure(s);Motion.Configure(s);
                foreach(var (name,entry) in cases)
                {
                    var menu=dock.BuildWindowMenu(anchor,entry);
                    check($"Dock menu {name} ({theme}) has a header and actions",menu.Items.Count>=4);
                    var surface=await Show(menu,anchor);
                    if(name=="firefox")
                    {
                        var face=menu.Template?.FindName("MenuSurface",menu) as FrameworkElement;
                        check($"Dock menu ({theme}) shows every row without scrolling",menu.Template?.FindName("MenuSurface",menu) is Border {Child:Grid g}&&g.Children.OfType<ScrollViewer>().FirstOrDefault() is {} viewer&&viewer.ScrollableHeight<0.5);
                        check($"Dock menu ({theme}) keeps room for its shadow around the surface",face!=null&&face.Margin==MayDockMenuShadow.Space&&Math.Abs(face.ActualWidth-MayDockMenuLook.Width)<0.5);
                    }
                    Save(surface,folder,$"{theme}-{name}",backdrop);
                    if(name=="firefox")
                    {
                        var icon=menu.Items.OfType<MenuItem>().FirstOrDefault(i=>i.HasItems&&i.Header is TextBlock t&&t.Text==Localization.Text("Dock icon"));
                        check($"Dock menu ({theme}) groups icon settings in one submenu",icon!=null);
                        if(icon!=null)
                        {
                            icon.IsSubmenuOpen=true;await Task.Delay(260);
                            if(icon.Template.FindName("PART_Popup",icon) is Popup {Child:FrameworkElement sub})Save(VisualTreeHelper.GetParent(sub) as FrameworkElement??sub,folder,$"{theme}-submenu",backdrop);
                            icon.IsSubmenuOpen=false;
                        }
                    }
                    menu.IsOpen=false;await Task.Delay(120);
                }
                var empty=dock.BuildDockMenu();
                check($"Empty dock menu ({theme}) is built",empty.Items.Count>=6);
                Save(await Show(empty,anchor),folder,$"{theme}-dock",backdrop);
                empty.IsOpen=false;await Task.Delay(120);
            }
        }
        finally
        {
            fixture.Close();
            s.MayFinderStyle=oldStyle;s.UiLanguage=oldLanguage;s.AccessibilityHighContrast=oldHigh;s.EcoMode=oldEco;s.ReduceMotion=oldMotion;
            Localization.Configure(s);Motion.Configure(s);Accessibility.Configure(s);
        }
    }
    private static async Task<FrameworkElement> Show(ContextMenu menu,FrameworkElement anchor)
    {
        menu.PlacementTarget=anchor;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;
        await Task.Delay(320);menu.UpdateLayout();return menu;
    }
    private static void Save(FrameworkElement element,string folder,string name,Brush backdrop)
    {
        StartVisualDiagnostics.Save(element,Path.Combine(folder,name+"-alpha.png"),scale:2);
        StartVisualDiagnostics.Save(element,Path.Combine(folder,name+".png"),scale:2,backdrop:backdrop);
    }
    private static BitmapSource Cover()
    {
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0xE0,0x6D,0x4F),Color.FromRgb(0x4B,0x3C,0x8F),45),null,new Rect(0,0,96,96));
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(0x70,0xFF,0xFF,0xFF)),null,new Point(48,48),22,22);
        }
        var image=new RenderTargetBitmap(96,96,96,96,PixelFormats.Pbgra32);image.Render(visual);image.Freeze();return image;
    }
}
