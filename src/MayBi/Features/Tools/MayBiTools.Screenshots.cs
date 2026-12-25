using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Drawing=System.Drawing;
using Forms=System.Windows.Forms;

namespace MayBi;

internal sealed partial class MayBiTools
{
    private bool screenshotBusy;
    private Task<BitmapSource>? pendingWindowSnapshot;
    private async Task ReleaseWindowSnapshot(Task<BitmapSource> task)
    {
        try{await task;}catch(Exception ex){App.Store.Log(ex);}
        finally{if(ReferenceEquals(pendingWindowSnapshot,task))pendingWindowSnapshot=null;}
    }
    // Straight to the area picker, without the page: for hot corners.
    internal async Task ScreenshotArea()
    {
        if(IsDisposed||App.DiagnosticMode||screenshotBusy)return;screenshotBusy=true;
        try
        {
            App.MayFinder?.HidePanel();
            if(await CaptureRegionPicker.Pick() is not {} area||IsDisposed)return;
            await Task.Delay(180);var image=await Task.Run(()=>ScreenshotImage.Capture(area));if(IsDisposed)return;
            var editor=new ScreenshotEditorWindow(image);TrackCaptureWindow(editor);editor.Show();editor.Activate();
        }
        catch(Exception ex){App.Store.Log(ex);App.Notify(Localization.Text("Screenshot"),CaptureError(ex));}
        finally{screenshotBusy=false;}
    }
    private FrameworkElement ScreenshotPage(ToolPageNavigation? navigation)
    {
        bool compact=navigation!=null;
        var p=new StackPanel();p.Children.Add(ToolText("Capture a region, a display, all displays or a window. Edit and export the image before saving.",11,true));
        var sources=new ComboBox{ItemsSource=new[]{"Area","Display","All displays","Window"}.Select(Localization.Text).ToArray(),SelectedIndex=0};UI.LocalizedName(sources,"Screenshot source");p.Children.Add(UI.Caption("Screenshot source",11,UI.Muted));p.Children.Add(sources);
        var target=new ComboBox{Visibility=Visibility.Collapsed,Margin=new(0,4,0,4)};UI.LocalizedName(target,"Capture target");p.Children.Add(target);
        var status=ToolText("",11,true);Button? capture=null;int revision=0;
        async Task Refresh()
        {
            int epoch=++revision;int mode=sources.SelectedIndex;
            target.Visibility=mode is 1 or 3?Visibility.Visible:Visibility.Collapsed;
            target.ItemsSource=null;if(capture!=null)capture.IsEnabled=mode is 0 or 2;
            if(mode is not (1 or 3))return;
            if(App.DiagnosticMode){target.ItemsSource=new[]{new CaptureSource(Localization.Text("Display")+" 1",null,IntPtr.Zero,new Drawing.Rectangle(0,0,800,600))};target.SelectedIndex=0;if(capture!=null)capture.IsEnabled=true;return;}
            try
            {
                var list=mode==1?ScreenRecordingService.Displays():await Task.Run(ScreenRecordingService.Windows);
                if(epoch!=revision)return;target.ItemsSource=list;target.SelectedIndex=list.Count>0?0:-1;
                if(capture!=null)capture.IsEnabled=list.Count>0;
            }
            catch(Exception ex){if(epoch==revision)status.Text=CaptureError(ex);}
        }
        capture=CaptureButton("Capture screenshot",async()=>
        {
            if(screenshotBusy||pendingWindowSnapshot is {IsCompleted:false}){status.Text=Localization.Text("A window capture is still finishing.");return;}
            if(App.DiagnosticMode){status.Text=Localization.Text("Capture is disabled in visual diagnostics.");return;}
            int mode=sources.SelectedIndex;var selected=target.SelectedItem as CaptureSource;
            screenshotBusy=true;capture!.IsEnabled=false;
            try
            {
                BitmapSource? image=null;
                using(navigation?.SuspendForPicker())
                {
                    if(navigation==null)App.MayFinder?.HidePanel();
                    Drawing.Rectangle? area=mode switch{0=>await CaptureRegionPicker.Pick(),1=>selected?.Bounds,2=>Forms.SystemInformation.VirtualScreen,3=>selected?.Bounds,_=>null};
                    if(!area.HasValue||navigation?.IsCurrent==false||IsDisposed)return;
                    await Task.Delay(180);
                    if(navigation?.IsCurrent==false||IsDisposed)return;
                    if(mode==3&&selected!=null)
                    {
                        var task=Task.Run(()=>ScreenshotImage.CaptureWindow(selected.Window));pendingWindowSnapshot=task;
                        try{image=await task.WaitAsync(TimeSpan.FromSeconds(8));}
                        finally{if(task.IsCompleted)pendingWindowSnapshot=null;else _=ReleaseWindowSnapshot(task);}
                    }
                    else image=await Task.Run(()=>ScreenshotImage.Capture(area.Value));
                }
                if(IsDisposed||navigation?.IsCurrent==false)return;
                var editor=new ScreenshotEditorWindow(image!);TrackCaptureWindow(editor);editor.Show();
            }
            catch(Exception ex){status.Text=CaptureError(ex);}
            finally{screenshotBusy=false;capture!.IsEnabled=true;}
        });p.Children.Add(capture);
        p.Children.Add(PrimaryRow(compact,
            CaptureButton("Open image…", async () =>
            {
                if (screenshotBusy || App.DiagnosticMode) return;
                try
                {
                    string? path;
                    using (navigation?.SuspendForPicker())
                    {
                        var picker = new OpenFileDialog { Title = Localization.Text("Open image…"), Filter = Localization.Text("Image files") + "|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp", CheckFileExists = true };
                        path = picker.ShowDialog() == true ? picker.FileName : null;
                    }
                    if (path == null || IsDisposed || navigation?.IsCurrent == false) return;
                    screenshotBusy = true;
                    var source = await Task.Run(() => ScreenshotImage.Open(path));
                    if (IsDisposed || navigation?.IsCurrent == false) return;
                    var editor = new ScreenshotEditorWindow(source, importedImage: true);
                    TrackCaptureWindow(editor);
                    editor.Show();
                }
                catch (Exception ex) { status.Text = CaptureError(ex); }
                finally { screenshotBusy = false; }
            }),
            CaptureButton("QR from text…", () =>
            {
                var window = new CaptureQrWindow();
                TrackCaptureWindow(window);
                window.Show();
            })));
        p.Children.Add(status);
        p.Children.Add(ToolText("Protected video or exclusive fullscreen apps may not allow a window snapshot. Use a display capture if needed.",10,true));
        sources.SelectionChanged+=async(_,_)=>await Refresh();p.Unloaded+=(_,_)=>revision++;p.Loaded+=async(_,_)=>await Refresh();return ToolCard(p);
    }
}
