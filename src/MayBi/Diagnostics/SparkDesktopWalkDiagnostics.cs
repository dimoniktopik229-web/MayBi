using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace MayBi;

// Draws the four moments of Spark's desktop outing to diagnostics\spark-desktop,
// beside the approved storyboard: hopping out of the island, sitting on a window's
// top edge, trailing a dragged window on the spring and walking on the dock.
// Every position comes from SparkDesktopWalk, the same code the outing runs on.
internal static class SparkDesktopWalkDiagnostics
{
    private const double SceneWidth=940,SceneHeight=500;
    private static readonly Color Amber=Color.FromRgb(0xFF,0xC8,0x6F);

    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Spark desktop previews require isolated diagnostics.");
        string folder=System.IO.Path.Combine(directory,"spark-desktop");Directory.CreateDirectory(folder);
        var s=app.Settings;bool oldMotion=s.ReduceMotion,oldReduced=s.PetEditorReduceMotion;string oldCharacter=s.PetCharacter;
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];double scale=Native.Scale(screen);var area=screen.WorkingArea;
        var host=new Grid();
        var fixture=new StableWindow{Title="MayBi synthetic Spark desktop fixture",Width=SceneWidth,Height=SceneHeight,Left=(area.Left+16)/scale,Top=(area.Top+16)/scale,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,ShowActivated=false,Topmost=true,Content=host};
        var work=new Rect(0,0,SceneWidth,SceneHeight);
        try
        {
            s.SelectPetCharacter("Spark");s.ReduceMotion=false;s.PetEditorReduceMotion=false;Motion.Configure(s);
            fixture.Show();await Task.Delay(150);

            async Task Draw(string name,Canvas scene,Action? posed=null)
            {
                host.Children.Clear();host.Children.Add(scene);
                await Task.Delay(220);posed?.Invoke();await Task.Delay(140);scene.UpdateLayout();
                StartVisualDiagnostics.Save(scene,System.IO.Path.Combine(folder,name));
            }

            // 1. She hops out of the island head onto the active window.
            {
                var frame=new Rect(240,170,480,250);
                var (scene,head)=Scene(true,frame,null);
                var seat=SparkDesktopWalk.WindowSeat(frame,work,1)!.Value;
                var target=new Point(seat.Left+(seat.Right-seat.Left)*.85,frame.Top);
                double flight=SparkDesktopWalk.FlightSeconds(head,target,1),height=SparkDesktopWalk.HopHeight(head,target,1);
                for(double t=0;t<=.76;t+=.06)
                {
                    var dot=SparkDesktopWalk.HopPoint(head,target,height,new(t,4*t*(1-t),1,1,false));
                    Add(scene,new Ellipse{Width=3.4,Height=3.4,Fill=new SolidColorBrush(Amber),Opacity=.85},dot.X-1.7,dot.Y-36);
                }
                var pose=SparkDesktopWalk.Hop(SparkDesktopWalk.CrouchSeconds+flight*.76,flight);
                var feet=SparkDesktopWalk.HopPoint(head,target,height,pose);
                var spark=Figure(scene,feet);double size=SparkDesktopWalk.EmergeScale(pose.Travel);
                spark.Pose(pose.ScaleX*size,pose.ScaleY*size,0,(1-pose.Lift)*size);
                Caption(scene,"фьють!",feet.X-130,feet.Y-90);
                var landing=SparkDesktopWalk.HopPoint(head,target,height,SparkDesktopWalk.Hop(SparkDesktopWalk.HopTotal(flight)+.01,flight));
                check("Spark's hop from the island lands on the window's top edge",(landing-target).Length<.5&&feet.Y<Math.Max(head.Y,target.Y));
                await Draw("spark-desktop-01-hop-out.png",scene);
            }

            // 2. She sits on the window's top edge and looks around.
            {
                var frame=new Rect(240,170,480,250);
                var (scene,_)=Scene(true,frame,null);
                var seat=SparkDesktopWalk.WindowSeat(frame,work,1)!.Value;
                var feet=new Point(seat.Left+(seat.Right-seat.Left)*.72,frame.Top);
                var spark=Figure(scene,feet);spark.Pose(1,1,0,1);
                Caption(scene,"сидит и смотрит",feet.X+42,feet.Y-90);
                check("Spark's seat keeps clear of the window's caption buttons",seat.Right<=frame.Right-160&&seat.Left>=frame.Left+40);
                await Draw("spark-desktop-02-sit-window.png",scene,()=>spark.Spark.LookAt(-.7,-.3));
            }

            // 3. The window is dragged: she lags behind on the spring and leans back.
            {
                var before=new Rect(150,190,480,250);var after=new Rect(330,175,480,250);
                var (scene,_)=Scene(true,after,before);
                var oldSeat=SparkDesktopWalk.WindowSeat(before,work,1)!.Value;var newSeat=SparkDesktopWalk.WindowSeat(after,work,1)!.Value;
                Point At((double Left,double Right) seat,Rect frame)=>new(seat.Left+(seat.Right-seat.Left)*.45,frame.Top);
                Point start=At(oldSeat,before),end=At(newSeat,after);
                var spring=new SparkSpring();spring.Snap(start);
                for(int i=1;i<=14;i++)spring.Step(start+(end-start)*(i/14d),1/60d);
                var feet=spring.Position;feet.Y=Math.Min(feet.Y,end.Y+6);
                for(double t=.1;t<.9;t+=.08)
                {
                    var dot=start+(feet-start)*t;
                    Add(scene,new Ellipse{Width=3,Height=3,Fill=Brushes.White,Opacity=.25+.5*t},dot.X-1.5,dot.Y-38);
                }
                var spark=Figure(scene,feet);double lean=SparkDesktopWalk.Lean(feet.X-end.X,1);spark.Pose(1,1,lean,1);
                Caption(scene,"пружинит и держится",feet.X+46,feet.Y-96);
                check("A dragged window leaves Spark trailing behind and leaning back",feet.X<end.X&&lean<0);
                await Draw("spark-desktop-03-drag-spring.png",scene,()=>spark.Spark.Press(true));
                spark.Spark.Press(false);
            }

            // 4. She walks along the top of the dock.
            {
                var frame=new Rect(240,90,480,250);
                var (scene,_)=Scene(true,frame,null);
                var bar=DockBar;var seat=SparkDesktopWalk.DockSeat(bar,work,1)!.Value;
                var feet=new Point(seat.Left+(seat.Right-seat.Left)*.46,bar.Top);
                for(int i=1;i<=3;i++)Add(scene,new Ellipse{Width=4,Height=4,Fill=new SolidColorBrush(Amber),Opacity=.25*i},feet.X-30-14*(4-i),bar.Top-5);
                var spark=Figure(scene,feet);spark.Pose(1,1,3,1);
                Caption(scene,"гуляет по доку",feet.X+44,feet.Y-90);
                check("Spark stands on the dock bar, not on its transparent margin",Math.Abs(feet.Y-bar.Top)<.5&&feet.X>bar.Left&&feet.X<bar.Right);
                await Draw("spark-desktop-04-dock-walk.png",scene,()=>{spark.Spark.PlayPetCue(PetCue.IslandWalk);spark.Spark.SeekPetScene(.31);});
            }
        }
        finally
        {
            fixture.Close();
            s.SelectPetCharacter(oldCharacter);s.ReduceMotion=oldMotion;s.PetEditorReduceMotion=oldReduced;Motion.Configure(s);
        }
    }

    private static readonly Rect DockBar=new(262,428,416,60);

    // The desktop: wallpaper, island with Spark's warm dot, a window and the dock.
    private static (Canvas Scene,Point Head) Scene(bool away,Rect window,Rect? ghost)
    {
        var scene=new Canvas{Width=SceneWidth,Height=SceneHeight,ClipToBounds=true,
            Background=new LinearGradientBrush(new GradientStopCollection{new(Color.FromRgb(0x9A,0x6E,0x5A),0),new(Color.FromRgb(0x6A,0x4C,0x7E),.5),new(Color.FromRgb(0x22,0x27,0x4A),1)},new Point(0,0),new Point(1,1))};
        if(ghost is Rect previous){var faded=AppWindow(previous);faded.Opacity=.3;Add(scene,faded,previous.Left,previous.Top);}
        Add(scene,AppWindow(window),window.Left,window.Top);
        Add(scene,Dock(),DockBar.Left,DockBar.Top);
        var island=new Border{Width=270,Height=38,CornerRadius=new CornerRadius(0,0,19,19),Background=new SolidColorBrush(Color.FromRgb(0x0B,0x0C,0x0E))};
        var row=new Grid();
        row.Children.Add(new TextBlock{Text="18:10",Foreground=Brushes.White,FontSize=13,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,46,0)});
        var bars=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(22,0,0,0)};
        foreach(double h in new[]{6d,11,8,12})bars.Children.Add(new Rectangle{Width=2.4,Height=h,RadiusX=1.2,RadiusY=1.2,Fill=Brushes.White,Margin=new Thickness(0,0,2.4,0),VerticalAlignment=VerticalAlignment.Center});
        row.Children.Add(bars);island.Child=row;
        Add(scene,island,SceneWidth/2-135,0);
        var head=new Point(SceneWidth/2+135-26,19);
        if(away)Add(scene,new Ellipse{Width=6,Height=6,Fill=new SolidColorBrush(Amber),Effect=new DropShadowEffect{Color=Amber,BlurRadius=9,ShadowDepth=0,Opacity=.9}},head.X-3,head.Y-3);
        return (scene,new Point(head.X,head.Y+14));
    }

    private static Border AppWindow(Rect frame)
    {
        var body=new Grid();
        body.RowDefinitions.Add(new RowDefinition{Height=new GridLength(34)});body.RowDefinitions.Add(new RowDefinition());
        var title=new Grid();
        title.Children.Add(new TextBlock{Text="Документ — Заметки",Foreground=new SolidColorBrush(Color.FromRgb(0xC9,0xCC,0xD3)),FontSize=12.5,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(16,0,0,0)});
        var ink=new SolidColorBrush(Color.FromRgb(0xA8,0xAC,0xB5));
        var caption=new Canvas{Width=92,Height=34,HorizontalAlignment=HorizontalAlignment.Right};
        caption.Children.Add(new Line{X1=8,Y1=17,X2=18,Y2=17,Stroke=ink,StrokeThickness=1.2});
        var square=new Rectangle{Width=10,Height=10,Stroke=ink,StrokeThickness=1.2};Canvas.SetLeft(square,38);Canvas.SetTop(square,12);caption.Children.Add(square);
        caption.Children.Add(new Line{X1=68,Y1=12,X2=78,Y2=22,Stroke=ink,StrokeThickness=1.2});caption.Children.Add(new Line{X1=78,Y1=12,X2=68,Y2=22,Stroke=ink,StrokeThickness=1.2});
        title.Children.Add(caption);body.Children.Add(title);
        var content=new Grid{Margin=new Thickness(20,10,20,20)};
        content.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(190)});content.ColumnDefinitions.Add(new ColumnDefinition());
        content.Children.Add(new Border{CornerRadius=new CornerRadius(8),Background=new SolidColorBrush(Color.FromRgb(0x33,0x47,0x5F))});
        var lines=new StackPanel{Margin=new Thickness(26,6,0,0)};Grid.SetColumn(lines,1);
        foreach(double w in new[]{200d,180,190,140,170,105})lines.Children.Add(new Border{Width=w,Height=8,CornerRadius=new CornerRadius(4),Background=new SolidColorBrush(Color.FromRgb(0x4A,0x4E,0x58)),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,14)});
        content.Children.Add(lines);Grid.SetRow(content,1);body.Children.Add(content);
        return new Border{Width=frame.Width,Height=frame.Height,CornerRadius=new CornerRadius(10),Background=new SolidColorBrush(Color.FromRgb(0x20,0x22,0x27)),
            BorderBrush=new SolidColorBrush(Color.FromRgb(0x3A,0x3D,0x45)),BorderThickness=new Thickness(1),Child=body,
            Effect=new DropShadowEffect{BlurRadius=24,ShadowDepth=6,Opacity=.4,Color=Colors.Black}};
    }

    private static Border Dock()
    {
        var icons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        foreach(var hex in new[]{"#4D8EF7","#F08A5D","#57CF7E","#F2D45C","#B07CF2","#46C8D8","#F0637E","#9AA0AA"})
            icons.Children.Add(new Border{Width=38,Height=38,CornerRadius=new CornerRadius(10),Background=UI.Brush(hex),Margin=new Thickness(6,0,6,0)});
        return new Border{Width=DockBar.Width,Height=DockBar.Height,CornerRadius=new CornerRadius(16),Background=new SolidColorBrush(Color.FromArgb(0xD9,0x1C,0x1F,0x25)),
            BorderBrush=new SolidColorBrush(Color.FromArgb(0x33,0xFF,0xFF,0xFF)),BorderThickness=new Thickness(1),Child=icons};
    }

    private static SparkDesktopFigure Figure(Canvas scene,Point feet)
    {
        var figure=new SparkDesktopFigure();
        Add(scene,figure,feet.X-SparkDesktopFigure.FeetX,feet.Y-SparkDesktopFigure.FeetY);
        return figure;
    }

    private static void Caption(Canvas scene,string text,double x,double y)
    {
        var pill=new Border{CornerRadius=new CornerRadius(11),Padding=new Thickness(10,3,10,4),Background=new SolidColorBrush(Color.FromRgb(0x15,0x16,0x18)),
            BorderBrush=new SolidColorBrush(Color.FromArgb(0x99,0xFF,0xC8,0x6F)),BorderThickness=new Thickness(1),
            Child=new TextBlock{Text=text,FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=new SolidColorBrush(Amber)}};
        Add(scene,pill,Math.Clamp(x,8,SceneWidth-170),Math.Max(44,y));
    }

    private static void Add(Canvas scene,UIElement element,double x,double y){Canvas.SetLeft(element,x);Canvas.SetTop(element,y);scene.Children.Add(element);}
}
