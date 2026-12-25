using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// What a running recording tells the island. Sound and Microphone are null when the video has no such track; a silent one (a GIF) shows no buttons for them.
internal sealed record RecordingState(string Time,bool Paused,string Quality,bool? Sound,bool? Microphone,bool Silent=false);

// The recording on the closed island: time and quality on the left, sound, microphone, pause and stop on the right.
// Without actions it is a still picture for a settings page.
internal sealed class RecordingBar:Grid
{
    internal const double ButtonSize=24;
    private readonly Ellipse dot=new(){Width=10,Height=10,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
    private readonly TextBlock time=UI.Text("",12.5),quality=UI.Text("",12.5);
    private readonly Button sound,microphone,pause,stop;
    private RecordingState? shown;
    private Brush ink=Brushes.White;
    private Brush? shownInk;
    internal RecordingBar(Action<bool>? toggleSound=null,Action? togglePause=null,Action? stopAndSave=null)
    {
        for(int column=0;column<8;column++)ColumnDefinitions.Add(new(){Width=column==3?new GridLength(1,GridUnitType.Star):GridLength.Auto});
        TextElement.SetFontFamily(this,IslandMockupStyle.Font);
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
        time.FontWeight=FontWeights.Bold;time.Margin=new(9,0,0,0);quality.Margin=new(10,0,10,0);
        foreach(var text in new[]{time,quality}){text.VerticalAlignment=VerticalAlignment.Center;text.TextWrapping=TextWrapping.NoWrap;text.IsHitTestVisible=false;Typography.SetNumeralAlignment(text,FontNumeralAlignment.Tabular);}
        sound=Small("RecordingSound",()=>toggleSound?.Invoke(false));microphone=Small("RecordingMicrophone",()=>toggleSound?.Invoke(true));pause=Small("RecordingPause",()=>togglePause?.Invoke());
        stop=UI.CaptionButton("Stop",()=>stopAndSave?.Invoke());AutomationProperties.SetAutomationId(stop,"RecordingStop");
        stop.ToolTip=Localization.Text("Stop and save");AutomationProperties.SetName(stop,Localization.Text("Stop and save"));
        stop.Height=ButtonSize;stop.MinHeight=0;stop.MinWidth=0;stop.Padding=new(12,0,12,0);stop.Margin=new(8,0,0,0);stop.Tag=new CornerRadius(ButtonSize/2);
        stop.FontSize=12;stop.FontWeight=FontWeights.Bold;stop.BorderThickness=new(0);stop.VerticalAlignment=VerticalAlignment.Center;
        if(!Accessibility.HighContrast){stop.Background=UI.Brush("#D9443C");stop.Foreground=Brushes.White;}
        FrameworkElement[] parts=[dot,time,quality,sound,microphone,pause,stop];
        for(int index=0;index<parts.Length;index++){SetColumn(parts[index],index<3?index:index+1);Children.Add(parts[index]);}
        if(stopAndSave==null)IsHitTestVisible=false;
    }
    internal static RecordingBar Preview(RecordingState state,Brush? ink=null){var bar=new RecordingBar();bar.Show(state,ink??Brushes.White);return bar;}
    private static Button Small(string id,Action action)
    {
        var button=UI.Button("",action);AutomationProperties.SetAutomationId(button,id);
        button.Width=button.Height=ButtonSize;button.MinWidth=button.MinHeight=0;button.Padding=new(0);button.Margin=new(2,0,0,0);button.Tag=new CornerRadius(ButtonSize/2);
        button.Background=button.BorderBrush=Brushes.Transparent;button.BorderThickness=new(0);button.VerticalAlignment=VerticalAlignment.Center;
        ToolTipService.SetShowOnDisabled(button,true);return button;
    }
    // Room for everything; the island grows to it while the recording is shown.
    internal double Need()
    {
        // The row itself has a fixed width, so its parts are asked one by one.
        double width=0;foreach(UIElement part in Children){part.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));width+=part.DesiredSize.Width;}
        InvalidateMeasure();return Math.Ceiling(width)+2;
    }
    internal void Show(RecordingState state,Brush color)
    {
        ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:color;
        bool repaint=!ReferenceEquals(shownInk,ink);var before=repaint?null:shown;shownInk=ink;shown=state;
        if(time.Text!=state.Time)time.Text=state.Time;if(quality.Text!=state.Quality)quality.Text=state.Quality;
        if(repaint){time.Foreground=quality.Foreground=ink;quality.Opacity=Accessibility.HighContrast?1:.62;}
        if(before==null||before.Paused!=state.Paused)
        {
            dot.Fill=UI.Brush(state.Paused?"#E8C468":"#FF4D4D");
            dot.Effect=state.Paused||Accessibility.HighContrast?null:new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(255,77,77),BlurRadius=9,ShadowDepth=0};
            pause.Content=Icons.Create(state.Paused?"play":"pause",11,ink);Say(pause,state.Paused?"Resume":"Pause");
        }
        sound.Visibility=microphone.Visibility=state.Silent?Visibility.Collapsed:Visibility.Visible;
        if(before==null||before.Sound!=state.Sound)Track(sound,state.Sound,false);
        if(before==null||before.Microphone!=state.Microphone)Track(microphone,state.Microphone,true);
    }
    private void Track(Button button,bool? on,bool mic)
    {
        button.Content=Glyph(mic,on==true,ink);button.IsEnabled=on.HasValue;button.Opacity=on switch{true=>1,false=>.6,_=>.35};
        Say(button,(mic,on) switch
        {
            (false,true)=>"Do not record computer sound",(false,false)=>"Record computer sound",(false,_)=>"This recording has no computer sound",
            (true,true)=>"Do not record the microphone",(true,false)=>"Record the microphone",_=>"This recording has no microphone"
        });
    }
    private static void Say(Button button,string text){string words=Localization.Text(text);button.ToolTip=words;AutomationProperties.SetName(button,words);}
    // A solid speaker and microphone, as on the mockup; a switched off one is crossed out.
    internal static FrameworkElement Glyph(bool mic,bool on,Brush ink)
    {
        var canvas=new Canvas{Width=24,Height=24};
        void Draw(string data,bool solid)=>canvas.Children.Add(new Path{Data=Geometry.Parse(data),Fill=solid?ink:null,Stroke=ink,StrokeThickness=1.8,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round});
        if(mic)
        {
            Draw("M9,6 A3,3 0 0 1 15,6 V11 A3,3 0 0 1 9,11 Z",true);Draw("M5.5,11 A6.5,6.5 0 0 0 18.5,11 M12,17.5 V21",false);
            if(!on)Draw("M4,3 L20,21",false);
        }
        else
        {
            Draw("M3,9.5 H6.5 L12,5 V19 L6.5,14.5 H3 Z",true);Draw(on?"M15.5,9 Q17.8,12 15.5,15 M18.5,6.5 Q22.6,12 18.5,17.5":"M16.5,9.5 L21.5,14.5 M21.5,9.5 L16.5,14.5",false);
        }
        return new Viewbox{Width=16,Height=16,Child=canvas,IsHitTestVisible=false};
    }
}
