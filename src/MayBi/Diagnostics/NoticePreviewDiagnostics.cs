using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Renders every kind of alert on the island and as a separate card, side by side, from an isolated
// profile: --diagnostics <dir> --isolated-diagnostics --notice-preview-only
internal static class NoticePreviewDiagnostics
{
    private const double TileWidth=470,TileHeight=190;

    internal static async Task Run(App app,OverlayWindow overlay,string directory,Action<string,bool> check)
    {
        var s=app.Settings;s.UiLanguage="ru";Localization.Configure(s);
        s.Preset="Mac";s.DockEdge="Top";s.ExternalNotifications=true;s.ExternalNotificationText=true;s.NotificationDelivery="Notch";s.QuietHours=false;s.WeatherRainWarning=true;app.ChangeSettings();
        overlay.Show();await Task.Delay(600);overlay.DiagnosticBanners=true;
        string file=Path.Combine(directory,"Фото.zip");File.WriteAllBytes(file,new byte[400*1024]);
        var message=new InternalNotice("external","Анна","Встречаемся в 18:00 у входа",null,"Telegram","Synthetic.Chat");
        InternalNotice Own(string kind,string title,string detail,string? reason=null,string[]? files=null)=>new(kind,Localization.Text(title),detail,files,"MayBi",Reason:reason);
        var kinds=new (string Name,InternalNotice Notice)[]
        {
            ("timer",Own("timer","Time's up",Localization.Format("Timer for {0}",ProgressText.TimeWords(1500)),"timer:")),
            ("focus",Own("focus","You can rest",Localization.Format("Focus {0}, now a break of {1}",ProgressText.TimeWords(1500),ProgressText.TimeWords(300)),"focus:break")),
            ("event",Own("event",Localization.Format("{0} in {1}","Встреча",ProgressText.TimeWords(900)),"15:33","event:synthetic")),
            ("download",Own("downloads","Download ready","",null,[file])),
            ("update",Own("updates","A new MayBi is out",Localization.Format("Version {0}, installs in a minute","9.9.9"),"update:available")),
            ("disk",Own("smart-warning",Localization.Format("Low space on disk {0}","C:"),Localization.Format("{0} left",ProgressText.Bytes(8d*1024*1024*1024)),"disk:C:\\")),
            ("memory",Own("smart-warning","Memory almost full",Localization.Format("{0} takes the most: {1}","Браузер",ProgressText.Bytes(6.4*1024*1024*1024)),"ram")),
            ("hung",Own("smart-warning",Localization.Format("“{0}” is not responding","Заметки"),Localization.Format("For {0} already",ProgressText.TimeWords(15)),"hung:0")),
            ("failure",Own("failure","Файл не загрузился","Пропал интернет")),
            ("rain",Own("weather","Rain within an hour",Localization.Format("From {0}, take an umbrella","18:00"))),
            ("rights",Own("rights","MayBi has the rights","Administrator windows now work too"))
        };
        try
        {
            var looks=new List<(string,BitmapSource)>();
            foreach(string look in new[]{NoticeLook.Glow,NoticeLook.Calm,NoticeLook.Line})
            {
                s.NoticeLook=look;await Both(look,look,[message],false,looks);
                if(look==NoticeLook.Line)await Both("Line, pointer over it",look,[message],true,looks);
            }
            s.NoticeLook=NoticeLook.Glow;
            await Both("Several",NoticeLook.Glow,[message,message with{Title="Борис"},message with{Title="Вера"}],false,looks);
            await Both("Long text, pointer over it",NoticeLook.Glow,[message with{Detail="Скинь, пожалуйста, фото с выходных: хочу показать маме до вечера. И захвати зонт, обещают дождь, а мы пойдём пешком через парк."}],true,looks);
            Sheet(looks,Path.Combine(directory,"notice-looks.png"));
            var all=new List<(string,BitmapSource)>();
            foreach(var (name,notice) in kinds)await Both(name,NoticeLook.Glow,[notice],false,all);
            Sheet(all,Path.Combine(directory,"notice-kinds.png"));
            await Requests(app,overlay,directory,check);
        }
        finally{s.NoticePlaces.Clear();s.NoticeLook=NoticeLook.Glow;overlay.DiagnosticBanners=false;app.Notifications.Clear();app.Notifications.ClearHistory();File.Delete(file);}

        async Task Both(string name,string look,InternalNotice[] notices,bool hover,List<(string,BitmapSource)> target)
        {
            foreach(string place in notices[0].Kind=="rights"?[NoticeLook.Island]:new[]{NoticeLook.Island,NoticeLook.Card})
            {
                foreach(string kind in NoticeLook.Kinds)s.NoticePlaces[kind]=place;
                overlay.Collapse();app.Notifications.Clear();await Task.Delay(450);
                foreach(var notice in notices)app.Notifications.Post(s,notice,false,_=>{},DateTimeOffset.UtcNow,insideOnly:notice.Kind!="external");
                await Task.Delay(900);
                var window=overlay.DiagnosticNoticeWindow;bool card=place==NoticeLook.Card;
                var root=card?window==null?null:Diagnostics.Descendants(window).OfType<Border>().FirstOrDefault(b=>b.Cursor==Cursors.Hand):
                    typeof(OverlayWindow).GetField("noticeCard",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(overlay) as Border;
                check($"{name} appears {(card?"as its own card":"on the island")}",root!=null&&(card?window is {IsVisible:true}&&!overlay.NoticeBannerOpen:overlay.NoticeBannerOpen&&window is not {IsVisible:true}));
                if(hover&&root!=null){root.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseEnterEvent});await Task.Delay(700);}
                int buttons=root==null?0:Diagnostics.Descendants(root).OfType<Button>().Count(b=>b.IsVisible&&b.ActualHeight>=30);
                check($"{name} {(card?"card":"island")} has the right number of buttons",buttons==(notices[0].Kind is "weather" or "rights"||look==NoticeLook.Line&&!hover?0:2));
                target.Add(($"{name} · {(card?"card":"island")}",Tile(overlay,card?window:null)));
                app.Notifications.Clear();
            }
        }
    }
    // What the person has to do (mockup mk71-svc): the question, the work, the failure and several at once.
    private static async Task Requests(App app,OverlayWindow overlay,string directory,Action<string,bool> check)
    {
        var s=app.Settings;s.NoticeLook=NoticeLook.Glow;overlay.Collapse();app.Notifications.Clear();await Task.Delay(450);
        overlay.StartActionHints();var hints=app.ActionHints;var tiles=new List<(string,BitmapSource)>();int ran=0;
        ActionHint Service(string id,string reason,int priority)=>new(id,"refresh",Localization.Text("Update MayBi service"),Localization.Text(reason),Localization.Text("Update now"),()=>ran++,priority,true,
            Localization.Text("Updating the service"),Localization.Text("Answer in the Windows window"),Localization.Text("The service was not updated"));
        Border? Card()=>typeof(OverlayWindow).GetField("noticeCard",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(overlay) as Border;
        List<Button> Buttons()=>Card() is {} card?Diagnostics.Descendants(card).OfType<Button>().Where(button=>button.IsVisible).ToList():[];
        void Press(int index){var wide=Buttons().Where(button=>button.ActualHeight>=30).ToList();if(index<wide.Count)wide[index].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));}
        bool Says(string text)=>Card() is {} card&&Diagnostics.Descendants(card).OfType<TextBlock>().Any(words=>words.IsVisible&&words.Text==Localization.Text(text));
        async Task Show(string name){await Task.Delay(900);tiles.Add((name,Tile(overlay,null)));}
        try
        {
            hints.Update("a",Service("a","It starts another copy of the app",10));await Show("Out of the island");
            check("A request hangs out of the island with two buttons and a cross",overlay.ActionHintOpen&&Buttons().Count==3&&Says("Update MayBi service"));
            check("The reason of a request fits on one line",Diagnostics.Descendants(Card()!).OfType<TextBlock>().First(words=>words.Text==Localization.Text("It starts another copy of the app")).ActualHeight<20*Accessibility.TextScale);
            app.Notifications.Post(s,new InternalNotice("timer","Time's up","",null,"MayBi",Reason:"timer:"),false,_=>{},DateTimeOffset.UtcNow,insideOnly:true);await Task.Delay(300);
            check("An alert waits while a request is open",overlay.ActionHintOpen&&!overlay.NoticeBannerOpen);app.Notifications.Clear();await Task.Delay(300);
            check("Clearing alerts leaves the request alone",overlay.ActionHintOpen);
            Press(1);await Show("Update pressed");
            check("While the service is updated there is nothing to press",ran==1&&overlay.ActionHintOpen&&Buttons().Count==0&&Says("Updating the service"));
            hints.Finish("a",Localization.Text("Windows gave no permission"));await Show("It did not work");
            check("A failure says why and offers another try",overlay.ActionHintOpen&&Buttons().Count==2&&Says("The service was not updated")&&Says("Windows gave no permission"));
            Press(1);await Task.Delay(300);check("Another try runs the same action",ran==2&&hints.IsBusy("a"));
            hints.Finish("a",Localization.Text("MayBi service setup was not verified. Existing settings were preserved."));await Show("A long reason");
            Press(0);await Show("Put away: the sign on Spark");
            check("Putting a failure away leaves only the sign on Spark",!overlay.ActionHintOpen&&hints.Count==1&&hints.Failure("a")==null);
            hints.Update("a",null);hints.Update("b",Service("b","Needed for the wallpaper on the lock screen",12));await Show("For the lock screen");
            hints.Update("a",Service("a","It starts another copy of the app",10));await Show("Several");
            check("Several requests show how many more wait",overlay.ActionHintOpen&&Says("+1"));
            Press(0);await Task.Delay(700);check("Later moves on to the next request",overlay.ActionHintOpen&&hints.Count==1&&hints.Visible[0].Id=="b"&&!Says("+1"));
            Buttons()[0].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));await Task.Delay(700);
            check("The cross puts the request away for good",!overlay.ActionHintOpen&&hints.Count==0);
            hints.Update("u",new("u","refresh",Localization.Text("A new MayBi is out"),Localization.Format("Version {0}","9.9.9"),Localization.Text("Open updates"),()=>ran++,20));await Show("A new version");
            hints.Update("u",null);hints.Update("s",new("s","gamepad",Localization.Text("Scene engine not found"),Localization.Text("Scene wallpapers do not play without it"),Localization.Text("Open wallpapers"),()=>ran++,15));await Show("The scene engine");
            Press(1);await Task.Delay(700);check("An action that opens something closes the request",ran==3&&!overlay.ActionHintOpen);
            hints.Update("s",null);await Task.Delay(500);check("Without requests the island is closed again",!overlay.ActionHintOpen&&!overlay.NoticeBannerOpen);
            Sheet(tiles,Path.Combine(directory,"notice-requests.png"));
        }
        finally{foreach(var hint in hints.Visible.ToArray())hints.Update(hint.Id,null);}
    }
    private static BitmapSource Tile(OverlayWindow overlay,NoticeCardWindow? window)
    {
        overlay.UpdateLayout();window?.UpdateLayout();
        double left=overlay.Left+(overlay.ActualWidth-TileWidth)/2,top=overlay.Top;
        var visual=new DrawingVisual();
        using(var drawing=visual.RenderOpen())
        {
            // The background stays clear, so the picture can be put over any wallpaper.
            foreach(var part in new Window?[]{overlay,window})
                if(part is {IsVisible:true,Content:Visual content})
                    drawing.DrawRectangle(new VisualBrush(content){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,part.ActualWidth,part.ActualHeight)},null,new Rect(part.Left-left,part.Top-top,part.ActualWidth,part.ActualHeight));
        }
        var bitmap=new RenderTargetBitmap((int)(TileWidth*2),(int)(TileHeight*2),192,192,PixelFormats.Pbgra32);bitmap.Render(visual);bitmap.Freeze();return bitmap;
    }
    private static void Sheet(List<(string Name,BitmapSource Image)> tiles,string path)
    {
        const double gap=12,caption=20;int rows=(tiles.Count+1)/2;double width=2*TileWidth+3*gap,height=rows*(TileHeight+caption+gap)+gap;
        var visual=new DrawingVisual();
        using(var drawing=visual.RenderOpen())
        {
            for(int i=0;i<tiles.Count;i++)
            {
                double x=gap+i%2*(TileWidth+gap),y=gap+i/2*(TileHeight+caption+gap);
                drawing.DrawText(new FormattedText(tiles[i].Name,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),12,UI.Brush("#BCB9B2"),2),new Point(x+4,y));
                drawing.PushClip(new RectangleGeometry(new Rect(x,y+caption,TileWidth,TileHeight),14,14));
                drawing.DrawImage(tiles[i].Image,new Rect(x,y+caption,TileWidth,TileHeight));drawing.Pop();
            }
        }
        var bitmap=new RenderTargetBitmap((int)(width*2),(int)(height*2),192,192,PixelFormats.Pbgra32);bitmap.Render(visual);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var output=File.Create(path);encoder.Save(output);
    }
}
