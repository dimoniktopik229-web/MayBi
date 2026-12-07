using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using Microsoft.Win32;

namespace MayBi;

internal sealed class StartBackgroundWindow:StableWindow
{
    private readonly App app;
    private readonly SettingsDraft draft;
    private readonly Border preview=new(){Height=280,CornerRadius=new(14),ClipToBounds=true,Margin=new(0,8,0,9)};
    private readonly TextBlock status=UI.Caption("Changes stay in this draft until Apply.",11,MayFinderAppearance.Muted);
    private readonly TextBlock imageName=UI.Caption("Default background",12,MayFinderAppearance.Ink);
    private readonly Button apply;
    private readonly Slider saturation,dim,opacity,blur,glassBlur;
    private readonly ComboBox fit;
    private BitmapSource image=StartBackground.Standard;
    private BitmapSource? pendingImage;
    private int generation;
    private bool closed,loading,saving;
    internal Task StageImage(string path)=>Load(path,true);

    internal StartBackgroundWindow(Window owner,App app)
    {
        this.app=app;draft=new(app.Settings);
        Owner=owner;Title=Localization.Text("Customize Start background");
        Width=Math.Min(700,SystemParameters.WorkArea.Width-32);Height=Math.Min(770,SystemParameters.WorkArea.Height-32);
        MinWidth=Math.Min(380,Width);MinHeight=Math.Min(390,Height);WindowStartupLocation=WindowStartupLocation.CenterOwner;
        ShowInTaskbar=false;
        Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(MayFinderAppearance.Light?"#F1EFEC":"#1A1C20");
        Foreground=MayFinderAppearance.Ink;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.CanResizeWithGrip;UseLayoutRounding=true;SnapsToDevicePixels=true;
        Resources=SettingsTheme.ChromeResources();
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=46,ResizeBorderThickness=new(6),
            CornerRadius=new(14),GlassFrameThickness=new(0),UseAeroCaptionButtons=false});
        AutomationProperties.SetAutomationId(this,"StartBackgroundEditor");
        var frame=new Grid();frame.RowDefinitions.Add(new(){Height=GridLength.Auto});frame.RowDefinitions.Add(new());frame.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var header=new DockPanel{Margin=new(22,15,16,13)};
        var close=Command("Close","close",Close);close.Width=34;close.Height=34;close.Padding=new(8);close.Margin=new(12,0,0,0);
        close.Content=StartLineIcons.Create("close",17);close.ToolTip=Localization.Text("Close");close.Background=Brushes.Transparent;
        WindowChrome.SetIsHitTestVisibleInChrome(close,true);DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);
        var heading=UI.Caption("Customize Start background",20,MayFinderAppearance.Ink);heading.FontFamily=SettingsTheme.Display;heading.FontWeight=FontWeights.SemiBold;
        AutomationProperties.SetHeadingLevel(heading,AutomationHeadingLevel.Level1);
        heading.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(heading);
        frame.Children.Add(header);
        var panel=new StackPanel{Margin=new(22,3,22,18)};
        panel.Children.Add(UI.Caption("Live preview",12,MayFinderAppearance.Muted));panel.Children.Add(preview);
        AutomationProperties.SetAutomationId(preview,"StartBackgroundPreview");
        preview.Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(MayFinderAppearance.Light?"#E9E6E2":"#14161A");
        preview.BorderBrush=MayFinderAppearance.Line;preview.BorderThickness=new(1);
        preview.SizeChanged+=(_,_)=>preview.Clip=new RectangleGeometry(new Rect(0,0,preview.ActualWidth,preview.ActualHeight),14,14);
        SizeChanged+=(_,args)=>{if(args.HeightChanged)preview.Height=Math.Clamp(args.NewSize.Height*.36,150,280);};
        panel.Children.Add(UI.Caption("Image blur affects the selected picture. Start glass blur softens the desktop behind the menu.",11,MayFinderAppearance.Muted));
        panel.Children.Add(UI.Caption("Glass preview uses a synthetic backdrop; native blur depends on Windows transparency.",11,MayFinderAppearance.Muted));
        var imageRow=new DockPanel{Margin=new(0,17,0,17)};
        var choose=Command("Choose image…","photos",PickImage);choose.Margin=new(12,0,0,0);DockPanel.SetDock(choose,Dock.Right);imageRow.Children.Add(choose);
        imageName.TextWrapping=TextWrapping.NoWrap;imageName.TextTrimming=TextTrimming.CharacterEllipsis;
        AutomationProperties.SetAutomationId(imageName,"StartBackgroundImageName");
        imageRow.Children.Add(new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={imageName,UI.Caption("PNG / JPEG · up to 20 MB",10,MayFinderAppearance.Muted)}});panel.Children.Add(imageRow);
        var controls=new UniformGrid{Columns=2};
        saturation=AddSlider("Saturation (%)",0,200,draft.Working.StartBackgroundSaturation,"%",value=>draft.Working.StartBackgroundSaturation=value);
        dim=AddSlider("Dim background (%)",0,85,draft.Working.StartBackgroundDim,"%",value=>draft.Working.StartBackgroundDim=value);
        opacity=AddSlider("Start background opacity",0,100,draft.Working.StartBackgroundOpacity,"%",value=>draft.Working.StartBackgroundOpacity=value);
        blur=AddSlider("Image blur",0,30,draft.Working.StartBackgroundBlur," "+Localization.Text("px"),value=>draft.Working.StartBackgroundBlur=value,"Start background blur");
        glassBlur=AddSlider("Start glass blur",0,100,draft.Working.StartBackdropBlur*100,"%",value=>draft.Working.StartBackdropBlur=value/100);
        controls.SizeChanged+=(_,_)=>{int columns=controls.ActualWidth<490?1:2;if(controls.Columns!=columns)controls.Columns=columns;};
        panel.Children.Add(controls);
        var fitRow=new Grid{Margin=new(0,6,0,0)};fitRow.ColumnDefinitions.Add(new());fitRow.ColumnDefinitions.Add(new(){Width=new(170)});
        fitRow.Children.Add(UI.Caption("Image fit",12,MayFinderAppearance.Ink));
        fit=new ComboBox{MinHeight=32,Margin=new(0),Padding=new(9,6,9,6)};UI.LocalizedName(fit,"Image fit");Grid.SetColumn(fit,1);
        fit.Items.Add(new ComboBoxItem{Content=Localization.Text("Fill"),Tag="Cover"});fit.Items.Add(new ComboBoxItem{Content=Localization.Text("Fit"),Tag="Contain"});
        fit.SelectedIndex=draft.Working.StartBackgroundFit=="Contain"?1:0;fitRow.Children.Add(fit);panel.Children.Add(fitRow);
        var scroller=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new(0)};
        AutomationProperties.SetAutomationId(scroller,"StartBackgroundEditorViewport");
        Grid.SetRow(scroller,1);frame.Children.Add(scroller);
        var footer=new StackPanel{Margin=new(22,11,22,13)};status.Margin=new(0,0,0,10);Accessibility.Live(status);UI.LocalizedName(status,"Start background status");footer.Children.Add(status);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};footer.Children.Add(actions);
        var reset=Command("Restore default background","recent",Reset);reset.Background=Brushes.Transparent;actions.Children.Add(reset);
        var commitActions=new StackPanel{Orientation=Orientation.Horizontal};actions.Children.Add(commitActions);
        var cancel=Command("Cancel","close",Close);cancel.IsCancel=true;commitActions.Children.Add(cancel);
        apply=UI.CaptionButton("Apply",Apply,true);apply.IsDefault=true;apply.Background=SettingsTheme.NeutralAccent;
        apply.Foreground=SettingsTheme.NeutralAccentInk;apply.Margin=new(0,0,0,0);commitActions.Children.Add(apply);
        var footerLine=new Border{BorderBrush=MayFinderAppearance.Line,BorderThickness=new(0,1,0,0),Child=footer};Grid.SetRow(footerLine,2);frame.Children.Add(footerLine);
        Content=frame;
        fit.SelectionChanged+=(_,_)=>{draft.Working.StartBackgroundFit=fit.SelectedIndex==1?"Contain":"Cover";Paint();};
        PreviewKeyDown+=(_,e)=>
        {
            if(e.Key!=Key.Escape||saving)return;
            if(fit.IsDropDownOpen)fit.IsDropDownOpen=false;else Close();
            e.Handled=true;
        };
        Closing+=(_,e)=>{if(saving){e.Cancel=true;return;}closed=true;generation++;};
        Paint();Loaded+=async(_,_)=>
        {
            choose.Focus();
            if(draft.Working.StartBackgroundPath.Length==0)return;
            try{await Load(draft.Working.StartBackgroundPath,false);}
            catch(Exception ex){app.Store.Log(ex);SetStatus("The saved image is unavailable. The default background is shown.");}
        };
        Slider AddSlider(string caption,double minimum,double maximum,double initial,string unit,Action<double> changed,string? identity=null)
        {
            var group=new StackPanel{Margin=new(0,0,16,12)};
            var labels=new DockPanel();
            var value=UI.Text(initial.ToString("0.#",Localization.DisplayCulture)+unit,12,MayFinderAppearance.Ink);value.FontWeight=FontWeights.SemiBold;value.Margin=new(12,0,0,0);DockPanel.SetDock(value,Dock.Right);labels.Children.Add(value);
            labels.Children.Add(UI.Caption(caption,12,MayFinderAppearance.Ink));group.Children.Add(labels);
            var slider=new Slider{Minimum=minimum,Maximum=maximum,Value=initial,Height=24,Margin=new(0,5,0,0),SmallChange=1,LargeChange=5};UI.LocalizedName(slider,identity??caption);AutomationProperties.SetName(slider,Localization.Text(caption));
            slider.ValueChanged+=(_,_)=>{changed(slider.Value);value.Text=slider.Value.ToString("0.#",Localization.DisplayCulture)+unit;Paint();};
            group.Children.Add(slider);controls.Children.Add(group);return slider;
        }
    }
    private static Button Command(string caption,string icon,Action action)
    {
        var button=UI.CaptionButton(caption,action);button.Margin=new(0,0,8,0);button.Padding=new(11,8,11,8);button.MinHeight=34;
        var row=new StackPanel{Orientation=Orientation.Horizontal};var glyph=StartLineIcons.Create(icon,16);glyph.Margin=new(0,0,7,0);row.Children.Add(glyph);
        if(glyph is Border border)border.SetBinding(Border.BackgroundProperty,new Binding(nameof(Button.Foreground)){Source=button});
        var label=UI.Caption(caption,12);label.SetBinding(TextBlock.ForegroundProperty,new Binding(nameof(Button.Foreground)){Source=button});
        row.Children.Add(label);button.Content=row;return button;
    }
    private void Paint()
    {
        if(closed)return;
        preview.Child=new Viewbox
        {
            Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
            Child=StartBackgroundPreview.Create(draft.Working,image),
            IsHitTestVisible=false,Focusable=false
        };
    }
    private void SetStatus(string text)=>status.Text=Localization.Text(text);
    private async void PickImage()
    {
        if(loading||saving)return;
        var picker=new OpenFileDialog{Title=Localization.Text("Choose Start background"),Filter=Localization.Text("Image files")+"|*.png;*.jpg;*.jpeg",CheckFileExists=true};
        if(picker.ShowDialog(this)!=true)return;
        try{await Load(picker.FileName,true);}
        catch(Exception ex){app.Store.Log(ex);if(!closed)SetStatus("Could not open the image. Choose PNG or JPEG up to 20 MB.");}
    }
    private async Task Load(string path,bool selected)
    {
        int request=++generation;loading=true;apply.IsEnabled=false;SetStatus("Loading image…");
        try
        {
            var loaded=await Task.Run(()=>StartBackground.LoadFile(path));
            if(closed||request!=generation)return;
            image=loaded;if(selected)pendingImage=loaded;imageName.Text=Path.GetFileName(path);imageName.ToolTip=path;Paint();SetStatus("Background changed in this draft.");
        }
        finally{if(!closed&&request==generation){loading=false;apply.IsEnabled=true;}}
    }
    private void Reset()
    {
        if(saving)return;generation++;loading=false;apply.IsEnabled=true;pendingImage=null;image=StartBackground.Standard;
        draft.Working.StartBackgroundPath="";saturation.Value=100;dim.Value=48;opacity.Value=100;blur.Value=0;glassBlur.Value=35;fit.SelectedIndex=0;
        imageName.Text=Localization.Text("Default background");imageName.ToolTip=null;Paint();SetStatus("Default background selected in this draft.");
    }
    private async void Apply()
    {
        if(closed||loading||saving)return;saving=true;apply.IsEnabled=false;
        try
        {
            if(pendingImage!=null)draft.Working.StartBackgroundPath=await Task.Run(()=>StartBackground.SaveImage(pendingImage,app.Store.DirectoryPath));
            if(!app.ApplySettingsDraft(draft)){SetStatus("Could not apply changes. Your draft is still available.");return;}
            saving=false;Close();
        }
        catch(Exception ex){app.Store.Log(ex);SetStatus("Could not apply changes. Your draft is still available.");}
        finally{saving=false;if(!closed)apply.IsEnabled=true;}
    }
}
