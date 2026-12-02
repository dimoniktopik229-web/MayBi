using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

internal static class MayFinderCapsuleVisual
{
    internal static (Grid Body,TextBlock Rates) Left(Size size,Brush ink)
    {
        var rates=new TextBlock
        {
            Foreground=ink,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis
        };
        var body=new Grid{Background=Brushes.Transparent,Cursor=System.Windows.Input.Cursors.Hand};
        body.Children.Add(rates);SizeLeft(body,rates,size);return(body,rates);
    }

    internal static void SizeLeft(Grid body,TextBlock rates,Size size)
    {
        if(body.Width!=size.Width)body.Width=size.Width;
        if(body.Height!=size.Height)body.Height=size.Height;
        double scale=Math.Clamp(size.Height/36,.9,2);
        double font=10*scale,line=13*scale,width=Math.Max(1,size.Width-12);
        if(rates.FontSize!=font)rates.FontSize=font;
        if(rates.LineHeight!=line)rates.LineHeight=line;
        if(rates.MaxWidth!=width)rates.MaxWidth=width;
    }

    internal static (FrameworkElement Body,TextBlock Language,Button LanguageButton,Button Tray,Button Bell,Button Control) Right(
        Settings settings,Brush ink,Action<Button>? openLanguage=null,Action<Button>? openTray=null,
        Action<Button>? openNotices=null,Action<Button>? openControl=null)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(7,3,7,3)};
        var language=new TextBlock{Foreground=ink};
        var lang=UI.CaptionButton("Keyboard language",()=>{});
        if(openLanguage!=null)lang.Click+=(_,_)=>openLanguage(lang);
        lang.Content=language;lang.MinHeight=30;lang.Padding=new(6,0,6,0);lang.Margin=new(0);lang.Background=Brushes.Transparent;
        row.Children.Add(lang);
        var tray=Add("arrow","System tray",openTray);
        tray.Content=new Path{Data=Geometry.Parse("M1,8 L6,3 L11,8"),Stroke=ink,StrokeThickness=1.5,Width=12,Height=10,Stretch=Stretch.Uniform};
        var bell=Add("bell","Notifications",openNotices);
        var control=Add("settings","Control center",openControl);
        if(settings.MayFinderRightCapsuleWidth<=0&&settings.MayFinderRightCapsuleHeight<=0)return(row,language,lang,tray,bell,control);

        // Uniform scaling preserves the real proportions of icons and hit targets.
        foreach(var button in row.Children.OfType<Button>()){button.MinWidth=Math.Max(32,button.MinWidth);button.Height=32;}
        var body=new Viewbox{Stretch=Stretch.Uniform,Child=row};SizeRight(body,settings,double.PositiveInfinity);
        return(body,language,lang,tray,bell,control);

        Button Add(string icon,string title,Action<Button>? action)
        {
            Button? button=null;
            button=Icons.Button(icon,title,()=>action?.Invoke(button!),false,30);
            button.Width=32;button.Height=30;button.MinHeight=0;button.Padding=new(7);button.Margin=new(0);
            button.Background=Brushes.Transparent;button.Foreground=ink;
            button.Content=Icons.Create(icon,icon=="settings"?14:16,ink);
            if(icon=="settings"){button.Tag=new CornerRadius(8);button.Padding=new(8);}
            row.Children.Add(button);return button;
        }
    }

    internal static void SizeRight(Viewbox body,Settings settings,double monitorWidth)
    {
        double maxWidth=Math.Max(1,monitorWidth-MayFinderCapsuleSizing.HorizontalInset);
        if(body.MaxWidth!=maxWidth)body.MaxWidth=maxWidth;
        double width=settings.MayFinderRightCapsuleWidth>0?Math.Min(settings.MayFinderRightCapsuleWidth-MayFinderCapsuleSizing.HorizontalInset,maxWidth):double.NaN;
        if(!body.Width.Equals(width))body.Width=width;
        double height=settings.MayFinderRightCapsuleHeight>0?settings.MayFinderRightCapsuleHeight-MayFinderCapsuleSizing.VerticalInset:36;
        if(body.Height!=height)body.Height=height;
    }
}
