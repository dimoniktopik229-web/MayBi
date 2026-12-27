using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MayBi;

// The Settings sidebar: a field that finds a page as you type, the few top-level places, and
// folding groups whose pages hang from a thin guide line. Every row shares one template, so
// hover, the selected plate and the accent bar read the same in dark, light, glass and
// high-contrast modes. The sidebar paints itself (it is preserved from the window repaint).
public sealed partial class SettingsWindow
{
    private const string SidebarHoverTag="nav-hover",SidebarSelectionTag="nav-selection",SidebarTileTag="nav-tile",SidebarLineTag="nav-line";

    private sealed record SidebarGroup(string Key,StackPanel Block,Button Heading,Border Frame,StackPanel Rows,Border Guide,
        Border Tile,TextBlock Title,Border Badge,TextBlock Count,Path Arrow,RotateTransform Turn);
    private sealed record SidebarEntry(string Id,Button Row,string? Group,string Haystack);
    private readonly record struct SidebarInk(Brush Hover,Brush Selected,Brush SelectedLine,Brush Tile,Brush TileSelected,
        Brush Guide,Brush Badge,Brush Field,Brush FieldLine);

    private readonly Dictionary<string,SidebarGroup> sidebarGroups=new(StringComparer.Ordinal);
    private readonly List<SidebarEntry> sidebarEntries=new();
    private readonly HashSet<string> collapsedGroups=new(StringComparer.Ordinal);
    private readonly HashSet<string> knownGroups=new(StringComparer.Ordinal);
    private StackPanel? sidebarPanel;
    private TextBox? sidebarFilter;
    private Border? sidebarFilterFrame;
    private TextBlock? sidebarFilterHint,sidebarEmpty;
    private FrameworkElement? sidebarFilterGlyph;
    private bool SidebarFiltering=>!string.IsNullOrWhiteSpace(sidebarFilter?.Text);

    // Parsed on first use (on the UI thread), not when the type initializes.
    private static ControlTemplate? sidebarRowTemplate;
    private static ControlTemplate SidebarRowTemplate=>sidebarRowTemplate??=(ControlTemplate)XamlReader.Parse("""
    <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Button">
      <Border Background="Transparent" Padding="{TemplateBinding Padding}">
        <ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="{TemplateBinding VerticalContentAlignment}" RecognizesAccessKey="False"/>
      </Border>
      <ControlTemplate.Triggers><Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate>
    """);

    private static SidebarInk SidebarPalette()
    {
        if(Accessibility.HighContrast)
            return new(Brushes.Transparent,SystemColors.HighlightBrush,SystemColors.HighlightBrush,Brushes.Transparent,Brushes.Transparent,
                SystemColors.WindowTextBrush,Brushes.Transparent,SystemColors.WindowBrush,SystemColors.WindowTextBrush);
        return MayFinderAppearance.Light
            ? new(UI.Brush("#0E000000"),UI.Brush("#FFFFFFFF"),UI.Brush("#FFE1DCD5"),UI.Brush("#0C000000"),UI.Brush("#FFEFEBE5"),
                UI.Brush("#1E000000"),UI.Brush("#0F000000"),UI.Brush("#D9FFFFFF"),UI.Brush("#FFDCD7D0"))
            : new(UI.Brush("#10FFFFFF"),UI.Brush("#1EFFFFFF"),UI.Brush("#17FFFFFF"),UI.Brush("#12FFFFFF"),UI.Brush("#28FFFFFF"),
                UI.Brush("#1CFFFFFF"),UI.Brush("#14FFFFFF"),UI.Brush("#12FFFFFF"),UI.Brush("#1FFFFFFF"));
    }

    // The bar follows the person's Settings accent when they chose one; otherwise it stays neutral like the other controls.
    private Brush SidebarAccent()=>Accessibility.HighContrast?SystemColors.HighlightTextBrush:
        SettingsTheme.NeutralAccent;

    // Coloured pictures for the sidebar: a badge for each group and a small scene for each page.
    private static readonly Dictionary<string,ImageSource?> catalogPictures=new(StringComparer.Ordinal);
    private static ImageSource? CatalogPicture(string? name)
    {
        if(string.IsNullOrEmpty(name)||Accessibility.HighContrast)return null;
        if(catalogPictures.TryGetValue(name,out var known))return known;
        ImageSource? found=null;
        try
        {
            var uri=new Uri("pack://application:,,,/Assets/SettingsCatalog/"+name+".png");
            if(System.Windows.Application.GetResourceStream(uri)!=null)
            {
                var bitmap=new BitmapImage();
                bitmap.BeginInit();bitmap.UriSource=uri;bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.EndInit();bitmap.Freeze();
                found=bitmap;
            }
        }
        catch(Exception ex) when(ex is System.IO.IOException or InvalidOperationException or NotSupportedException){found=null;}
        catalogPictures[name]=found;
        return found;
    }

    private static FrameworkElement CatalogImage(ImageSource source,double width,double height)
    {
        var image=new Image{Source=source,Width=width,Height=height,Stretch=Stretch.Uniform,IsHitTestVisible=false,
            VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,SnapsToDevicePixels=true};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        return image;
    }

    private static void ConfigureNavigationButton(Button button,string caption,string image,string fallback,FrameworkElement? ending=null,string? picture=null)
    {
        var ink=SidebarPalette();
        button.Template=SidebarRowTemplate;
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        button.VerticalContentAlignment=VerticalAlignment.Stretch;
        button.Padding=new(0);
        button.Margin=new(0,0,4,2);
        button.MinHeight=36;
        button.Background=Brushes.Transparent;
        button.BorderBrush=Brushes.Transparent;
        button.BorderThickness=new(0);
        button.Tag=new CornerRadius(10);
        // A list should not grow under the pointer; the plate and the bar show the state instead.
        button.RenderTransform=Transform.Identity;
        var hover=new Border{Tag=SidebarHoverTag,CornerRadius=new(10),Background=ink.Hover,Opacity=0,IsHitTestVisible=false};
        var plate=new Border{Tag=SidebarSelectionTag,CornerRadius=new(10),Background=ink.Selected,BorderBrush=ink.SelectedLine,
            BorderThickness=new(1),Opacity=0,IsHitTestVisible=false};
        var bar=new Border{Tag=NavigationAccentTag,Width=3,Height=16,CornerRadius=new(1.5),Margin=new(3,0,0,0),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false,
            Background=Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.Bone,
            RenderTransformOrigin=new(.5,.5),RenderTransform=new ScaleTransform(1,0)};
        var line=new DockPanel{Tag=SidebarLineTag,Margin=new(9,5,10,5),LastChildFill=true};
        if(ending!=null)
        {
            ending.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(ending,Dock.Right);
            line.Children.Add(ending);
        }
        // Mockup v3: a page is a coloured tile with a white glyph; the small scene stays only where no tile is drawn.
        var badge=picture!=null&&picture.StartsWith("page-",StringComparison.Ordinal)?CatalogPicture("tile-"+picture["page-".Length..]):null;
        var art=badge??CatalogPicture(picture);
        bool scene=badge==null&&art!=null&&picture!.StartsWith("page-",StringComparison.Ordinal);
        FrameworkElement glyph=art!=null?CatalogImage(art,scene?46:26,scene?30:26):NavigationGlyph(image,fallback,16);
        glyph.HorizontalAlignment=HorizontalAlignment.Center;
        var tile=new Border{Tag=SidebarTileTag,Width=scene?46:26,Height=scene?30:26,CornerRadius=new(scene?7:8),Background=art!=null?Brushes.Transparent:ink.Tile,Child=glyph,
            Margin=new(0,0,10,0),VerticalAlignment=VerticalAlignment.Center};
        if(scene)button.MinHeight=40;
        DockPanel.SetDock(tile,Dock.Left);
        line.Children.Add(tile);
        var text=UI.Text(caption,14);
        text.VerticalAlignment=VerticalAlignment.Center;
        // A long page name takes a second line instead of losing its end.
        text.TextWrapping=TextWrapping.Wrap;text.LineHeight=17*Accessibility.TextScale;text.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;text.TextTrimming=TextTrimming.CharacterEllipsis;
        text.SetBinding(TextBlock.ForegroundProperty,new Binding(nameof(Control.Foreground)){Source=button});
        text.SetBinding(TextBlock.FontWeightProperty,new Binding(nameof(Control.FontWeight)){Source=button});
        MayFinderAppearance.Preserve(text);
        line.Children.Add(text);
        var row=new Grid();
        row.Children.Add(hover);row.Children.Add(plate);row.Children.Add(bar);row.Children.Add(line);
        button.Content=row;
        HoverWash(button,hover);
        MayFinderAppearance.Preserve(button);
    }

    private static void HoverWash(Button button,Border hover)
    {
        button.MouseEnter+=(_,_)=>Motion.Fade(hover,1,110);
        button.MouseLeave+=(_,_)=>Motion.Fade(hover,0,180);
    }

    private static T? SidebarPart<T>(DependencyObject root,string tag) where T:FrameworkElement
    {
        if(root is T match && Equals(match.Tag,tag))return match;
        object? next=root switch{ContentControl content=>content.Content,Decorator decorator=>decorator.Child,_=>null};
        if(next is DependencyObject single)return SidebarPart<T>(single,tag);
        if(root is Panel panel)
            foreach(UIElement child in panel.Children)
                if(SidebarPart<T>(child,tag) is {} found)return found;
        return null;
    }

    private void SetNavigationSelection(Button button,bool selected)
    {
        var ink=SidebarPalette();
        bool page=SidebarPart<Border>(button,SidebarTileTag) is {} scene&&scene.Width>scene.Height;
        // Mockup kit: every row is Medium; a page inside a group is smaller and quieter until it is the open one.
        button.FontWeight=selected?FontWeights.SemiBold:FontWeights.Medium;
        bool inside=sidebarEntries.Any(entry=>entry.Row==button&&entry.Group!=null);
        if(SidebarPart<DockPanel>(button,SidebarLineTag)?.Children.OfType<TextBlock>().FirstOrDefault() is {} words)words.FontSize=(inside?13.5:14)*Accessibility.TextScale;
        button.Foreground=Accessibility.HighContrast
            ? selected?SystemColors.HighlightTextBrush:SystemColors.WindowTextBrush
            : selected||!inside&&!page?SettingsTheme.Bone:SettingsTheme.Quiet;
        button.Background=Brushes.Transparent;
        button.BorderBrush=Brushes.Transparent;
        if(SidebarPart<Border>(button,SidebarHoverTag) is {} hover)hover.Background=ink.Hover;
        if(SidebarPart<Border>(button,SidebarSelectionTag) is {} plate)
        {
            plate.Background=ink.Selected;plate.BorderBrush=Brushes.Transparent;
            Motion.Fade(plate,selected?1:0,selected?170:130);
        }
        if(SidebarPart<Border>(button,SidebarTileTag) is {} tile)
        {
            tile.Background=Brushes.Transparent;
            // Page thumbnails (the wide tiles) get the accent frame when their page is open.
            tile.BorderThickness=new(tile.Width>tile.Height?1.5:0);
            tile.BorderBrush=selected&&tile.Width>tile.Height?SidebarAccent():Brushes.Transparent;
        }
        if(SidebarPart<Border>(button,NavigationAccentTag) is {} bar)
        {
            bar.Background=SidebarAccent();bar.Opacity=Accessibility.HighContrast?1:0;
            var scale=bar.RenderTransform as ScaleTransform;
            if(scale==null||scale.IsFrozen){scale=new ScaleTransform(1,0);bar.RenderTransformOrigin=new(.5,.5);bar.RenderTransform=scale;}
            Motion.To(scale,ScaleTransform.ScaleYProperty,selected?1:0,selected?240:130);
        }
        MayFinderAppearance.Preserve(button);
    }

    private void StyleNavigationSelection(string selected)
    {
        foreach(var (id,button) in navigationButtons)
        {
            bool active=id==SidebarPlace(selected);
            SetNavigationSelection(button,active);
            AutomationProperties.SetItemStatus(button,active?Localization.Text("Current section"):"");
        }
        RefreshNavigationGroups();
        PaintSidebar();
        // Opening a page from search or a link scrolls its row into the sidebar's view.
        if(navigationButtons.TryGetValue(SidebarPlace(selected),out var chosen))
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>{if(chosen.IsVisible)chosen.BringIntoView();});
    }

    private static (string Image,string Fallback) SidebarGroupIcon(string key)=>key switch
    {
        "WindowsLook"=>("tile-windows-taskbar","nav-panels"),
        "Island"=>("tile-island-expanded","nav-status"),
        "Design"=>("appearance","nav-design"),
        "Desktop"=>("wallpapers","nav-screen"),
        "Sound"=>("audio","mixer"),
        "Windows"=>("application","nav-win"),
        "Tools"=>("desktop-tools","nav-tools"),
        "Assistant"=>("ai","chat"),
        "App"=>("application","nav-settings"),
        _=>("menu","nav-settings")
    };

    private static string SidebarGroupPicture(string key)=>key switch
    {
        "WindowsLook"=>"panels","Design"=>"design","Tools"=>"tools","Assistant"=>"assistant",_=>key.ToLowerInvariant()
    };

    private SidebarGroup SidebarGroupBlock(string key,string label)
    {
        var ink=SidebarPalette();
        var (image,fallback)=SidebarGroupIcon(key);
        var badgeArt=CatalogPicture("group-"+SidebarGroupPicture(key));
        var turn=new RotateTransform(0);
        var arrow=new Path
        {
            Data=Geometry.Parse("M 4,1 L 8,5 4,9"),Width=12,Height=10,Stretch=Stretch.None,
            Stroke=SettingsTheme.Quiet,StrokeThickness=1.5,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,
            VerticalAlignment=VerticalAlignment.Center,Margin=new(6,0,0,0),RenderTransformOrigin=new(.5,.5),RenderTransform=turn
        };
        var count=UI.Text("",10.5,SettingsTheme.Quiet);
        count.TextAlignment=TextAlignment.Center;count.VerticalAlignment=VerticalAlignment.Center;
        var badge=new Border{CornerRadius=new(8),Padding=new(6,1,6,1),MinWidth=20,Background=ink.Badge,Child=count,VerticalAlignment=VerticalAlignment.Center};
        FrameworkElement glyph=badgeArt!=null?CatalogImage(badgeArt,26,26):NavigationGlyph(image,fallback,16);
        glyph.HorizontalAlignment=HorizontalAlignment.Center;
        var tile=new Border{Width=26,Height=26,CornerRadius=new(8),Background=badgeArt!=null?Brushes.Transparent:ink.Tile,Child=glyph,Margin=new(0,0,10,0),VerticalAlignment=VerticalAlignment.Center};
        var title=UI.Caption(label,14,SettingsTheme.Bone);
        title.FontWeight=FontWeights.Medium;title.VerticalAlignment=VerticalAlignment.Center;
        title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
        var line=new DockPanel{Margin=new(9,5,4,5),LastChildFill=true};
        DockPanel.SetDock(arrow,Dock.Right);line.Children.Add(arrow);
        DockPanel.SetDock(badge,Dock.Right);line.Children.Add(badge);
        DockPanel.SetDock(tile,Dock.Left);line.Children.Add(tile);
        line.Children.Add(title);
        var hover=new Border{Tag=SidebarHoverTag,CornerRadius=new(10),Background=ink.Hover,Opacity=0,IsHitTestVisible=false};
        var content=new Grid();content.Children.Add(hover);content.Children.Add(line);
        var heading=UI.CaptionButton(label,()=>ToggleSidebarGroup(key));
        heading.Template=SidebarRowTemplate;heading.Content=content;
        heading.HorizontalContentAlignment=HorizontalAlignment.Stretch;heading.VerticalContentAlignment=VerticalAlignment.Stretch;
        heading.Padding=new(0);heading.Margin=new(0,1,4,1);heading.MinHeight=38;
        heading.Background=Brushes.Transparent;heading.BorderThickness=new(0);heading.Tag=new CornerRadius(10);
        heading.RenderTransform=Transform.Identity;
        HoverWash(heading,hover);
        AutomationProperties.SetName(heading,Localization.Text(label));
        AutomationProperties.SetAutomationId(heading,"sidebar-group:"+key);
        AutomationProperties.SetHeadingLevel(heading,AutomationHeadingLevel.Level2);
        // Pages hang from a guide line drawn under the group's icon.
        var guide=new Border{Width=1,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(21.5,1,0,7),Background=ink.Guide,IsHitTestVisible=false};
        var rows=new StackPanel{Margin=new(30,0,0,4)};
        var host=new Grid();host.Children.Add(guide);host.Children.Add(rows);
        var frame=new Border{Child=host};
        var block=new StackPanel();block.Children.Add(heading);block.Children.Add(frame);
        // Every group starts folded; only the person unfolds one.
        if(knownGroups.Add(key))collapsedGroups.Add(key);
        var group=new SidebarGroup(key,block,heading,frame,rows,guide,tile,title,badge,count,arrow,turn);
        sidebarGroups[key]=group;
        return group;
    }

    private void ToggleSidebarGroup(string key)
    {
        if(SidebarFiltering)return;
        bool opening=collapsedGroups.Remove(key);
        if(!opening)collapsedGroups.Add(key);
        else foreach(var other in sidebarGroups.Keys)if(other!=key)collapsedGroups.Add(other);
        RefreshNavigationGroups();
        if(opening && sidebarGroups.TryGetValue(key,out var group))
        {
            Motion.Enter(group.Frame,-6);
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>{if(group.Frame.IsVisible)group.Frame.BringIntoView();});
        }
    }

    private void RefreshNavigationGroups()
    {
        if(sidebarPanel==null)return;
        if(SidebarFiltering){ApplySidebarFilter();return;}
        if(sidebarEmpty!=null)sidebarEmpty.Visibility=Visibility.Collapsed;
        foreach(var entry in sidebarEntries.Where(e=>e.Group==null))entry.Row.Visibility=Visibility.Visible;
        foreach(var group in sidebarGroups.Values)
        {
            group.Block.Visibility=Visibility.Visible;
            // A folded group still shows the page that is open.
            bool folded=collapsedGroups.Contains(group.Key),any=false;
            foreach(var entry in sidebarEntries.Where(e=>e.Group==group.Key))
            {
                bool show=!folded||entry.Id==SidebarPlace(current);
                entry.Row.Visibility=show?Visibility.Visible:Visibility.Collapsed;
                any|=show;
            }
            group.Frame.Visibility=any?Visibility.Visible:Visibility.Collapsed;
        }
        PaintNavigationGroups();
    }

    private void PaintNavigationGroups()
    {
        bool filtering=SidebarFiltering;
        foreach(var group in sidebarGroups.Values)
        {
            bool folded=!filtering && collapsedGroups.Contains(group.Key);
            Motion.To(group.Turn,RotateTransform.AngleProperty,folded?0:90,200);
            AutomationProperties.SetItemStatus(group.Heading,Localization.Text(folded?"Collapsed":"Expanded"));
        }
    }

    private void PaintSidebar()
    {
        var ink=SidebarPalette();
        var text=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Bone;
        if(sidebarFilterFrame!=null)
        {
            sidebarFilterFrame.Background=ink.Field;
            sidebarFilterFrame.BorderBrush=sidebarFilter?.IsKeyboardFocusWithin==true?SettingsTheme.Quiet:ink.FieldLine;
        }
        if(sidebarFilterHint!=null)sidebarFilterHint.Foreground=SettingsTheme.Quiet;
        if(sidebarFilterGlyph!=null)TintGlyph(sidebarFilterGlyph,SettingsTheme.Quiet);
        if(sidebarEmpty!=null)sidebarEmpty.Foreground=SettingsTheme.Quiet;
        foreach(var group in sidebarGroups.Values)
        {
            bool holds=sidebarEntries.Any(e=>e.Group==group.Key&&e.Id==SidebarPlace(current));
            group.Title.Foreground=text;
            group.Count.Foreground=SettingsTheme.Quiet;
            group.Badge.Background=ink.Badge;
            group.Tile.Background=Brushes.Transparent;group.Badge.Visibility=Visibility.Collapsed;
            group.Guide.Background=ink.Guide;
            group.Arrow.Stroke=SettingsTheme.Quiet;
            group.Heading.Foreground=holds?SidebarAccent():text;
            if(SidebarPart<Border>(group.Heading,SidebarHoverTag) is {} hover)hover.Background=ink.Hover;
        }
    }

    private static void TintGlyph(FrameworkElement glyph,Brush brush)
    {
        IEnumerable<Shape> shapes=glyph switch
        {
            Viewbox {Child:Canvas canvas}=>canvas.Children.OfType<Shape>(),
            Viewbox {Child:Shape inner}=>new[]{inner},
            Shape shape=>new[]{shape},
            _=>Enumerable.Empty<Shape>()
        };
        foreach(var shape in shapes)
        {
            if(shape.Stroke!=null)shape.Stroke=brush;
            else if(shape.Fill!=null)shape.Fill=brush;
        }
    }

    private TextBlock SidebarEmptyNote()
    {
        var note=UI.Caption("Nothing found",12,SettingsTheme.Quiet);
        note.Margin=new(12,2,8,10);note.TextWrapping=TextWrapping.Wrap;note.Visibility=Visibility.Collapsed;
        Accessibility.Live(note);
        sidebarEmpty=note;
        return note;
    }

    private Border SidebarFilterField()
    {
        var ink=SidebarPalette();
        var filter=UI.Input("Find a section","");
        filter.Background=Brushes.Transparent;filter.BorderThickness=new(0);filter.Margin=new(0);filter.Padding=new(0,6,0,6);filter.MinHeight=32;filter.FontSize=12.5;
        filter.ToolTip=Localization.Text("Find a section");
        sidebarFilter=filter;
        var row=new DockPanel();
        var glyph=Icons.Create("search",14,SettingsTheme.Quiet);
        glyph.Margin=new(0,0,8,0);glyph.VerticalAlignment=VerticalAlignment.Center;
        sidebarFilterGlyph=glyph;
        DockPanel.SetDock(glyph,Dock.Left);row.Children.Add(glyph);
        var clear=UI.CaptionButton("Clear search",()=>{filter.Clear();filter.Focus();});
        clear.Template=SidebarRowTemplate;clear.Content=Icons.Create("x",11,SettingsTheme.Quiet);
        clear.Width=22;clear.Height=22;clear.MinHeight=22;clear.Padding=new(0);clear.Margin=new(4,0,0,0);
        clear.HorizontalContentAlignment=HorizontalAlignment.Center;clear.VerticalContentAlignment=VerticalAlignment.Center;
        clear.ToolTip=Localization.Text("Clear search");clear.Visibility=Visibility.Collapsed;
        DockPanel.SetDock(clear,Dock.Right);row.Children.Add(clear);
        var host=new Grid();host.Children.Add(filter);
        var hint=UI.Caption("Find a section",12.5,SettingsTheme.Quiet);
        hint.IsHitTestVisible=false;hint.VerticalAlignment=VerticalAlignment.Center;hint.TextWrapping=TextWrapping.NoWrap;hint.TextTrimming=TextTrimming.CharacterEllipsis;
        sidebarFilterHint=hint;
        host.Children.Add(hint);row.Children.Add(host);
        var frame=new Border{Child=row,Background=ink.Field,BorderBrush=ink.FieldLine,BorderThickness=new(1),CornerRadius=new(10),Padding=new(10,0,5,0),Margin=new(0,2,4,10)};
        sidebarFilterFrame=frame;
        filter.TextChanged+=(_,_)=>
        {
            bool empty=filter.Text.Length==0;
            hint.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
            clear.Visibility=empty?Visibility.Collapsed:Visibility.Visible;
            RefreshNavigationGroups();
        };
        filter.GotKeyboardFocus+=(_,_)=>frame.BorderBrush=SettingsTheme.Quiet;
        filter.LostKeyboardFocus+=(_,_)=>frame.BorderBrush=SidebarPalette().FieldLine;
        filter.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key==Key.Escape && filter.Text.Length>0){filter.Clear();e.Handled=true;}
            else if(e.Key==Key.Down && SidebarRows().FirstOrDefault() is {} first){first.Focus();e.Handled=true;}
            else if(e.Key==Key.Enter && SidebarFiltering && sidebarEntries.FirstOrDefault(entry=>entry.Row.Visibility==Visibility.Visible) is {} match)
            {
                match.Row.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;
            }
        };
        return frame;
    }

    private static string SidebarText(string text)=>text.ToLowerInvariant().Replace('ё','е');

    private void RegisterSidebarRow(string id,Button row,string? group)
    {
        var words=new List<string>{AutomationProperties.GetName(row)};
        if(id=="Presets")words.AddRange(new[]{"Presets",Localization.Text("Presets"),"setups profiles сборки"});
        if(SettingsCategories.FirstOrDefault(c=>c.Id==id) is {} category)
        {
            words.AddRange(new[]{category.Title,Localization.Text(category.Title),category.Terms,Localization.Text(category.Description)});
            foreach(var page in category.Sections??Array.Empty<string>())words.AddRange(new[]{page,Localization.Text(page)});
        }
        // A place with tabs is found by the words of every tab.
        foreach(var tab in SettingsCategories.Where(c=>c.Id!=id&&SidebarPlace(c.Id)==id))
            words.AddRange(new[]{tab.Title,Localization.Text(tab.Title),tab.Terms,Localization.Text(tab.Description)});
        if(group!=null)words.Add(SidebarGroupTerms(id));
        sidebarEntries.Add(new(id,row,group,SidebarText(string.Join(' ',words))));
    }

    private void ApplySidebarFilter()
    {
        var words=SidebarText(sidebarFilter?.Text??"").Split(' ',StringSplitOptions.RemoveEmptyEntries);
        int found=0;
        foreach(var entry in sidebarEntries)
        {
            bool match=words.All(word=>entry.Haystack.Contains(word,StringComparison.Ordinal));
            entry.Row.Visibility=match?Visibility.Visible:Visibility.Collapsed;
            if(match)found++;
        }
        foreach(var group in sidebarGroups.Values)
        {
            bool any=sidebarEntries.Any(entry=>entry.Group==group.Key&&entry.Row.Visibility==Visibility.Visible);
            group.Block.Visibility=any?Visibility.Visible:Visibility.Collapsed;
            group.Frame.Visibility=Visibility.Visible;
        }
        if(sidebarEmpty!=null)sidebarEmpty.Visibility=found==0?Visibility.Visible:Visibility.Collapsed;
        PaintNavigationGroups();
    }

    // Rows and group headings in reading order, for arrow-key movement.
    private IEnumerable<Button> SidebarRows()=>sidebarPanel==null?Enumerable.Empty<Button>():SidebarButtons(sidebarPanel).Where(button=>button.IsVisible);

    private IEnumerable<Button> SidebarButtons(UIElement element)
    {
        if(ReferenceEquals(element,sidebarFilterFrame))yield break;
        if(element is Button button){yield return button;yield break;}
        if(element is Panel panel)
        {
            foreach(UIElement child in panel.Children)
                foreach(var found in SidebarButtons(child))yield return found;
        }
        else if(element is Decorator {Child:{} inner})
            foreach(var found in SidebarButtons(inner))yield return found;
    }
}
