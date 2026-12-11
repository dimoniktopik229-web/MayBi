using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace MayBi;

// Brightness block: a pill slider over the desktop, like the one in Windows quick settings.
internal sealed partial class CustomWidgetCard
{
    private const string BrightnessTemplate="""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Slider">
          <Grid Background="Transparent" Height="24">
            <Border Height="6" CornerRadius="3" Background="{TemplateBinding Background}" VerticalAlignment="Center"/>
            <Track x:Name="PART_Track">
              <Track.DecreaseRepeatButton>
                <RepeatButton Command="Slider.DecreaseLarge" Focusable="False">
                  <RepeatButton.Template>
                    <ControlTemplate TargetType="RepeatButton">
                      <Border Height="6" CornerRadius="3,0,0,3" Background="{Binding Foreground, RelativeSource={RelativeSource AncestorType=Slider}}"/>
                    </ControlTemplate>
                  </RepeatButton.Template>
                </RepeatButton>
              </Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton>
                <RepeatButton Command="Slider.IncreaseLarge" Focusable="False" Opacity="0"/>
              </Track.IncreaseRepeatButton>
              <Track.Thumb>
                <Thumb>
                  <Thumb.Template>
                    <ControlTemplate TargetType="Thumb">
                      <Ellipse Width="16" Height="16" Fill="{Binding Foreground, RelativeSource={RelativeSource AncestorType=Slider}}"/>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate>
        """;

    private void AddBrightness()
    {
        var sun=Icons.Create("sun",17,palette.Ink);sun.VerticalAlignment=VerticalAlignment.Center;sun.Margin=new(0,0,10,0);
        var percent=UI.Text("",12,palette.Muted);percent.Width=38;percent.TextAlignment=TextAlignment.Right;percent.VerticalAlignment=VerticalAlignment.Center;
        var slider=new Slider
        {
            Minimum=0,Maximum=100,SmallChange=1,LargeChange=10,IsMoveToPointEnabled=true,VerticalAlignment=VerticalAlignment.Center,
            Template=(ControlTemplate)XamlReader.Parse(BrightnessTemplate),
            Foreground=WidgetPresentation.Tint(definition.Tint,palette.Light),Background=palette.Line,IsEnabled=false
        };
        UI.LocalizedName(slider,"Screen brightness");
        var row=new DockPanel();
        DockPanel.SetDock(sun,Dock.Left);DockPanel.SetDock(percent,Dock.Right);
        row.Children.Add(sun);row.Children.Add(percent);row.Children.Add(slider);
        var note=UI.Caption("This display doesn't support brightness control.",11,palette.Muted);note.Visibility=Visibility.Collapsed;note.Margin=new(0,4,0,0);
        Details.Children.Add(new StackPanel{Margin=new(4,6,4,8),Children={row,note}});
        bool showing=false;
        slider.ValueChanged+=(_,e)=>
        {
            int next=(int)Math.Round(e.NewValue);
            percent.Text=next+"%";
            if(!showing)command?.Invoke("brightness:"+next.ToString(CultureInfo.InvariantCulture));
        };
        heroes.Add(text=>
        {
            string value=text("brightness");
            bool unsupported=value==DisplayBrightness.Unsupported;
            note.Visibility=unsupported?Visibility.Visible:Visibility.Collapsed;
            row.Opacity=unsupported?.4:1;
            // Never move the thumb out from under the pointer.
            if(!int.TryParse(value,out int level)){slider.IsEnabled=false;return;}
            slider.IsEnabled=true;
            if(slider.IsMouseCaptureWithin)return;
            showing=true;slider.Value=level;percent.Text=level+"%";showing=false;
        });
    }
}
