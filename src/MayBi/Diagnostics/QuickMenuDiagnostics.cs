using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

// Draws the right-click menus of the island, the dock and the capsules in every
// theme to diagnostics\quick-menu, and checks that changes wait for Apply.
internal static class QuickMenuDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        string folder=Path.Combine(directory,"quick-menu");Directory.CreateDirectory(folder);
        var s=app.Settings;
        string oldStyle=s.MayFinderStyle,oldLanguage=s.UiLanguage;bool oldEco=s.EcoMode,oldMotion=s.ReduceMotion;double oldWidth=s.Width;
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];double scale=Native.Scale(screen);var area=screen.WorkingArea;
        var backdrop=new LinearGradientBrush(Color.FromRgb(0x5B,0x6E,0x8C),Color.FromRgb(0xC9,0x8E,0x6A),new Point(0,0),new Point(1,1));
        var anchor=new Border{Width=44,Height=44,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(40,30,0,0),Background=Brushes.Transparent};
        var grid=new Grid{Background=backdrop};grid.Children.Add(anchor);
        var fixture=new StableWindow{Title="MayBi synthetic quick menu fixture",Width=Math.Min(760,(area.Width-64)/scale),Height=Math.Min(900,(area.Height-64)/scale),Left=(area.Left+32)/scale,Top=(area.Top+32)/scale,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,ShowActivated=false,Topmost=true,Content=grid};
        try
        {
            s.UiLanguage="ru";s.ReduceMotion=true;s.EcoMode=false;Localization.Configure(s);Motion.Configure(s);
            fixture.Show();await Task.Delay(150);
            using var coordinator=new MayDockCoordinator(app,fixture:true,headless:true);
            coordinator.SetFixture([]);
            var dock=coordinator.Dock??throw new InvalidOperationException("Synthetic MayDock failed to initialize.");
            foreach(var style in new[]{"Glass","Dark","Light"})
            {
                s.MayFinderStyle=style;Accessibility.Configure(s);Motion.Configure(s);
                foreach(var (name,menu) in new[]{("island",OverlayWindow.BuildQuickMenu(app)),("dock",dock.BuildDockMenu()),("capsules",MayFinderWindow.BuildCapsuleQuickMenu(app,"right")),("capsule-activity",MayFinderWindow.BuildCapsuleQuickMenu(app,"activity"))})
                {
                    menu.PlacementTarget=anchor;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;
                    await Task.Delay(320);menu.UpdateLayout();
                    Save(menu,folder,$"{style.ToLowerInvariant()}-{name}",backdrop);
                    menu.IsOpen=false;await Task.Delay(120);
                }
            }

            // A change stays in the menu until Apply.
            s.Width=260;
            var quick=new QuickSettingsMenu(app,"menu-island","Island");
            quick.Stepper("Width",x=>(int)x.Width,(x,v)=>x.Width=v,20,(int)Settings.ClosedWidthMin,(int)Settings.ClosedWidthMax);
            quick.Footer();
            check("A fresh quick menu has nothing to apply",!quick.Dirty);
            quick.Draft.Width=280;quick.Refresh();
            check("A quick menu change waits for Apply",quick.Dirty&&app.Settings.Width==260);
            quick.Menu.PlacementTarget=anchor;quick.Menu.Placement=PlacementMode.Bottom;quick.Menu.IsOpen=true;
            await Task.Delay(320);quick.Menu.UpdateLayout();
            Save(quick.Menu,folder,"light-changed",backdrop);
            quick.Menu.IsOpen=false;await Task.Delay(120);
            check("Apply saves the quick menu change",quick.Commit()&&app.Settings.Width==280);

            // Alt + click takes the press and opens settings; a plain click does not.
            int opened=0;bool alt=false,enabled=true;
            var target=new Border{Width=40,Height=40,Background=Brushes.Transparent};grid.Children.Add(target);
            QuickSettingsMenu.AltClick(target,()=>enabled,()=>opened++,()=>alt);
            bool Click()
            {
                var down=new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount,System.Windows.Input.MouseButton.Left){RoutedEvent=UIElement.PreviewMouseLeftButtonDownEvent};
                target.RaiseEvent(down);
                var up=new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount,System.Windows.Input.MouseButton.Left){RoutedEvent=UIElement.PreviewMouseLeftButtonUpEvent};
                target.RaiseEvent(up);
                return down.Handled;
            }
            check("A plain click passes through",!Click()&&opened==0);
            alt=true;check("Alt + click opens the element settings",Click()&&opened==1);
            enabled=false;check("Alt + click can be turned off",!Click()&&opened==1);
        }
        finally
        {
            fixture.Close();
            s.Width=oldWidth;s.MayFinderStyle=oldStyle;s.UiLanguage=oldLanguage;s.EcoMode=oldEco;s.ReduceMotion=oldMotion;
            Localization.Configure(s);Motion.Configure(s);Accessibility.Configure(s);
        }
    }
    private static void Save(FrameworkElement element,string folder,string name,Brush backdrop)
        =>StartVisualDiagnostics.Save(element,Path.Combine(folder,name+".png"),scale:2,backdrop:backdrop);
}
