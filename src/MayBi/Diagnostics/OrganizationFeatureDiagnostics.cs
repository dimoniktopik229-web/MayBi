using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class OrganizationFeatureDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Organization fixtures require isolated diagnostics.");
        directory=Path.GetFullPath(directory);Directory.CreateDirectory(directory);string original=Path.Combine(directory,"Synthetic shelf original.txt");File.WriteAllText(original,"Synthetic fixture only.");
        bool activity=app.Settings.LocalActivityHistory;app.Settings.LocalActivityHistory=true;app.ChangeSettings();
        try
        {
            await MayBiUrlDownloadTests.Exercise(Path.Combine(directory,"loopback-downloads"),check);
            app.Tools.SeedForegroundUsageFixture();
            app.Tools.RecordLocalActivity("recording-saved");app.Tools.DownloadHistory.Add(new[]{original},DateTimeOffset.UtcNow);
            check("Organization journal records a fixed MayBi event without a private path",app.Tools.LocalJournal.Items.Any(e=>e.Kind=="recording-saved")&&!File.ReadAllText(Path.Combine(app.Store.DirectoryPath,"activity-history.local.json")).Contains(original));
            string imagePath=Path.Combine(directory,"Synthetic shelf image.png");
            var bitmap=BitmapSource.Create(2,2,96,96,PixelFormats.Bgra32,null,new byte[]{80,160,110,255,80,160,110,255,80,160,110,255,80,160,110,255},8);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var imageFile=File.Create(imagePath))encoder.Save(imageFile);
            app.Productivity.AddFiles(new[]{imagePath});using(var shelfView=new DetachedPreviewView(app,"files",()=>{}))
            {
                var host=new Window{Content=shelfView.Content,Width=340,Height=350,ShowActivated=false,Background=UI.Brush("#181818"),Title="Synthetic shelf fixture"};
                try
                {
                    host.Show();shelfView.SetVisible(true);await Task.Delay(180);host.UpdateLayout();StartVisualDiagnostics.Save(host,Path.Combine(directory,"floating-shelf.png"));
                    var imageRow=Diagnostics.Descendants(host).OfType<ListBoxItem>().First(i=>i.Tag is ShelfItem file&&file.Path==imagePath);
                    check("Organization floating shelf loads a synthetic image thumbnail",Diagnostics.Descendants(imageRow).OfType<Image>().Any(i=>i.Source!=null));
                    var remove=Diagnostics.Descendants(imageRow).OfType<Button>().First(b=>UI.Identity(b)=="Remove from file shelf");var shelf=Diagnostics.Descendants(host).OfType<ListBox>().Single();
                    check("Organization floating shelf only opens or drags from a file row",DetachedPreviewView.IsShelfFileTarget(imageRow,shelf)&&!DetachedPreviewView.IsShelfFileTarget(remove,shelf)&&!DetachedPreviewView.IsShelfFileTarget(shelf,shelf));
                    remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    check("Organization shelf remove control unlinks without deleting the original",File.Exists(imagePath)&&!app.Productivity.Shelf.Any(e=>e.Path==imagePath));
                }
                finally{host.Close();}
            }
            foreach(string id in new[]{"tools-downloads","tools-history","tools-pc-health"})
            {
                var finder=app.MayFinder!;finder.ShowPanel(id);await Task.Delay(100);finder.FlyoutWindow.UpdateLayout();
                check("Organization page is visible with real controls: "+id,finder.FlyoutWindow.IsVisible&&Diagnostics.Descendants(finder.FlyoutWindow).OfType<Button>().Any());
                StartVisualDiagnostics.Save(finder.FlyoutWindow,Path.Combine(directory,id+".png"));finder.HidePanel();
            }
            var report=app.FinderWidgets!.HealthReport();check("Organization PC export is synthetic and excludes process metadata",report.Contains("\"Synthetic\": true")&&!report.Contains("ProcessName")&&!report.Contains(original));File.WriteAllText(Path.Combine(directory,"synthetic-pc-status.json"),report);
            check("Organization search exposes settings and bounded MayBi actions",StartUniversalSearch.Settings("Theme").Length>0&&StartUniversalSearch.Actions("история").Any(e=>e.Id=="tools-history"));
            var notice=new InternalNotice("test","Synthetic history title","Synthetic history detail",Source:"Synthetic source");app.Notifications.Post(app.Settings,notice,false,_=>{},DateTimeOffset.UtcNow);
            check("Organization notification filters use source and message",InternalNotifications.Filter(app.Notifications.History,"detail","Synthetic source").Any());
            app.MayFinder!.ShowPanel("notifications");await Task.Delay(100);var notificationWindow=app.MayFinder.NotificationWindow!;
            var search=Diagnostics.Descendants(notificationWindow).OfType<TextBox>().First(t=>UI.Identity(t)=="Search notifications");search.Text="No matching synthetic query";await Task.Delay(30);
            check("Organization notification search control filters actual cards",!Diagnostics.Descendants(notificationWindow).OfType<TextBlock>().Any(t=>t.Text=="Synthetic history title"));
            search.Text="Synthetic history";await Task.Delay(30);check("Organization notification search restores matching cards",Diagnostics.Descendants(notificationWindow).OfType<TextBlock>().Any(t=>t.Text=="Synthetic history title"));
            StartVisualDiagnostics.Save(notificationWindow,Path.Combine(directory,"notification-search.png"));app.MayFinder.HidePanel();
        }
        finally{app.Settings.LocalActivityHistory=activity;app.ChangeSettings();}
    }
}
