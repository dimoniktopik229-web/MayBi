using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Sender avatars: the selected pet for MayBi, app logos for external alerts,
// and a coloured initial when Windows provides no logo.
internal static class NoticeAvatar
{
    private static readonly string[] Palette={"#3B6EA8","#7A4FA3","#2F8F6B","#B5643A","#A33F5F","#4F7A2E","#2F7C8F","#8A6D2F"};
    internal static string Initial(string name)=>name.Trim().FirstOrDefault(char.IsLetterOrDigit) is var c && c!='\0'?char.ToUpperInvariant(c).ToString():"?";
    internal static string Color(string name){int hash=0;foreach(char c in name.ToLowerInvariant())hash=unchecked(hash*31+c);return Palette[(int)((uint)hash%(uint)Palette.Length)];}
    internal static FrameworkElement Create(InternalNotice notice,double size)
    {
        if(notice.Kind!="external")return CreatePet(size);
        var host=new Grid{Width=size,Height=size,ClipToBounds=false,VerticalAlignment=VerticalAlignment.Top};
        host.Clip=new EllipseGeometry(new Point(size/2,size/2),size/2,size/2);
        var logo=ExternalAppIcons.Get(notice.AppId);
        if(logo!=null)
        {
            // Full-bleed icons fill the circle; transparent glyph logos sit inside a soft plate.
            bool fullBleed=ExternalAppIcons.FullBleed(notice.AppId);
            host.Children.Add(new System.Windows.Shapes.Ellipse{Fill=UI.Brush("#2A2D33")});
            var image=new Image{Source=logo,Stretch=fullBleed?Stretch.UniformToFill:Stretch.Uniform,Margin=new(fullBleed?0:size*.2)};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);host.Children.Add(image);
            return host;
        }
        string name=notice.Source??"App";
        host.Children.Add(new System.Windows.Shapes.Ellipse{Fill=UI.Brush(Color(name))});
        var letter=UI.Text(Initial(name),size*.42);letter.FontWeight=FontWeights.SemiBold;letter.Foreground=Brushes.White;letter.HorizontalAlignment=HorizontalAlignment.Center;letter.VerticalAlignment=VerticalAlignment.Center;letter.TextAlignment=TextAlignment.Center;
        host.Children.Add(letter);return host;
    }
    internal static FrameworkElement CreateAppIcon(InternalNotice notice,double size)
    {
        if(notice.Kind!="external")return CreatePet(size);
        var logo=ExternalAppIcons.Get(notice.AppId);
        if(logo==null)return Create(notice,size);
        var image=new Image{Source=logo,Width=size,Height=size,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);return image;
    }
    internal static FrameworkElement CreatePet(double size,Settings? preview=null)
    {
        var settings=preview??(Application.Current as App)?.Settings;
        return new AssistantOrb
        {
            Width=size,Height=size,Presentation=PetPresentation.IslandHead,
            Character=settings?.PetCharacter??"Spark",PreviewSettings=preview,PreviewMode=preview!=null,
            StaticAvatar=true,ReduceMotion=true,TrackPointerLocally=false,IsHitTestVisible=false,
            VerticalAlignment=VerticalAlignment.Center
        };
    }
}
