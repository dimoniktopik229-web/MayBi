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
    }
    // Plain coloured tiles: no third-party logos in the test pictures.
    private static BitmapSource Icon(int index)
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
