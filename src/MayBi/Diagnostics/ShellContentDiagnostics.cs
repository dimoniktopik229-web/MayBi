using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

internal static class ShellContentDiagnostics
{
    private static string evidence="";
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Shell content diagnostics require an isolated synthetic profile.");
        evidence=Path.Combine(directory,"shell-geometry-evidence.txt");File.WriteAllText(evidence,"");
        var finder=app.MayFinder??throw new InvalidOperationException("No diagnostic MayFinder.");
        var panels=(MayFinderPanels)typeof(MayFinderWindow).GetField("panels",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(finder)!;
        if(!panels.Diagnostics)throw new InvalidOperationException("Refusing a live Shell controller.");
        int before=panels.NativeWriteCount;app.Settings.ReduceMotion=true;Motion.Configure(app.Settings);
        foreach(string style in new[]{"Glass","Dark","Light"})
        {
            app.Settings.MayFinderStyle=style;app.ChangeSettings();finder.ShowPanel("control");await Task.Delay(100);var host=finder.FlyoutWindow;
            StartVisualDiagnostics.Save(host,Path.Combine(directory,"shell-control-"+style+".png"));
            var buttons=Diagnostics.Descendants(host).OfType<Button>().ToArray();var windows=buttons.Single(b=>UI.Identity(b)=="Окна");var projection=buttons.Single(b=>UI.Identity(b)=="Проекция");var focus=buttons.Single(b=>UI.Identity(b)=="Фокусировка");var desktop=buttons.Single(b=>UI.Identity(b)=="Рабочий стол");
            Point At(Button button)=>button.TranslatePoint(new(),host);
            check(style+" shell control preserves requested 2 by 2 order",At(windows).X<At(projection).X&&At(windows).Y<At(focus).Y&&At(focus).X<At(desktop).X&&Math.Abs(At(windows).Y-At(projection).Y)<1);
            check(style+" compact lower control captions remain complete and retain full accessible names",new[]{focus,desktop}.All(button=>
            {
                var caption=Diagnostics.Descendants(button).OfType<TextBlock>().Single();caption.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                return caption.DesiredSize.Width<=caption.ActualWidth+.5&&(caption.Text is "Фокус" or "Раб. стол")&&button.ToolTip is string full&&full==UI.Identity(button);
            }));
            desktop.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(50);check(style+" desktop opens its own panel",Diagnostics.Descendants(host).OfType<CheckBox>().Any(c=>UI.Identity(c)=="Показывать значки рабочего стола"));
            var toggle=Diagnostics.Descendants(host).OfType<CheckBox>().Single();toggle.IsChecked=false;toggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));check(style+" desktop diagnostics block shell writes",panels.NativeWriteCount==before&&toggle.IsChecked==true);
            StartVisualDiagnostics.Save(host,Path.Combine(directory,"shell-desktop-"+style+".png"));finder.HidePanel();
        }
        app.Settings.StartContentEnabled=app.Settings.StartRecommendedApps=app.Settings.StartRecommendedFiles=true;app.Settings.StartContentMode="Recommended";app.Settings.StartRecommendedRows=2;app.Settings.StartMenuEnabled=true;app.Settings.StartMenuPhonePanel=false;
        var menu=new CornerStartWindow(app,true);int executed=0;using var timer=new StartPowerTimer(_=>executed++,_=>{});
        menu.SetRecentFixture(Enumerable.Range(0,6).Select(i=>new StartRecentItem(i==0?"Синтетическое приложение с длинным названием":"Тестовый элемент "+i,"C:/synthetic/"+i+".txt",i%2==0?"Recently installed":"Downloaded",DateTime.Today.AddMinutes(-i))).ToArray());
        try
        {
            menu.Show();menu.Open(false);await Task.Delay(100);
            foreach(double dpi in new[]{1d,1.25,1.5})StartVisualDiagnostics.Save(menu,Path.Combine(directory,$"shell-recommended-{dpi*100:0}.png"),dpi);
            var grid=Diagnostics.Descendants(menu).OfType<Grid>().Single(g=>System.Windows.Automation.AutomationProperties.GetAutomationId(g)=="StartRecommendations");
            check("Shell recommendations use exactly two columns and two rows by default",grid.ColumnDefinitions.Count==2&&grid.RowDefinitions.Count==2&&grid.Children.Count==4);
            var recommendations=grid.Children.OfType<Button>().ToArray();
            var recommendationChecks=recommendations.Select(button=>new[]{FullyVisible(menu,button,menu.Contour,button)}.Concat(Diagnostics.Descendants(button).OfType<TextBlock>().Select(text=>FullyVisible(menu,text,menu.Contour,button))).ToArray()).ToArray();
            check("Shell all four recommendations and both metadata rows are fully visible in the current native viewport",recommendations.Length==4&&recommendationChecks.All(results=>results.All(pass=>pass)));
            check("Shell recommendation fix retains the established Start height",menu.ActualHeight<=536.1);
            check("Shell recommendations have no show-all button or inline mode switch",!Diagnostics.Descendants(menu).OfType<Button>().Any(b=>UI.Identity(b) is "All" or "Show less" or "Recommended" or "Recent"));
            menu.DiagnosticShowPower(timer);await Task.Delay(100);var view=((StartPowerFlyout)menu.PowerFlyoutVisual!).PowerView;
            check("Shell power every visible button has a tooltip",Diagnostics.Descendants(view).OfType<Button>().Where(b=>b.IsVisible).All(b=>b.ToolTip!=null));
            var restart=Diagnostics.Descendants(view).OfType<Button>().Single(b=>UI.Identity(b)=="Restart");restart.Focus();await Task.Delay(30);check("Shell power keyboard focus opens the action tooltip",restart.ToolTip is ToolTip{IsOpen:true});
            view.Focus();
            var amount=Diagnostics.Descendants(view).OfType<TextBox>().Single(text=>UI.Identity(text)=="Delay amount");var units=Diagnostics.Descendants(view).OfType<Button>().Where(button=>UI.Identity(button) is "Seconds" or "Minutes" or "Hours").ToArray();
            bool timeReachable=true;
            foreach(var control in new FrameworkElement[]{amount}.Concat(units))
            {
                control.BringIntoView();await Task.Delay(30);menu.UpdateLayout();
                timeReachable&=FullyVisible(menu,control,menu.Contour,control)&&((StartPowerFlyout)menu.PowerFlyoutVisual!).Clip!.FillContains(control.TranslatePoint(new Point(control.ActualWidth/2,control.ActualHeight/2),menu.PowerFlyoutVisual!));
            }
            check("Shell power duration input and every unit are fully reachable by scrolling and hit testing",timeReachable&&units.Length==3);
            StartVisualDiagnostics.Save(menu.PowerFlyoutVisual!,Path.Combine(directory,"shell-power-time-entry.png"),backdrop:UI.Brush("#59616D"));view.OptionsScroll.ScrollToTop();menu.UpdateLayout();
            StartVisualDiagnostics.Save(menu.PowerFlyoutVisual!,Path.Combine(directory,"shell-power.png"),backdrop:UI.Brush("#59616D"));
            check("Shell visual checks never execute system power or desktop writes",executed==0&&panels.NativeWriteCount==before);
        }
        finally{menu.DisposeMenu();finder.HidePanel();app.Settings.StartContentMode="Recent";}
    }
    private static bool FullyVisible(Window host,FrameworkElement target,Geometry contour,FrameworkElement hitOwner)
    {
        string identity=target is TextBlock text?"Text:"+text.Text:target.GetType().Name+":"+UI.Identity(target);
        bool Fail(string reason){File.AppendAllText(evidence,"FAIL "+identity+" "+reason+Environment.NewLine);return false;}
        if(!target.IsVisible||target.ActualWidth<1||target.ActualHeight<1)return Fail("not-visible/zero-size");
        var region=CreateRectRgn(0,0,0,0);var hwnd=new WindowInteropHelper(host).Handle;
        try
        {
            if(GetWindowRgn(hwnd,region)<=0||!Native.GetWindowRect(hwnd,out var native))return Fail("no-native-region");
            var bounds=target.TransformToAncestor(host).TransformBounds(new Rect(target.RenderSize));
            File.AppendAllText(evidence,identity+" bounds="+bounds+Environment.NewLine);
            for(DependencyObject? node=target;node!=null&&node!=host;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))
            {
                if(node is ScrollContentPresenter viewport)
                {
                    var viewportBounds=viewport.TransformToAncestor(host).TransformBounds(new Rect(viewport.RenderSize));
                    File.AppendAllText(evidence,"  viewport="+viewportBounds+Environment.NewLine);
                    if(bounds.Top<viewportBounds.Top-.5||bounds.Bottom>viewportBounds.Bottom+.5||bounds.Left<viewportBounds.Left-.5||bounds.Right>viewportBounds.Right+.5)return Fail("outside viewport "+viewportBounds);
                }
            }
            double inset=Math.Min(2,Math.Min(target.ActualWidth,target.ActualHeight)/4);
            foreach(var local in new[]{new Point(inset,inset),new Point(target.ActualWidth-inset,inset),new Point(inset,target.ActualHeight-inset),new Point(target.ActualWidth-inset,target.ActualHeight-inset),new Point(target.ActualWidth/2,target.ActualHeight/2)})
            {
                var point=target.TranslatePoint(local,host);var screen=target.PointToScreen(local);
                if(!contour.FillContains(point)||!PtInRegion(region,(int)Math.Round(screen.X-native.Left),(int)Math.Round(screen.Y-native.Top)))return Fail("outside native/contour at "+point);
                for(DependencyObject? ancestor=target;ancestor!=null&&ancestor!=host;ancestor=ancestor is Visual?VisualTreeHelper.GetParent(ancestor):LogicalTreeHelper.GetParent(ancestor))
                    if(ancestor is FrameworkElement{Clip:{} clip} clipped&&!clip.FillContains(target.TranslatePoint(local,clipped)))return Fail("ancestor clip "+clipped.GetType().Name+" "+clip.Bounds+" at "+target.TranslatePoint(local,clipped));
            }
            // A rounded Button deliberately passes through its transparent
            // rectangular corners. Check its actual body at the center and four
            // edge midpoints; the full rectangle still passed all clip checks above.
            foreach(var local in new[]{new Point(inset,target.ActualHeight/2),new Point(target.ActualWidth-inset,target.ActualHeight/2),new Point(target.ActualWidth/2,inset),new Point(target.ActualWidth/2,target.ActualHeight-inset),new Point(target.ActualWidth/2,target.ActualHeight/2)})
            {
                var point=target.TranslatePoint(local,host);
                var hit=host.InputHitTest(point) as DependencyObject;bool reached=false;
                for(var node=hit;node!=null;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))if(node==hitOwner){reached=true;break;}
                if(!reached)return Fail("hit at "+point+" reached "+hit?.GetType().Name+" "+(hit==null?"":UI.Identity(hit))+" instead of "+hitOwner.GetType().Name+":"+UI.Identity(hitOwner));
            }
            File.AppendAllText(evidence,"PASS "+identity+" full viewport/native/ancestor clip bounds; center and four edge-midpoint hit targets"+Environment.NewLine);
            return true;
        }
        finally{MayFinderGlass.DeleteObject(region);}
    }
    [DllImport("gdi32.dll")]private static extern IntPtr CreateRectRgn(int left,int top,int right,int bottom);
    [DllImport("gdi32.dll")]private static extern bool PtInRegion(IntPtr region,int x,int y);
    [DllImport("user32.dll")]private static extern int GetWindowRgn(IntPtr window,IntPtr region);
}
