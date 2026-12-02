using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

internal static class StartGlyphs
{
    internal static string Kind(Shortcut? shortcut,string fallback)
    {
        if(shortcut==null)return fallback;
        string target=shortcut.Target;
        if(target.StartsWith("ms-settings:",StringComparison.OrdinalIgnoreCase) || shortcut.AppId?.StartsWith("windows.immersivecontrolpanel",StringComparison.OrdinalIgnoreCase)==true)return "settings";
        if(System.IO.Path.GetFileName(target).Equals("explorer.exe",StringComparison.OrdinalIgnoreCase))return "folder";
        return fallback;
    }
    internal static bool Custom(Shortcut shortcut)=>Kind(shortcut,"") is "settings" or "folder";
    internal static FrameworkElement Create(string kind,double size)
    {
        if(kind is not ("settings" or "folder" or "phone"))return Icons.Create(kind,size,Brushes.White);
        var canvas=new Canvas{Width=32,Height=32};
        void Shape(string data,Brush fill,Brush? stroke=null)=>canvas.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Fill=fill,Stroke=stroke,StrokeThickness=1.5,StrokeLineJoin=PenLineJoin.Round});
        if(Accessibility.HighContrast)return Icons.Create(kind=="phone"?"screen":kind,size,SystemColors.WindowTextBrush);
        if(kind=="folder")
        {
            Shape("M3,8 Q3,5 6,5 H13 L16,9 H27 Q29,9 29,12 V25 Q29,28 26,28 H6 Q3,28 3,25 Z",UI.Brush("#D89022"));
            Shape("M3,12 Q3,10 6,10 H27 Q30,10 29.5,13 L28,25 Q27.7,28 25,28 H6 Q3,28 3,25 Z",new LinearGradientBrush(UI.Brush("#FFE29A").Color,UI.Brush("#F3B743").Color,90));
            Shape("M6,14 H26",Brushes.Transparent,UI.Brush("#FFF2C7"));
        }
        else if(kind=="settings")
        {
            canvas.Children.Add(new Border{Width=30,Height=30,CornerRadius=new(9),Background=new LinearGradientBrush(UI.Brush("#579CFF").Color,UI.Brush("#285AC4").Color,90)});
            var gear=new System.Windows.Shapes.Path{Data=Geometry.Parse("M12,2 L14,2 15,5 17,6 20,6 22,10 20,12 20,14 21,17 18,20 15,19 13,20 11,22 7,20 7,17 5,15 2,14 2,10 5,9 6,7 6,4 10,2 Z M12,8 A4,4 0 1 0 12,16 A4,4 0 1 0 12,8 Z"),Fill=Brushes.White,Stretch=Stretch.Uniform,Width=22,Height=22};Canvas.SetLeft(gear,4);Canvas.SetTop(gear,4);canvas.Children.Add(gear);
        }
        else
        {
            Shape("M10,2 H22 Q25,2 25,5 V27 Q25,30 22,30 H10 Q7,30 7,27 V5 Q7,2 10,2 Z",new LinearGradientBrush(UI.Brush("#7BA6C8").Color,UI.Brush("#47566C").Color,90));
            Shape("M11,5 H21 Q22,5 22,6 V24 H10 V6 Q10,5 11,5 Z",UI.Brush("#151D28"));
            Shape("M14,27 H18",Brushes.Transparent,Brushes.White);
        }
        return new Viewbox{Width=size,Height=size,Child=canvas};
    }
}
