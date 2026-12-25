using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Draws the approved Start mockups (corner, dock, search, power, notifications) to diagnostics\start.
internal static class StartPreviewDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        string folder=Path.Combine(directory,"start");Directory.CreateDirectory(folder);
        var s=app.Settings;s.UiLanguage="ru";s.ReduceMotion=false;s.EcoMode=false;s.StartMenuEnabled=true;s.StartMenuCorner="BottomRight";s.StartMenuPhonePanel=false;s.StartMenuKeepOpen=false;s.MayDockEnabled=true;s.MayDockEdge="Bottom";
        s.StartSearchApps=true;s.StartSearchWeb=true;s.StartSearchEverything=true;s.StartShowMonitoring=true;
        string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        Shortcut Pin(string name,string file)=>new(){Name=name,Target=Path.Combine(windows,file)};
        s.Shortcuts=[Pin("Проводник","explorer.exe"),Pin("Блокнот","System32\\notepad.exe"),Pin("Paint","System32\\mspaint.exe"),Pin("Калькулятор","System32\\calc.exe"),Pin("Терминал","System32\\cmd.exe"),Pin("Диспетчер задач","System32\\Taskmgr.exe")];
        Localization.Configure(s);Motion.Configure(s);
        var now=DateTime.Now;
        StartRecentItem[] recent=[new("План.pdf",@"C:\Synthetic\План.pdf","Recently opened",now.AddHours(-1)),new("Дом.blend",@"C:\Synthetic\Дом.blend","Recently opened",now.AddHours(-2)),
            new("Заметки.txt",@"C:\Synthetic\Заметки.txt","Recently opened",now.Date),new("Отпуск.jpg",@"C:\Synthetic\Отпуск.jpg","Recently opened",now.AddDays(-1))];
        var backdrop=new LinearGradientBrush(Color.FromRgb(0x5B,0x6E,0x8C),Color.FromRgb(0xC9,0x8E,0x6A),new Point(0,0),new Point(1,1));backdrop.Freeze();
        void Save(FrameworkElement element,string name)=>StartVisualDiagnostics.Save(element,Path.Combine(folder,name+".png"),2,backdrop);
        var corners=new Canvas{Width=1000,Height=560,Background=backdrop};
        for(int row=0;row<2;row++)for(int step=0;step<4;step++)
        {
            var mark=new HotCornerMark(HotCorner.TopLeft,row==1,ThemePalette.LiveAccent(ThemeSurface.Dock));
            mark.DiagnosticSet(row==1?1:new[]{.2,.6,1,1}[step],row==0&&step==3?1:0,row==1?new[]{0,.25,.5,.8}[step]:0);
            var screen=new Border{Width=230,Height=250,Background=UI.Brush("#30000000"),Child=mark};mark.HorizontalAlignment=HorizontalAlignment.Left;mark.VerticalAlignment=VerticalAlignment.Top;
            Canvas.SetLeft(screen,15+step*247);Canvas.SetTop(screen,15+row*275);corners.Children.Add(screen);
        }
        corners.Measure(new Size(1000,560));corners.Arrange(new Rect(0,0,1000,560));corners.UpdateLayout();
        StartVisualDiagnostics.Save(corners,Path.Combine(folder,"corner-answers.png"),2);
        // The drop: growing, ring half full, just fired, wave on its way; a corner, an edge, and a corner over a white page.
        var lake=AssistantLookDiagnostics.Lake(2400,1350);var drops=new Canvas{Width=1000,Height=900,Background=UI.Brush("#1B1A18")};
        for(int row=0;row<3;row++)for(int step=0;step<4;step++)
        {
            var corner=row==0?HotCorner.TopRight:row==1?HotCorner.LeftMiddle:HotCorner.TopLeft;var size=HotCornerDrop.Extent(corner);
            BitmapSource page=new CroppedBitmap(lake,new Int32Rect(row==0?1900:300,row==0?500:260,(int)size.Width*2,(int)size.Height*2));
            if(row==2){var white=new DrawingVisual();using(var draw=white.RenderOpen())draw.DrawRectangle(Brushes.White,null,new Rect(0,0,460,460));var sheet=new RenderTargetBitmap(460,460,96,96,PixelFormats.Pbgra32);sheet.Render(white);page=sheet;}
            var mark=new HotCornerDrop(corner,row==0?"Note":row==1?"Media":"TaskView",Color.FromRgb(0xF2,0xA0,0x7C),2,page);
            mark.DiagnosticAt(new[]{.24,.44,.92,1.25}[step],.8,step>1);
            var screen=new Grid{Width=size.Width,Height=size.Height,Background=new ImageBrush(page)};screen.Children.Add(mark);
            Canvas.SetLeft(screen,15+step*247);Canvas.SetTop(screen,15+(row==0?0:row==1?245:640));drops.Children.Add(screen);
        }
        drops.Measure(new Size(1000,900));drops.Arrange(new Rect(0,0,1000,900));drops.UpdateLayout();
        StartVisualDiagnostics.Save(drops,Path.Combine(folder,"corner-drop.png"),2);
        var zones=new WindowZoneOverlay();zones.DiagnosticShow(new Settings(),new System.Drawing.Rectangle(0,0,1200,600),1);
        var zoneBoard=zones.Board;zones.Content=null;var zonePicture=new Grid{Width=1200,Height=600,Background=new ImageBrush(AssistantLookDiagnostics.Lake(1200,675)){Stretch=Stretch.UniformToFill}};zonePicture.Children.Add(zoneBoard);
        zonePicture.Measure(new Size(1200,600));zonePicture.Arrange(new Rect(0,0,1200,600));zonePicture.UpdateLayout();
        StartVisualDiagnostics.Save(zonePicture,Path.Combine(folder,"window-zones.png"),2);zones.Close();
        foreach(string style in new[]{"Glass","Dark","Light"})
        {
            string prefix=style.ToLowerInvariant()+"-";s.MayFinderStyle=style;Accessibility.Configure(s);
            foreach(string place in StartDockLayout.Places)
            {
                s.StartPlace=place;app.ChangeSettings();
                var menu=new CornerStartWindow(app,true);menu.SetRecentFixture(recent);
                menu.SetSearchFixture([]);
                string name=prefix+place.ToLowerInvariant()+"-";
                try
                {
                    menu.Show();await Task.Delay(200);
                    check(name+"closed Start leaves the desktop free",!menu.Contour.FillContains(new Point(menu.Width/2,menu.Height/2)));
                    menu.Open(false);
                    if(place=="Dock"&&style=="Glass"){await Task.Delay(110);Save((FrameworkElement)menu.Content,name+"growing");}
                    await Task.Delay(1100);menu.UpdateLayout();
                    check(name+"Start is open",menu.IsOpen&&menu.RevealProgress>.99);
                    Save((FrameworkElement)menu.Content,name+"home");
                    check(name+"every home card is shown whole",menu.HomeOverflow<1);
                    if(style=="Glass")
                    {
                        // The approved picture of long names: whole under the pointer, or in two lines.
                        foreach(string app2 in new[]{"Калькулятор","Диспетчер задач"})
                        {
                            var pin=Diagnostics.Descendants(menu).OfType<Button>().First(b=>UI.Identity(b)==app2);var pinned=Diagnostics.Descendants(pin).OfType<StartPinnedName>().Single();
                            bool cut=pinned.Cut;pinned.Show(pin,true);await Task.Delay(250);
                            check(name+app2+" opens only when it does not fit",pinned.Open==cut&&Math.Abs(pinned.Shown-(cut?0:1))<.01);
                            if(app2=="Диспетчер задач")Save((FrameworkElement)menu.Content,name+"name-open");
                            pinned.Show(pin,false);await Task.Delay(250);check(name+app2+" closes again",!pinned.Open&&pinned.Shown>.99);
                        }
                    }
                    var readings=Diagnostics.Descendants(menu).OfType<TextBlock>().FirstOrDefault(t=>t.Text==Localization.Text("Monitoring"));
                    var files=Diagnostics.Descendants(menu).OfType<TextBlock>().FirstOrDefault(t=>t.Text==Localization.Text("Recently used"));
                    if(readings!=null&&files!=null)
                    {
                        Point a=files.TranslatePoint(new(),menu),b=readings.TranslatePoint(new(),menu);
                        check(name+(place=="Dock"?"readings stand beside the recent files":"readings stand under the recent files"),place=="Dock"?Math.Abs(a.Y-b.Y)<1&&b.X>a.X:b.Y>a.Y);
                    }
                    else check(name+"recent files and readings are shown",false);
                    menu.SearchBox.Text="па";menu.SetFileSearchFixture("па",[@"C:\Synthetic\Картинки\Отпуск\Парк.jpg",@"C:\Synthetic\Документы\Паспорт.pdf"]);await Task.Delay(500);menu.UpdateLayout();
                    Save((FrameworkElement)menu.Content,name+"search");menu.SearchBox.Text="";await Task.Delay(400);
                    menu.OpenPowerTimer();await Task.Delay(500);menu.UpdateLayout();check(name+"power opens",menu.PowerFlyoutOpen);
                    Save((FrameworkElement)menu.Content,name+"power");
                }
                finally{menu.DisposeMenu();}
            }
            if(style=="Glass")
            {
                s.StartNameLines="Two";
                foreach(string place in StartDockLayout.Places)
                {
                    s.StartPlace=place;app.ChangeSettings();var menu=new CornerStartWindow(app,true);menu.SetRecentFixture(recent);menu.SetSearchFixture([]);
                    try{menu.Show();await Task.Delay(200);menu.Open(false);await Task.Delay(1200);menu.UpdateLayout();Save((FrameworkElement)menu.Content,prefix+place.ToLowerInvariant()+"-names-two");check(prefix+place.ToLowerInvariant()+"-two lines leave every home card whole",menu.HomeOverflow<1);}
                    finally{menu.DisposeMenu();}
                }
                s.StartNameLines="One";app.ChangeSettings();
            }
            app.Notifications.Clear();app.Notifications.ClearHistory();
            var time=DateTimeOffset.UtcNow;var allow=new Settings{ExternalNotifications=true,NotificationDelivery="Off"};
            void Post(string kind,string title,string text,string source,int minutes)=>app.Notifications.Post(allow,new(kind,title,text,null,source),false,_=>{},time.AddMinutes(-minutes));
            Post("external","Аня","Скинь, пожалуйста, фото с выходных, хочу распечатать пару штук для бабушки","Telegram",3);
            Post("external","Рабочий чат","Встреча переехала на 15:00","Telegram",18);
            Post("external","Миша","Ок, договорились","Telegram",40);
            Post("downloads","Загрузка готова","Отпуск.zip, 1,2 ГБ","Steam",55);
            Post("external","Скидка на игру из списка","Действует до 29 декабря","Steam",120);
            var panel=new StartCompanionPanel(app,_=>{},()=>{},()=>{},true);
            try
            {
                panel.UseNotificationsOnly();panel.Select(CompanionPage.Notifications);panel.Place(80,80,1,panel.PreferredHeight(700),1);await Task.Delay(500);panel.UpdateLayout();
                Save(panel,prefix+"notifications");
                check(prefix+"every app has one card",Diagnostics.Descendants(panel).OfType<Button>().Count(b=>UI.Identity(b)=="Telegram")==1);
                var row=Diagnostics.Descendants(panel).OfType<Button>().First(b=>UI.Identity(b)=="Аня");
                row.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));await Task.Delay(200);panel.UpdateLayout();Save(panel,prefix+"notifications-open");
                check(prefix+"an opened notification is read",app.Notifications.History.Single(e=>e.Notice.Title=="Аня").Read);
            }
            finally{panel.Close();app.Notifications.Clear();app.Notifications.ClearHistory();}
        }
    }
}
