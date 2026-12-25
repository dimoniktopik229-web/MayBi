using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

// Mockup mk58-admin, page "Effects": the one switch for administrator windows, what happens, and how it stands now.
public sealed partial class SettingsWindow
{
    private bool adminWatched;

    // Windows asks once, so the question follows the Apply that turned the switch on, and nothing else.
    private void WatchAdminWindows()
    {
        if(adminWatched||app.DiagnosticMode)return;
        adminWatched=true;bool on=app.Settings.AdminWindowsEnabled;
        async void Applied()
        {
            bool now=app.Settings.AdminWindowsEnabled;if(now==on)return;
            on=now;if(!now)return;
            try
            {
                for(int i=0;i<60&&AdminWindowAccess.State is AdminWindowState.Off or AdminWindowState.Connecting;i++)await Task.Delay(250);
                if(AdminWindowAccess.State is AdminWindowState.NeedsService or AdminWindowState.NeedsUpdate)await app.ConfirmAdminWindows();
            }
            catch(Exception error){app.Store.Log(error);}
        }
        app.SettingsChanged+=Applied;Closed+=(_,_)=>app.SettingsChanged-=Applied;
    }

    private Border AdminWindowsCard(Settings s)
    {
        WatchAdminWindows();
        var pictures=new UniformGrid{Columns=2};
        pictures.Children.Add(AdminPicture(AdminQuestionScene(),"Once¦admin","Windows asks for permission, press “Yes”¦admin",true));
        pictures.Children.Add(AdminPicture(AdminDoneScene(),"No more questions¦admin","Also after a restart and after an update¦admin",false));

        var word=UI.Text("",13,SettingsTheme.Quiet);word.FontWeight=FontWeights.SemiBold;word.VerticalAlignment=VerticalAlignment.Center;MayFinderAppearance.Preserve(word);
        var confirm=StartPill("Allow administrator windows","Confirm¦admin",async()=>
        {
            if(app.DiagnosticMode)return;
            try{await app.ConfirmAdminWindows();}catch(Exception error){app.Store.Log(error);}
        });
        confirm.Margin=new(10,0,0,0);
        var now=new StackPanel{Orientation=Orientation.Horizontal,Children={word,confirm}};
        void Show()
        {
            var state=AdminWindowAccess.State;
            word.Text="● "+Localization.Text(state switch
            {
                AdminWindowState.Working=>"Works¦admin",AdminWindowState.Connecting=>"Connecting…¦admin",AdminWindowState.NeedsService=>"Needs your permission¦admin",
                AdminWindowState.NeedsUpdate=>"The service needs an update¦admin",AdminWindowState.OpenFolder=>"MayBi stands in a folder open to everyone¦admin",
                AdminWindowState.NoAdministrator=>"No administrator account¦admin",AdminWindowState.Unavailable=>"The service does not answer¦admin",_=>"Off¦admin"
            });
            word.Foreground=Accessibility.HighContrast?SystemColors.WindowTextBrush:state switch
            {
                AdminWindowState.Working=>UI.Brush(MayFinderAppearance.Light?"#2E7D49":"#6BE08A"),AdminWindowState.Off or AdminWindowState.Connecting=>SettingsTheme.Quiet,
                _=>UI.Brush(MayFinderAppearance.Light?"#8F6414":"#E6B45A")
            };
            confirm.Visibility=state is AdminWindowState.NeedsService or AdminWindowState.NeedsUpdate?Visibility.Visible:Visibility.Collapsed;
        }
        void Changed()=>Dispatcher.BeginInvoke(new Action(Show));
        now.Loaded+=(_,_)=>{AdminWindowAccess.Changed-=Changed;AdminWindowAccess.Changed+=Changed;Show();};
        now.Unloaded+=(_,_)=>AdminWindowAccess.Changed-=Changed;
        Show();

        return PageCard("Administrator rights¦card",
            CardRow("Work with administrator windows too","MayBi will be able to move, minimize and pin them. You confirm once.",
                GestureSwitch("Work with administrator windows too",s.AdminWindowsEnabled,on=>s.AdminWindowsEnabled=on)),
            CardBlock("How it will go¦admin","",pictures),
            CardRow("Right now¦admin","The service watches the network, administrator windows and the lock screen.",now));
    }

    private static Border AdminPicture(FrameworkElement scene,string title,string note,bool left)
    {
        var stage=new Border{Height=170,CornerRadius=new(14,14,0,0),Background=PreviewCardWallpaper,IsHitTestVisible=false,ClipToBounds=true,
            // A scene with the island in it hangs from the top edge, the question stands in the middle.
            Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=scene,VerticalAlignment=left?VerticalAlignment.Center:VerticalAlignment.Top}};
        MayFinderAppearance.Preserve(stage);
        var name=UI.Text(Localization.Text(title),13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.Wrap;
        var about=UI.Text(Localization.Text(note),11.5,SettingsTheme.Quiet);about.TextWrapping=TextWrapping.Wrap;about.Margin=new(0,2,0,0);
        MayFinderAppearance.Preserve(name);MayFinderAppearance.Preserve(about);
        return new Border{Margin=new(0,0,left?12:0,0),CornerRadius=new(14),Background=SettingsTheme.CardRaised,
            Child=new StackPanel{Children={stage,new StackPanel{Margin=new(13,9,13,11),Children={name,about}}}}};
    }

    private static TextBlock AdminWords(string english,double size,string color,FontWeight? weight=null)
        =>new(){Text=Localization.Text(english),FontSize=size,Foreground=UI.Brush(color),FontWeight=weight??FontWeights.Normal,TextWrapping=TextWrapping.Wrap};

    // The question Windows itself shows, drawn small.
    private static FrameworkElement AdminQuestionScene()
    {
        Border Answer(string english,string fill,string ink)
        {
            var words=AdminWords(english,11,ink,FontWeights.SemiBold);words.HorizontalAlignment=HorizontalAlignment.Center;
            return new Border{Width=112,Padding=new(0,4,0,5),CornerRadius=new(4),Background=UI.Brush(fill),Child=words,Margin=new(3,0,3,0)};
        }
        var mark=new Image{Source=System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/island.ico")),Width=22,Height=22,Margin=new(0,0,10,0)};
        var who=new StackPanel{Children={AdminWords("MayBi service¦admin",12,"#FFFFFF",FontWeights.SemiBold),AdminWords("File origin: this computer¦admin",10,"#B8B8B8")}};
        var head=new StackPanel{Margin=new(14,9,14,9),Children={AdminWords("User Account Control¦admin",10,"#C8C8C8"),AdminWords("Allow this app to make changes to your device?¦admin",13,"#FFFFFF",FontWeights.SemiBold)}};
        var body=new StackPanel{Margin=new(14,10,14,12),Children=
        {
            new StackPanel{Orientation=Orientation.Horizontal,Children={mark,who}},
            new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,11,0,0),Children={Answer("Yes¦admin","#4CC2FF","#08263A"),Answer("No¦admin","#3A3A3A","#FFFFFF")}}
        }};
        var window=new Border{Width=270,Margin=new(10),CornerRadius=new(8),Background=UI.Brush("#2B2B2B"),BorderBrush=UI.Brush("#40FFFFFF"),BorderThickness=new(1),
            Child=new StackPanel{Children={new Border{Background=UI.Brush("#202020"),CornerRadius=new(8,8,0,0),Child=head},body}}};
        MayFinderAppearance.Preserve(window);return window;
    }

    // Afterwards: the island says so, and an administrator's window answers like any other.
    private static FrameworkElement AdminDoneScene()
    {
        var shield=new System.Windows.Shapes.Path{Data=Geometry.Parse("M9.72 2.08a.5.5 0 0 1 .56 0q2.9 1.94 6.3 2.43A.5.5 0 0 1 17 5v4.6Q15.86 9 14.5 9a5.5 5.5 0 0 0-4.28 8.95l-.04.02a.5.5 0 0 1-.36 0C5.31 16.23 3 13.39 3 9.5V5a.5.5 0 0 1 .43-.5 15 15 0 0 0 6.3-2.42M19 14.5a4.5 4.5 0 1 0-9 0 4.5 4.5 0 0 0 9 0m-2.15-1.85c.2.2.2.5 0 .7l-3 3a.5.5 0 0 1-.7 0l-1-1a.5.5 0 0 1 .7-.7l.65.64 2.65-2.64c.2-.2.5-.2.7 0"),Fill=UI.Brush("#8BE0A4"),Width=15,Height=15,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
        var said=AdminWords("MayBi has the rights",13,"#FFFFFF",FontWeights.SemiBold);said.VerticalAlignment=VerticalAlignment.Center;said.Margin=new(8,0,30,0);
        var pet=NoticeAvatar.CreatePet(30);pet.VerticalAlignment=VerticalAlignment.Center;
        var island=new Border{CornerRadius=new(0,0,16,16),Background=UI.Brush("#F2141416"),Padding=new(18,4,14,6),HorizontalAlignment=HorizontalAlignment.Center,
            Child=new StackPanel{Orientation=Orientation.Horizontal,Children={shield,said,pet}}};
        var lines=new StackPanel{Margin=new(12,4,12,12)};
        foreach(var (label,share,color) in new[]{("Processor¦admin",.34,"#5AA9FF"),("Memory¦admin",.62,"#5BE07F"),("Disk¦admin",.18,"#FFC04D")})
        {
            var row=new DockPanel{Margin=new(0,5,0,0)};
            var name=AdminWords(label,10,"#C9CCD3");name.Width=70;DockPanel.SetDock(name,Dock.Left);row.Children.Add(name);
            var track=new Grid{Width=130,Height=4,VerticalAlignment=VerticalAlignment.Center,Children={
                new Border{CornerRadius=new(2),Background=UI.Brush("#24FFFFFF")},new Border{Width=130*share,HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new(2),Background=UI.Brush(color)}}};
            row.Children.Add(track);lines.Children.Add(row);
        }
        var title=new DockPanel{Margin=new(10,7,10,2)};
        var badge=new Border{Width=16,Height=16,CornerRadius=new(4),Background=UI.Brush("#3B7DD8"),Margin=new(0,0,7,0),Child=new TextBlock{Text="\uE9D9",FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=9,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
        DockPanel.SetDock(badge,Dock.Left);title.Children.Add(badge);
        var buttons=new TextBlock{Text="\uE921   \uE922   \uE8BB",FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=7.5,Foreground=UI.Brush("#8E919A"),VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(buttons,Dock.Right);title.Children.Add(buttons);
        var caption=AdminWords("Task Manager",11,"#FFFFFF",FontWeights.SemiBold);caption.VerticalAlignment=VerticalAlignment.Center;title.Children.Add(caption);
        var window=new Border{Width=230,Margin=new(0,12,0,8),CornerRadius=new(8),Background=UI.Brush("#F01D1F25"),Child=new StackPanel{Children={title,lines}},RenderTransformOrigin=new(.5,.5),RenderTransform=new RotateTransform(1)};
        var scene=new StackPanel{Width=300,Children={island,window}};
        MayFinderAppearance.Preserve(scene);return scene;
    }
}
