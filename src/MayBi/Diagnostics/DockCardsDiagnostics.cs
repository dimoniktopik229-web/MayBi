using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Draws the approved dock mockups (name capsule, parted icons, folder, recycle
// bin, window previews) in every theme to diagnostics\dock-cards.
internal static class DockCardsDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        string folder=Path.Combine(directory,"dock-cards");Directory.CreateDirectory(folder);
        var s=app.Settings;s.UiLanguage="ru";s.ReduceMotion=false;s.EcoMode=false;s.MayDockEnabled=true;s.MayStageEnabled=false;s.MayDockVisibility="Always";s.MayDockShowRunning=true;s.MayDockEdge="Bottom";s.MayDockIdleRail=true;
        s.MayDockCustomNames=new(StringComparer.OrdinalIgnoreCase);s.MayDockCustomIcons=new(StringComparer.OrdinalIgnoreCase);s.MayDockItemOrder=[];s.MayDockDividers=new(StringComparer.OrdinalIgnoreCase);s.MayDockHiddenUtilities=[];
        var apps=new[]{"Проводник","Музыка","Почта","Рисование","Код","Заметки"}.Select((name,i)=>new Shortcut{Name=name,Target=$@"C:\Fixture\Dock{i}.exe"}).ToArray();
        for(int i=0;i<apps.Length;i++)s.MayDockCustomIcons[DockPinPolicy.Identity(apps[i])]=DockPersonalization.SaveIcon(directory,Icon(i));
        s.MayDockPins=apps.Take(4).ToList();
        s.MayDockAppGroups=[new(){Name="Работа",Kind=MayDockAppGroupKind.Folder,Items=apps.Skip(1).Take(5).Select(DockAppGroupPolicy.Copy).ToList()}];
        Localization.Configure(s);Motion.Configure(s);
        var backdrop=new LinearGradientBrush(Color.FromRgb(0x5B,0x6E,0x8C),Color.FromRgb(0xC9,0x8E,0x6A),new Point(0,0),new Point(1,1));backdrop.Freeze();
        void Save(FrameworkElement element,string name)=>StartVisualDiagnostics.Save(element,Path.Combine(folder,name+".png"),scale:2,backdrop:backdrop);
        using var coordinator=new MayDockCoordinator(app,fixture:true);
        coordinator.SetFixture([]);await Task.Delay(700);
        var dock=coordinator.Dock??throw new InvalidOperationException("Synthetic MayDock failed to initialize.");
        var stand=new Border{Width=44,Height=44,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new(40,30,0,0),Background=Brushes.Transparent};
        var grid=new Grid{Background=backdrop};grid.Children.Add(stand);
        var fixture=new StableWindow{Title="MayBi synthetic dock cards fixture",Width=900,Height=620,Left=20,Top=20,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,ShowActivated=false,Topmost=true,Content=grid};
        try
        {
            fixture.Show();await Task.Delay(150);
            async Task Card(string name,ContextMenu menu,Func<Task>? change=null)
            {
                menu.PlacementTarget=stand;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;await Task.Delay(450);
                if(change!=null){await change();await Task.Delay(120);}
                menu.UpdateLayout();Save(menu,name);menu.IsOpen=false;await Task.Delay(100);
            }
            static void Press(ContextMenu menu,string text)
            {
                var target=Diagnostics.Descendants(menu).OfType<Border>().First(b=>UI.Identity(b)==text);
                target.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount,System.Windows.Input.MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonUpEvent});
            }
            foreach(string style in new[]{"Glass","Dark","Light"})
            {
                string prefix=style.ToLowerInvariant()+"-";
                s.MayFinderStyle=style;Accessibility.Configure(s);Motion.Configure(s);app.ChangeSettings();await Task.Delay(700);
                dock=coordinator.Dock!;dock.DiagnosticLook(false);dock.UpdateLayout();
                Save((FrameworkElement)dock.Content,prefix+"dock");
                var buttons=Diagnostics.Descendants(dock).OfType<Button>().ToArray();
                var named=buttons.First(b=>UI.Identity(b)=="Почта");
                dock.DiagnosticShowName(named);await Task.Delay(520);
                check(style+": the name capsule shows the icon's name",dock.DiagnosticName=="Почта");
                if(dock.DiagnosticNameVisual is {} capsule)Save(capsule,prefix+"name");
                dock.DiagnosticShowName(buttons.First(b=>UI.Identity(b)=="Работа"));await Task.Delay(520);
                check(style+": the capsule moves on to the next icon",dock.DiagnosticName=="Работа");
                dock.DiagnosticHideName();check(style+": the capsule leaves",dock.DiagnosticName==null);
                if(style=="Glass")
                {
                    int icons=dock.DiagnosticPart(0,0).Length;
                    var parted=dock.DiagnosticPart(icons-2,2);dock.UpdateLayout();
                    Save((FrameworkElement)dock.Content,prefix+"dock-drag");
                    check("Icons between the old and the new place step aside, the rest stand still",parted.Take(2).All(x=>x==0)&&parted.Skip(2).Take(icons-4).All(x=>x>20)&&parted[^1]==0);
                    var opened=dock.DiagnosticPart(-1,3);dock.UpdateLayout();
                    Save((FrameworkElement)dock.Content,prefix+"dock-new-item");
                    check("A gap for one icon opens for a new item",opened.Take(3).All(x=>x<-20)&&opened.Skip(3).All(x=>x>20));
                    dock.DiagnosticPart(-1,-1);
                }
                await Card(prefix+"folder",dock.BuildFolderCard(s.MayDockAppGroups[0],(item,size)=>DockAppGroupArtwork.AppIcon(app,item,size)));
                int emptied=0;var contents=new RecycleBin.Contents(true,1288490188,214);
                Task<RecycleBin.Contents> Read()=>Task.FromResult(contents);
                Task<bool> Empty(){emptied++;contents=new(true,0,0);return Task.FromResult(true);}
                var bin=dock.BuildBinCard(Read,Empty);
                await Card(prefix+"bin",bin);
                bin=dock.BuildBinCard(Read,Empty);
                await Card(prefix+"bin-confirm",bin,()=>{Press(bin,Localization.Text("Empty bin"));return Task.CompletedTask;});
                check(style+": the bin is not emptied before the second press",emptied==0);
                bin=dock.BuildBinCard(Read,Empty);
                await Card(prefix+"bin-empty",bin,async()=>{Press(bin,Localization.Text("Empty bin"));await Task.Delay(60);bin.UpdateLayout();Press(bin,Localization.Text("Delete all"));await Task.Delay(120);});
                check(style+": the second press empties the bin once",emptied==1);

                // The mockup is drawn with the peach accent, which the menus and this card take from the settings.
                string? accent=s.UiAccent;s.UiAccent="#F4A582";app.ChangeSettings();
                await RestoreCard(style,folder,check);s.UiAccent=accent;app.ChangeSettings();

                string explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
                using var headless=new MayDockCoordinator(app,fixture:true,headless:true);
                using var preview=new MayDockPreviewWindow(headless,()=>{});
                DockWindow Window(int id,string title,int width,int height)=>new(new(id),1,explorer,"Проводник",title,"",false,SourceWidth:width,SourceHeight:height);
                var windows=new[]{Window(101,"Обзор камеры",1920,1080),Window(102,"Фото природы, поездка в горы",1920,1200),Window(103,"Куда поехать",700,1100)};
                preview.Present(new DockEntry("synthetic",windows[0].Shortcut,false,windows),new Rect(0,0,1600,900),new Rect(400,820,800,72),new Rect(750,820,54,54),"Bottom",1,false);
                preview.DiagnosticMedia(new(){Title="Обзор камеры",Playing=true});preview.DiagnosticHover(1);
                var panel=(FrameworkElement)preview.Content;preview.Content=null;panel.HorizontalAlignment=HorizontalAlignment.Left;panel.VerticalAlignment=VerticalAlignment.Top;panel.Width=preview.Width;panel.Height=preview.Height;
                var room=new Border{Padding=new(20),Child=panel,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};grid.Children.Add(room);await Task.Delay(500);panel.UpdateLayout();
                Save(room,prefix+"windows");grid.Children.Remove(room);room.Child=null;
            }
        }
        finally{fixture.Close();}
        await Look(app,directory,folder,coordinator,check);
        await Tips(app,folder,check);
    }
    // Tooltips on glass (mockup mk63-tip): a real tooltip over a picture, taken from the screen while it arrives and at rest.
    private static async Task Tips(App app,string folder,Action<string,bool> check)
    {
        var s=app.Settings;
        foreach(string style in new[]{"Dark","Light"})
        {
            bool light=style=="Light";s.MayFinderStyle=style;s.ReduceMotion=false;Accessibility.Configure(s);Motion.Configure(s);app.ChangeSettings();await Task.Delay(500);
            var target=new Border{Width=36,Height=36,CornerRadius=new(9),Background=UI.Brush(light?"#EBE8E4":"#2A2D33"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new(70,40,0,0)};
            var scene=new Grid{Background=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill}};scene.Children.Add(target);
            var window=new StableWindow{Title="MayBi synthetic tooltip fixture",Width=530,Height=220,Left=30,Top=30,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,ShowActivated=false,Topmost=true,Content=scene};
            void Shot(string name)
            {
                Point corner=window.PointToScreen(new(0,0)),end=window.PointToScreen(new(window.ActualWidth,window.ActualHeight));
                using var bitmap=new System.Drawing.Bitmap((int)(end.X-corner.X),(int)(end.Y-corner.Y));
                using(var graphics=System.Drawing.Graphics.FromImage(bitmap))graphics.CopyFromScreen((int)corner.X,(int)corner.Y,0,0,bitmap.Size);
                bitmap.Save(Path.Combine(folder,style.ToLowerInvariant()+"-tip-"+name+".png"));
            }
            ToolTip Tip(string text)=>new(){Content=text,PlacementTarget=target,Placement=PlacementMode.Bottom};
            T Part<T>(ToolTip tip,string name) where T:FrameworkElement=>(T)tip.Template.FindName(name,tip);
            try
            {
                window.Show();await Task.Delay(400);Shot("before");
                var tip=Tip(light?"Открыть в мини-плеере":"Микшер громкости");
                tip.IsOpen=true;await Task.Delay(570);Shot("open");
                var root=Part<Grid>(tip,"TipRoot");
                // The moment 40 ms after opening, held still: the runner draws too slowly to catch it.
                double part=new System.Windows.Media.Animation.CubicEase().Ease(40d/GlassTip.EnterMs);root.Opacity=part;root.RenderTransform=new TranslateTransform(0,GlassTip.Rise*(1-part));
                await Task.Delay(150);Shot("middle");root.Opacity=1;root.RenderTransform=Transform.Identity;await Task.Delay(100);var card=Part<Border>(tip,"TipCard");
                Point at=card.PointToScreen(new(0,0)),foot=target.PointToScreen(new(0,target.ActualHeight));
                check($"{style}: the tooltip lies on glass ({card.ActualWidth:0}x{card.ActualHeight:0})",card.Background is ImageBrush&&card.ActualHeight is >32 and <37&&tip.FontSize==GlassTip.TextSize*Accessibility.TextScale);
                check($"{style}: the shadow's room does not move the tooltip ({at.X-foot.X:0.#}, {at.Y-foot.Y:0.#})",Math.Abs(at.X-foot.X)<2&&Math.Abs(at.Y-foot.Y)<2);
                check(style+": the tooltip is fully visible at rest",root.Opacity==1&&root.RenderTransform.Value.IsIdentity);
                tip.IsOpen=false;await Task.Delay(400);
                tip.IsOpen=true;await Task.Delay(400);var again=card.PointToScreen(new(0,0));
                check(style+": opened again it stands in the same place",(again-at).Length<1&&card.Background is ImageBrush);tip.IsOpen=false;await Task.Delay(300);
                s.ReduceMotion=true;Motion.Configure(s);var still=Tip("Без движения");still.IsOpen=true;await Task.Delay(60);
                check(style+": without motion the tooltip is there at once",Part<Grid>(still,"TipRoot") is {Opacity:1} quiet&&!quiet.HasAnimatedProperties);still.IsOpen=false;
                var own=Tip("Папка");own.Background=MayFinderAppearance.Surface;own.IsOpen=true;await Task.Delay(120);
                check(style+": a tooltip with its own background keeps it",ReferenceEquals(Part<Border>(own,"TipCard").Background,own.Background)&&own.HorizontalOffset==0);own.IsOpen=false;
            }
            finally{window.Close();}
            Sheet(light,Path.Combine(folder,style.ToLowerInvariant()+"-tip-2x.png"));
        }
        check("Words on the glass stay readable over any picture",new[]{Colors.White,Colors.Black,Colors.Gray}.All(c=>GlassTip.Strength(c,true) is >=.56 and <.95&&GlassTip.Strength(c,false) is >=.38 and <.95)
            &&GlassTip.Strength(Colors.Black,false)==.38&&GlassTip.Strength(Colors.White,true)==.56);
    }
    // The glass at the mockup's double size: the runner's own display has no such scale.
    private static void Sheet(bool light,string file)
    {
        var picture=new RenderTargetBitmap(1060,440,96,96,PixelFormats.Pbgra32);var scene=new DrawingVisual();
        var coast=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill};
        using(var d=scene.RenderOpen())d.DrawRectangle(coast,null,new Rect(0,0,1060,440));picture.Render(scene);picture.Freeze();
        var words=new FormattedText(light?"Открыть в мини-плеере":"Микшер громкости",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(IslandMockupStyle.Font,FontStyles.Normal,FontWeights.Medium,FontStretches.Normal),26,GlassTip.Ink(light),1);
        var card=new Rect(434,202,Math.Round(words.Width)+56,68);var drawn=new DrawingVisual();
        using(var d=drawn.RenderOpen())
        {
            d.DrawImage(picture,new Rect(0,0,1060,440));
            d.PushClip(new RectangleGeometry(card,24,24));d.DrawImage(GlassTip.Bend(picture,card,2,light),card);d.Pop();
            d.DrawText(words,new Point(card.X+28,card.Y+(card.Height-words.Height)/2));
        }
        var image=new RenderTargetBitmap(1060,440,96,96,PixelFormats.Pbgra32);image.Render(drawn);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using var stream=File.Create(file);png.Save(stream);
    }
    // The question before the Windows taskbars come back (mockup mk61-restore): its picture, both answers and the keys.
    private static async Task RestoreCard(string style,string folder,Action<string,bool> check)
    {
        int restored=0;
        async Task<RestoreTaskbarsCard> Open(){var card=new RestoreTaskbarsCard(()=>restored++,clear:style=="Glass");card.Show();await Task.Delay(300);card.UpdateLayout();return card;}
        static Button Find(Window card,string name)=>Diagnostics.Descendants(card).OfType<Button>().Single(b=>UI.Identity(b)==name);
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var card=await Open();
        // The blurred desktop that Windows draws behind the real card.
        var lake=new Image{Source=AssistantLookDiagnostics.Lake(1200,675),Width=1200,Height=675,Stretch=Stretch.Fill,Effect=new System.Windows.Media.Effects.BlurEffect{Radius=60}};
        lake.Measure(new Size(1200,675));lake.Arrange(new Rect(0,0,1200,675));
        var soft=new RenderTargetBitmap(1200,675,96,96,PixelFormats.Pbgra32);soft.Render(lake);soft.Freeze();
        var behind=new ImageBrush(soft){Viewbox=new Rect(.36,.38,.27,.21),Stretch=Stretch.UniformToFill};behind.Freeze();
        StartVisualDiagnostics.Save(card,Path.Combine(folder,style.ToLowerInvariant()+"-restore.png"),scale:2,backdrop:behind);
        check(style+": the restore question stands on Cancel",ReferenceEquals(System.Windows.Input.FocusManager.GetFocusedElement(card),Find(card,"Cancel"))&&Find(card,"Cancel").IsCancel);
        var label=Diagnostics.Descendants(card).OfType<TextBlock>().ToArray();
        check(style+$": the restore question fits its card ({card.ActualWidth:0}x{card.ActualHeight:0})",label.All(t=>t.ActualWidth>0)&&card.ActualHeight is >130 and <150);
        Click(Find(card,"Cancel"));await Task.Delay(60);check(style+": Cancel leaves the taskbars hidden",!card.IsVisible&&restored==0);
        card=await Open();card.Close();await Task.Delay(60);check(style+": closing the question leaves the taskbars hidden",restored==0);
        card=await Open();Click(Find(card,"Bring back"));await Task.Delay(60);check(style+": Bring back restores the taskbars once",!card.IsVisible&&restored==1);
    }
    // The approved mockup dk-look: drawn stand-ins shaped like the usual logos, and the real icons this PC has.
    private static async Task Look(App app,string directory,string folder,MayDockCoordinator coordinator,Action<string,bool> check)
    {
        var s=app.Settings;s.MayDockAppGroups=[];s.MayDockShowRunning=false;s.MayDockIconSize=64;s.MayDockIdleRail=true;s.MayDockMagnify=false;
        var shapes=new[]{"Диск разных цветов","Синий диск","Discord","Диск с переходом","Синий знак","Белый знак"};
        var apps=shapes.Select((name,i)=>new Shortcut{Name=name,Target=$@"C:\Fixture\Logo{i}.exe"}).ToList();
        for(int i=0;i<apps.Count;i++)s.MayDockCustomIcons[DockPinPolicy.Identity(apps[i])]=DockPersonalization.SaveIcon(directory,Logo(i));
        string files=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        apps.Insert(0,new(){Name="Проводник",Target=Path.Combine(windows,"explorer.exe")});
        foreach(var (name,path) in new[]{("Chrome",Path.Combine(files,@"Google\Chrome\Application\chrome.exe")),("Firefox",Path.Combine(files,@"Mozilla Firefox\firefox.exe")),("Edge",Path.Combine(files+" (x86)",@"Microsoft\Edge\Application\msedge.exe")),("Блокнот",Path.Combine(windows,@"System32\notepad.exe"))})
            if(File.Exists(path))apps.Add(new(){Name=name,Target=path});
        s.MayDockPins=apps;var wallpaper=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill};wallpaper.Freeze();
        foreach(string style in new[]{"Glass","Dark","Light"})foreach(string icons in style=="Glass"?new[]{"Rounded","Original"}:new[]{"Rounded"})
        {
            s.MayFinderStyle=style;s.MayDockIconStyle=icons;Accessibility.Configure(s);Motion.Configure(s);app.ChangeSettings();await Task.Delay(1500);
            var dock=coordinator.Dock!;dock.DiagnosticLook(true);dock.UpdateLayout();
            string name=style.ToLowerInvariant()+"-look"+(icons=="Original"?"-original":"");
            StartVisualDiagnostics.Save((FrameworkElement)dock.Content,Path.Combine(folder,name+".png"),scale:2,backdrop:wallpaper);
            var widths=Diagnostics.Descendants(dock).OfType<Button>().Select(b=>Diagnostics.Descendants(b).OfType<Border>().FirstOrDefault(x=>Math.Abs(x.CornerRadius.TopLeft-x.Width*DockTileLook.Radius)<.01)?.Width??0).Where(x=>x>0).ToArray();
            // Plain icons have no tiles to measure: they only have to be there without them.
            int pictures=Diagnostics.Descendants(dock).OfType<Button>().Count(b=>Diagnostics.Descendants(b).OfType<Image>().Any());
            if(icons=="Rounded")check(name+": every tile has one size",widths.Length>=8&&widths.Max()-widths.Min()<.01);
            else check($"{name}: icons stand without tiles ({pictures} pictures, {widths.Length} tiles)",pictures>=8&&widths.Length==0);
            var air=dock.DiagnosticIconLine();double tile=s.MayDockIconSize;
            check($"{name}: every icon stands on one line with the approved room ({air.Spread:0.##}, {air.Inner:0.#}, {air.Outer:0.#})",
                air.Spread<.6&&(icons!="Rounded"||Math.Abs(air.Inner/tile-.21)<.04&&Math.Abs(air.Outer/tile-.31)<.04));
        }
        s.MayDockIconStyle="Rounded";app.ChangeSettings();
    }
    private static BitmapSource Logo(int index)
    {
        var visual=new DrawingVisual();
        using(var d=visual.RenderOpen())
        {
            var whole=new Rect(0,0,256,256);
            Brush Fade(string a,string b,double angle)=>new LinearGradientBrush(((SolidColorBrush)UI.Brush(a)).Color,((SolidColorBrush)UI.Brush(b)).Color,angle);
            if(index==0)
            {
                d.PushClip(new EllipseGeometry(whole));
                d.DrawRectangle(UI.Brush("#EA4335"),null,new Rect(0,0,256,110));d.DrawRectangle(UI.Brush("#34A853"),null,new Rect(0,110,128,146));d.DrawRectangle(UI.Brush("#FBBC05"),null,new Rect(128,110,128,146));
                d.Pop();d.DrawEllipse(UI.Brush("#4285F4"),new Pen(Brushes.White,12),new Point(128,128),52,52);
            }
            else if(index==1){d.DrawEllipse(Fade("#37BBFE","#1C93E3",90),null,new Point(128,128),128,128);d.DrawGeometry(Brushes.White,null,Geometry.Parse("M52,126 L196,66 170,192 124,160 100,184 96,146 Z"));}
            else if(index==2){d.DrawRoundedRectangle(UI.Brush("#5865F2"),null,whole,58,58);d.DrawRoundedRectangle(Brushes.White,null,new Rect(60,78,136,100),40,40);d.DrawEllipse(UI.Brush("#5865F2"),null,new Point(104,130),14,16);d.DrawEllipse(UI.Brush("#5865F2"),null,new Point(152,130),14,16);}
            else if(index==3){d.DrawEllipse(Fade("#111D2E","#1387B8",60),null,new Point(128,128),128,128);d.DrawEllipse(null,new Pen(Brushes.White,16),new Point(164,98),34,34);d.DrawLine(new Pen(Brushes.White,26),new Point(20,140),new Point(100,170));}
            else if(index==4)d.DrawGeometry(Fade("#2BA4F2","#0065A9",90),null,Geometry.Parse("M190,0 L256,32 256,224 190,256 76,150 26,190 0,176 0,80 26,66 76,106 Z M190,76 L122,128 190,180 Z"));
            else d.DrawEllipse(null,new Pen(Brushes.White,34),new Point(128,128),104,104);
        }
        var image=new RenderTargetBitmap(256,256,96,96,PixelFormats.Pbgra32);image.Render(visual);image.Freeze();return image;
    }
    // Plain coloured tiles: no third-party logos in the test pictures.
    internal static BitmapSource Icon(int index)
    {
        var colors=new[]{"#F8B816","#2FBF71","#2F8CF0","#E8604C","#34343A","#8A5CF0"};
        var visual=new DrawingVisual();
        using(var drawing=visual.RenderOpen())
        {
            drawing.DrawRoundedRectangle(UI.Brush(colors[index%colors.Length]),null,new Rect(0,0,256,256),61,61);
            drawing.DrawEllipse(Brushes.White,null,new Point(128,128),52,52);
        }
        var image=new RenderTargetBitmap(256,256,96,96,PixelFormats.Pbgra32);image.Render(visual);image.Freeze();return image;
    }
}
