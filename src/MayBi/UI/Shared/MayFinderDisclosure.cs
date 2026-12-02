using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace MayBi;

// Keep the native Expander automation peer and keyboard behaviour while matching
// MayFinder's existing tile material. Only the header occupies space when closed.
internal static class MayFinderDisclosure
{
    private static readonly ControlTemplate Template=(ControlTemplate)XamlReader.Parse("""
    <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Expander">
      <Grid>
       <Border x:Name="Card" Background="{TemplateBinding Background}" CornerRadius="15">
        <StackPanel>
          <ToggleButton x:Name="PART_Header" Content="{TemplateBinding Header}" AutomationProperties.Name="{Binding Path=(AutomationProperties.Name), RelativeSource={RelativeSource TemplatedParent}}"
                        IsChecked="{Binding IsExpanded, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}"
                        HorizontalContentAlignment="Stretch" Foreground="{TemplateBinding Foreground}" MinHeight="36" FocusVisualStyle="{x:Null}">
            <ToggleButton.Template>
              <ControlTemplate TargetType="ToggleButton">
                <Grid Background="Transparent">
                  <Grid Margin="10,8">
                    <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width="14"/></Grid.ColumnDefinitions>
                    <ContentPresenter Content="{TemplateBinding Content}" TextElement.Foreground="{TemplateBinding Foreground}" TextElement.FontSize="12" VerticalAlignment="Center" Margin="0,0,8,0" RecognizesAccessKey="False"/>
                    <Path x:Name="Arrow" Grid.Column="1" Data="M 4,1 L 9,6 4,11" Width="14" Height="12" Stroke="{TemplateBinding Foreground}" StrokeThickness="1.6" StrokeStartLineCap="Round" StrokeEndLineCap="Round" StrokeLineJoin="Round" VerticalAlignment="Center" RenderTransformOrigin="0.5,0.5">
                      <Path.RenderTransform><RotateTransform Angle="0"/></Path.RenderTransform>
                    </Path>
                  </Grid>
                </Grid>
                <ControlTemplate.Triggers>
                  <Trigger Property="IsChecked" Value="True"><Setter TargetName="Arrow" Property="RenderTransform"><Setter.Value><RotateTransform Angle="90"/></Setter.Value></Setter></Trigger>
                  <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </ToggleButton.Template>
          </ToggleButton>
          <ContentPresenter x:Name="Details" ContentSource="Content" Margin="10,0,10,8" Visibility="Collapsed"/>
        </StackPanel>
       </Border>
       <Border x:Name="Hover" Background="{DynamicResource MayFinderDisclosureInk}" CornerRadius="15" Opacity="0" IsHitTestVisible="False"/>
       <Border x:Name="Outline" BorderBrush="{DynamicResource MayFinderDisclosureLine}" BorderThickness="1" CornerRadius="15" Visibility="Collapsed" IsHitTestVisible="False"/>
      </Grid>
      <ControlTemplate.Triggers>
        <Trigger Property="IsExpanded" Value="True"><Setter TargetName="Details" Property="Visibility" Value="Visible"/><Setter TargetName="Outline" Property="Visibility" Value="Visible"/></Trigger>
        <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Hover" Property="Opacity" Value="0.07"/></Trigger>
        <Trigger Property="IsKeyboardFocusWithin" Value="True"><Setter TargetName="Outline" Property="Visibility" Value="Visible"/><Setter TargetName="Outline" Property="BorderBrush" Value="{DynamicResource MayFinderDisclosureInk}"/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate>
    """);

    internal static Expander Create(string caption,UIElement content)
        =>Create(caption,content,caption);

    internal static Expander Create(object header,UIElement content,string accessibleName)
    {
        var expander=new Expander
        {
            Header=header,Content=content,IsExpanded=false,Template=Template,
            Foreground=MayFinderAppearance.Ink,Background=MayFinderAppearance.Tile,
            HorizontalContentAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,3,0,5)
        };
        expander.Resources["MayFinderDisclosureInk"]=MayFinderAppearance.Ink;
        expander.Resources["MayFinderDisclosureLine"]=MayFinderAppearance.Line;
        UI.Named(expander,accessibleName);
        return expander;
    }
}
