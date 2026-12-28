using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

internal static class ContextMenuMaterialDiagnostics
{
    private sealed class Checker:FrameworkElement
    {
        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.White,null,new Rect(RenderSize));
            for(int y=0;y<ActualHeight;y+=12)for(int x=0;x<ActualWidth;x+=12)
                if((x/12+y/12)%2==0)dc.DrawRectangle(Brushes.Black,null,new Rect(x,y,Math.Min(12,ActualWidth-x),Math.Min(12,ActualHeight-y)));
        }
    }
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!MayFinderGlass.Measure)throw new InvalidOperationException("Context menu fixtures require isolated diagnostics.");
        var sampleArea=new Rect(-800,0,800,520);
        var sampleSize=new Size(240,140);
        foreach(var (name,parent,expected) in new[]
        {
            ("left edge",new Rect(-800,100,300,220),new Point(-496,120)),
            ("right edge",new Rect(-300,100,300,220),new Point(-544,120)),
            ("above",new Rect(-630,300,470,220),new Point(-610,156)),
            ("below",new Rect(-630,0,470,220),new Point(-610,224))
        })
        {
            var sampleAnchor=new Point(parent.Left+20,parent.Top+20);
            var result=AdjacentContextMenu.Place(sampleAnchor,parent,sampleArea,sampleSize,4,false);
            check("Adjacent submenu placement at "+name,result.Location==expected&&sampleArea.Contains(result)&&!result.IntersectsWith(parent));
        }
        bool screenProof=MayFinderCompositionDiagnostics.CanRunVisibleFixture(Environment.GetCommandLineArgs());
        string oldStyle=app.Settings.MayFinderStyle,oldMenuStyle=app.Settings.ContextMenuStyle;bool oldEco=app.Settings.EcoMode,oldHigh=app.Settings.AccessibilityHighContrast;
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];double scale=Native.Scale(screen);var area=screen.WorkingArea;
        var anchor=new Button{Content="Синтетический элемент · ПКМ",Width=290,Height=38,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new(35)};
        var grid=new Grid();grid.Children.Add(new Checker());grid.Children.Add(anchor);
        var fixture=new StableWindow{Title="MayBi synthetic context menu fixture",Width=Math.Min(700,(area.Width-64)/scale),Height=Math.Min(560,(area.Height-64)/scale),Left=(area.Left+32)/scale,Top=(area.Top+32)/scale,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Topmost=screenProof,ShowActivated=false,ShowInTaskbar=false,Background=Brushes.White,Content=grid};
        var evidence=new List<object>();ContextMenu? menu=null;
        try
        {
            fixture.Show();await Task.Delay(120);
            foreach(var variant in new[]{("Glass",false,false,"Classic"),("Dark",false,false,"Classic"),("Light",false,false,"Classic"),
                ("Glass",true,false,"Classic"),("Glass",false,true,"Glass"),("Dark",false,false,"Glass")})
            {
                var (style,eco,high,menuStyle)=variant;
                bool selectedGlass=!high&&menuStyle=="Glass";
                string name=style+(eco?"-Eco":"")+(high?"-HighContrast":"")+(selectedGlass?"-GlassMenu":"");
                app.Settings.MayFinderStyle=style;app.Settings.ContextMenuStyle=menuStyle;app.Settings.EcoMode=eco;app.Settings.AccessibilityHighContrast=high;Motion.Configure(app.Settings);Accessibility.Configure(app.Settings);
                menu=new ContextMenu{PlacementTarget=anchor,Placement=PlacementMode.Bottom,MinWidth=310,Background=MayFinderAppearance.Surface};
                menu.Items.Add(new MenuItem{Header="Открыть окно"});menu.Items.Add(new MenuItem{Header="Закрепить в MayDock",IsCheckable=true,IsChecked=true});menu.Items.Add(new Separator());menu.Items.Add(new MenuItem{Header="Параметры приложения"});menu.Items.Add(new MenuItem{Header="Недоступное действие",IsEnabled=false});
                var nested=new MenuItem{Header="Положение на экране"};nested.Items.Add(new MenuItem{Header="Слева",IsCheckable=true,IsChecked=true});nested.Items.Add(new MenuItem{Header="Справа"});menu.Items.Insert(4,nested);
                anchor.ContextMenu=menu;menu.IsOpen=true;await Task.Delay(220);menu.UpdateLayout();
                check(name+" context menu receives shared material behavior",ContextMenuMaterial.GetEnabled(menu)&&ContextMenuMaterial.Handle(menu)!=IntPtr.Zero);
                check(name+" respects the chosen right-click style",ContextMenuMaterial.GetGlass(menu)==selectedGlass);
                string materialStyle=selectedGlass?"Glass":style;
                var conditions=SettingsBackdrop.ReadConditions() with{HighContrast=Accessibility.HighContrast};bool allowed=MayFinderGlass.NativeAllowed(materialStyle,true,Motion.SimplifyEffects,conditions,OperatingSystem.IsWindowsVersionAtLeast(10,0,22000));
                check(name+" context menu follows actual native policy",!ContextMenuMaterial.Active(menu)||allowed);
                check(name+" menu has a dense readable fill",menu.Background is SolidColorBrush fill&&fill.Color.A>=217);
                if(eco||high||materialStyle!="Glass")check(name+" context menu remains opaque with native material disabled",!ContextMenuMaterial.Active(menu)&&menu.Background is SolidColorBrush opaque&&opaque.Color.A==255);
                var first=(MenuItem)menu.Items[0];check(name+" normal menu text contrast meets 4.5",Contrast(first.Foreground,menu.Background)>=4.5);
                check(name+" menu selection contrast meets 4.5",Contrast((Brush)menu.Resources["SelectionText"],(Brush)menu.Resources["SelectionFill"])>=4.5);
                StartVisualDiagnostics.Save(menu,Path.Combine(directory,"context-menu-"+name+"-over-white.png"),backdrop:Brushes.White);
                StartVisualDiagnostics.Save(menu,Path.Combine(directory,"context-menu-"+name+"-over-black.png"),backdrop:Brushes.Black);
                nested.Focus();nested.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(nested),Environment.TickCount,Key.Right){RoutedEvent=Keyboard.KeyDownEvent});await Task.Delay(160);
                check(name+" Right arrow opens the nested menu",nested.IsSubmenuOpen);
                // Keep subsequent native popup checks useful even if keyboard
                // focus could not be acquired on an unattended desktop.
                nested.IsSubmenuOpen=true;await Task.Delay(80);
                var popup=nested.Template.FindName("PART_Popup",nested) as Popup;var nestedSurface=popup?.Child as FrameworkElement;
                check(name+" nested menu owns a visible separate popup",popup is {IsOpen:true}&&nestedSurface is {IsVisible:true}&&ContextMenuMaterial.Handle(nested)!=IntPtr.Zero&&ContextMenuMaterial.Handle(nested)!=ContextMenuMaterial.Handle(menu));
                check(name+" adjacent native popup remains in the work area and clears its parent",
                    NativeBounds(menu) is {} parentBounds&&NativeBounds(nested) is {} nestedBounds
                    &&area.Contains(nestedBounds)&&!parentBounds.IntersectsWith(nestedBounds));
                if(nestedSurface!=null)StartVisualDiagnostics.Save(nestedSurface,Path.Combine(directory,"context-submenu-"+name+".png"),backdrop:Brushes.White);
                var nestedFill=nested.Resources["ContextMenuFill"] as Brush;check(name+" submenu text contrast meets 4.5",nestedFill!=null&&Contrast(((MenuItem)nested.Items[0]).Foreground,nestedFill)>=4.5);
                ContextMenuMaterial.SuppressForDiagnostics(nested,true);await Task.Delay(40);
                check(name+" submenu compositor loss preserves opaque fallback",ContextMenuMaterial.BackdropHandle(nested)==IntPtr.Zero&&nested.Resources["ContextMenuFill"] is SolidColorBrush nestedOpaque&&nestedOpaque.Color.A==255);
                var nestedItem=(MenuItem)nested.Items[0];nestedItem.Focus();nestedItem.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(nestedItem),Environment.TickCount,Key.Left){RoutedEvent=Keyboard.KeyDownEvent});await Task.Delay(60);
                check(name+" Left arrow closes nested menu",!nested.IsSubmenuOpen);nested.IsSubmenuOpen=false;
                check(name+" closing submenu releases material popup",ContextMenuMaterial.Handle(nested)==IntPtr.Zero&&ContextMenuMaterial.BackdropHandle(nested)==IntPtr.Zero);
                if(style=="Glass"&&!eco&&!high)
                {
                    bool native=ContextMenuMaterial.Active(menu);string nativeStatus=ContextMenuMaterial.Status(menu);var nativeHandle=ContextMenuMaterial.BackdropHandle(menu);
                    if(screenProof&&native)
                    {
                        ContextMenuMaterial.NativeOpacityForDiagnostics(menu,0);await Task.Delay(100);using var off=Capture("context-menu-native-off");
                        ContextMenuMaterial.NativeOpacityForDiagnostics(menu,1);await Task.Delay(100);using var on=Capture("context-menu-native-on");
                        double edgesOff=0,edgesOn=0;int pairs=0;
                        for(int y=14;y<on.Height-14;y+=2)for(int x=16;x<32;x++)
                        {edgesOff+=Difference(off.GetPixel(x,y),off.GetPixel(x+4,y));edgesOn+=Difference(on.GetPixel(x,y),on.GetPixel(x+4,y));pairs++;}
                        double ratio=edgesOn/Math.Max(1,edgesOff);check("Native context menu visibly smooths synthetic checkerboard with unchanged WPF tint",pairs>100&&edgesOff>50&&ratio<.85);
                        evidence.Add(new{Kind="NativeScreenProof",Pairs=pairs,UnblurredEdges=edgesOff,BlurredEdges=edgesOn,BlurRatio=ratio});
                    }
                    ContextMenuMaterial.SuppressForDiagnostics(menu,true);await Task.Delay(60);
                    check("Context menu compositor loss keeps a fully opaque fallback",!ContextMenuMaterial.Active(menu)&&ContextMenuMaterial.BackdropHandle(menu)==IntPtr.Zero&&menu.Background is SolidColorBrush fallback&&fallback.Color.A==255);
                    check("Context menu fallback destroys native host",nativeHandle==IntPtr.Zero||!IsWindow(nativeHandle));
                    StartVisualDiagnostics.Save(menu,Path.Combine(directory,"context-menu-fallback.png"),backdrop:Brushes.White);
                    ContextMenuMaterial.SuppressForDiagnostics(menu,false);await Task.Delay(180);
                    evidence.Add(new{Name=name,NativeCommitted=native,Status=nativeStatus,ScreenProofRequested=screenProof});
                }
                // WPF's system menu fade completes after IsOpen becomes false;
                // Closed owns final HWND/material cleanup at that boundary.
                var handle=ContextMenuMaterial.BackdropHandle(menu);menu.IsOpen=false;await Task.Delay(240);
                check(name+" closing menu releases material and popup source",ContextMenuMaterial.BackdropHandle(menu)==IntPtr.Zero&&ContextMenuMaterial.Handle(menu)==IntPtr.Zero&&(handle==IntPtr.Zero||!IsWindow(handle)));
                menu.IsOpen=true;await Task.Delay(180);check(name+" reopening menu reacquires its own popup HWND",ContextMenuMaterial.Handle(menu)!=IntPtr.Zero);menu.IsOpen=false;await Task.Delay(240);
            }
        }
        finally
        {
            if(menu!=null)menu.IsOpen=false;fixture.Close();app.Settings.MayFinderStyle=oldStyle;app.Settings.ContextMenuStyle=oldMenuStyle;app.Settings.EcoMode=oldEco;app.Settings.AccessibilityHighContrast=oldHigh;Motion.Configure(app.Settings);Accessibility.Configure(app.Settings);
            File.WriteAllText(Path.Combine(directory,"context-menu-material-evidence.json"),JsonSerializer.Serialize(evidence,new JsonSerializerOptions{WriteIndented=true}));
        }
        System.Drawing.Bitmap Capture(string name)
        {
            var handle=ContextMenuMaterial.Handle(menu!);if(!Native.GetWindowRect(handle,out var r))throw new InvalidOperationException("Missing synthetic menu HWND.");
            var rect=new System.Drawing.Rectangle(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);var fixtureHandle=new WindowInteropHelper(fixture).Handle;
            void Covered()
            {
                if(!fixture.IsVisible||!Native.GetWindowRect(fixtureHandle,out var bounds)||!new System.Drawing.Rectangle(bounds.Left,bounds.Top,bounds.Right-bounds.Left,bounds.Bottom-bounds.Top).Contains(rect)||!screen.Bounds.Contains(rect))throw new InvalidOperationException("Screen capture extends beyond the opaque synthetic fixture.");
                bool reached=false,foreign=false;
                EnumWindows((hwnd,_)=>{if(hwnd==fixtureHandle){reached=true;return false;}if(!Native.IsWindowVisible(hwnd)||!Native.GetWindowRect(hwnd,out var other)||!new System.Drawing.Rectangle(other.Left,other.Top,other.Right-other.Left,other.Bottom-other.Top).IntersectsWith(rect))return true;DwmGetWindowAttribute(hwnd,14,out int cloaked,4);if(cloaked!=0)return true;GetWindowThreadProcessId(hwnd,out uint pid);if(pid!=(uint)Environment.ProcessId){foreign=true;return false;}return true;},IntPtr.Zero);
                if(!reached||foreign)throw new InvalidOperationException("A foreign window overlaps the synthetic menu; capture refused.");
            }
            Covered();DwmFlush();var image=new System.Drawing.Bitmap(rect.Width,rect.Height);
            try{using(var graphics=System.Drawing.Graphics.FromImage(image))graphics.CopyFromScreen(rect.Location,System.Drawing.Point.Empty,rect.Size);Covered();image.Save(Path.Combine(directory,name+".png"));return image;}catch{image.Dispose();throw;}
        }
        static System.Drawing.Rectangle? NativeBounds(Control control)
        {
            var handle=ContextMenuMaterial.Handle(control);
            return handle!=IntPtr.Zero&&Native.GetWindowRect(handle,out var bounds)
                ?System.Drawing.Rectangle.FromLTRB(bounds.Left,bounds.Top,bounds.Right,bounds.Bottom):null;
        }
    }
    private static double Contrast(Brush a,Brush b)
    {
        static double L(Brush brush){if(brush is not SolidColorBrush s)return 0;static double C(byte b){double v=b/255d;return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);}return .2126*C(s.Color.R)+.7152*C(s.Color.G)+.0722*C(s.Color.B);}
        double x=L(a),y=L(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);
    }
    private static int Difference(System.Drawing.Color a,System.Drawing.Color b)=>Math.Max(Math.Abs(a.R-b.R),Math.Max(Math.Abs(a.G-b.G),Math.Abs(a.B-b.B)));
    private delegate bool EnumWindowsCallback(IntPtr hwnd,IntPtr state);
    [DllImport("user32.dll")]private static extern bool EnumWindows(EnumWindowsCallback callback,IntPtr state);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll")]private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out int value,int size);
    [DllImport("dwmapi.dll")]private static extern int DwmFlush();
}
