using System;
using System.Collections.Generic;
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
    private const string StartMenuAppearanceCategory="StartMenuAppearance";
    private BitmapSource? pendingStartBackgroundImage,startAppearanceImage;
    private string pendingStartBackgroundSource="",startAppearanceImagePath="";
    private int startAppearanceImageGeneration;
    private bool startAppearanceImageLoading;
    private Border? startAppearancePreview;
    private StudioDesktop? startLookDesktop;
    private TextBlock? startAppearanceStatus;
    private ArcDial? startOpacityTrack;
    private readonly Dictionary<string,(CheckBox Tile,Border Picture)> startLookTiles=new(StringComparer.Ordinal);
    private double startPhotoOpacity=100;

    // The "Start appearance" page of mockup v3-06: ready-made styles, the picture, its colour and the blur as
    // cards under one large menu. Every change shows there at once and reaches the real menu only with Apply.
    private void StartMenuAppearanceSettings()
    {
        var s=Draft;
        startAppearancePreview=null;startLookDesktop=null;startOpacityTrack=null;startLookTiles.Clear();
        if(s.StartBackgroundOpacity>0)startPhotoOpacity=s.StartBackgroundOpacity;
        var choose=StartPill("Choose image…","Choose…",PickStartAppearanceImage);
        AutomationProperties.SetAutomationId(choose,"StartBackgroundChooseImage");
        var fit=StartChoice("Image fit",["Fill¦start","Fit¦start"],s.StartBackgroundFit=="Contain"?1:0,index=>s.StartBackgroundFit=index==1?"Contain":"Cover");
        AutomationProperties.SetAutomationId(fit,nameof(Settings.StartBackgroundFit));
        startAppearanceStatus=CardNote("");startAppearanceStatus.Visibility=Visibility.Collapsed;
        AutomationProperties.SetAutomationId(startAppearanceStatus,"StartBackgroundStatus");
        var usual=new Settings();
        Border Track(string row,string help,string identity,string key,double value,double max,double normal,string unit,Action<double> change)
            =>CardRow(row,help,TrackNumber(identity,key,value,0,max,normal,unit,change));
        var opacity=Track("Background opacity¦start","","Background opacity (%)",nameof(Settings.StartBackgroundOpacity),s.StartBackgroundOpacity,100,usual.StartBackgroundOpacity,"%",value=>
        {
            s.StartBackgroundOpacity=value;
            if(value>0)startPhotoOpacity=value;
        });
        startOpacityTrack=SettingTree(opacity).OfType<ArcDial>().First();
        var body=new StackPanel{Children=
        {
            PageCard("Ready-made styles",CardBlock("One touch¦start","A style sets the values below at once.",StartLookChoices())),
            PageCard("Picture¦start",
                CardRow("Background picture¦start","PNG or JPEG up to 20 MB.",choose),startAppearanceStatus,
                CardRow("Picture fit¦start","",fit)),
            PageCard("Color",
                Track("Saturation¦start","","Saturation (%)",nameof(Settings.StartBackgroundSaturation),s.StartBackgroundSaturation,200,usual.StartBackgroundSaturation,"%",value=>s.StartBackgroundSaturation=value),
                Track("Dimming¦start","Keeps the text readable on a light picture.","Dim background (%)",nameof(Settings.StartBackgroundDim),s.StartBackgroundDim,85,usual.StartBackgroundDim,"%",value=>s.StartBackgroundDim=value),
                opacity),
            PageCard("Blur",
                Track("Picture blur¦start","","Image blur",nameof(Settings.StartBackgroundBlur),s.StartBackgroundBlur,30,usual.StartBackgroundBlur,"px",value=>s.StartBackgroundBlur=value),
                Track("Glass blur¦start","Blurs the desktop behind the menu.","Start glass blur",nameof(Settings.StartBackdropBlur),s.StartBackdropBlur*100,100,usual.StartBackdropBlur*100,"%",value=>s.StartBackdropBlur=value/100))
        }};
        AutomationProperties.SetAutomationId(body,"start-appearance-page");
        page.Children.Add(SectionFrame("Start background","Start background",null,body,out _));
        if(s.StartBackgroundPath.Length>0&&s.StartBackgroundPath!=startAppearanceImagePath)
            _=LoadStartAppearanceImage(s.StartBackgroundPath,false);
    }

    // A thin line with a dot at the standard value and the exact number in a field beside it.
    private Grid TrackNumber(string label,string key,double value,double min,double max,double usual,string unit,Action<double> change,double step=1)
    {
        var view=new Grid{Height=36*Math.Max(1,Accessibility.TextScale)};
        view.ColumnDefinitions.Add(new(){Width=GridLength.Auto});view.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var slider=new ArcDial{Minimum=min,Maximum=max,Value=value,TickFrequency=step,IsSnapToTickEnabled=true,SmallChange=step,LargeChange=step*5,
            Unit=Localization.Text(unit),Label=label,VerticalAlignment=VerticalAlignment.Center};
        slider.ShowTrack(usual);
        slider.SetValue(PrecisePreviewAttachedProperty,true);
        UI.LocalizedName(slider,label);AutomationProperties.SetAutomationId(slider,key);
        string range=Localization.Format("{0:0.##} to {1:0.##} {2}",min,max,Localization.Text(unit));
        AutomationProperties.SetHelpText(slider,range);
        view.Children.Add(slider);
        var number=UI.Input(label+Localization.Text(" value"),NumberText(value));
        number.Background=Brushes.Transparent;number.BorderThickness=new(0);number.Padding=new(0);number.Margin=new(0);number.MinWidth=30;number.MinHeight=0;
        number.FontWeight=FontWeights.SemiBold;number.HorizontalContentAlignment=HorizontalAlignment.Right;number.VerticalAlignment=VerticalAlignment.Center;number.ToolTip=range;
        var suffix=UI.Caption(unit,11,SettingsTheme.Quiet);suffix.Margin=new(4,0,0,0);suffix.VerticalAlignment=VerticalAlignment.Center;suffix.IsHitTestVisible=false;
        var field=new Border{MinWidth=84,Height=34*Math.Max(1,Accessibility.TextScale),Margin=new(8,0,0,0),Padding=new(8,0,10,0),CornerRadius=new(10),BorderThickness=new(1),
            Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.Line,VerticalAlignment=VerticalAlignment.Center,
            Child=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Children={number,suffix}}};
        MayFinderAppearance.Preserve(field);
        Grid.SetColumn(field,1);view.Children.Add(field);
        slider.ValueChanged+=(_,_)=>
        {
            if(!number.IsKeyboardFocusWithin)number.Text=NumberText(slider.Value);
            change(slider.Value);ConfigurePreviewForSetting(label);Save();
        };
        void Commit()
        {
            if(double.TryParse(number.Text.Replace(',','.'),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double typed)&&double.IsFinite(typed))
                slider.Value=Math.Clamp(Math.Round(typed/step)*step,min,max);
            else Accessibility.Announce(status,Localization.Format("Enter a number from {0} to {1} {2}.",min.ToString("0.##"),max.ToString("0.##"),Localization.Text(unit)));
            number.Text=NumberText(slider.Value);
        }
        number.LostKeyboardFocus+=(_,_)=>Commit();
        number.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){Commit();e.Handled=true;}};
        return view;
    }

    // ---- Styles

    private static string StartLook(Settings s)=>s.StartBackgroundOpacity>0?"Photo":s.StartBackgroundSolid?"Dark":"Glass";
    private static string StartLookTitle(string look)=>look switch{"Dark"=>"Dark¦start","Photo"=>"Photo¦start",_=>"Glass¦start"};

    private void SetStartLook(Settings s,string look)
    {
        s.StartBackgroundSolid=look=="Dark";
        s.StartBackgroundOpacity=look=="Photo"?startPhotoOpacity:0;
    }

    private System.Windows.Controls.Primitives.UniformGrid StartLookChoices()
    {
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        UI.LocalizedName(grid,"Ready-made styles");
        foreach(var (look,help) in new[]{("Glass","The blurred desktop behind"),("Dark","Solid, without a picture"),("Photo","Your picture")})
        {
            var picture=new Border{Height=150,ClipToBounds=true,IsHitTestVisible=false,Focusable=false};
            picture.SizeChanged+=(_,_)=>picture.Clip=new RectangleGeometry(new Rect(0,0,picture.ActualWidth,picture.ActualHeight+12),12,12);
            var name=UI.Caption(StartLookTitle(look),13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.Margin=new(10,9,8,0);
            var note=UI.Caption(help,12,SettingsTheme.Quiet);note.TextWrapping=TextWrapping.Wrap;note.Margin=new(10,2,8,10);
            var tile=new CheckBox{Content=new StackPanel{Children={picture,name,note}},IsChecked=StartLook(Draft)==look,Template=HideTileTemplate,
                Margin=new(0,0,look=="Photo"?0:10,0),Cursor=System.Windows.Input.Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Stretch};
            AutomationProperties.SetAutomationId(tile,"StartStyle."+look);AutomationProperties.SetName(tile,Localization.Text(StartLookTitle(look)));
            MayFinderAppearance.Preserve(tile);
            tile.Click+=(_,_)=>
            {
                SetStartLook(Draft,look);
                // The opacity below follows the style; its own change saves and repaints the same draft.
                if(startOpacityTrack!=null)startOpacityTrack.Value=Draft.StartBackgroundOpacity;
                Save();MarkStartLook();
            };
            startLookTiles[look]=(tile,picture);
            grid.Children.Add(tile);
        }
        PaintStartLookTiles();
        return grid;
    }

    private void MarkStartLook()
    {
        string chosen=StartLook(Draft);
        foreach(var (look,(tile,_)) in startLookTiles)tile.IsChecked=look==chosen;
        if(current==StartMenuAppearanceCategory&&inspectedSetting==null)appearancePreviewValue.Text=Localization.Text(StartLookTitle(chosen));
    }

    // Each tile is the same menu with the style applied, cut to its upper half.
    private void PaintStartLookTiles()
    {
        foreach(var (look,(_,picture)) in startLookTiles)
        {
            var sample=new SettingsDraft(Draft).Working;
            SetStartLook(sample,look);
            var desk=new Canvas{Width=700,Height=520,Background=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill}};
            PanelSettingPreviewScene.DrawStartStage(desk,sample,PanelSettingPreviewScene.StartLookSection,_=>{},StartAppearancePicture(sample),70);
            picture.Child=new Viewbox{Child=desk,Stretch=Stretch.UniformToFill,VerticalAlignment=VerticalAlignment.Top};
        }
    }

    // ---- Preview

    private void ShowStartLook()
    {
        if(startAppearancePreview==null||startLookDesktop==null)
        {
            double height=CardDesktopHeight;
            startLookDesktop=CardDesktopScene(height);startLookDesktop.Height=height;startLookDesktop.Bare=true;
            startLookDesktop.Decorate=(layer,s)=>PanelSettingPreviewScene.DrawStartStage(layer,s,PanelSettingPreviewScene.StartLookSection,_=>{},StartAppearancePicture(s));
            startAppearancePreview=Framed(startLookDesktop);
            UI.LocalizedName(startAppearancePreview,"Start appearance preview");
            AutomationProperties.SetAutomationId(startAppearancePreview,"start-appearance-preview");
        }
        startLookDesktop.Paint(Draft);
        appearancePreviewName.Text=desktopOverviewTitle=Localization.Text("Style¦start");
        appearancePreviewBody.Child=desktopOverviewScene=startAppearancePreview;
        MarkStartLook();
    }

    private ImageSource? StartAppearancePicture(Settings s)=>s.StartBackgroundPath==pendingStartBackgroundSource?pendingStartBackgroundImage:
        s.StartBackgroundPath==startAppearanceImagePath?startAppearanceImage:null;

    private void PaintStartAppearancePreview()
    {
        if(current!=StartMenuAppearanceCategory||startAppearancePreview==null)return;
        startLookDesktop?.Paint(Draft);PaintStartLookTiles();
    }

    private void StartAppearanceStatus(string text)
    {
        if(startAppearanceStatus==null)return;
        startAppearanceStatus.Text=Localization.Text(text);
        startAppearanceStatus.Visibility=text.Length>0?Visibility.Visible:Visibility.Collapsed;
    }

    private async void PickStartAppearanceImage()
    {
        if(startAppearanceImageLoading)return;
        var picker=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Choose Start background"),Filter=Localization.Text("Image files")+"|*.png;*.jpg;*.jpeg",CheckFileExists=true};
        if(picker.ShowDialog(this)==true)await LoadStartAppearanceImage(picker.FileName,true);
    }
    internal Task StageStartAppearanceImage(string path)=>LoadStartAppearanceImage(path,true);

    private async Task LoadStartAppearanceImage(string path,bool selected)
    {
        int request=++startAppearanceImageGeneration;startAppearanceImageLoading=true;
        StartAppearanceStatus("Loading image…");
        try
        {
            var image=await Task.Run(()=>StartBackground.LoadFile(path));
            if(request!=startAppearanceImageGeneration||!IsLoaded)return;
            startAppearanceImage=image;startAppearanceImagePath=path;
            if(selected)
            {
                pendingStartBackgroundImage=image;pendingStartBackgroundSource=path;Draft.StartBackgroundPath=path;
                // A picture chosen while the style shows none is meant to be seen.
                if(Draft.StartBackgroundOpacity<=0)
                {
                    SetStartLook(Draft,"Photo");
                    if(startOpacityTrack!=null)startOpacityTrack.Value=Draft.StartBackgroundOpacity;
                }
                Save();MarkStartLook();
            }
            PaintStartAppearancePreview();
            StartAppearanceStatus("");
        }
        catch(Exception ex)
        {
            app.Store.Log(ex);
            if(request==startAppearanceImageGeneration)
                StartAppearanceStatus(selected?"Could not open the image. Choose PNG or JPEG up to 20 MB.":"The saved image is unavailable. The default background is shown.");
        }
        finally{if(request==startAppearanceImageGeneration)startAppearanceImageLoading=false;}
    }

    // The selected original is read into a frozen bitmap. Only Apply creates a
    // content-addressed MayBi copy, then commits that path with the normal draft.
    private bool PrepareStartAppearanceDraft()
    {
        if(startAppearanceImageLoading){SetSaveFeedback("Loading image…");return false;}
        if(pendingStartBackgroundImage!=null&&Draft.StartBackgroundPath==pendingStartBackgroundSource)
            Draft.StartBackgroundPath=StartBackground.SaveImage(pendingStartBackgroundImage,app.Store.DirectoryPath);
        return true;
    }
    private void ClearStartAppearanceDraft()
    {
        startAppearanceImageGeneration++;startAppearanceImageLoading=false;
        pendingStartBackgroundImage=null;pendingStartBackgroundSource="";startAppearanceImage=null;startAppearanceImagePath="";
    }
}
