using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    internal static readonly (string Style,string Title,string Glyph,string Description)[] ParallaxStyleChoices=
    {
        ("Depth","Depth","","Near parts of the picture move more than far ones."),
        ("Flat","Layer","","The whole picture glides as one layer."),
        ("Tilt","Tilt","","The picture turns like a card in your hand.")
    };

    // A live 3D preview of the current picture beside the choices. The preview follows the pointer
    // over it and plays a short sweep after each change; nothing reaches the desktop until Apply.
    private Border WallpaperParallaxCard(Settings preferences,Settings applied)
    {
        var layout=new Grid();AutomationProperties.SetAutomationId(layout,"wallpaper-parallax");
        layout.ColumnDefinitions.Add(new());layout.ColumnDefinitions.Add(new());
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new(){Height=GridLength.Auto});

        var scene=new ParallaxScene();var driver=new ParallaxDriver(scene);
        scene.Configure(ParallaxOptions.From(preferences),"Fill");
        var stage=new Grid{Background=Brushes.Black,Cursor=Cursors.Cross};
        stage.Children.Add(scene.View);
        UI.LocalizedName(stage,"Parallax preview");
        var pill=new Border
        {
            CornerRadius=new(12),Padding=new(12,5,12,6),Margin=new(12),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
            Background=new SolidColorBrush(Color.FromArgb(70,0,0,0)),BorderBrush=new SolidColorBrush(Color.FromArgb(46,255,255,255)),BorderThickness=new(.8),IsHitTestVisible=false,
            Child=new TextBlock{Text=SpacedTitle(Localization.Text("Parallax")),FontFamily=SettingsTheme.Display,FontWeight=FontWeights.Bold,FontSize=10.5*Accessibility.TextScale,Foreground=Brushes.White}
        };
        var hint=UI.Caption("Move the pointer over the picture",11,Brushes.White);
        var hintChip=new Border{Child=hint,CornerRadius=new(10),Padding=new(10,4,10,5),Margin=new(12),Background=new SolidColorBrush(Color.FromArgb(0x88,0,0,0)),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,IsHitTestVisible=false};
        var off=UI.Caption("Parallax is off",12,Brushes.White);
        var offChip=new Border{Child=off,CornerRadius=new(10),Padding=new(12,6,12,7),Background=new SolidColorBrush(Color.FromArgb(0x99,0,0,0)),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
        stage.Children.Add(pill);stage.Children.Add(hintChip);stage.Children.Add(offChip);
        var card=new Border
        {
            CornerRadius=new(16),BorderThickness=new(1),BorderBrush=PreviewCardRim,Background=Brushes.Black,VerticalAlignment=VerticalAlignment.Top,Child=stage,
            Effect=Accessibility.HighContrast?null:new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=28,ShadowDepth=6,Direction=270,Opacity=.3,Color=Colors.Black}
        };
        // Keep the picture inside the rounded corners and at the display's shape.
        stage.SizeChanged+=(_,args)=>
        {
            if(args.WidthChanged){double height=Math.Clamp(args.NewSize.Width*9/16,170,420);if(Math.Abs(stage.Height-height)>.5)stage.Height=height;}
            stage.Clip=new RectangleGeometry(new Rect(args.NewSize),15,15);
        };
        stage.MouseMove+=(_,args)=>
        {
            if(stage.ActualWidth<=0||stage.ActualHeight<=0)return;
            var point=args.GetPosition(stage);
            driver.Target(Math.Clamp(point.X/stage.ActualWidth*2-1,-1,1),Math.Clamp(point.Y/stage.ActualHeight*2-1,-1,1));
            hintChip.Visibility=Visibility.Collapsed;
        };
        stage.MouseLeave+=(_,_)=>driver.Center();
        layout.IsVisibleChanged+=(_,_)=>{if(!layout.IsVisible){driver.Stop();driver.Center(true);}};
        layout.Unloaded+=(_,_)=>driver.Stop();

        var controls=new StackPanel();
        var panel=new Border{CornerRadius=new(16),BorderThickness=new(1),BorderBrush=SettingsTheme.Line,Background=SettingsTheme.Card,Padding=new(16,12,16,14),VerticalAlignment=VerticalAlignment.Top,Child=controls};
        layout.Children.Add(card);layout.Children.Add(panel);
        void Arrange()
        {
            bool wide=layout.ActualWidth>=760*Accessibility.TextScale;
            layout.ColumnDefinitions[0].Width=new GridLength(wide?1.25:1,GridUnitType.Star);
            layout.ColumnDefinitions[1].Width=wide?new GridLength(1,GridUnitType.Star):new GridLength(0);
            Grid.SetColumn(panel,wide?1:0);Grid.SetRow(panel,wide?0:1);
            panel.Margin=wide?new Thickness(14,0,0,0):new Thickness(0,14,0,0);
        }
        layout.SizeChanged+=(_,args)=>{if(args.WidthChanged)Arrange();};Arrange();

        var tuning=new StackPanel();
        void Heading(StackPanel target,string text)
        {
            var label=UI.Caption(text,13,SettingsTheme.Bone);label.FontWeight=FontWeights.SemiBold;label.Margin=new(0,14,0,6);target.Children.Add(label);
        }
        void Show(bool demo)
        {
            bool on=preferences.WallpaperParallaxEnabled;
            scene.Configure(ParallaxOptions.From(preferences),"Fill");
            offChip.Visibility=on?Visibility.Collapsed:Visibility.Visible;
            scene.View.Opacity=on?1:.55;
            tuning.IsEnabled=on;tuning.Opacity=on?1:.5;
            if(demo&&on&&!preferences.ReduceMotion&&layout.IsVisible)driver.Demo();
        }
        controls.Children.Add(Check("Parallax for image wallpapers",preferences.WallpaperParallaxEnabled,v=>{preferences.WallpaperParallaxEnabled=v;Show(true);}));

        Heading(tuning,"Style");
        var tiles=new List<(Button Button,string Style,TextBlock Title,TextBlock Icon)>();
        void PaintTiles()
        {
            foreach(var (button,style,title,icon) in tiles)
            {
                bool selected=style==preferences.WallpaperParallaxStyle;
                button.Background=selected?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.SelectionSurface):Brushes.Transparent;
                button.BorderBrush=selected?(Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.NeutralAccent):(Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Line);
                title.Foreground=icon.Foreground=selected?(Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.Bone):SettingsTheme.Quiet;
                AutomationProperties.SetItemStatus(button,selected?Localization.Text("Selected"):"");
            }
        }
        var tileGrid=new UniformGrid{Columns=3};UI.LocalizedName(tileGrid,"Parallax style");
        foreach(var (style,titleText,glyph,description) in ParallaxStyleChoices)
        {
            var icon=UI.Text(glyph,18,SettingsTheme.Quiet);icon.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");icon.HorizontalAlignment=HorizontalAlignment.Left;icon.Margin=new(0,0,0,6);
            var title=UI.Caption(titleText,12.5,SettingsTheme.Quiet);title.FontWeight=FontWeights.SemiBold;
            var detail=UI.Caption(description,10.5,UI.Muted);detail.Margin=new(0,3,0,0);
            var content=new StackPanel{HorizontalAlignment=HorizontalAlignment.Stretch};content.Children.Add(icon);content.Children.Add(title);content.Children.Add(detail);
            MayFinderAppearance.Preserve(icon);MayFinderAppearance.Preserve(title);
            var button=UI.CaptionButton(titleText,()=>{preferences.WallpaperParallaxStyle=style;PaintTiles();Show(true);Save();});
            button.Content=content;button.Padding=new(10,9,10,10);button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(12);
            button.BorderThickness=new(1);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.VerticalContentAlignment=VerticalAlignment.Top;
            button.ToolTip=Localization.Text(description);
            AutomationProperties.SetAutomationId(button,"parallax-style-"+style);MayFinderAppearance.Preserve(button);
            tiles.Add((button,style,title,icon));tileGrid.Children.Add(button);
        }
        tuning.Children.Add(tileGrid);PaintTiles();

        Heading(tuning,"Movement");
        AddSlider(tuning,"Parallax strength",preferences.WallpaperParallaxStrength,5,100,value=>{preferences.WallpaperParallaxStrength=(int)value;Show(true);},"%",5);
        AddSlider(tuning,"Parallax smoothness",preferences.WallpaperParallaxSmoothness,0,100,value=>{preferences.WallpaperParallaxSmoothness=(int)value;Show(true);},"%",5);
        tuning.Children.Add(Check("Reverse parallax direction",preferences.WallpaperParallaxInvert,v=>{preferences.WallpaperParallaxInvert=v;Show(true);}));
        Heading(tuning,"Pause");
        tuning.Children.Add(Check("Pause parallax on battery power",preferences.WallpaperParallaxPauseBattery,v=>preferences.WallpaperParallaxPauseBattery=v));
        controls.Children.Add(tuning);
        foreach(var text in new[]{
            "Works with image wallpapers placed with Fill or Stretch. Videos and scenes keep their own motion.",
            "Parallax follows the wallpaper pause rules and stays still while Reduce motion is on. It draws only while the pointer moves.",
            "Changes stay in this draft until Apply."})
        {
            var note=UI.Caption(text,11,UI.Muted);note.Margin=new(0,8,0,0);controls.Children.Add(note);
        }

        // The preview shows the picture on the desktop now, or the first image in the library, or a sample.
        string? path=PreviewPath();
        string? PreviewPath()
        {
            var images=applied.WallpaperLibrary.Where(entry=>entry.Kind=="Image"&&File.Exists(entry.Path)).ToArray();
            var assigned=applied.WallpaperAssignments.Select(a=>images.FirstOrDefault(entry=>entry.Id==a.EntryId)).FirstOrDefault(entry=>entry!=null);
            return(assigned??images.FirstOrDefault())?.Path;
        }
        try{scene.SetPicture(ParallaxPicture.Sample());}catch(Exception ex){app.Store.Log(ex);}
        if(path!=null)
        {
            var dispatcher=Dispatcher;
            Task.Run(()=>ParallaxPicture.Load(path,1280)).ContinueWith(task=>dispatcher.BeginInvoke(()=>
            {
                if(task.Exception is {} error){app.Store.Log(error.GetBaseException());return;}
                scene.SetPicture(task.Result);
            }),TaskScheduler.Default);
        }
        Show(false);
        bool introduced=false;
        layout.IsVisibleChanged+=(_,_)=>{if(layout.IsVisible&&!introduced){introduced=true;Show(true);}};
        var cardBorder=WallpaperCard("Parallax wallpapers",layout);
        WallpaperArea(cardBorder,"wallpaper-area:parallax","Parallax wallpapers");
        return cardBorder;
    }
}
