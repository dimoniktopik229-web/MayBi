using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
namespace MayBi;

/// <summary>One history row: the item, its tile, the focusable button and what it can do.</summary>
internal sealed record ClipRow(ClipItem Item,FrameworkElement Tile,Button View,Action<string> Highlight,Action Copy);

public sealed partial class OverlayWindow
{
    private ViewportThumbnails? clipboardThumbnails;
    private static readonly string[] ClipBadgeColors={"#5B8DEF","#E0795B","#3FAE84","#A77BDF","#D9A842","#3FA7C0","#DC6795","#7F8EA6"};
    private static readonly Brush ClipHighlight=UI.Brush("#66E8B04A");
    private static readonly Brush ClipDanger=UI.Brush("#FF8C84");

    // Fills a caption with the search matches marked and, for a link, its site in bold.
    private static void ClipInlines(TextBlock block,string text,IReadOnlyList<(int Start,int Length)> marks,int boldUntil)
    {
        block.Inlines.Clear();
        var cuts=new SortedSet<int>{0,text.Length};if(boldUntil>0&&boldUntil<text.Length)cuts.Add(boldUntil);
        foreach(var (start,length) in marks){cuts.Add(Math.Clamp(start,0,text.Length));cuts.Add(Math.Clamp(start+length,0,text.Length));}
        var points=cuts.ToArray();
        for(int i=0;i+1<points.Length;i++)
        {
            int from=points[i],to=points[i+1];if(to<=from)continue;
            var run=new Run(text[from..to]);
            if(from<boldUntil)run.FontWeight=FontWeights.SemiBold;else if(boldUntil>0)run.Foreground=UI.Muted;
            if(marks.Any(m=>from>=m.Start&&to<=m.Start+m.Length)){run.Background=ClipHighlight;run.Foreground=Brushes.White;}
            block.Inlines.Add(run);
        }
        ThemeInk.Reapply(block);
    }

    // One compact row: what it is on the left, the text and its time, quick actions on the right.
    // A picture gets the whole width, so it can actually be seen.
    private ClipRow ClipboardTile(ClipItem item,ViewportThumbnails thumbnails)
    {
        var p=app.Productivity;var kind=SmartClipboard.Classify(item);bool picture=kind.Kind==SmartClipKind.Image;bool temporary=p.IsTemporaryClip(item);
        var layout=new Grid();Image? image=null;TextBlock? caption=null;string shown="";int boldUntil=0;
        if(picture)
        {
            // Opening a picture grows it in place.
            layout.RowDefinitions.Add(new(){Height=new GridLength(selectedClipId==item.Id?260:132)});layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
            image=new Image{Stretch=Stretch.Uniform,Margin=new(4)};
            var bed=new Border{CornerRadius=new(10),Child=image};bed.SetResourceReference(Border.BackgroundProperty,"ControlFill");layout.Children.Add(bed);
        }
        else
        {
            layout.ColumnDefinitions.Add(new(){Width=new GridLength(46)});layout.ColumnDefinitions.Add(new());
            var badge=new Border{Width=36,Height=36,CornerRadius=new(kind.Kind==SmartClipKind.Link?18:9),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
            badge.SetResourceReference(Border.BackgroundProperty,"ControlFill");layout.Children.Add(badge);
            var (host,rest)=kind.Kind==SmartClipKind.Link?SmartClipboard.LinkParts(item.Text):("","");
            if(kind.Kind==SmartClipKind.Color){badge.Background=UI.Brush(kind.Hex);badge.BorderThickness=new(1);badge.BorderBrush=UI.Brush("#33FFFFFF");}
            else if(host.Length>0)
            {
                // A letter on the site's own colour reads as a small preview of where the link goes.
                int hue=0;foreach(char c in host)hue=(hue*31+char.ToLowerInvariant(c))&0x7fffffff;
                badge.Background=UI.Brush(ClipBadgeColors[hue%ClipBadgeColors.Length]);
                var letter=UI.Text(char.ToUpper(host[0],Localization.DisplayCulture).ToString(),15,Brushes.White);letter.FontWeight=FontWeights.SemiBold;letter.HorizontalAlignment=HorizontalAlignment.Center;letter.TextWrapping=TextWrapping.NoWrap;badge.Child=letter;
            }
            else badge.Child=Icons.Create(kind.Kind==SmartClipKind.Link?"link":"file-text",15,UI.Muted);
            shown=kind.Kind switch
            {
                SmartClipKind.Color=>kind.Hex+"  ·  "+kind.Rgb,
                SmartClipKind.Link when host.Length>0=>host+rest,
                _=>item.Text.Length>170?item.Text[..170]:item.Text
            };
            if(kind.Kind==SmartClipKind.Link&&host.Length>0)boldUntil=host.Length;
            shown=shown.Replace("\r"," ").Replace("\n"," ").Replace("\t"," ").Trim();
            while(shown.Contains("   "))shown=shown.Replace("   ","  ");
        }
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};layout.Children.Add(words);
        if(picture){Grid.SetRow(words,1);words.Margin=new(2,5,0,0);}
        else
        {
            Grid.SetColumn(words,1);words.Margin=new(0,0,34,0);
            caption=UI.Text(shown,12);caption.TextWrapping=kind.Kind==SmartClipKind.Text?TextWrapping.Wrap:TextWrapping.NoWrap;caption.TextTrimming=TextTrimming.CharacterEllipsis;caption.MaxHeight=33;caption.LineHeight=16;words.Children.Add(caption);
            ClipInlines(caption,shown,Array.Empty<(int,int)>(),boldUntil);
        }
        string timestamp=item.Timestamp.ToLocalTime().ToString(item.Timestamp.LocalDateTime.Date==DateTime.Today?"HH:mm":"MMM d · HH:mm",Localization.DisplayCulture);
        string size=picture&&p.GetClipImageInfo(item) is { } info?SmartClipboard.DescribeImage(info)+" · ":"";
        var stats=kind.Kind==SmartClipKind.Text?SmartClipboard.Stats(item.Text):default;
        string lines=stats.Lines>1?Localization.Format("Lines: {0}",stats.Lines)+" · ":"";
        var metaRow=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,1,0,0)};
        if(item.Pinned){var pinGlyph=Icons.Create("settings-pin",10,UI.Muted);pinGlyph.Margin=new(0,0,4,0);pinGlyph.VerticalAlignment=VerticalAlignment.Center;metaRow.Children.Add(pinGlyph);}
        var meta=UI.Text((item.Pinned?Localization.Text("Pinned item")+" · ":"")+(temporary?Localization.Text("Temporary")+" · ":"")+(item.Category.Length>0?item.Category+" · ":"")+size+lines+timestamp,11,UI.Muted);meta.TextWrapping=TextWrapping.NoWrap;meta.TextTrimming=TextTrimming.CharacterEllipsis;metaRow.Children.Add(meta);words.Children.Add(metaRow);
        void Details()
        {
            selectedClipId=selectedClipId==item.Id?null:item.Id;RefreshTools();ResizeToolPanel();
            Dispatcher.BeginInvoke(()=>{if(clipboardScroll?.Content is Panel content)foreach(FrameworkElement part in content.Children)if(part.Tag as string=="clip-detail"){part.BringIntoView();break;}});
        }
        var view=UI.Button(Localization.Text("View ")+Localization.Text(kind.Kind.ToString()),Details);
        System.Windows.Automation.AutomationProperties.SetAutomationId(view,"clipboard-view:"+kind.Kind);view.Uid="clip:"+item.Id;
        view.Content=layout;view.Padding=new(6,5,6,5);view.Margin=new(0);view.MinHeight=48;view.HorizontalContentAlignment=HorizontalAlignment.Stretch;view.Tag=new CornerRadius(12);
        view.Background=selectedClipId==item.Id?UI.Brush("#1AFFFFFF"):Brushes.Transparent;view.BorderThickness=new(0);
        view.ToolTip=Localization.Text("Show details")+"\n"+Localization.Text("Enter copies · Delete removes · Ctrl+P pins · right click for more");
        var tile=new Grid{Margin=new(0,0,0,2),Background=Brushes.Transparent};tile.Children.Add(view);
        bool selected=selectedClipId==item.Id;
        var solid=UI.Brush("#F21F2127");
        var actions=new Border{CornerRadius=new(10),Padding=new(1),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=picture?VerticalAlignment.Top:VerticalAlignment.Center,Margin=picture?new(0,10,10,0):new(0,0,4,0)};
        var row=new StackPanel{Orientation=Orientation.Horizontal};actions.Child=row;
        var extra=new List<Button>();
        Button? copy=null;var done=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1.4)};
        void Copy()
        {
            bool copied=p.TryCopyClip(item);
            copy!.ToolTip=copied?Localization.Text("Copied"):Localization.Text("Clipboard is busy. Try again.");
            if(copied){copy.Content=Icons.Create("check",15);done.Stop();done.Start();}
            else ShowClipboardNotice(Localization.Text("Clipboard is busy. Try again."));
        }
        copy=IslandPages.IconAction("copy","Quick copy "+kind.Kind.ToString().ToLowerInvariant(),Copy,28);
        done.Tick+=(_,_)=>{done.Stop();copy.Content=Icons.Create("copy",15);};
        copy.ToolTip=Localization.Text("Copy");row.Children.Add(copy);
        Uri? address=null;
        if(kind.Kind==SmartClipKind.Link&&Uri.TryCreate(item.Text.Trim(),UriKind.Absolute,out var parsed)&&(parsed.Scheme==Uri.UriSchemeHttp||parsed.Scheme==Uri.UriSchemeHttps))
        {
            address=parsed;
            var open=IslandPages.IconAction("external-link","Quick open link",()=>ShortcutService.Open(new(){Target=parsed.AbsoluteUri}),28);
            open.ToolTip=Localization.Text("Open link");row.Children.Add(open);extra.Add(open);
        }
        if(!temporary)
        {
            var pin=IslandPages.IconAction("settings-pin",item.Pinned?"Quick unpin":"Quick pin",()=>ToggleClipPinFromList(item,false),28);
            pin.ToolTip=Localization.Text(item.Pinned?"Unpin":"Pin");row.Children.Add(pin);if(!item.Pinned)extra.Add(pin);
        }
        var remove=IslandPages.IconAction("x","Quick remove",()=>RemoveClipWithUndo(item,false),28);remove.ToolTip=Localization.Text("Remove");row.Children.Add(remove);extra.Add(remove);
        tile.Children.Add(actions);
        // Copy is always in reach; the rest appears for the row under the pointer, focused or opened.
        void Show()
        {
            bool on=selected||tile.IsMouseOver||tile.IsKeyboardFocusWithin;
            foreach(var button in extra)button.Visibility=on?Visibility.Visible:Visibility.Collapsed;
            actions.Background=on||picture?solid:Brushes.Transparent;
        }
        Show();tile.MouseEnter+=(_,_)=>Show();tile.MouseLeave+=(_,_)=>Show();tile.GotKeyboardFocus+=(_,_)=>Show();tile.LostKeyboardFocus+=(_,_)=>Show();
        ContextMenu? menu=null;
        void Menu(bool atPointer)
        {
            var entries=new List<(string Label,Action Run)?>{(Localization.Text(picture?"Copy image":"Copy"),Copy)};
            foreach(var variant in SmartClipboard.Variants(item)){var value=variant.Value;entries.Add((Localization.Text(variant.Label),()=>CopyClipVariant(item,value)));}
            if(address!=null)entries.Add((Localization.Text("Open link"),()=>ShortcutService.Open(new(){Target=address.AbsoluteUri})));
            if(picture)entries.Add((Localization.Text("Save as PNG…"),()=>SaveClipImageAs(item,ShowClipboardNotice)));
            entries.Add(null);
            if(!temporary)entries.Add((Localization.Text(item.Pinned?"Unpin":"Pin"),()=>ToggleClipPinFromList(item,false)));
            entries.Add((Localization.Text(selected?"Hide details":"Show details"),Details));
            entries.Add(null);
            entries.Add((Localization.Text("Remove"),()=>RemoveClipWithUndo(item,false)));
            if(menu!=null)menu.IsOpen=false;
            menu=MinimalWidgets.Menu(view,entries);menu.Placement=atPointer?PlacementMode.MousePoint:PlacementMode.Bottom;menu.IsOpen=true;
        }
        tile.MouseRightButtonUp+=(_,e)=>{Menu(true);e.Handled=true;};
        view.Unloaded+=(_,_)=>{if(menu!=null)menu.IsOpen=false;};
        view.PreviewKeyDown+=(_,e)=>
        {
            var modifiers=Keyboard.Modifiers;
            switch(e.Key)
            {
                case Key.Enter when modifiers==ModifierKeys.None:Copy();break;
                case Key.Space when modifiers==ModifierKeys.None:LookAtClip(item);break;
                case Key.C when modifiers==ModifierKeys.Control:Copy();break;
                case Key.Delete when modifiers==ModifierKeys.None:RemoveClipWithUndo(item,true);break;
                case Key.P when modifiers==ModifierKeys.Control&&!temporary:ToggleClipPinFromList(item,true);break;
                case Key.O when modifiers==ModifierKeys.Control&&address!=null:ShortcutService.Open(new(){Target=address.AbsoluteUri});break;
                case Key.Apps:Menu(false);break;
                case Key.F10 when modifiers==ModifierKeys.Shift:Menu(false);break;
                case Key.System when e.SystemKey==Key.F10&&modifiers==ModifierKeys.Shift:Menu(false);break;
                case Key.Down or Key.Up when modifiers==ModifierKeys.None:MoveClipboardFocus(item.Id,e.Key==Key.Down?1:-1);break;
                case Key.Home or Key.End when modifiers==ModifierKeys.None:MoveClipboardFocus(null,e.Key==Key.Home?1:-1);break;
                case Key.F when modifiers==ModifierKeys.Control:FocusClipboardSearch();break;
                case Key.Escape when selectedClipId==item.Id:clipboardFocusOverride=item.Id;Details();break;
                case Key.Escape:FocusClipboardSearch();break;
                default:return;
            }
            e.Handled=true;
        };
        QuickLookKey.Shared.Watch(tile,()=>IsVisible,()=>LookAtClip(item));
        if(image!=null)thumbnails.Add(tile,image,pixels=>Task.FromResult(p.LoadClipImage(item,pixels)));
        void Highlight(string query){if(caption!=null)ClipInlines(caption,shown,SmartClipboard.Highlights(shown,query),boldUntil);}
        return new(item,tile,view,Highlight,Copy);
    }
}
