using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// Picture tiles that are still check boxes: the outline and the brightness say whether it is chosen.
public sealed partial class SettingsWindow
{
    // Hiding tiles fade while off; picked-one-of tiles keep every picture equally bright.
    private static readonly ControlTemplate HideTileTemplate=TileTemplate(".62"),PlainTileTemplate=TileTemplate("1","#12FFFFFF");

    private static ControlTemplate TileTemplate(string idle,string line="#28FFFFFF")=>(ControlTemplate)XamlReader.Parse(
        "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>"+
        "<Border x:Name='frame' CornerRadius='14' BorderThickness='2' Padding='2' BorderBrush='"+line+"' Background='#0AFFFFFF' Opacity='"+idle+"'>"+
        "<ContentPresenter/></Border><ControlTemplate.Triggers>"+
        "<Trigger Property='IsChecked' Value='True'><Setter TargetName='frame' Property='BorderBrush' Value='#F2A07C'/><Setter TargetName='frame' Property='Opacity' Value='1'/></Trigger>"+
        "<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='frame' Property='Background' Value='#24FFFFFF'/></Trigger>"+
        "</ControlTemplate.Triggers></ControlTemplate>");

    private CheckBox HideTile(string identity,string title,FrameworkElement art,bool value,Action<bool> change,string? note=null)
    {
        var name=UI.Caption(title,13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.Wrap;name.Margin=new(10,8,6,note==null?9:0);
        var words=new StackPanel{Children={art,name}};
        if(note!=null){var hint=UI.Caption(note,11,SettingsTheme.Quiet);hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new(10,2,6,9);words.Children.Add(hint);}
        var tile=new CheckBox{Content=words,IsChecked=value,Template=HideTileTemplate,Margin=new(0,0,8,8),
            Cursor=System.Windows.Input.Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        UI.LocalizedName(tile,identity);tile.ToolTip=Localization.Text(identity);
        MayFinderAppearance.Preserve(tile);WireSettingPreview(tile,identity);
        void Apply(object sender,RoutedEventArgs args){change(tile.IsChecked==true);ConfigurePreviewForSetting(identity);Save();}
        tile.Checked+=Apply;tile.Unchecked+=Apply;
        return tile;
    }

    // The corner is picked on small pictures of the screen instead of a list.
    private UniformGrid StartCornerTiles()
    {
        var grid=new UniformGrid{Columns=4,Margin=new(0,6,0,6)};
        UI.LocalizedName(grid,"MayBi Start corner");
        string[] titles=["Bottom right","Bottom left","Top right","Top left"];
        var tiles=new CheckBox[titles.Length];
        for(int index=0;index<titles.Length;index++)
        {
            string id=CornerStartLayout.Corners[index];
            bool right=id.EndsWith("Right",StringComparison.Ordinal),top=id.StartsWith("Top",StringComparison.Ordinal);
            var menu=StartMenuSketch(70,10);menu.HorizontalAlignment=right?HorizontalAlignment.Right:HorizontalAlignment.Left;menu.VerticalAlignment=top?VerticalAlignment.Top:VerticalAlignment.Bottom;menu.Margin=new(8);
            var desk=new Border{Child=menu,Height=96,CornerRadius=new(12),Background=PreviewCardWallpaper,IsHitTestVisible=false};
            var name=UI.Caption(titles[index],13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.Wrap;name.Margin=new(8,8,6,8);
            var tile=new CheckBox{Content=new StackPanel{Children={desk,name}},IsChecked=Draft.StartMenuCorner==id,Template=PlainTileTemplate,
                Margin=new(0,0,8,0),Cursor=System.Windows.Input.Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Stretch};
            System.Windows.Automation.AutomationProperties.SetAutomationId(tile,"StartCornerOption."+id);
            System.Windows.Automation.AutomationProperties.SetName(tile,Localization.Text(titles[index]));
            MayFinderAppearance.Preserve(tile);
            tile.Click+=(_,_)=>
            {
                Draft.StartMenuCorner=id;
                for(int other=0;other<tiles.Length;other++)tiles[other].IsChecked=CornerStartLayout.Corners[other]==id;
                Save();
            };
            tiles[index]=tile;grid.Children.Add(tile);
        }
        return grid;
    }

    private static Border Scene(Canvas desk)=>new(){Child=new Viewbox{Child=desk,Stretch=Stretch.Uniform},Height=96,ClipToBounds=true,CornerRadius=new(12),
        Background=PreviewCardWallpaper,IsHitTestVisible=false};

    private static void Put(Canvas desk,double x,double y,double width,double height,double radius,Brush fill)
    {
        var shape=new Rectangle{Width=width,Height=height,RadiusX=radius,RadiusY=radius,Fill=fill};
        Canvas.SetLeft(shape,x);Canvas.SetTop(shape,y);desk.Children.Add(shape);
    }

    private static readonly Brush SceneInk=new SolidColorBrush(Color.FromArgb(235,9,10,14));
    private static Brush Hue(string value)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
}
