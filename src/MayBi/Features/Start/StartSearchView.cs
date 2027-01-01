using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;

// The approved search look: while there is a query, Start shows only the pill, the found
// groups and a line of key hints. The rail, greeting and chips come back with an empty box.
internal sealed partial class CornerStartWindow
{
    private Border? searchHints;
    private bool searchMode;
    private Button? firstSearchButton;
    private readonly Dictionary<Button,FrameworkElement> searchKeys=new();
    private readonly TranslateTransform searchSlide=new();

    private void SetSearchMode(bool on)
    {
        if(startHeader==null||startSearch==null||startList is not Grid list||startFooter==null)return;
        if(on&&searchHints==null){searchHints=BuildSearchHints();Grid.SetRow(searchHints,1);list.Children.Add(searchHints);}
        if(finderStartWidgets!=null)finderStartWidgets.Visibility=!on&&app.Settings.StartShowMonitoring?Visibility.Visible:Visibility.Collapsed;
        if(searchHints!=null)searchHints.Visibility=on?Visibility.Visible:Visibility.Collapsed;
        bool changed=searchMode!=on;searchMode=on;
        double before=changed&&startSearch.IsVisible&&startSearch.IsDescendantOf(content)?startSearch.TranslatePoint(new(),content).Y-searchSlide.Y:double.NaN;
        startHeader.Visibility=startFooter.Visibility=on?Visibility.Collapsed:Visibility.Visible;
        content.ColumnDefinitions[0].Width=new(on?0:CornerStartVisual.RailWidth);
        bool fixedSearch=!FromDock&&ReferenceEquals(startSearch.Parent,content);if(FromDock)PlaceDockSearch();
        if(fixedSearch)startSearch.Margin=on?new(CornerStartVisual.Side):new(CornerStartVisual.Side,Grid.GetRow(startSearch)==0?CornerStartVisual.Side:14,CornerStartVisual.Side,0);
        if(on&&fixedSearch)startSearch.Margin=new(CornerStartVisual.Side,CornerStartVisual.Side,CornerStartVisual.Side,0);
        list.Margin=new(Side,0,Side,on?0:18);
        if(startPhoto!=null)startPhoto.Margin=StartPhotoMargin;
        startSearch.RenderTransform=searchSlide;
        if(!changed||double.IsNaN(before)||!Motion.Enabled||!opened){searchSlide.BeginAnimation(TranslateTransform.YProperty,null);searchSlide.Y=0;return;}
        // The pill travels to its new place instead of jumping there; the results follow it in.
        content.UpdateLayout();double travel=before-(startSearch.TranslatePoint(new(),content).Y-searchSlide.Y);
        var move=new DoubleAnimation(travel,0,TimeSpan.FromMilliseconds(260)){EasingFunction=new QuarticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
        StartMotion.Pace(move);searchSlide.Y=0;searchSlide.BeginAnimation(TranslateTransform.YProperty,move);
        entries.Opacity=0;Motion.Fade(entries,1,200);
    }

    private Border BuildSearchHints()
    {
        var palette=MayFinderAppearance.Live;
        var line=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        void Hint(string text,params string[] keys)
        {
            foreach(string key in keys){var chip=StartCards.Key(key,palette);chip.Margin=new(0,0,7,0);line.Children.Add(chip);}
            var label=StartCards.Text(Localization.Text(text),13,StartCards.Muted(palette),FontWeights.Normal);label.Margin=new(1,0,18,0);line.Children.Add(label);
        }
        Hint("choose","↑","↓");Hint("open it","Enter");if(app.Settings.StartSearchWeb)Hint("search the web","Ctrl","Enter");Hint("close it","Esc");
        ((FrameworkElement)line.Children[^1]).Margin=new(1,0,0,0);
        var bar=new Border{Height=48,Margin=new(-Side,10,-Side,0),Padding=new(16,0,16,0),
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(palette.Light?"#121B2430":"#38000000"),
            Child=new Viewbox{Child=line,StretchDirection=StretchDirection.DownOnly,Stretch=Stretch.Uniform}};
        StartCards.TextElementFont(bar);MayFinderAppearance.Preserve(bar);return bar;
    }
    // The first row, tile and hint ever drawn cost far more than all the later ones. Drawn once aside, they no longer
    // hold up the first letter.
    internal void WarmSearch()
    {
        var palette=MayFinderAppearance.Live;var tile=StartCards.AppTile(new Shortcut{Name="MayBi",Target="MayBi"},FromDock?42:36,false,palette);
        var aside=new StackPanel{Children={BuildSearchHints(),SearchHeading("Programs",palette),
            SearchResultVisual("MayBi","MayBi",tile,()=>{},"m",palette,out var key,FromDock)}};
        key.Visibility=Visibility.Visible;MayFinderAppearance.Apply(aside);
        aside.Measure(new(600,double.PositiveInfinity));aside.Arrange(new(aside.DesiredSize));aside.UpdateLayout();
    }
    // The hints follow the theme and the web search setting.
    private void DropSearchHints(){if(searchHints?.Parent is Panel owner)owner.Children.Remove(searchHints);searchHints=null;}

    internal static TextBlock SearchHeading(string text,MayFinderAppearance.Palette palette)
    {
        var label=StartCards.Text(Localization.Text(text),13,StartCards.Muted(palette),FontWeights.Bold);label.Margin=new(12,14,12,6);
        System.Windows.Automation.AutomationProperties.SetHeadingLevel(label,System.Windows.Automation.AutomationHeadingLevel.Level2);return label;
    }

    // The letters that matched stand out in the accent colour.
    internal static TextBlock Highlighted(string text,string query,double size,Brush ink,Brush accent)
    {
        var label=StartCards.Text("",size,ink);var parts=Split(text,query).ToArray();
        // Found through the other keyboard layout: the same letters, as they were meant.
        if(!parts.Any(part=>part.Found))parts=Split(text,MayDockLibrarySearch.SwapLayout(query)).ToArray();
        foreach(var (part,found) in parts)
        {
            var run=new Run(part);if(found){run.Foreground=accent;run.FontWeight=FontWeights.Bold;}label.Inlines.Add(run);
        }
        return label;
    }
    internal static IEnumerable<(string Text,bool Found)> Split(string text,string query)
    {
        var marks=new bool[text.Length];
        foreach(string word in query.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries))
        {
            // The first place at the start of a word wins over one in the middle.
            int at=-1;
            for(int i=text.IndexOf(word,StringComparison.CurrentCultureIgnoreCase);i>=0&&i+word.Length<=text.Length;i=i+1<text.Length?text.IndexOf(word,i+1,StringComparison.CurrentCultureIgnoreCase):-1)
            {if(at<0)at=i;if(i==0||!char.IsLetterOrDigit(text[i-1])){at=i;break;}}
            if(at>=0)for(int i=at;i<Math.Min(text.Length,at+word.Length);i++)marks[i]=true;
        }
        for(int start=0;start<text.Length;)
        {
            int end=start;while(end<text.Length&&marks[end]==marks[start])end++;
            yield return(text[start..end],marks[start]);start=end;
        }
    }

    // "Pictures › Holiday": the two folders nearest to the file. The full path stays in the tooltip.
    internal static string ShortPlace(string path)
    {
        string? folder=Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(path));
        if(string.IsNullOrEmpty(folder))return path;
        var parts=folder.Split(new[]{'\\','/'},StringSplitOptions.RemoveEmptyEntries);
        return string.Join(" › ",parts.TakeLast(2));
    }

    private Button SearchResult(string name,string detail,FrameworkElement tile,Action action,string identity,bool primary=true,Action? press=null)
    {
        var button=SearchResultVisual(name,detail,tile,press??(()=>Run(action)),renderedQuery,MayFinderAppearance.Live,out var key,FromDock);
        searchKeys[button]=key;RegisterSearchResult(button,action,identity,primary);return button;
    }
    internal static Button SearchResultVisual(string name,string detail,FrameworkElement tile,Action press,string query,MayFinderAppearance.Palette palette,out FrameworkElement key,bool large=false)
    {
        var row=new DockPanel();tile.Margin=new(0,0,14,0);tile.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(tile);
        key=StartCards.Key("Enter",palette);key.Margin=new(12,0,0,0);key.Visibility=Visibility.Collapsed;DockPanel.SetDock(key,Dock.Right);row.Children.Add(key);
        row.Children.Add(new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={
            Highlighted(name,query,large?18:15.5,palette.Ink,StartCards.AccentInk(palette)),
            StartCards.Text(detail,large?14.5:12.5,StartCards.Muted(palette),FontWeights.Normal)}});
        var button=StartCards.Plain(name,press,row,16);button.Height=large?66:56;button.Padding=new(12,0,12,0);button.ToolTip=detail;button.FocusVisualStyle=null;
        System.Windows.Automation.AutomationProperties.SetHelpText(button,detail);StartCards.TextElementFont(button);MayFinderAppearance.Preserve(button);return button;
    }

    // The row Enter would open: the one with the keyboard, otherwise the first found.
    private void SelectSearchRow()
    {
        if(searchKeys.Count==0)return;
        var focused=searchRows.FirstOrDefault(row=>row.Button.IsKeyboardFocused).Button;
        var selected=focused??(entries.IsKeyboardFocusWithin?null:firstSearchButton);
        var palette=MayFinderAppearance.Live;
        foreach(var (button,key) in searchKeys)
        {
            bool on=ReferenceEquals(button,selected);
            button.Background=on?StartCards.Raised(palette):Brushes.Transparent;button.BorderBrush=StartCards.Line(palette);button.BorderThickness=new(on?1:0);
            button.Padding=on?new(11,0,11,0):new(12,0,12,0);key.Visibility=on?Visibility.Visible:Visibility.Collapsed;
        }
    }

    internal static FrameworkElement SearchFileTile(string path,double size,bool pictures,MayFinderAppearance.Palette palette)
    {
        var shortcut=new Shortcut{Name=Path.GetFileName(path),Target=path};
        var tile=StartCards.ItemTile(shortcut,size,pictures,palette,Path.HasExtension(path)?"document":"folder");
        if(!pictures||StartCards.FileKind(path)?.Icon is not ("picture" or "video"))return tile;
        // The picture itself says more than a tile; until it is read, the tile holds its place.
        var host=new Grid{Width=size,Height=size};host.Children.Add(tile);
        host.Loaded+=async(_,_)=>
        {
            if(host.Children.Count>1)return;
            var source=await AppIconCache.Thumbnail(path,96,true);
            if(source==null||!host.IsLoaded||host.Children.Count>1)return;
            var fill=new ImageBrush(source){Stretch=Stretch.UniformToFill};fill.Freeze();
            host.Children.Add(new Border{Background=fill,CornerRadius=new(size*.27)});tile.Visibility=Visibility.Collapsed;
        };
        return host;
    }
}
