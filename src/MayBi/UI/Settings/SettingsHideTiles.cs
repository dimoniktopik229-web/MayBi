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
    private static readonly ControlTemplate HideTileTemplate=(ControlTemplate)XamlReader.Parse(
        "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>"+
        "<Border x:Name='frame' CornerRadius='14' BorderThickness='2' Padding='2' BorderBrush='#28FFFFFF' Background='#0AFFFFFF' Opacity='0.55'>"+
        "<ContentPresenter/></Border><ControlTemplate.Triggers>"+
        "<Trigger Property='IsChecked' Value='True'><Setter TargetName='frame' Property='BorderBrush' Value='#F2A07C'/><Setter TargetName='frame' Property='Opacity' Value='1'/></Trigger>"+
        "<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='frame' Property='Background' Value='#24FFFFFF'/></Trigger>"+
        "</ControlTemplate.Triggers></ControlTemplate>");

    private CheckBox HideTile(string identity,string title,FrameworkElement art,bool value,Action<bool> change)
    {
        var name=UI.Caption(title,13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.Wrap;name.Margin=new(8,8,6,8);
        var tile=new CheckBox{Content=new StackPanel{Children={art,name}},IsChecked=value,Template=HideTileTemplate,Margin=new(0,0,8,8),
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
            var desk=new Canvas{Width=180,Height=96};
            bool right=id.EndsWith("Right",StringComparison.Ordinal),top=id.StartsWith("Top",StringComparison.Ordinal);
            Put(desk,right?106:8,top?8:28,66,60,10,SceneInk);
            Put(desk,right?118:20,top?20:40,42,7,3.5,Hue("#F2A07C"));
            Put(desk,right?118:20,top?34:54,42,5,2.5,Hue("#8D8C89"));
            Put(desk,right?118:20,top?46:66,30,5,2.5,Hue("#8D8C89"));
            var name=UI.Caption(titles[index],12,SettingsTheme.Bone);name.TextWrapping=TextWrapping.Wrap;name.Margin=new(8,8,6,8);
            var tile=new CheckBox{Content=new StackPanel{Children={Scene(desk),name}},IsChecked=Draft.StartMenuCorner==id,Template=HideTileTemplate,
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

    private static Border StartScene()
    {
        var desk=new Canvas{Width=180,Height=96};
        Put(desk,8,28,108,62,12,SceneInk);
        string[] hues=["#C9484A","#4F8AD6","#1F9D57","#D98A2B","#7A5BD6","#2B9FB4","#D9607A","#8D8C89"];
        for(int i=0;i<8;i++)Put(desk,18+i%4*23,40+i/4*22,16,16,5,Hue(hues[i]));
        Put(desk,124,66,24,24,12,Hue("#F2A07C"));
        return Scene(desk);
    }

    private static Border CapsuleScene(bool left)
    {
        var desk=new Canvas{Width=180,Height=96};
        Put(desk,62,0,56,18,8,SceneInk);
        double x=left?8:122;
        Put(desk,x,0,50,20,9,SceneInk);
        for(int i=0;i<3;i++)Put(desk,x+9+i*13,6,8,8,4,Hue(left?"#8FC2FF":"#5BE07F"));
        Put(desk,x,28,50,40,10,SceneInk);
        Put(desk,x+8,37,34,4,2,Hue("#8FC2FF"));Put(desk,x+8,47,26,4,2,Hue("#B98CFF"));Put(desk,x+8,57,30,4,2,Hue("#5BE07F"));
        return Scene(desk);
    }

    private static Border PinScene()
    {
        var desk=new Canvas{Width=180,Height=96};
        string[] hues=["#5AA9FF","#B98CFF","#5BE07F"];
        for(int i=0;i<3;i++)
        {
            Put(desk,28+i*46,30,36,36,10,SceneInk);
            var ring=new Ellipse{Width=22,Height=22,Stroke=Hue(hues[i]),StrokeThickness=4};
            Canvas.SetLeft(ring,35+i*46);Canvas.SetTop(ring,37);desk.Children.Add(ring);
        }
        return Scene(desk);
    }
}
