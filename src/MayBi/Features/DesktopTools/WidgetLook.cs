using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace MayBi;

// The paint shared by desktop widgets and notes that do not follow the panel theme. The desktop windows and
// the settings previews use the same methods, so a preview shows what will stand on the desktop.
internal static class WidgetLook
{
    // "" keeps the panel theme.
    internal static readonly string[] Backgrounds=["","Dark","Glass","None","Color"];
    internal static readonly string[] TextColors=["White","Wallpaper","Accent"];
    internal static readonly string[] Notes=["Classic","Widget","Glass","Sheet"];
    internal const double Radius=18;

    // Dark tiles and white glyphs for the parts drawn by the ordinary card code.
    internal static MayFinderAppearance.Palette Palette=>MayFinderAppearance.For(darkTheme);
    private static readonly Settings darkTheme=new(){MayFinderStyle="Dark"};

    // Which native backdrop stands behind the surface: only glass blurs the desktop.
    internal static string Backdrop(string background)=>background=="Glass"?"Glass":"Dark";
    internal static string NoteBackground(string look)=>look switch{"Glass"=>"Glass","Sheet"=>"Sheet",_=>"Dark"};

    internal static Brush Fill(string background,string tint="Neutral")
    {
        if(Accessibility.HighContrast)return SystemColors.WindowBrush;
        switch(background)
        {
            case "Glass":return UI.Brush("#2EFFFFFF");
            // Almost nothing, but enough for the pointer to find the widget.
            case "None":return UI.Brush("#01000000");
            case "Sheet":return UI.Brush("#FFE08A");
            case "Color":
                var (first,last)=tint switch
                {
                    "Green"=>("#7FD6A0","#2F9E86"),"Amber"=>("#FFC665","#E0803A"),"Violet"=>("#B98CFF","#6D5BD8"),
                    "Blue"=>("#6FB7FF","#3F6FD6"),"Rose"=>("#FF9DB8","#C94F8A"),_=>("#F2A07C","#D9607A")
                };
                var paint=new LinearGradientBrush(((SolidColorBrush)UI.Brush(first)).Color,((SolidColorBrush)UI.Brush(last)).Color,new Point(0,0),new Point(1,1));
                paint.Freeze();return paint;
            default:return UI.Brush("#E814161C");
        }
    }

    internal static Brush Ink(string textColor)
    {
        if(Accessibility.HighContrast)return SystemColors.WindowTextBrush;
        if(textColor=="Accent")return ThemePalette.LiveAccentBrush(ThemeSurface.Settings);
        if(textColor!="Wallpaper")return Brushes.White;
        // The wallpaper color, lifted halfway to white so that it reads on the dark and the glass background.
        var color=WallpaperTint.Vivid(WallpaperTint.Current);
        byte Lift(byte channel)=>(byte)(channel+(255-channel)/2);
        var brush=new SolidColorBrush(Color.FromRgb(Lift(color.R),Lift(color.G),Lift(color.B)));brush.Freeze();return brush;
    }
    internal static Brush Quiet=>Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#D6FFFFFF");

    internal static void Paint(SurfaceBorder surface,string background,string tint="Neutral")
    {
        // The theme walker and the lens leave this surface alone.
        surface.Tag="MayFinderPreserve";surface.InlineTool=true;surface.Reflections=false;
        surface.Background=Fill(background,tint);surface.CornerRadius=new(Radius);
        bool contrast=Accessibility.HighContrast;
        surface.BorderBrush=contrast?SystemColors.WindowTextBrush:background switch{"Glass"=>UI.Brush("#70FFFFFF"),"Dark"=>UI.Brush("#26FFFFFF"),_=>null};
        surface.BorderThickness=new(contrast||background is "Glass" or "Dark"?1:0);
        surface.InvalidateVisual();
    }

    internal static void PaintTheme(SurfaceBorder surface,double radius)
    {
        surface.Tag="MayFinderSurface";surface.InlineTool=false;surface.Reflections=true;
        surface.Background=MayFinderAppearance.Surface;surface.BorderBrush=MayFinderAppearance.Line;
        surface.BorderThickness=new(.7);surface.CornerRadius=new(radius);
        surface.InvalidateVisual();
    }

    internal static SurfaceBorder Surface(string background,UIElement child,string tint="Neutral")
    {
        var surface=new SurfaceBorder{GlassOverride=false,Child=child};Paint(surface,background,tint);return surface;
    }

    // Text that stands on the wallpaper itself needs a halo; on glass a faint one keeps it readable over bright pictures.
    internal static Effect? Halo(string background)=>Accessibility.HighContrast||Motion.SimplifyEffects?null:background switch
    {
        "None"=>new DropShadowEffect{Color=Colors.Black,Opacity=.95,BlurRadius=8,ShadowDepth=2,Direction=270},
        "Glass"=>new DropShadowEffect{Color=Colors.Black,Opacity=.4,BlurRadius=5,ShadowDepth=1,Direction=270},
        _=>null
    };

    internal static Brush NoteInk(string look)=>Accessibility.HighContrast?SystemColors.WindowTextBrush:look=="Sheet"?UI.Brush("#2A1D10"):Brushes.White;

    // The first line of a note is its title.
    internal static void NoteText(TextBlock target,string text,string look)
    {
        var ink=NoteInk(look);target.FontFamily=IslandMockupStyle.Font;target.Inlines.Clear();
        string[] lines=(text??"").Replace("\r","").Split('\n',2);
        target.Inlines.Add(new Run(lines[0]){FontWeight=FontWeights.Bold,Foreground=ink});
        if(lines.Length>1)target.Inlines.Add(new Run("\n"+lines[1]){Foreground=ink});
    }

    // What a note with this look shows on the desktop while nobody edits it.
    internal static FrameworkElement NotePreview(string look,string text,double width=280,double height=210)
    {
        var words=new TextBlock{FontSize=14,TextWrapping=TextWrapping.Wrap,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new(16,14,16,14)};
        SurfaceBorder surface;
        if(look=="Classic")
        {
            var stack=new DockPanel{Margin=new(14)};var caption=UI.Caption("Note",12,MayFinderAppearance.Muted);caption.Margin=new(0,0,0,16);
            DockPanel.SetDock(caption,Dock.Top);stack.Children.Add(caption);
            words.Margin=new(2,0,2,0);words.Text=text;words.Foreground=MayFinderAppearance.Ink;stack.Children.Add(words);
            surface=(SurfaceBorder)MayFinderAppearance.Card(stack,18);
        }
        else
        {
            NoteText(words,text,look);words.Effect=Halo(NoteBackground(look));
            surface=Surface(NoteBackground(look),words);
        }
        surface.Width=width;surface.Height=height;surface.IsHitTestVisible=false;
        return surface;
    }

    // Names short enough to stand before a level bar.
    internal static string Short(string id)=>id switch
    {
        "uptime"=>Localization.Language=="ru"?"Работает":"Uptime","cpu"=>Localization.Language=="ru"?"ЦП":"CPU","ram"=>Localization.Text("RAM"),"gpu"=>Localization.Language=="ru"?"ГП":"GPU","disk"=>"C:",
        _=>Localization.Text(CustomWidgetCatalog.Blocks.First(block=>block.Id==id).Caption)
    };
}

// A level with round ends. Only a new value repaints it.
internal sealed class WidgetLevelBar:FrameworkElement
{
    internal static readonly DependencyProperty ValueProperty=DependencyProperty.Register("Value",typeof(double),typeof(WidgetLevelBar),
        new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    private readonly Brush paint;
    internal WidgetLevelBar(Brush paint){this.paint=paint;Height=6;IsHitTestVisible=false;VerticalAlignment=VerticalAlignment.Center;}
    internal double Value{get=>(double)GetValue(ValueProperty);set=>SetValue(ValueProperty,value);}
    protected override void OnRender(DrawingContext dc)
    {
        double height=ActualHeight,radius=height/2;if(ActualWidth<=0||height<=0)return;
        bool contrast=Accessibility.HighContrast;
        dc.DrawRoundedRectangle(contrast?null:UI.Brush("#2EFFFFFF"),contrast?new Pen(SystemColors.WindowTextBrush,1):null,new Rect(0,0,ActualWidth,height),radius,radius);
        double value=double.IsFinite(Value)?Math.Clamp(Value,0,100):0;
        if(value>0)dc.DrawRoundedRectangle(contrast?SystemColors.WindowTextBrush:paint,null,new Rect(0,0,Math.Max(height,ActualWidth*value/100),height),radius,radius);
    }
}
