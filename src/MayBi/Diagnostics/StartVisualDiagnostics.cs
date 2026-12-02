using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class StartVisualDiagnostics
{
    internal static BitmapSource SyntheticIcon()
    {
        var info=new Info{Size=40,Width=32,Height=-32,Planes=1,Bits=32};var bitmap=CreateDIBSection(IntPtr.Zero,ref info,0,out var pointer,IntPtr.Zero,0);
        if(bitmap==IntPtr.Zero)throw new InvalidOperationException("Synthetic bitmap creation failed.");
        try
        {
            var pixels=new byte[32*32*4];for(int y=0;y<32;y++)for(int x=0;x<32;x++){int i=(y*32+x)*4;if((x-16)*(x-16)+(y-16)*(y-16)>130)continue;pixels[i]=220;pixels[i+1]=155;pixels[i+2]=65;pixels[i+3]=255;if(x>=14&&x<=18&&y>=8&&y<=16)pixels[i]=pixels[i+1]=pixels[i+2]=255;}
            Marshal.Copy(pixels,0,pointer,pixels.Length);return AppIconCache.ReadBitmap(bitmap)??throw new InvalidOperationException("Synthetic bitmap decoding failed.");
        }
        finally{DeleteObject(bitmap);}
    }
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        app.Settings.StartMenuEnabled=app.Settings.StartMenuPhonePanel=true;app.Settings.ReduceMotion=false;app.Settings.StartMenuCorner="BottomRight";app.Settings.HideFullscreen=false;Motion.Configure(app.Settings);
        var menu=new CornerStartWindow(app,true);int executed=0;using var timer=new StartPowerTimer(_=>executed++,_=>{});
        var icon=SyntheticIcon();var bytes=new byte[32*32*4];icon.CopyPixels(bytes,32*4,0);check("Shell icon preserves transparency and opaque white",bytes[3]==0&&bytes[(10*32+16)*4+3]==255&&bytes[(10*32+16)*4]==255);
        var board=new Border{Width=80,Height=80,Background=UI.Brush("#161719"),Child=new Image{Source=icon,Width=48,Height=48}};board.Measure(new(80,80));board.Arrange(new(0,0,80,80));Save(board,Path.Combine(directory,"icon-alpha.png"));
        menu.SetRecentFixture(new[]{new StartRecentItem("Тестовый проводник",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"Recently installed",DateTime.Today),new StartRecentItem("Тестовый документ с очень длинным названием для проверки границ.pdf","C:/synthetic/report.pdf","Downloaded",DateTime.Today),new StartRecentItem("Тестовое открытие","C:/synthetic/open.txt","Recently opened",DateTime.Today),new StartRecentItem("Дополнительный документ","C:/synthetic/extra.txt","Downloaded",DateTime.Today)});
        menu.SetPhoneFixture(new(true,"Тестовый телефон",IntPtr.Zero,Rect.Empty,""));
        try
        {
            menu.Show();menu.Open();await Task.Delay(650);Save(menu,Path.Combine(directory,"start-home.png"));Save(menu,Path.Combine(directory,"start-home-125.png"),1.25);Save(menu,Path.Combine(directory,"start-home-150.png"),1.5);
            var all=Diagnostics.Descendants(menu).OfType<Button>().First(b=>UI.Identity(b)=="All");all.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(50);check("Recent expansion retains extra items",Diagnostics.Descendants(menu).OfType<TextBlock>().Any(t=>t.Text=="Дополнительный документ"));Diagnostics.Descendants(menu).OfType<Button>().First(b=>UI.Identity(b)=="Show less").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var power=Diagnostics.Descendants(menu).OfType<Button>().First(b=>UI.Identity(b)=="Power");var recentTitle=Diagnostics.Descendants(menu).OfType<TextBlock>().First(t=>t.Text==Localization.Text("Recent"));check("Action icons stay above Recent",power.TranslatePoint(new Point(0,power.ActualHeight),menu).Y<=recentTitle.TranslatePoint(new Point(),menu).Y);
            ExternalAppIcons.DiagnosticIcon("Synthetic.Editor",icon);app.Notifications.ClearHistory();var noticeSettings=new Settings{NotificationDelivery="Notch",ExternalNotifications=true};for(int i=0;i<4;i++)app.Notifications.Post(noticeSettings,new("external","Согласование макета "+i,"Тестовое длинное уведомление. Это синтетический текст для проверки компактности и ограничения двух строк.",null,"Тестовое приложение","Synthetic.Editor"),false,_=>{},DateTimeOffset.UtcNow.AddMinutes(-i));
            var panel=new StartCompanionPanel(app,_=>{},()=>{},()=>{});try{panel.Select(CompanionPage.Notifications);panel.Place(80,80,1,536,1);await Task.Delay(150);Save(panel,Path.Combine(directory,"notifications-compact.png"));check("Notification source shows cached app image",Diagnostics.Descendants(panel).OfType<Image>().Any(i=>ReferenceEquals(i.Source,icon)));}finally{panel.Close();app.Notifications.Clear();app.Notifications.ClearHistory();}
            menu.DiagnosticShowPower(timer);await Task.Delay(60);Save(menu,Path.Combine(directory,"start-power-060.png"));await Task.Delay(80);Save(menu,Path.Combine(directory,"start-power-140.png"));await Task.Delay(340);check("Power drop stays inside open Start",menu.PowerFlyoutOpen&&menu.IsOpen);Save(menu,Path.Combine(directory,"start-power.png"));Save(menu.PowerFlyoutVisual!,Path.Combine(directory,"power-layer.png"),backdrop:UI.Brush("#59616D"));foreach(double dpi in new[]{1d,1.25,1.5,2})Save(menu,Path.Combine(directory,$"power-menu-simulated-{dpi*100:0}.png"),dpi,backdrop:UI.Brush("#59616D"));
            menu.HidePower();await Task.Delay(390);check("Power drop closes without closing Start",!menu.PowerFlyoutOpen&&menu.IsOpen);
            foreach(string corner in new[]{"TopRight","TopLeft","BottomLeft"})
            {
                menu.Collapse();app.Settings.StartMenuCorner=corner;menu.ApplySettings();menu.Open(false);await Task.Delay(450);menu.DiagnosticShowPower(timer);await Task.Delay(480);Save(menu,Path.Combine(directory,"power-"+corner+".png"));Save(menu.PowerFlyoutVisual!,Path.Combine(directory,"power-layer-"+corner+".png"),backdrop:UI.Brush("#59616D"));check("Power panel adapts to "+corner,menu.PowerFlyoutOpen);
                // Header and footer are fixed outside the options ScrollViewer.
                // Verify that scrolling options does not move or clip the footer.
                var flyout=(StartPowerFlyout)menu.PowerFlyoutVisual!;var view=flyout.PowerView;var powerScroll=view.OptionsScroll;
                var finalHint=Diagnostics.Descendants(view).OfType<TextBlock>().Single(t=>t.Text==Localization.Text("The timer runs while MayBi is open."));
                Rect HintBounds()=>finalHint.TransformToAncestor(flyout).TransformBounds(new Rect(finalHint.RenderSize));
                var beforeHint=HintBounds();powerScroll.ScrollToEnd();await Task.Delay(20);menu.UpdateLayout();var hintBounds=HintBounds();
                check("Power footer remains fully visible: "+corner,finalHint.IsVisible&&hintBounds.Width>0&&hintBounds.Height>0&&Math.Abs(hintBounds.Top-beforeHint.Top)<.5&&flyout.Clip?.FillContains(new RectangleGeometry(hintBounds))==true);
                var scrollBar=powerScroll.Template.FindName("PART_VerticalScrollBar",powerScroll) as System.Windows.Controls.Primitives.ScrollBar;
                check("Power options visibly indicate overflow: "+corner,powerScroll.ScrollableHeight<=0||scrollBar is {IsVisible:true,Opacity:>=.5});menu.HidePower(true);
            }
            app.Settings.ReduceMotion=true;Motion.Configure(app.Settings);menu.DiagnosticShowPower(timer);check("Power drop supports reduced motion",menu.PowerFlyoutOpen);menu.HidePower();check("Reduced-motion power close is immediate",!menu.PowerFlyoutOpen);check("Visual power checks perform no system action",executed==0);
        }
        finally{menu.DisposeMenu();}
    }
    internal static void Save(FrameworkElement element,string path,double scale=1,Brush? backdrop=null)
    {
        element.UpdateLayout();double pad=backdrop==null?0:8;var image=new RenderTargetBitmap(Math.Max(1,(int)Math.Ceiling((element.ActualWidth+pad*2)*scale)),Math.Max(1,(int)Math.Ceiling((element.ActualHeight+pad*2)*scale)),96*scale,96*scale,PixelFormats.Pbgra32);
        if(backdrop==null)image.Render(element);else{var visual=new DrawingVisual();using(var dc=visual.RenderOpen()){dc.DrawRectangle(backdrop,null,new Rect(0,0,element.ActualWidth+pad*2,element.ActualHeight+pad*2));dc.DrawRectangle(new VisualBrush(element){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,element.ActualWidth,element.ActualHeight),Stretch=Stretch.Fill},null,new Rect(pad,pad,element.ActualWidth,element.ActualHeight));}image.Render(visual);}
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using var stream=File.Create(path);png.Save(stream);
    }
    [StructLayout(LayoutKind.Sequential)]private struct Info{internal uint Size;internal int Width,Height;internal ushort Planes,Bits;internal uint Compression,ImageSize;internal int X,Y;internal uint Colors,Important;}
    [DllImport("gdi32.dll")]private static extern IntPtr CreateDIBSection(IntPtr dc,ref Info info,uint usage,out IntPtr pixels,IntPtr section,uint offset);
    [DllImport("gdi32.dll")]private static extern bool DeleteObject(IntPtr bitmap);
}
