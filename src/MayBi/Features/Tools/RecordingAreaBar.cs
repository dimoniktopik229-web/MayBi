using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace MayBi;

// The bar under a chosen area (approved mockup mk42-gif): video or GIF, sound, microphone, size, record, close.
// It changes the same settings as the recording page.
internal sealed class RecordingAreaBar:Border
{
    internal const double BarHeight=50,Gap=17;
    private const double Round=34;
    private readonly Settings settings;
    private readonly Action save;
    private readonly Button video,gif,sound,microphone;
    private readonly TextBlock size=UI.Text("",12.5,UI.Brush("#CFC7BF"));

    internal RecordingAreaBar(Settings settings,Action save,Action record,Action close)
    {
        this.settings=settings;this.save=save;
        TextElement.SetFontFamily(this,MayDockMenuLook.CardFont);TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
        Height=BarHeight;Padding=new(8,0,8,0);CornerRadius=new(BarHeight/2);BorderThickness=new(1);
        HorizontalAlignment=HorizontalAlignment.Left;VerticalAlignment=VerticalAlignment.Top;Cursor=System.Windows.Input.Cursors.Arrow;
        Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#F2221E1C");BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#2EFFFFFF");
        if(!Accessibility.HighContrast)Effect=new DropShadowEffect{BlurRadius=26,ShadowDepth=9,Direction=270,Opacity=.45};
        var row=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        video=Choice("Video","Mp4");gif=Choice("GIF","Gif");
        row.Children.Add(new Border{Child=new StackPanel{Orientation=Orientation.Horizontal,Children={video,gif}},Background=UI.Brush("#14FFFFFF"),CornerRadius=new(17),Padding=new(3)});
        sound=Circle("RecordingAreaSound",()=>{settings.CaptureRecordingSystemAudio=!settings.CaptureRecordingSystemAudio;Changed();});
        microphone=Circle("RecordingAreaMicrophone",()=>{settings.CaptureRecordingMicrophone=!settings.CaptureRecordingMicrophone;Changed();});
        row.Children.Add(sound);row.Children.Add(microphone);
        size.TextWrapping=TextWrapping.NoWrap;size.VerticalAlignment=VerticalAlignment.Center;size.Margin=new(12,0,3,0);row.Children.Add(size);
        var start=UI.CaptionButton("Record",record);AutomationProperties.SetAutomationId(start,"RecordingAreaStart");
        Flat(start,new(18,0,18,0));start.Margin=new(9,0,0,0);start.FontWeight=FontWeights.Bold;
        var words=UI.Text(Localization.Text("Record"),12.5,Brushes.White);words.FontWeight=FontWeights.Bold;words.VerticalAlignment=VerticalAlignment.Center;words.Margin=new(7,0,0,0);
        start.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={new Ellipse{Width=9,Height=9,Fill=Brushes.White,VerticalAlignment=VerticalAlignment.Center},words}};
        if(!Accessibility.HighContrast)start.Background=UI.Brush("#D9443C");
        row.Children.Add(start);
        var end=Circle("RecordingAreaClose",close);end.Content=Icons.Create("x",12,Brushes.White);Say(end,"Cancel");row.Children.Add(end);
        Child=row;Paint();
    }
    internal void Show(int width,int height)=>size.Text=$"{width} × {height}";

    // Below the area; above it when the screen ends there; inside it when it takes the whole height.
    internal static Point Place(Rect area,Size bar,Size screen)
    {
        double left=Math.Clamp(area.Left+(area.Width-bar.Width)/2,8,Math.Max(8,screen.Width-bar.Width-8));
        double top=area.Bottom+Gap+bar.Height+8<=screen.Height?area.Bottom+Gap:area.Top-Gap-bar.Height>=8?area.Top-Gap-bar.Height:Math.Max(8,Math.Min(area.Bottom,screen.Height)-bar.Height-Gap);
        return new(left,top);
    }

    private Button Choice(string caption,string format)
    {
        var button=UI.CaptionButton(caption,()=>{if(settings.CaptureFormat==format)return;settings.CaptureFormat=format;Changed();});
        AutomationProperties.SetAutomationId(button,"RecordingArea"+format);
        button.FontWeight=FontWeights.Bold;Flat(button,new(12,0,12,0));button.Height=28;button.Tag=new CornerRadius(14);return button;
    }
    private static Button Circle(string id,Action action)
    {
        var button=UI.Button("",action);AutomationProperties.SetAutomationId(button,id);Flat(button,new(0));button.Width=Round;button.Margin=new(9,0,0,0);
        if(!Accessibility.HighContrast)button.Background=UI.Brush("#1CFFFFFF");ToolTipService.SetShowOnDisabled(button,true);return button;
    }
    private static void Flat(Button button,Thickness padding)
    {
        button.MinWidth=button.MinHeight=0;button.Height=Round;button.Tag=new CornerRadius(Round/2);button.Padding=padding;button.Margin=new(0);button.BorderThickness=new(0);button.FontSize=12.5;button.VerticalAlignment=VerticalAlignment.Center;
    }
    private void Changed(){Paint();save();}
    private void Paint()
    {
        bool picture=MayBiTools.Gif(settings);
        foreach(var (button,on) in new[]{(video,!picture),(gif,picture)})
        {
            if(on){button.SetResourceReference(BackgroundProperty,"Accent");button.SetResourceReference(Control.ForegroundProperty,"AccentText");}
            else{button.Background=Brushes.Transparent;button.Foreground=Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White;}
            AutomationProperties.SetItemStatus(button,on?"selected":"");
        }
        Track(sound,false,settings.CaptureRecordingSystemAudio,picture);Track(microphone,true,settings.CaptureRecordingMicrophone,picture);
    }
    private static void Track(Button button,bool mic,bool on,bool picture)
    {
        button.Content=RecordingBar.Glyph(mic,on&&!picture,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White);button.IsEnabled=!picture;button.Opacity=1;
        Say(button,picture?"A GIF has no sound":(mic,on) switch{(false,true)=>"Do not record computer sound",(false,false)=>"Record computer sound",(true,true)=>"Do not record the microphone",_=>"Record the microphone"});
    }
    private static void Say(Button button,string text){string words=Localization.Text(text);button.ToolTip=words;AutomationProperties.SetName(button,words);}
}
