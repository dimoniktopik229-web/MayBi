using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

// The approved Start look: quiet cards on the glass pane, one accent colour, coloured file tiles.
// Cards choose their own brushes, so the shared theme pass leaves them alone; Start draws them again after a theme change.
internal static class StartCards
{
    internal const double Radius=18,Gap=12,Inset=16;
    // The scroll bar lives in the side padding of the pane, so cards are as wide as the search box.
    internal const double ScrollGutter=14;
    internal static FontFamily Font=>MayDockMenuLook.CardFont;

    internal static SolidColorBrush Accent(Settings? settings=null)=>Accessibility.HighContrast?SystemColors.HighlightBrush:ThemePalette.LiveAccentBrush(ThemeSurface.Start,settings);
    // Words and thin lines in the accent colour. On the light look a pale accent is taken darker until it can be read.
    internal static SolidColorBrush AccentInk(MayFinderAppearance.Palette palette,Settings? settings=null)
    {
        var accent=Accent(settings);if(!palette.Light||Accessibility.HighContrast)return accent;
        var ink=new SolidColorBrush(Readable(accent.Color));ink.Freeze();return ink;
    }
    internal static Color Readable(Color color)
    {
        static double Part(byte value){double part=value/255d;return part<=.04045?part/12.92:Math.Pow((part+.055)/1.055,2.4);}
        static double Light(Color color)=>.2126*Part(color.R)+.7152*Part(color.G)+.0722*Part(color.B);
        // 4.5 to 1 against the grey of a chosen row, about #E3E4E6.
        double limit=(Light(Color.FromRgb(0xE3,0xE4,0xE6))+.05)/4.5-.05;
        for(double part=1;part>0;part-=.02){var ink=Color.FromRgb((byte)(color.R*part),(byte)(color.G*part),(byte)(color.B*part));if(Light(ink)<=limit)return ink;}
        return Colors.Black;
    }
    internal static Brush OnAccent(Settings? settings=null)=>Accessibility.HighContrast?SystemColors.HighlightTextBrush:UI.ContrastText(Accent(settings).Color.ToString());
    internal static Brush Fill(MayFinderAppearance.Palette palette)=>Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(palette.Light?"#0F1B2430":"#12FFFFFF");
    internal static Brush Raised(MayFinderAppearance.Palette palette)=>Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(palette.Light?"#1A1B2430":"#24FFFFFF");
    internal static Brush Chip(MayFinderAppearance.Palette palette)=>Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(palette.Light?"#141B2430":"#17FFFFFF");
    internal static Brush Line(MayFinderAppearance.Palette palette)=>Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush(palette.Light?"#1F1B2430":"#14FFFFFF");
    internal static Brush Muted(MayFinderAppearance.Palette palette)=>Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush(palette.Light?"#59606C":"#CFC7BF");

    internal static Border Card(UIElement child,MayFinderAppearance.Palette palette)
    {
        var card=new Border{Child=child,CornerRadius=new(Radius),Background=Fill(palette),BorderBrush=Line(palette),BorderThickness=new(1),
            Padding=new(Inset-1,13,Inset-1,13),Margin=new(0,Gap,0,0)};
        TextElementFont(card);MayFinderAppearance.Preserve(card);return card;
    }
    internal static void TextElementFont(FrameworkElement element)=>element.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,Font);

    internal static TextBlock Text(string text,double size,Brush ink,FontWeight? weight=null)
    {
        var label=UI.Text(text,size,ink);label.FontWeight=weight??FontWeights.Medium;label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
        return label;
    }

    // The name of a card and, on the right, the way to the rest of its contents.
    internal static DockPanel Heading(string title,string? link,Action? follow,MayFinderAppearance.Palette palette)
    {
        var header=new DockPanel{Margin=new(0,0,0,12),Height=17*Accessibility.TextScale};
        if(link!=null)
        {
            var more=UI.CaptionButton(link,()=>follow?.Invoke());
            more.Content=Text(Localization.Text(link)+" ›",14,Muted(palette));
            more.Padding=new(8,3,8,3);more.MinHeight=0;more.MinWidth=0;more.Margin=new(0,-5,-8,-5);more.Tag=new CornerRadius(9);
            more.Background=Brushes.Transparent;more.BorderThickness=new(0);DockPanel.SetDock(more,Dock.Right);header.Children.Add(more);
        }
        var label=Text(Localization.Text(title),14,palette.Ink,FontWeights.Bold);System.Windows.Automation.AutomationProperties.SetHeadingLevel(label,System.Windows.Automation.AutomationHeadingLevel.Level2);
        header.Children.Add(label);return header;
    }

    // A flat button whose resting state shows only its contents.
    internal static Button Plain(string name,Action action,UIElement content,double radius=12)
    {
        var button=UI.Button(name,action);button.Content=content;button.Background=Brushes.Transparent;button.BorderThickness=new(0);
        button.MinWidth=button.MinHeight=0;button.Padding=new(0);button.Margin=new(0);button.Tag=new CornerRadius(radius);
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;return button;
    }

    internal static Border Tile(string icon,Brush fill,double size,double iconScale=.56)=>new()
    {
        Width=size,Height=size,CornerRadius=new(size*.27),Background=Accessibility.HighContrast?SystemColors.HighlightBrush:fill,
        BorderBrush=UI.Brush("#26FFFFFF"),BorderThickness=new(0,1,0,0),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
        Child=StartLineIcons.Fixed(icon,Math.Round(size*iconScale),Accessibility.HighContrast?SystemColors.HighlightTextBrush:Brushes.White)
    };
    internal static Brush Gradient(string from,string to)
    {
        var brush=new LinearGradientBrush(UI.Brush(from).Color,UI.Brush(to).Color,90);brush.Freeze();return brush;
    }

    private static readonly Dictionary<string,(string Icon,string Fill)> kinds=Kinds();
    private static Dictionary<string,(string,string)> Kinds()
    {
        var known=new Dictionary<string,(string,string)>(StringComparer.OrdinalIgnoreCase);
        void Add(string icon,string fill,string extensions){foreach(string extension in extensions.Split(' '))known["."+extension]=(icon,fill);}
        Add("document","#C9604A","pdf");
        Add("notes","#C99A2B","txt md log rtf");
        Add("picture","#4F8AD6","jpg jpeg png gif webp bmp heic avif svg tif tiff ico");
        Add("music","#8A5CF0","mp3 flac wav ogg m4a aac wma opus");
        Add("video","#D9588F","mp4 mkv avi mov webm wmv m4v");
        Add("archive","#8F7A55","zip rar 7z tar gz");
        return known;
    }
    internal static (string Icon,string Fill)? FileKind(string path)=>kinds.TryGetValue(Extension(path),out var kind)?kind:null;
    private static string Extension(string path){try{return Path.GetExtension(path);}catch(ArgumentException){return "";}}

    // Known kinds of files get a coloured tile, everything else keeps the icon Windows shows for it.
    internal static FrameworkElement ItemTile(Shortcut shortcut,double size,bool shellIcons,MayFinderAppearance.Palette palette,string fallback="document")
    {
        if(FileKind(shortcut.Target) is {} kind)return Tile(kind.Icon,UI.Brush(kind.Fill),size);
        return AppTile(shortcut,size,shellIcons,palette,fallback);
    }
    internal static Grid AppTile(Shortcut shortcut,double size,bool shellIcons,MayFinderAppearance.Palette palette,string fallback="grid")
    {
        var host=new Grid{Width=size,Height=size};
        host.Children.Add(new Border{CornerRadius=new(size*.27),Background=Raised(palette),BorderBrush=Line(palette),BorderThickness=new(1)});
        double picture=Math.Round(size*.66);
        var custom=StartGlyphs.Kind(shortcut,"");
        FrameworkElement glyph=custom.Length>0?StartGlyphs.Create(custom,picture):StartLineIcons.Fixed(fallback,Math.Round(size*.5),palette.Ink);
        glyph.HorizontalAlignment=HorizontalAlignment.Center;glyph.VerticalAlignment=VerticalAlignment.Center;host.Children.Add(glyph);
        if(shellIcons&&custom.Length==0)
        {
            var icon=new ShortcutIcon(shortcut){Width=picture,Height=picture,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            icon.AvailabilityChanged+=loaded=>glyph.Visibility=loaded?Visibility.Collapsed:Visibility.Visible;host.Children.Add(icon);
        }
        return host;
    }

    internal static Border Key(string text,MayFinderAppearance.Palette palette)=>new()
    {
        Child=new TextBlock{Text=text,FontSize=12.5,FontWeight=FontWeights.Bold,Foreground=palette.Ink,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center},
        Height=24,MinWidth=26,Padding=new(8,0,8,0),CornerRadius=new(8),Background=Raised(palette),BorderBrush=UI.Brush("#33000000"),BorderThickness=new(0,0,0,2),VerticalAlignment=VerticalAlignment.Center
    };

    internal static FrameworkElement Bar(double percent,Brush fill,MayFinderAppearance.Palette palette)
    {
        var bar=new MeterBar{Height=5,Margin=new(0,9,0,0),Track=Raised(palette),Fill=fill,Percent=percent};return bar;
    }
    // One drawn element, so a reading changes without new layout.
    internal sealed class MeterBar:FrameworkElement
    {
        internal Brush Track=Brushes.Transparent,Fill=Brushes.White;
        private double percent;
        internal double Percent{get=>percent;set{value=double.IsFinite(value)?Math.Clamp(value,0,100):0;if(Math.Abs(value-percent)<.05)return;percent=value;InvalidateVisual();}}
        protected override void OnRender(DrawingContext drawing)
        {
            double r=ActualHeight/2;if(ActualWidth<=0||r<=0)return;
            drawing.DrawRoundedRectangle(Track,null,new(0,0,ActualWidth,ActualHeight),r,r);
            double width=percent<=0?0:Math.Max(ActualHeight,ActualWidth*percent/100);
            if(width>0)drawing.DrawRoundedRectangle(Fill,null,new(0,0,width,ActualHeight),r,r);
        }
    }
}
