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
    private const string StartMenuAppearanceCategory="StartMenuAppearance";
    private BitmapSource? pendingStartBackgroundImage,startAppearanceImage;
    private string pendingStartBackgroundSource="",startAppearanceImagePath="";
    private int startAppearanceImageGeneration;
    private bool startAppearanceImageLoading;
    private Border? startAppearancePreview;
    private TextBlock? startAppearanceStatus;

    private void StartMenuAppearanceSettings()
    {
        var s=Draft;
        var body=new StackPanel();AutomationProperties.SetAutomationId(body,"start-appearance-page");
        body.Children.Add(UI.Caption("Changes stay in this draft until Apply.",12,UI.Muted));
        var layout=new Grid{Margin=new(0,12,0,0)};
        layout.ColumnDefinitions.Add(new());layout.ColumnDefinitions.Add(new());
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var controls=new StackPanel();
        startAppearancePreview=new Border{Padding=new(12),CornerRadius=new(12),Background=SettingsTheme.CardRaised,
            BorderBrush=SettingsTheme.Line,BorderThickness=new(1),VerticalAlignment=VerticalAlignment.Top};
        UI.LocalizedName(startAppearancePreview,"Start appearance preview");
        AutomationProperties.SetAutomationId(startAppearancePreview,"start-appearance-preview");
        layout.Children.Add(startAppearancePreview);layout.Children.Add(controls);body.Children.Add(layout);
        void Arrange()
        {
            bool wide=layout.ActualWidth>=770*Accessibility.TextScale;
            layout.ColumnDefinitions[0].Width=new GridLength(wide?1.12:1,GridUnitType.Star);
            layout.ColumnDefinitions[1].Width=wide?new GridLength(1,GridUnitType.Star):new GridLength(0);
            Grid.SetColumn(controls,wide?1:0);
            Grid.SetRow(controls,wide?0:1);
            controls.Margin=wide?new Thickness(16,0,0,0):new Thickness(0,12,0,0);
        }
        layout.SizeChanged+=(_,args)=>{if(args.WidthChanged)Arrange();};
        Arrange();
        var choose=UI.CaptionButton("Choose image…",PickStartAppearanceImage);
        AutomationProperties.SetAutomationId(choose,"StartBackgroundChooseImage");choose.HorizontalAlignment=HorizontalAlignment.Left;controls.Children.Add(choose);
        startAppearanceStatus=UI.Text("",11,UI.Muted);startAppearanceStatus.TextWrapping=TextWrapping.Wrap;controls.Children.Add(startAppearanceStatus);
        AutomationProperties.SetAutomationId(startAppearanceStatus,"StartBackgroundStatus");
        void Slider(string caption,string key,double value,double min,double max,Action<double> change,string unit)
        {
            AddSlider(controls,caption,value,min,max,next=>{change(next);PaintStartAppearancePreview();},unit,1);
            AutomationProperties.SetAutomationId(SettingTree(controls).OfType<System.Windows.Controls.Slider>().Last(),key);
        }
        Slider("Saturation (%)",nameof(Settings.StartBackgroundSaturation),s.StartBackgroundSaturation,0,200,value=>s.StartBackgroundSaturation=value,"%");
        Slider("Dim background (%)",nameof(Settings.StartBackgroundDim),s.StartBackgroundDim,0,85,value=>s.StartBackgroundDim=value,"%");
        Slider("Background opacity (%)",nameof(Settings.StartBackgroundOpacity),s.StartBackgroundOpacity,0,100,value=>s.StartBackgroundOpacity=value,"%");
        Slider("Image blur",nameof(Settings.StartBackgroundBlur),s.StartBackgroundBlur,0,30,value=>s.StartBackgroundBlur=value,Localization.Text("px"));
        Slider("Start glass blur",nameof(Settings.StartBackdropBlur),s.StartBackdropBlur*100,0,100,value=>s.StartBackdropBlur=value/100,"%");
        controls.Children.Add(UI.Caption("Image blur affects the selected picture. Start glass blur softens the desktop behind the menu.",11,UI.Muted));
        controls.Children.Add(UI.Caption("Glass preview uses a synthetic backdrop; native blur depends on Windows transparency.",11,UI.Muted));
        controls.Children.Add(UI.Caption("Image fit",12,UI.Muted));
        var fit=new ComboBox{SelectedValuePath="Tag",SelectedValue=s.StartBackgroundFit,MinHeight=32};
        fit.Items.Add(new ComboBoxItem{Content=Localization.Text("Fill"),Tag="Cover"});fit.Items.Add(new ComboBoxItem{Content=Localization.Text("Fit"),Tag="Contain"});fit.SelectedValue=s.StartBackgroundFit;
        UI.LocalizedName(fit,"Image fit");AutomationProperties.SetAutomationId(fit,nameof(Settings.StartBackgroundFit));
        fit.SelectionChanged+=(_,_)=>{if(fit.SelectedValue is string value){s.StartBackgroundFit=value;PaintStartAppearancePreview();Save();}};controls.Children.Add(fit);
        var reset=UI.CaptionButton("Restore default background",()=>
        {
            ClearStartAppearanceDraft();var defaults=new Settings();
            s.StartBackgroundPath="";s.StartBackgroundSaturation=defaults.StartBackgroundSaturation;s.StartBackgroundDim=defaults.StartBackgroundDim;
            s.StartBackgroundOpacity=defaults.StartBackgroundOpacity;s.StartBackgroundBlur=defaults.StartBackgroundBlur;s.StartBackdropBlur=defaults.StartBackdropBlur;s.StartBackgroundFit=defaults.StartBackgroundFit;
            Save();Navigate(StartMenuAppearanceCategory);
        });
        AutomationProperties.SetAutomationId(reset,"StartBackgroundReset");reset.Margin=new(0,12,0,0);
        reset.HorizontalAlignment=HorizontalAlignment.Left;controls.Children.Add(reset);
        page.Children.Add(Section("Start background",body));
        PaintStartAppearancePreview();
        if(s.StartBackgroundPath.Length>0&&s.StartBackgroundPath!=startAppearanceImagePath)
            _=LoadStartAppearanceImage(s.StartBackgroundPath,false);
    }

    private void PaintStartAppearancePreview()
    {
        if(current!=StartMenuAppearanceCategory||startAppearancePreview==null)return;
        ImageSource? image=Draft.StartBackgroundPath==pendingStartBackgroundSource?pendingStartBackgroundImage:
            Draft.StartBackgroundPath==startAppearanceImagePath?startAppearanceImage:null;
        startAppearancePreview.Child=new Viewbox{Stretch=Stretch.Uniform,MaxHeight=360,Child=StartBackgroundPreview.Create(Draft,image),IsHitTestVisible=false,Focusable=false};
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
        if(startAppearanceStatus!=null)startAppearanceStatus.Text=Localization.Text("Loading image…");
        try
        {
            var image=await Task.Run(()=>StartBackground.LoadFile(path));
            if(request!=startAppearanceImageGeneration||!IsLoaded)return;
            startAppearanceImage=image;startAppearanceImagePath=path;
            if(selected){pendingStartBackgroundImage=image;pendingStartBackgroundSource=path;Draft.StartBackgroundPath=path;Save();}
            PaintStartAppearancePreview();
            if(startAppearanceStatus!=null)startAppearanceStatus.Text=Localization.Text(selected?"Background changed in this draft.":"Changes stay in this draft until Apply.");
        }
        catch(Exception ex)
        {
            app.Store.Log(ex);
            if(request==startAppearanceImageGeneration&&startAppearanceStatus!=null)
                startAppearanceStatus.Text=Localization.Text(selected?"Could not open the image. Choose PNG or JPEG up to 20 MB.":"The saved image is unavailable. The default background is shown.");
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
