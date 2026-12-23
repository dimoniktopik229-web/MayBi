using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace MayBi;
internal static class NewToolsDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("New tools fixtures require an isolated profile.");
        var finder=app.MayFinder??throw new InvalidOperationException("MayFinder was not initialized.");var tools=app.Tools;
        app.Settings.QuietHours=false;app.Settings.ReduceMotion=true;app.ChangeSettings();
        var note=tools.SeedDiagnosticTools();
        foreach(var (id,title,icon,value) in new[]{("fixture-record","Synthetic recording","screen","00:18"),("fixture-event","Synthetic event","timer","04:59"),("fixture-power","Synthetic power countdown","timer","12:00"),("workspace-restore","Synthetic workspace restore","windows","68%")})tools.PublishActivity(id,title,icon,value,"Synthetic fixture",()=>{},()=>tools.RemoveActivity(id));
        await Task.Delay(100);var surface=finder.Activities??throw new InvalidOperationException("Shared activity surface unavailable.");
        check("Shared activity uses a single native front capsule",surface.FrontWindow.IsVisible&&(surface.Joined?Math.Abs(surface.FrontWindow.Height-app.Settings.Height)<.01:Math.Abs(surface.FrontWindow.Width-96)<.01&&Math.Abs(surface.FrontWindow.Height-36)<.01));
        foreach(string style in new[]{"Glass","Dark"})
        {
            app.Settings.MayFinderStyle=style;app.ChangeSettings();surface.CloseReel();await Task.Delay(40);surface.FrontWindow.UpdateLayout();StartVisualDiagnostics.Save(surface.FrontWindow,Path.Combine(directory,"activity-front-"+style.ToLowerInvariant()+".png"));surface.OpenReel();await Task.Delay(80);surface.ReelWindow.UpdateLayout();
            check("Compact activity carousel has no panel or heading: "+style,surface.ReelWindow.IsVisible&&surface.ReelWindow.Width==96&&surface.ReelWindow.Height==120&&!Diagnostics.Descendants(surface.ReelWindow).OfType<TextBlock>().Any(t=>t.Text=="Activities"));
            check("Opening the activity carousel folds contextual controls: "+style,!finder.ToolsWindow.IsVisible&&!finder.FlyoutWindow.IsVisible);
            check("Activity carousel displays three complete 96 by 36 capsules: "+style,surface.VisibleCardBounds.Length==3&&surface.VisibleCardBounds.All(bounds=>Math.Abs(bounds.Width-96)<.01&&Math.Abs(bounds.Height-36)<.01)&&MayFinderGlass.Contains(surface.ReelWindow,new Point(48,102)));
            StartVisualDiagnostics.Save(island,Path.Combine(directory,"activity-island-"+style.ToLowerInvariant()+".png"));
            StartVisualDiagnostics.Save(surface.ReelWindow,Path.Combine(directory,"activity-carousel-"+style.ToLowerInvariant()+".png"));surface.Cycle(1);surface.Cycle(-1);surface.CloseReel();
            surface.OpenReel();await Task.Delay(40);CaptureActivityComposite(app,island,surface,Path.Combine(directory,"activity-anchor-composite-"+style.ToLowerInvariant()+".png"));surface.CloseReel();
            foreach(string id in new[]{"tools","tools-event","tools-record","tools-ocr","tools-workspaces","tools-note","tools-ducking","tools-phone"})
            {
                finder.ShowPanel(id);await Task.Delay(80);finder.FlyoutWindow.UpdateLayout();var window=finder.FlyoutWindow;
                var screen=System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(window).Handle).WorkingArea;Native.GetWindowRect(new WindowInteropHelper(window).Handle,out var bounds);
                check("Tool page is contained by the physical work area: "+style+"/"+id,window.IsVisible&&window.ActualHeight>40&&window.ActualWidth>100&&bounds.Left>=screen.Left-2&&bounds.Top>=screen.Top-2&&bounds.Right<=screen.Right+2&&bounds.Bottom<=screen.Bottom+2);
                StartVisualDiagnostics.Save(window,Path.Combine(directory,style.ToLowerInvariant()+"-"+id+".png"));if(style=="Dark")StartVisualDiagnostics.Save(window,Path.Combine(directory,id+".png"));finder.HidePanel();
            }
            await CaptureSettings(app,directory,style,check);
            await CaptureStart(app,directory,style,check);
        }
        tools.DesktopNotes.Delete(note);tools.CancelEvent();
        await DesktopToolsDiagnostics.Run(app,Path.Combine(directory,"desktop-tools"),check);
        await PlanningTools(app,finder,directory,check);
        await PetCharactersDiagnostics.Run(app,Path.Combine(directory,"pet-characters"),check);
        foreach(var activity in tools.ActivityRegistry.Ordered(app.Settings).ToArray())tools.RemoveActivity(activity.Id);check("Removing all fixtures dismisses the shared slot",!surface.FrontWindow.IsVisible);await Task.Delay(10);
    }

    private static async Task PlanningTools(App app,MayFinderWindow finder,string directory,Action<string,bool> check)
    {
        var window=finder.FlyoutWindow;
        async Task Show(string id)
        {
            finder.ShowPanel(id);await Task.Delay(120);window.UpdateLayout();
            StartVisualDiagnostics.Save(window,Path.Combine(directory,id+"-fixture.png"));
        }
        app.Store.Save("world-hours",new WorldHoursDocument{Cities=[new("GMT Standard Time",new(9,0),new(18,0)),new("Tokyo Standard Time",new(10,0),new(19,0))]});
        try
        {
            await Show("tools-world-hours");
            var slider=Diagnostics.Descendants(window).OfType<Slider>().Single(control=>UI.Identity(control)=="Meeting time in your time zone");
            var clocks=Diagnostics.Descendants(window).OfType<TextBlock>().Where(control=>control.Text.Contains(" · ")&&control.FontSize==16).ToArray();
            string[] before=clocks.Select(clock=>clock.Text).ToArray();
            slider.Value=slider.Value>=720?300:900;
            check("Working hours preview updates both actual city clocks without rebuilding their rows",clocks.Length==2
                &&clocks.Select(clock=>clock.Text).Zip(before).All(times=>times.First!=times.Second)
                &&clocks.All(clock=>Diagnostics.Descendants(window).Contains(clock)));
            app.Productivity.AddTask("Synthetic daily plan task");
            await Show("tools-daily-plan");
            var list=Diagnostics.Descendants(window).OfType<ListBox>().Single(control=>UI.Identity(control)=="Tasks to add to today");
            list.SelectedItem=list.Items.OfType<TaskItem>().Single(item=>item.Text=="Synthetic daily plan task");
            var add=Diagnostics.Descendants(window).OfType<Button>().Single(control=>UI.Identity(control)=="Add selected task to today");
            add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("MayFinder daily plan stores the selected underlying task ID once",app.Store.Load<DailyPlanDocument>("daily-plan").Today.Any(item=>item.Text=="Synthetic daily plan task"));
            await Show("tools-resource-budget");
            var cpu=Diagnostics.Descendants(window).OfType<ComboBox>().Single(control=>UI.Identity(control)=="CPU target");
            cpu.SelectedIndex=2;
            check("Resource budget keeps the real configured CPU target and renders its synthetic measurement",app.Store.Load<MayBiBudgetDocument>("maybi-resource-budget").CpuLimitPercent==5
                &&Diagnostics.Descendants(window).OfType<TextBlock>().Any(text=>text.Text.Contains("1.35%")&&text.Text.Contains("5%")));
        }
        finally{finder.HidePanel();}
    }
    private static void CaptureActivityComposite(App app,OverlayWindow island,ActivityCapsuleSurface surface,string path)
    {
        var crop=new Rect((island.ActualWidth-island.MayFinderAnchorWidth)/2,0,island.MayFinderAnchorWidth,app.Settings.Height);var scale=VisualTreeHelper.GetDpi(island).DpiScaleX;var at=island.PointToScreen(crop.TopLeft);var islandBounds=new Rect(at,new Size(crop.Width*scale,crop.Height*scale));
        static Rect Physical(Window window){var origin=window.PointToScreen(new Point());var dpi=VisualTreeHelper.GetDpi(window);return new Rect(origin,new Size(window.ActualWidth*dpi.DpiScaleX,window.ActualHeight*dpi.DpiScaleY));}
        var front=Physical(surface.FrontWindow);var reel=Physical(surface.ReelWindow);var total=Rect.Union(Rect.Union(islandBounds,front),reel);total.Inflate(12,12);var drawing=new DrawingVisual();
        using(var dc=drawing.RenderOpen())
        {
            dc.DrawRectangle(UI.Brush("#536F79"),null,new Rect(0,0,total.Width,total.Height));
            void Draw(Visual visual,Rect viewbox,Rect bounds){bounds.Offset(-total.X,-total.Y);dc.DrawRectangle(new VisualBrush(visual){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=viewbox,Stretch=Stretch.Fill},null,bounds);}
            Draw(island,crop,islandBounds);if(surface.FrontWindow.IsVisible)Draw(surface.FrontWindow,new Rect(0,0,surface.FrontWindow.Width,surface.FrontWindow.Height),front);Draw(surface.ReelWindow,new Rect(0,0,surface.ReelWindow.Width,surface.ReelWindow.Height),reel);
        }
        var image=new RenderTargetBitmap((int)Math.Ceiling(total.Width),(int)Math.Ceiling(total.Height),96,96,PixelFormats.Pbgra32);image.Render(drawing);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using(var file=File.Create(path))encoder.Save(file);
        File.WriteAllText(Path.ChangeExtension(path,"json"),System.Text.Json.JsonSerializer.Serialize(new{note="Owned WPF visuals at measured physical positions on a synthetic backdrop.",islandBounds,front,reel,visibleCards=surface.VisibleCardBounds},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
    }
    private static async Task CaptureSettings(App app,string directory,string style,Action<string,bool> check)
    {
        var window=new SettingsWindow(app){ShowActivated=false};bool showAll=app.Settings.SettingsShowAll;app.Settings.SettingsShowAll=true;
        try
        {
            window.Show();
            foreach(double width in new[]{1000d,900d,760d})
            {
                window.Width=width;window.Height=750;
                foreach(string category in new[]{"ActivityCapsules","CaptureTools","DesktopTools","SmartWarnings","Appearance"})
                {
                    window.OpenCategory(category);await Task.Delay(80);window.UpdateLayout();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                    var page=(FrameworkElement)typeof(SettingsWindow).GetField("page",flags)!.GetValue(window)!;
                    var form=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(v=>UI.Identity(v)=="Settings form viewport");var at=page.TransformToAncestor(form).Transform(new Point());
                    check("New settings page fits its form viewport: "+style+"/"+width+"/"+category,page.ActualWidth>0&&at.X+page.ActualWidth<=form.ViewportWidth+.5);
                    string prefix=Path.Combine(directory,style.ToLowerInvariant()+"-settings-"+width.ToString("0")+"-"+category);StartVisualDiagnostics.Save(window,prefix+".png");SaveFullForm(page,prefix+"-full.png");if(width==1000&&category is "ActivityCapsules" or "SmartWarnings"){string id=category=="ActivityCapsules"?"tools-activities":"tools-warnings";StartVisualDiagnostics.Save(window,Path.Combine(directory,style.ToLowerInvariant()+"-"+id+".png"));if(style=="Dark")StartVisualDiagnostics.Save(window,Path.Combine(directory,id+".png"));}
                }
            }
        }
        finally{window.Close();app.Settings.SettingsShowAll=showAll;}
    }
    private static void SaveFullForm(FrameworkElement form,string path)
    {
        double width=Math.Max(1,form.ActualWidth),height=Math.Max(1,Math.Min(8000,form.ActualHeight));var drawing=new DrawingVisual();using(var dc=drawing.RenderOpen())dc.DrawRectangle(new VisualBrush(form){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top},null,new Rect(0,0,width,height));var bitmap=new RenderTargetBitmap((int)Math.Ceiling(width),(int)Math.Ceiling(height),96,96,PixelFormats.Pbgra32);bitmap.Render(drawing);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using var output=File.Create(path);png.Save(output);
    }
    private static async Task CaptureStart(App app,string directory,string style,Action<string,bool> check)
    {
        string corner=app.Settings.StartMenuCorner;bool enabled=app.Settings.StartMenuEnabled;app.Settings.StartMenuEnabled=true;
        var menu=new CornerStartWindow(app,true);menu.SetRecentFixture([new("Synthetic recent document","C:/synthetic/recent.txt","Downloaded",DateTime.Today)]);
        try
        {
            menu.Show();foreach(string at in CornerStartLayout.Corners){app.Settings.StartMenuCorner=at;menu.ApplySettings();menu.Open(false);await Task.Delay(60);menu.UpdateLayout();Diagnostics.Descendants(menu).OfType<Button>().Last(button=>UI.Identity(button)==Localization.Text("All")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));menu.UpdateLayout();await Task.Delay(40);check("Approved Start tool entries are visible: "+style+"/"+at,new[]{"Workspaces","MayBi tools"}.All(key=>Diagnostics.Descendants(menu).OfType<TextBlock>().Any(text=>text.IsVisible&&text.Text==Localization.Text(key))));StartVisualDiagnostics.Save(menu,Path.Combine(directory,style.ToLowerInvariant()+"-start-"+at+".png"));menu.Collapse();}
        }
        finally{menu.DisposeMenu();app.Settings.StartMenuCorner=corner;app.Settings.StartMenuEnabled=enabled;}
    }
}
