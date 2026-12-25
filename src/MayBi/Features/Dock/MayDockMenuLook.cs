using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Windows.Media.Control;
using IOPath = System.IO.Path;
using ShapePath = System.Windows.Shapes.Path;

namespace MayBi;

// The MayDock right-click menu, built to the approved mockup A: an app header,
// the open windows, actions that fit the app, the dock icon settings in one
// submenu and the destructive action last. One look for Glass, Dark, Light and
// High contrast; MayDockMenu.xaml holds the templates, Paint the colors.
internal static class MayDockMenuLook
{
    internal const double Width=276,MediaWidth=284;
    internal static readonly string[] ResourceKeys=
    {
        "DockMenuFill","DockMenuShadowColor","DockMenuBorder","DockMenuHighlight","DockMenuGlow","DockMenuInk","DockMenuInk2","DockMenuMuted",
        "DockMenuHover","DockMenuHoverInk","DockMenuLine","DockMenuDanger","DockMenuDangerFill","DockMenuDangerLine","DockMenuCard","DockMenuCardLine"
    };

    // ---------- styles ----------
    private static ResourceDictionary? styles;
    private static ResourceDictionary Styles=>styles??=new ResourceDictionary{Source=new Uri("/MayBi;component/Features/Dock/MayDockMenu.xaml",UriKind.Relative)};
    private static Style Get(string key)=>(Style)Styles[key];
    internal static Style BlockStyle=>Get("MayDockMenuBlock");
    internal static bool StylesLoad()
    {
        try{return Get("MayDockMenu")!=null&&Get("MayDockMenuItem")!=null&&Get("MayDockMenuSeparator")!=null&&Get("MayDockMenuCaption")!=null&&Get("MayDockMenuBlock")!=null;}
        catch(Exception ex)when(ex is IOException or System.Windows.Markup.XamlParseException or InvalidCastException){return false;}
    }

    // ---------- theme colors (mockup A values) ----------
    private sealed record Tone(string Fill,string FillActive,string Border,string Highlight,string Ink,string Ink2,string Muted,string Hover,string Line,string Danger,string Card,string CardLine);
    private static readonly Tone Glass=new("#F21D1D1C","#91181817","#22FFFFFF","#2EFFFFFF","#F6F3EE","#BEBAB3","#96928C","#16FFFFFF","#1AFFFFFF","#FF9687","#0CFFFFFF","#1EFFFFFF");
    private static readonly Tone Dark=new("#20201F","#20201F","#3A3936","#0EFFFFFF","#F6F3EE","#BCB9B2","#8C8983","#10FFFFFF","#14FFFFFF","#FF8C7D","#08FFFFFF","#16FFFFFF");
    private static readonly Tone Light=new("#FAF9F6","#DEFAF9F6","#1C000000","#C8FFFFFF","#202331","#545662","#767884","#0E202331","#16202331","#C44634","#07202331","#16202331");
    private static Color C(string hex)=>(Color)ColorConverter.ConvertFromString(hex);
    private static SolidColorBrush B(Color color){var brush=new SolidColorBrush(color);brush.Freeze();return brush;}
    internal static string ThemeName=>Accessibility.HighContrast?"HighContrast":MayFinderAppearance.EffectiveStyle;

    internal static void Paint(Control menu,bool nativeActive)
    {
        var r=menu.Resources;Brush fill,border,ink,accent,hover,line;
        if(Accessibility.HighContrast)
        {
            fill=SystemColors.WindowBrush;border=SystemColors.WindowTextBrush;ink=SystemColors.WindowTextBrush;hover=SystemColors.HighlightBrush;line=SystemColors.WindowTextBrush;accent=SystemColors.HighlightBrush;
            r["DockMenuInk2"]=ink;r["DockMenuMuted"]=SystemColors.GrayTextBrush;r["DockMenuHoverInk"]=SystemColors.HighlightTextBrush;r["DockMenuDanger"]=ink;r["DockMenuDangerFill"]=fill;r["DockMenuDangerLine"]=line;
            r["DockMenuCard"]=fill;r["DockMenuCardLine"]=line;r["DockMenuHighlight"]=Brushes.Transparent;r["DockMenuGlow"]=Brushes.Transparent;
            r["DockMenuShadowColor"]=Colors.Transparent;
        }
        else
        {
            string style=MayFinderAppearance.EffectiveStyle;bool light=style=="Light",glass=style=="Glass";
            var t=light?Light:glass?Glass:Dark;
            var fillColor=C(nativeActive?t.FillActive:t.Fill);
            // Glass follows the chosen glass hue (neutral by default), like the rest of MayBi.
            if(glass)fillColor=GlassTransparency.Tone(fillColor);
            fill=B(fillColor);border=B(C(t.Border));ink=B(C(t.Ink));hover=B(C(t.Hover));line=B(C(t.Line));
            var highlight=C(t.Highlight);
            var glow=new LinearGradientBrush(Color.FromArgb((byte)(highlight.A*.35),highlight.R,highlight.G,highlight.B),Color.FromArgb(0,highlight.R,highlight.G,highlight.B),90);glow.Freeze();
            r["DockMenuInk2"]=B(C(t.Ink2));r["DockMenuMuted"]=B(C(t.Muted));r["DockMenuHoverInk"]=ink;r["DockMenuDanger"]=B(C(t.Danger));r["DockMenuDangerFill"]=B(C("#2EE5484D"));r["DockMenuDangerLine"]=B(C("#80E5484D"));
            r["DockMenuCard"]=B(C(t.Card));r["DockMenuCardLine"]=B(C(t.CardLine));r["DockMenuHighlight"]=B(highlight);r["DockMenuGlow"]=glow;
            // Mockup A: black, 43% under glass and 51% under the solid themes.
            r["DockMenuShadowColor"]=Color.FromArgb(glass?(byte)110:(byte)130,0,0,0);
            accent=App.Current==null&&Application.Current?.Resources["MenuAccent"] is SolidColorBrush standalone?standalone:SettingsTheme.AccentOn(ThemeSurface.Menus,light,ink);
            // On the light surface the accent is a step deeper so the bar,
            // the check and the dot stay visible (mockup light theme).
            if(light&&!ReferenceEquals(accent,ink)&&accent is SolidColorBrush solid)
                accent=B(Color.FromRgb((byte)(solid.Color.R*.88),(byte)(solid.Color.G*.88),(byte)(solid.Color.B*.88)));
        }
        r["DockMenuFill"]=fill;r["DockMenuBorder"]=border;r["DockMenuInk"]=ink;r["DockMenuHover"]=hover;r["DockMenuLine"]=line;r["MenuAccent"]=accent;
        // Rows that other code adds without the dock styles still read well.
        r["ControlText"]=ink;r["ControlBorder"]=border;r["SelectionFill"]=hover;r["SelectionText"]=r["DockMenuHoverInk"];r["ContextMenuFill"]=fill;r["ContextMenuLine"]=border;
        if(menu is ContextMenu){menu.SetCurrentValue(Control.BackgroundProperty,fill);menu.SetCurrentValue(Control.ForegroundProperty,ink);menu.SetCurrentValue(Control.BorderBrushProperty,border);}
    }

    // ---------- glyphs (24 px canvas, 1.7 px stroke at 16 px) ----------
    private static readonly Dictionary<string,string> glyphs=new(StringComparer.Ordinal)
    {
        ["menu-window"]="M5,5 H19 A2,2 0 0 1 21,7 V17 A2,2 0 0 1 19,19 H5 A2,2 0 0 1 3,17 V7 A2,2 0 0 1 5,5 Z M3,9 L21,9",
        ["menu-window-plus"]="M5,5 H19 A2,2 0 0 1 21,7 V17 A2,2 0 0 1 19,19 H5 A2,2 0 0 1 3,17 V7 A2,2 0 0 1 5,5 Z M3,9 L21,9 M12,11.5 L12,16.5 M9.5,14 L14.5,14",
        ["menu-incognito"]="M3,11 L21,11 M6,11 L7.5,5 L16.5,5 L18,11 M4.9,16 A2.6,2.6 0 1 1 10.1,16 A2.6,2.6 0 1 1 4.9,16 Z M13.9,16 A2.6,2.6 0 1 1 19.1,16 A2.6,2.6 0 1 1 13.9,16 Z M10.1,16 L13.9,16",
        ["menu-minimize"]="M5,12 L19,12",
        ["menu-minimize-all"]="M6,4 H18 A2,2 0 0 1 20,6 V12 A2,2 0 0 1 18,14 H6 A2,2 0 0 1 4,12 V6 A2,2 0 0 1 6,4 Z M7,19 L17,19",
        ["menu-close"]="M6,6 L18,18 M18,6 L6,18",
        ["menu-stop"]="M3,12 A9,9 0 1 1 21,12 A9,9 0 1 1 3,12 Z M9,9 H15 V15 H9 Z",
        ["menu-pin"]="M9,3 L15,3 M10,3 L10,9 L7,12 L7,14 L17,14 L17,12 L14,9 L14,3 M12,14 L12,21",
        ["menu-unpin"]="M9,3 L15,3 M10,3 L10,9 L7,12 L7,14 L17,14 L17,12 L14,9 L14,3 M12,14 L12,21 M3,3 L21,21",
        ["menu-folder"]="M3,7 L3,18 L21,18 L21,8.5 L11.5,8.5 L9.5,6 L3,6 L3,7",
        ["menu-download"]="M12,4 L12,15 M7.5,10.5 L12,15 L16.5,10.5 M5,19 L19,19",
        ["menu-doc"]="M6,3 L14,3 L19,8 L19,21 L6,21 L6,3 M14,3 L14,8 L19,8 M9,13 L16,13 M9,17 L14,17",
        ["menu-desktop"]="M5,4 H19 A2,2 0 0 1 21,6 V14 A2,2 0 0 1 19,16 H5 A2,2 0 0 1 3,14 V6 A2,2 0 0 1 5,4 Z M12,16 L12,20 M8,20 L16,20",
        ["menu-stage"]="M9,6 H19 A2,2 0 0 1 21,8 V15 A2,2 0 0 1 19,17 H9 A2,2 0 0 1 7,15 V8 A2,2 0 0 1 9,6 Z M3,9 L3,19 L16,19",
        ["menu-sliders"]="M4,7 L6.6,7 M11.4,7 L20,7 M4,17 L12.6,17 M17.4,17 L20,17 M6.6,7 A2.4,2.4 0 1 1 11.4,7 A2.4,2.4 0 1 1 6.6,7 Z M12.6,17 A2.4,2.4 0 1 1 17.4,17 A2.4,2.4 0 1 1 12.6,17 Z",
        ["menu-gear"]="M9,12 A3,3 0 1 1 15,12 A3,3 0 1 1 9,12 Z M5.8,12 A6.2,6.2 0 1 1 18.2,12 A6.2,6.2 0 1 1 5.8,12 Z M18.2,12 L20.6,12 M16.38,16.38 L18.08,18.08 M12,18.2 L12,20.6 M7.62,16.38 L5.92,18.08 M5.8,12 L3.4,12 M7.62,7.62 L5.92,5.92 M12,5.8 L12,3.4 M16.38,7.62 L18.08,5.92",
        ["menu-brush"]="M14,4 L20,10 L11,19 L5,13 L14,4 M5,13 L3,21 L11,19",
        ["menu-link"]="M10,8 H8 A4,4 0 0 0 8,16 H10 M14,8 H16 A4,4 0 0 1 16,16 H14 M9,12 H15",
        ["menu-move"]="M4,12 L20,12 M8,8 L4,12 L8,16 M16,8 L20,12 L16,16",
        ["menu-group"]="M5,3 H8 A2,2 0 0 1 10,5 V8 A2,2 0 0 1 8,10 H5 A2,2 0 0 1 3,8 V5 A2,2 0 0 1 5,3 Z M16,3 H19 A2,2 0 0 1 21,5 V8 A2,2 0 0 1 19,10 H16 A2,2 0 0 1 14,8 V5 A2,2 0 0 1 16,3 Z M5,14 H8 A2,2 0 0 1 10,16 V19 A2,2 0 0 1 8,21 H5 A2,2 0 0 1 3,19 V16 A2,2 0 0 1 5,14 Z M16,14 H19 A2,2 0 0 1 21,16 V19 A2,2 0 0 1 19,21 H16 A2,2 0 0 1 14,19 V16 A2,2 0 0 1 16,14 Z",
        ["menu-reveal"]="M3,7 L3,18 L21,18 L21,8.5 L11.5,8.5 L9.5,6 L3,6 L3,7 M10,13 L15,13 M13,11 L15,13 L13,15",
        ["menu-plus"]="M12,5 L12,19 M5,12 L19,12",
        ["menu-library"]="M6,4 H8.5 A2,2 0 0 1 10.5,6 V8.5 A2,2 0 0 1 8.5,10.5 H6 A2,2 0 0 1 4,8.5 V6 A2,2 0 0 1 6,4 Z M15.5,4 H18 A2,2 0 0 1 20,6 V8.5 A2,2 0 0 1 18,10.5 H15.5 A2,2 0 0 1 13.5,8.5 V6 A2,2 0 0 1 15.5,4 Z M6,13.5 H8.5 A2,2 0 0 1 10.5,15.5 V18 A2,2 0 0 1 8.5,20 H6 A2,2 0 0 1 4,18 V15.5 A2,2 0 0 1 6,13.5 Z M16.75,14 L16.75,19.5 M14,16.75 L19.5,16.75",
        ["menu-layout"]="M5,5 H19 A2,2 0 0 1 21,7 V17 A2,2 0 0 1 19,19 H5 A2,2 0 0 1 3,17 V7 A2,2 0 0 1 5,5 Z M9,5 L9,19",
        ["menu-maybi"]="M3,12 A9,9 0 1 1 21,12 A9,9 0 1 1 3,12 Z M8,15 L8,9 L12,13 L16,9 L16,15",
        ["menu-eye"]="M3.54,8.92 A9,9 0 0 1 20.46,8.92 M20.46,15.08 A9,9 0 0 1 3.54,15.08 M9,12 A3,3 0 1 1 15,12 A3,3 0 1 1 9,12 Z",
        ["menu-image"]="M5,4 H19 A2,2 0 0 1 21,6 V18 A2,2 0 0 1 19,20 H5 A2,2 0 0 1 3,18 V6 A2,2 0 0 1 5,4 Z M3,16 L8,11 L13,16 M12,15 L15,12 L21,18",
        ["menu-search"]="M4,11 A7,7 0 1 1 18,11 A7,7 0 1 1 4,11 Z M16,16 L21,21",
        ["menu-undo"]="M8,5 L4,9 L8,13 M4,9 H15 A5,5 0 0 1 15,19 H9",
        ["menu-trash"]="M4,7 L20,7 M10,4 L14,4 M6,7 L7,20 L17,20 L18,7 M10,11 L10,16 M14,11 L14,16",
        ["menu-island"]="M7,6 H17 A3.5,3.5 0 0 1 17,13 H7 A3.5,3.5 0 0 1 7,6 Z M4,18 H20 M7,15.5 L4,18 7,20.5 M17,15.5 L20,18 17,20.5",
        ["menu-dock"]="M5,11 H19 A2,2 0 0 1 21,13 V17 A2,2 0 0 1 19,19 H5 A2,2 0 0 1 3,17 V13 A2,2 0 0 1 5,11 Z M7,15 L7.01,15 M12,15 L12.01,15 M17,15 L17.01,15",
        ["menu-capsule"]="M7,8 H17 A4,4 0 0 1 17,16 H7 A4,4 0 0 1 7,8 Z M8,12 L11,12 M15,12 L16,12",
        // Filled media glyphs.
        ["menu-sound"]="M4,9.5 V14.5 H7.5 L12,18.5 V5.5 L7.5,9.5 Z M16,9 Q18,12 16,15 M18.8,6.5 Q22.8,12 18.8,17.5",
        ["media-play"]="M8,5 L19,12 8,19 Z",
        ["media-pause"]="M7,5 H10.5 V19 H7 Z M13.5,5 H17 V19 H13.5 Z",
        ["media-next"]="M5,6 L14,12 5,18 Z M16,6 H18.5 V18 H16 Z",
        ["media-previous"]="M19,6 L10,12 19,18 Z M5.5,6 H8 V18 H5.5 Z",
    };
    private static readonly Dictionary<string,Geometry> geometries=new(StringComparer.Ordinal);
    internal static FrameworkElement Glyph(string name,double size,string brush="DockMenuInk2")
    {
        if(!geometries.TryGetValue(name,out var geometry)){geometry=Geometry.Parse(glyphs[name]);geometry.Freeze();geometries[name]=geometry;}
        var path=new ShapePath{Data=geometry};
        if(name.StartsWith("media-",StringComparison.Ordinal))path.SetResourceReference(Shape.FillProperty,brush);
        else
        {
            path.StrokeThickness=2.5;path.StrokeStartLineCap=path.StrokeEndLineCap=PenLineCap.Round;path.StrokeLineJoin=PenLineJoin.Round;
            path.SetResourceReference(Shape.StrokeProperty,brush);
        }
        return new Viewbox{Width=size,Height=size,Stretch=Stretch.Uniform,Child=new Canvas{Width=24,Height=24,Children={path}},IsHitTestVisible=false};
    }

    // Where the menu window goes next to its dock icon, in device pixels from
    // the icon's top left: inward from the dock edge, flipped when it does
    // not fit, with the shadow room outside the icon.
    internal static CustomPopupPlacement[] Place(Size popup,Size target,string edge,DpiScale dpi)
    {
        var s=MayDockMenuShadow.Space;double l=s.Left*dpi.DpiScaleX,t=s.Top*dpi.DpiScaleY,r=s.Right*dpi.DpiScaleX,b=s.Bottom*dpi.DpiScaleY;
        var above=new CustomPopupPlacement(new Point(-l,-(popup.Height-b)),PopupPrimaryAxis.Horizontal);
        var below=new CustomPopupPlacement(new Point(-l,target.Height-t),PopupPrimaryAxis.Horizontal);
        var right=new CustomPopupPlacement(new Point(target.Width-l,-t),PopupPrimaryAxis.Vertical);
        var left=new CustomPopupPlacement(new Point(-(popup.Width-r),-t),PopupPrimaryAxis.Vertical);
        return edge switch{"Top"=>[below,above],"Left"=>[right,left],"Right"=>[left,right],_=>[above,below]};
    }

    // ---------- building blocks ----------
    internal static ContextMenu Menu(double width=Width)
    {
        var menu=new ContextMenu();ContextMenuMaterial.SetDock(menu,true);menu.Style=Get("MayDockMenu");
        if(width!=Width)menu.Width=width+MayDockMenuShadow.Space.Left+MayDockMenuShadow.Space.Right;return menu;
    }
    // The approved dock, Start and window mockups are set in Manrope; the island, its capsules and notices in Inter.
    internal static readonly System.Windows.Media.FontFamily CardFont=new(new Uri("pack://application:,,,/"),"./Assets/Fonts/#Manrope, Segoe UI Variable Display, Segoe UI");
    // A card is one block: only a hidden scroll bar gives its gutter back to the card.
    internal static ContextMenu CardMenu()
    {
        var menu=Menu();ScrollViewer.SetVerticalScrollBarVisibility(menu,ScrollBarVisibility.Hidden);menu.FontFamily=CardFont;return menu;
    }
    // The corners of a menu, and of a submenu when its row carries them.
    internal static void Corners(ResourceDictionary resources,double radius)
    {
        resources["DockMenuRounding"]=radius;resources["DockMenuRadius"]=new CornerRadius(radius);resources["DockMenuTopRadius"]=new CornerRadius(radius,radius,0,0);
    }
    private static TextBlock Label(string text)=>new(){Text=text,TextTrimming=TextTrimming.CharacterEllipsis};
    private static void Dock(MenuItem item){ContextMenuMaterial.SetDock(item,true);item.Style=Get("MayDockMenuItem");}
    internal static MenuItem Row(string glyph,string text,Action? action=null,string iconBrush="DockMenuInk2",bool danger=false)
    {
        var item=new MenuItem{Header=Label(text),Icon=Glyph(glyph,16,danger?"DockMenuDanger":iconBrush)};Dock(item);
        if(danger)item.SetResourceReference(Control.ForegroundProperty,"DockMenuDanger");
        if(action!=null)item.Click+=(_,e)=>{if(ReferenceEquals(e.OriginalSource,item))action();};
        return item;
    }
    internal static MenuItem Sub(string glyph,string text)=>Row(glyph,text);
    internal static MenuItem Toggle(string glyph,string text,bool value,Action<bool> changed)
    {
        var item=Row(glyph,text);item.IsCheckable=true;item.IsChecked=value;item.Click+=(_,_)=>changed(item.IsChecked);return item;
    }
    internal static MenuItem WindowRow(string title,bool active,Action select)
    {
        var item=Row("menu-window",string.IsNullOrWhiteSpace(title)?Localization.Text("Untitled window"):title,select);
        item.Height=32;item.ToolTip=title;if(item.Icon is FrameworkElement icon)icon.Width=icon.Height=14;
        if(active)item.Tag="MayDockActive";return item;
    }
    internal static MenuItem Caption(string text)=>new(){Header=text,Style=Get("MayDockMenuCaption")};
    internal static Separator Line()=>new(){Style=Get("MayDockMenuSeparator")};
    internal static MenuItem Header(string title,string status,Task<BitmapSource?>? icon,string fallbackGlyph="menu-window")
    {
        var item=new MenuItem{Style=Get("MayDockMenuBlock"),Height=52,IsHitTestVisible=false};ContextMenuMaterial.SetDock(item,true);
        var grid=new Grid();
        var tile=new Border{Width=30,Height=30,CornerRadius=new CornerRadius(7),Margin=new Thickness(14,11,0,0),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
        var image=new Image{Width=30,Height=30,Stretch=Stretch.Uniform};RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        if(icon==null){tile.SetResourceReference(Border.BackgroundProperty,"DockMenuCard");tile.Child=Glyph(fallbackGlyph,16);}
        else{tile.Child=image;Fill(image,tile,icon,fallbackGlyph);}
        grid.Children.Add(tile);
        var name=new TextBlock{Text=title,FontSize=14.5,FontWeight=FontWeights.SemiBold,Margin=new Thickness(54,8,14,0),VerticalAlignment=VerticalAlignment.Top,TextTrimming=TextTrimming.CharacterEllipsis};
        name.SetResourceReference(TextBlock.ForegroundProperty,"DockMenuInk");grid.Children.Add(name);
        var line=new TextBlock{Text=status,FontSize=12,Margin=new Thickness(54,28,14,0),VerticalAlignment=VerticalAlignment.Top,TextTrimming=TextTrimming.CharacterEllipsis};
        line.SetResourceReference(TextBlock.ForegroundProperty,"DockMenuMuted");grid.Children.Add(line);
        item.Header=grid;return item;
    }
    private static async void Fill(Image image,Border tile,Task<BitmapSource?> icon,string fallbackGlyph)
    {
        try{if(await icon is {} source){image.Source=source;return;}}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or COMException or ArgumentException or NotSupportedException or InvalidOperationException){}
        tile.SetResourceReference(Border.BackgroundProperty,"DockMenuCard");tile.Child=Glyph(fallbackGlyph,16);
    }

    // Applies the dock look to rows made by shared helpers (Position, MayStage
    // rules, app folders) so every level of the menu matches.
    internal static T Restyle<T>(T item,string glyph,string text) where T:MenuItem
    {
        item.Header=Label(text);item.Icon=Glyph(glyph,16);Dock(item);Adopt(item);return item;
    }
    internal static void Adopt(ItemsControl parent)
    {
        foreach(object child in parent.Items)
        {
            if(child is Separator separator){separator.Style=Get("MayDockMenuSeparator");continue;}
            if(child is not MenuItem item)continue;
            if(item.Style==null){Dock(item);if(item.Header is string text)item.Header=Label(text);}
            Adopt(item);
        }
    }
    internal static void TrimSeparators(ItemsControl menu)
    {
        while(menu.Items.Count>0&&menu.Items[menu.Items.Count-1] is Separator)menu.Items.RemoveAt(menu.Items.Count-1);
        for(int i=menu.Items.Count-1;i>0;i--)if(menu.Items[i] is Separator&&menu.Items[i-1] is Separator)menu.Items.RemoveAt(i);
    }

    // ---------- cards inside the menu surface (approved mockups dk-group, dk-trash) ----------
    // A pressable tile: hover light, mouse, Enter and Space. The menu keeps
    // its own mouse capture, so the press is taken here and goes no further.
    internal static Border Tile(FrameworkElement content,string name,Action press,double radius=10,string rest="")
    {
        var tile=new Border{CornerRadius=new CornerRadius(radius),Child=content,Cursor=Cursors.Hand,Focusable=true,FocusVisualStyle=null};
        void Fill(bool lit){if(lit)tile.SetResourceReference(Border.BackgroundProperty,rest==""?"DockMenuHover":"DockMenuCardLine");else if(rest!="")tile.SetResourceReference(Border.BackgroundProperty,rest);else tile.Background=Brushes.Transparent;}
        void Light()=>Fill(tile.IsEnabled&&(tile.IsMouseOver||tile.IsKeyboardFocused));
        Fill(false);UI.Named(tile,name);
        tile.MouseEnter+=(_,_)=>Light();tile.MouseLeave+=(_,_)=>Light();tile.GotKeyboardFocus+=(_,_)=>Light();tile.LostKeyboardFocus+=(_,_)=>Light();
        tile.IsEnabledChanged+=(_,_)=>{tile.Opacity=tile.IsEnabled?1:.4;Light();};
        tile.MouseLeftButtonDown+=(_,e)=>e.Handled=true;
        tile.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;if(tile.IsEnabled)press();};
        tile.KeyDown+=(_,e)=>{if(e.Key is Key.Enter or Key.Space&&tile.IsEnabled){e.Handled=true;press();}};
        return tile;
    }
    internal static Border TextButton(string text,Action press,bool danger=false)
    {
        var label=new TextBlock{Text=text,FontSize=12.5,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,12,1),TextTrimming=TextTrimming.CharacterEllipsis};
        label.SetResourceReference(TextBlock.ForegroundProperty,danger?"DockMenuDanger":"DockMenuInk");
        var button=Tile(label,text,press,rest:"DockMenuCard");button.Height=34;button.BorderThickness=new Thickness(.8);
        button.SetResourceReference(Border.BorderBrushProperty,danger?"DockMenuDangerLine":"DockMenuCardLine");
        if(danger)
        {
            // Red stays red under the pointer.
            void Red()=>button.SetResourceReference(Border.BackgroundProperty,"DockMenuDangerFill");
            Red();button.MouseEnter+=(_,_)=>Red();button.MouseLeave+=(_,_)=>Red();button.GotKeyboardFocus+=(_,_)=>Red();button.LostKeyboardFocus+=(_,_)=>Red();button.IsEnabledChanged+=(_,_)=>Red();
        }
        return button;
    }
    internal static MenuItem Block(FrameworkElement content)
    {
        var item=new MenuItem{Style=Get("MayDockMenuBlock"),Header=content};ContextMenuMaterial.SetDock(item,true);return item;
    }

    // ---------- words ----------
    internal static string BinSummary(long bytes,long count)
    {
        if(count<=0)return Localization.Text("Empty");
        string files=Localization.Language!="ru"?count==1?Localization.Text("1 file"):Localization.Format("{0} files",count)
            :Localization.Format(Plural((int)(count%100)) switch{0=>"{0} file (one)",1=>"{0} files (few)",_=>"{0} files"},count);
        return ProgressText.Bytes(bytes)+", "+files;
    }
    internal static string WindowCount(int count)
    {
        if(Localization.Language!="ru")return count==1?Localization.Text("1 window"):Localization.Format("{0} windows",count);
        return Localization.Format(Plural(count) switch{0=>"{0} window (one)",1=>"{0} windows (few)",_=>"{0} windows"},count);
    }
    internal static string CloseWindows(int count)
    {
        if(count==1)return Localization.Text("Close window");
        if(Localization.Language!="ru")return Localization.Format("Close {0} windows",count);
        return Localization.Format(Plural(count) switch{0=>"Close {0} window (one)",1=>"Close {0} windows (few)",_=>"Close {0} windows"},count);
    }
    // Russian plural forms: 0 = 1, 21, 31…; 1 = 2–4, 22–24…; 2 = the rest.
    private static int Plural(int n){int d=n%10,h=n%100;return d==1&&h!=11?0:d is >=2 and <=4&&(h<12||h>14)?1:2;}

    // ---------- browsers and Explorer ----------
    internal sealed record Browser(string Executable,string NewWindow,string? Private);
    internal static Browser? BrowserFor(string? executable)
    {
        if(string.IsNullOrWhiteSpace(executable))return null;
        string file=IOPath.GetFileName(executable).ToLowerInvariant();
        return file switch
        {
            "firefox.exe"=>new(executable,"-new-window","-private-window"),
            "chrome.exe" or "brave.exe" or "vivaldi.exe" or "chromium.exe"=>new(executable,"--new-window","--incognito"),
            "msedge.exe"=>new(executable,"--new-window","--inprivate"),
            "opera.exe"=>new(executable,"--new-window","--private"),
            "browser.exe" when executable.Contains("Yandex",StringComparison.OrdinalIgnoreCase)=>new(executable,"--new-window","--incognito"),
            _=>null
        };
    }
    internal static bool Launch(string executable,string argument)
    {
        try{var start=new ProcessStartInfo(executable){UseShellExecute=false,WorkingDirectory=IOPath.GetDirectoryName(executable)??""};start.ArgumentList.Add(argument);Process.Start(start)?.Dispose();return true;}
        catch(Exception ex)when(ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException){return false;}
    }
    internal static bool IsExplorer(Shortcut shortcut,string? executable)
        =>string.Equals(IOPath.GetFileName(executable),"explorer.exe",StringComparison.OrdinalIgnoreCase)
        ||string.Equals(shortcut.AppId,"Microsoft.Windows.Explorer",StringComparison.OrdinalIgnoreCase)
        ||string.Equals(IOPath.GetFileName(Environment.ExpandEnvironmentVariables(shortcut.Target)),"explorer.exe",StringComparison.OrdinalIgnoreCase);

    // ---------- media card ----------
    internal sealed class MediaView
    {
        internal string Title="",Artist="";internal ImageSource? Cover;internal bool Playing,CanPrevious,CanNext,CanToggle;
        internal Action? Previous,Toggle,Next;
        internal event Action? Changed;internal void Raise()=>Changed?.Invoke();
        internal Action? Attach,Detach;
    }
    internal static MediaView? MediaFor(Shortcut shortcut,IEnumerable<DockWindow> windows,bool browser)
    {
        var sessions=App.Current?.Media?.Sessions;if(sessions==null||sessions.Count==0)return null;
        var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? id){if(!string.IsNullOrWhiteSpace(id))ids.Add(id);}
        void AddExe(string? path){if(string.IsNullOrWhiteSpace(path)||!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return;Add(IOPath.GetFileName(path));Add(IOPath.GetFileNameWithoutExtension(path));}
        Add(shortcut.AppId);AddExe(Environment.ExpandEnvironmentVariables(shortcut.Target));
        foreach(var window in windows){Add(window.AppId);AddExe(window.Path);}
        foreach(var session in sessions.ToArray())
        {
            string id;try{id=session.SourceAppUserModelId;}catch(COMException){continue;}
            if(!ids.Contains(id)&&!ids.Contains(IOPath.GetFileNameWithoutExtension(id)))continue;
            // A browser shows the card only while something plays in it.
            if(browser&&!SessionPlaying(session))continue;
            return View(session);
        }
        return null;
    }
    private static bool SessionPlaying(GlobalSystemMediaTransportControlsSession session)
    {
        try{return session.GetPlaybackInfo()?.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;}
        catch(COMException){return false;}
    }
    private static MediaView View(GlobalSystemMediaTransportControlsSession session)
    {
        var view=new MediaView();var dispatcher=System.Windows.Threading.Dispatcher.CurrentDispatcher;
        void ReadPlayback()
        {
            try
            {
                var info=session.GetPlaybackInfo();var controls=info?.Controls;
                view.Playing=info?.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                view.CanToggle=controls==null||controls.IsPlayPauseToggleEnabled||controls.IsPlayEnabled||controls.IsPauseEnabled;
                view.CanNext=controls?.IsNextEnabled!=false;view.CanPrevious=controls?.IsPreviousEnabled!=false;
            }
            catch(COMException){}
        }
        async void ReadProperties()
        {
            try
            {
                var p=await session.TryGetMediaPropertiesAsync();if(p==null)return;
                view.Title=string.IsNullOrWhiteSpace(p.Title)?Localization.Text("Untitled media"):p.Title;view.Artist=p.Artist??"";
                if(p.Thumbnail!=null)
                {
                    using var stream=await p.Thumbnail.OpenReadAsync();
                    if(stream.Size>0&&stream.Size<=10*1024*1024)
                    {
                        using var managed=stream.AsStreamForRead();
                        var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=96;bitmap.StreamSource=managed;bitmap.EndInit();
                        view.Cover=DisplayThumbnail.Detach(bitmap);
                    }
                }
                view.Raise();
            }
            catch(Exception ex)when(ex is COMException or IOException or NotSupportedException or ArgumentException or InvalidOperationException){view.Raise();}
        }
        void Playback(GlobalSystemMediaTransportControlsSession sender,PlaybackInfoChangedEventArgs args)=>dispatcher.BeginInvoke(()=>{ReadPlayback();view.Raise();});
        void Properties(GlobalSystemMediaTransportControlsSession sender,MediaPropertiesChangedEventArgs args)=>dispatcher.BeginInvoke(()=>ReadProperties());
        view.Attach=()=>{try{session.PlaybackInfoChanged+=Playback;session.MediaPropertiesChanged+=Properties;}catch(COMException){}};
        view.Detach=()=>{try{session.PlaybackInfoChanged-=Playback;session.MediaPropertiesChanged-=Properties;}catch(COMException){}};
        static void Run(Func<Windows.Foundation.IAsyncOperation<bool>> command){try{_=command();}catch(COMException){}}
        view.Previous=()=>Run(session.TrySkipPreviousAsync);view.Next=()=>Run(session.TrySkipNextAsync);view.Toggle=()=>Run(session.TryTogglePlayPauseAsync);
        ReadPlayback();ReadProperties();return view;
    }
    internal static MenuItem MediaCard(MediaView media)
    {
        var item=new MenuItem{Style=Get("MayDockMenuBlock"),Height=64};ContextMenuMaterial.SetDock(item,true);
        var card=new Border{Margin=new Thickness(10,4,10,4),CornerRadius=new CornerRadius(12),BorderThickness=new Thickness(.7)};
        card.SetResourceReference(Border.BackgroundProperty,"DockMenuCard");card.SetResourceReference(Border.BorderBrushProperty,"DockMenuCardLine");
        var grid=new Grid();card.Child=grid;
        var cover=new Border{Width=40,Height=40,CornerRadius=new CornerRadius(8),Margin=new Thickness(8,7.3,0,0),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
        var title=new TextBlock{FontSize=13,FontWeight=FontWeights.Medium,Margin=new Thickness(58,7,92,0),VerticalAlignment=VerticalAlignment.Top,TextTrimming=TextTrimming.CharacterEllipsis};
        var artist=new TextBlock{FontSize=12,Margin=new Thickness(58,26,92,0),VerticalAlignment=VerticalAlignment.Top,TextTrimming=TextTrimming.CharacterEllipsis};
        title.SetResourceReference(TextBlock.ForegroundProperty,"DockMenuInk");artist.SetResourceReference(TextBlock.ForegroundProperty,"DockMenuMuted");
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,9,0)};
        var previous=MediaButton("media-previous",16,()=>media.Previous?.Invoke(),Localization.Text("Previous track"));
        var toggle=MediaButton("media-pause",17,()=>media.Toggle?.Invoke(),Localization.Text("Play or pause"));
        var next=MediaButton("media-next",16,()=>media.Next?.Invoke(),Localization.Text("Next track"));
        buttons.Children.Add(previous);buttons.Children.Add(toggle);buttons.Children.Add(next);
        grid.Children.Add(cover);grid.Children.Add(title);grid.Children.Add(artist);grid.Children.Add(buttons);
        void Show()
        {
            title.Text=media.Title;artist.Text=media.Artist;title.ToolTip=media.Title;
            if(media.Cover!=null){cover.Background=new ImageBrush(media.Cover){Stretch=Stretch.UniformToFill};cover.Child=null;}
            else{cover.SetResourceReference(Border.BackgroundProperty,"DockMenuCardLine");cover.Child??=Glyph("media-play",16,"DockMenuMuted");}
            toggle.Child=Glyph(media.Playing?"media-pause":"media-play",media.Playing?17:16,"DockMenuInk");
            previous.IsEnabled=media.CanPrevious;next.IsEnabled=media.CanNext;toggle.IsEnabled=media.CanToggle;
            previous.Opacity=media.CanPrevious?1:.4;next.Opacity=media.CanNext?1:.4;toggle.Opacity=media.CanToggle?1:.4;
        }
        media.Changed+=Show;Show();
        item.Loaded+=(_,_)=>media.Attach?.Invoke();item.Unloaded+=(_,_)=>media.Detach?.Invoke();
        item.Header=card;return item;
    }
    private static Border MediaButton(string glyph,double size,Action press,string tip)
    {
        var button=new Border{Width=26,Height=26,CornerRadius=new CornerRadius(13),Background=Brushes.Transparent,Child=Glyph(glyph,size,"DockMenuInk"),ToolTip=tip,Cursor=Cursors.Hand};
        button.MouseEnter+=(_,_)=>button.SetResourceReference(Border.BackgroundProperty,"DockMenuHover");
        button.MouseLeave+=(_,_)=>button.Background=Brushes.Transparent;
        button.MouseLeftButtonDown+=(_,e)=>e.Handled=true;
        button.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;if(button.IsEnabled)press();};
        return button;
    }
}
