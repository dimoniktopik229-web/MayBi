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

public sealed partial class SettingsWindow
{
    private SandboxDesign? sandbox;
    private BitmapSource? sandboxPhoto;
    private string sandboxPhotoPath="";

    private string SandboxFolder=>Path.Combine(app.Store.DirectoryPath,"sandbox");
    private string SandboxDesignPath=>Path.Combine(SandboxFolder,"design.json");

    // A small studio: the picture on the left, the tools on the right. The design is kept between
    // visits; "Save to library" renders it at the screen's size and adds it to the wallpapers.
    private void SandboxSettings()
    {
        var design=sandbox??=SandboxDesign.Load(SandboxDesignPath);
        var body=new StackPanel();AutomationProperties.SetAutomationId(body,"sandbox-page");
        var layout=new Grid();
        layout.ColumnDefinitions.Add(new());layout.ColumnDefinitions.Add(new());
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var controls=new StackPanel();

        var picture=new Grid();
        var effect=new DesktopEffectLayer(new(design.Effect,60,100,100,0),1080);
        var stage=new Grid{Width=1600,Height=900};
        var view=new Viewbox{Stretch=Stretch.Uniform,Child=stage};
        var frame=new Grid{Children={view}};
        frame.Children.Add(effect);
        UI.LocalizedName(frame,"Sandbox preview");AutomationProperties.SetAutomationId(frame,"sandbox-preview");
        var pill=new Border
        {
            CornerRadius=new(12),Padding=new(12,5,12,6),Margin=new(12),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
            Background=new SolidColorBrush(Color.FromArgb(70,0,0,0)),BorderBrush=new SolidColorBrush(Color.FromArgb(46,255,255,255)),BorderThickness=new(.8),
            Child=new TextBlock{Text=SpacedTitle(Localization.Text("Sandbox")),FontFamily=SettingsTheme.Display,FontWeight=FontWeights.Bold,
                FontSize=10.5*Accessibility.TextScale,Foreground=Brushes.White}
        };
        var card=new Border
        {
            CornerRadius=new(18),BorderThickness=new(1),BorderBrush=PreviewCardRim,ClipToBounds=true,VerticalAlignment=VerticalAlignment.Top,
            Child=new Grid{Children={frame,pill}},
            Effect=Accessibility.HighContrast?null:new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=28,ShadowDepth=6,Direction=270,Opacity=.32,Color=Colors.Black}
        };
        card.SizeChanged+=(_,_)=>card.Clip=new RectangleGeometry(new Rect(card.RenderSize),18,18);
        var panel=new Border{CornerRadius=new(18),BorderThickness=new(1),BorderBrush=SettingsTheme.Line,Background=SettingsTheme.CardRaised,
            Padding=new(18,14,18,16),VerticalAlignment=VerticalAlignment.Top,Child=controls};
        layout.Children.Add(card);layout.Children.Add(panel);body.Children.Add(layout);
        void Arrange()
        {
            bool wide=layout.ActualWidth>=770*Accessibility.TextScale;
            layout.ColumnDefinitions[0].Width=new GridLength(wide?1.35:1,GridUnitType.Star);
            layout.ColumnDefinitions[1].Width=wide?new GridLength(1,GridUnitType.Star):new GridLength(0);
            Grid.SetColumn(panel,wide?1:0);Grid.SetRow(panel,wide?0:1);
            panel.Margin=wide?new Thickness(16,0,0,0):new Thickness(0,16,0,0);
        }
        layout.SizeChanged+=(_,args)=>{if(args.WidthChanged)Arrange();};
        Arrange();

        var status=UI.Caption("",11,UI.Muted);status.TextWrapping=TextWrapping.Wrap;status.Margin=new(0,8,0,0);
        AutomationProperties.SetAutomationId(status,"sandbox-status");
        var gradientTools=new StackPanel();var photoTools=new StackPanel();
        var shapeCount=UI.Caption("",11,UI.Muted);
        void Paint(bool keep=true)
        {
            stage.Children.Clear();
            stage.Children.Add(design.Build(1600,900,design.PhotoPath==sandboxPhotoPath?sandboxPhoto:null));
            effect.Configure(new(design.Effect,60,100,100,0));
            gradientTools.Visibility=design.Background=="Gradient"?Visibility.Visible:Visibility.Collapsed;
            photoTools.Visibility=design.Background=="Photo"?Visibility.Visible:Visibility.Collapsed;
            shapeCount.Text=Localization.Format("Shapes: {0}",design.Shapes.Count);
            if(keep)try{design.Store(SandboxDesignPath);}catch(Exception ex){app.Store.Log(ex);}
        }
        void Heading(Panel target,string text,bool first=false)
        {
            var label=UI.Caption(text,13,SettingsTheme.Bone);label.FontWeight=FontWeights.SemiBold;label.Margin=new(0,first?0:14,0,6);
            target.Children.Add(label);
        }
        Button Chip(string label,Action click,string id)
        {
            var button=UI.CaptionButton(label,click);
            var text=UI.Caption(label,12,SettingsTheme.Bone);MayFinderAppearance.Preserve(text);
            button.Content=text;button.Padding=new(12,4,12,5);button.MinHeight=28;button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(14);
            button.BorderThickness=new(.7);button.BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Line;button.Background=Brushes.Transparent;
            AutomationProperties.SetAutomationId(button,id);MayFinderAppearance.Preserve(button);
            return button;
        }

        Heading(controls,"Background",true);
        var (backgroundChoice,_)=Segmented("Background",["Gradient","Photo"],design.Background=="Photo"?1:0,index=>{design.Background=index==1?"Photo":"Gradient";Paint();});
        backgroundChoice.HorizontalAlignment=HorizontalAlignment.Left;backgroundChoice.Margin=new(0,0,0,8);controls.Children.Add(backgroundChoice);
        controls.Children.Add(gradientTools);controls.Children.Add(photoTools);

        var palettes=new WrapPanel();UI.LocalizedName(palettes,"Palettes");
        foreach(var (name,colors) in SandboxDesign.Palettes)
        {
            var strip=new Border{Width=74,Height=22,CornerRadius=new(7),Background=new LinearGradientBrush(new GradientStopCollection(colors.Select((c,i)=>new GradientStop(SandboxDesign.ColorOf(c),i/2.0))),0)};
            var caption=UI.Caption(name,10.5,SettingsTheme.Quiet);caption.HorizontalAlignment=HorizontalAlignment.Center;caption.Margin=new(0,3,0,0);
            var button=UI.CaptionButton(name,()=>{design.Colors=colors.ToList();foreach(var shape in design.Shapes)shape.Color=colors[Math.Abs(shape.Color.GetHashCode())%colors.Length];Paint();});
            button.Content=new StackPanel{Children={strip,caption}};button.Padding=new(4,6,4,4);button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(10);button.Background=UI.Brush("#14FFFFFF");
            AutomationProperties.SetAutomationId(button,"sandbox-palette-"+name);
            palettes.Children.Add(button);
        }
        gradientTools.Children.Add(palettes);
        AddSlider(gradientTools,"Gradient angle",design.Angle,0,360,value=>{design.Angle=value;Paint();},"°",5);
        var custom=new Expander{Header=Localization.Text("Your own colors"),Margin=new(0,4,0,0),Foreground=SettingsTheme.Bone};
        var customColors=new StackPanel();custom.Content=customColors;
        for(int i=0;i<3;i++)
        {
            int index=i;string title=Localization.Format("Color {0}",i+1);
            var caption=UI.Caption(title,12,UI.Muted);caption.Margin=new(0,6,0,6);customColors.Children.Add(caption);
            customColors.Children.Add(new ColorPicker(title,design.Colors[index],SandboxDesign.Palettes.SelectMany(p=>p.Colors).Distinct().Take(12).ToArray(),Draft.RecentColors,
                color=>{design.Colors[index]=color;Paint();},_=>{}));
        }
        gradientTools.Children.Add(custom);

        var choose=UI.CaptionButton("Choose photo…",async()=>
        {
            var picker=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Choose photo…"),Filter=Localization.Text("Image files")+"|*.png;*.jpg;*.jpeg",CheckFileExists=true};
            if(picker.ShowDialog(this)!=true)return;
            try
            {
                var image=await Task.Run(()=>StartBackground.LoadFile(picker.FileName));
                sandboxPhoto=image;sandboxPhotoPath=picker.FileName;design.PhotoPath=picker.FileName;design.Background="Photo";Paint();
            }
            catch(Exception ex){app.Store.Log(ex);status.Text=Localization.Text("Could not open the image. Choose PNG or JPEG up to 20 MB.");}
        });
        choose.HorizontalAlignment=HorizontalAlignment.Left;AutomationProperties.SetAutomationId(choose,"sandbox-choose-photo");photoTools.Children.Add(choose);
        AddSlider(photoTools,"Photo blur",design.PhotoBlur,0,40,value=>{design.PhotoBlur=value;Paint();},Localization.Text("px"));
        AddSlider(photoTools,"Dim photo",design.PhotoDim,0,80,value=>{design.PhotoDim=value;Paint();},"%");

        Heading(controls,"Shapes");
        var shapes=new WrapPanel();
        foreach(var (kind,label) in new[]{("Blob","Soft glow"),("Circle","Circle"),("Ring","Ring"),("Wave","Wave")})
            shapes.Children.Add(Chip("+ "+Localization.Text(label),()=>{design.Shapes.Add(design.NewShape(kind));Paint();},"sandbox-add-"+kind));
        controls.Children.Add(shapes);
        var shapeActions=new WrapPanel();
        shapeActions.Children.Add(Chip(Localization.Text("Shuffle shapes"),()=>{design.Shuffle();Paint();},"sandbox-shuffle"));
        shapeActions.Children.Add(Chip(Localization.Text("Clear shapes"),()=>{design.Shapes.Clear();Paint();},"sandbox-clear"));
        controls.Children.Add(shapeActions);controls.Children.Add(shapeCount);
        AddSlider(controls,"Vignette",design.Vignette,0,100,value=>{design.Vignette=value;Paint();},"%");

        Heading(controls,"Effect on top");
        var effects=new WrapPanel();
        foreach(var (kind,label) in new[]{("None","No effect"),("Snow","Snow"),("Rain","Rain"),("Sakura","Sakura"),("Leaves","Leaves"),("Fireflies","Fireflies"),("Stars","Stars"),("Fog","Fog")})
            effects.Children.Add(Chip(label,()=>{design.Effect=kind;Paint();},"sandbox-effect-"+kind));
        controls.Children.Add(effects);

        var save=UI.CaptionButton("Save to wallpaper library",()=>
        {
            try
            {
                var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
                string path=design.Export(SandboxFolder,screen.Bounds.Width,screen.Bounds.Height,design.PhotoPath==sandboxPhotoPath?sandboxPhoto:null);
                int number=Draft.WallpaperLibrary.Count(entry=>entry.Path.StartsWith(SandboxFolder,StringComparison.OrdinalIgnoreCase))+1;
                Draft.WallpaperLibrary.Add(new WallpaperEntry{Name=Localization.Format("My wallpaper {0}",number),Path=path,PreviewPath=path,Kind="Image",AddedAt=DateTime.UtcNow});
                if(design.Effect!="None")Draft.DesktopEffect=design.Effect;
                Save();
                status.Text=Localization.Text(design.Effect!="None"
                    ?"Saved to the wallpaper library, and the effect is set for the desktop. Press Apply to keep both."
                    :"Saved to the wallpaper library. Press Apply to keep it.");
            }
            catch(Exception ex){app.Store.Log(ex);status.Text=Localization.Text("Could not save the picture.");}
        });
        save.Margin=new(0,16,0,0);save.HorizontalAlignment=HorizontalAlignment.Left;AutomationProperties.SetAutomationId(save,"sandbox-save");
        controls.Children.Add(save);controls.Children.Add(status);
        var widgets=UI.CaptionButton("Build your own widgets from blocks →",()=>Navigate("WidgetBuilder"));
        widgets.Margin=new(0,10,0,0);widgets.HorizontalAlignment=HorizontalAlignment.Left;AutomationProperties.SetAutomationId(widgets,"sandbox-widgets");
        controls.Children.Add(widgets);
        page.Children.Add(body);

        if(design.Shapes.Count==0&&!File.Exists(SandboxDesignPath))
            foreach(var kind in new[]{"Blob","Blob","Blob","Wave"})design.Shapes.Add(design.NewShape(kind));
        Paint(false);
        if(design.Background=="Photo"&&design.PhotoPath.Length>0&&design.PhotoPath!=sandboxPhotoPath)
            _=Task.Run(()=>StartBackground.LoadFile(design.PhotoPath)).ContinueWith(task=>
            {
                if(task.Status!=TaskStatus.RanToCompletion)return;
                sandboxPhoto=task.Result;sandboxPhotoPath=design.PhotoPath;if(current=="Sandbox")Paint(false);
            },TaskScheduler.FromCurrentSynchronizationContext());
    }
}
