using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MayBi;
public sealed partial class OverlayWindow
{
    private ViewportThumbnails? clipboardThumbnails;
    // One compact row: what it is on the left, the text and its time, quick actions on the right.
    // A picture gets the whole width, so it can actually be seen.
    private FrameworkElement ClipboardTile(ClipItem item,ViewportThumbnails thumbnails)
    {
        var p=app.Productivity;var kind=SmartClipboard.Classify(item);bool picture=kind.Kind==SmartClipKind.Image;
        var layout=new Grid();Image? image=null;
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
            var badge=new Border{Width=36,Height=36,CornerRadius=new(9),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
            badge.SetResourceReference(Border.BackgroundProperty,"ControlFill");layout.Children.Add(badge);
            if(kind.Kind==SmartClipKind.Color)badge.Background=UI.Brush(kind.Hex);
            else badge.Child=Icons.Create(kind.Kind==SmartClipKind.Link?"link":"file-text",15,UI.Muted);
        }
        string value=kind.Kind switch{SmartClipKind.Image=>Localization.Text("Image"),SmartClipKind.Color=>kind.Hex,_=>item.Text.Length>170?item.Text[..170]:item.Text};
        if(kind.Kind==SmartClipKind.Link&&value.StartsWith("http",StringComparison.OrdinalIgnoreCase)){int scheme=value.IndexOf("//",StringComparison.Ordinal);if(scheme>0)value=value[(scheme+2)..];if(value.StartsWith("www.",StringComparison.OrdinalIgnoreCase))value=value[4..];}
        value=value.Replace("\r"," ").Replace("\n"," ").Trim();
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};layout.Children.Add(words);
        if(picture){Grid.SetRow(words,1);words.Margin=new(2,5,0,0);}
        else
        {
            Grid.SetColumn(words,1);words.Margin=new(0,0,34,0);
            var text=UI.Text(value,12);text.TextWrapping=TextWrapping.Wrap;text.TextTrimming=TextTrimming.CharacterEllipsis;text.MaxHeight=33;text.LineHeight=16;words.Children.Add(text);
        }
        string timestamp=item.Timestamp.ToLocalTime().ToString(item.Timestamp.LocalDateTime.Date==DateTime.Today?"HH:mm":"MMM d · HH:mm");
        string size=picture&&p.GetClipImageInfo(item) is { } info?SmartClipboard.DescribeImage(info)+" · ":"";
        var meta=UI.Text((item.Pinned?Localization.Text("Pinned item")+" · ":"")+(item.Category.Length>0?item.Category+" · ":"")+size+timestamp,10,UI.Muted);meta.TextWrapping=TextWrapping.NoWrap;meta.TextTrimming=TextTrimming.CharacterEllipsis;meta.Margin=new(0,1,0,0);words.Children.Add(meta);
        var view=UI.Button(Localization.Text("View ")+Localization.Text(kind.Kind.ToString()),()=>
        {
            selectedClipId=selectedClipId==item.Id?null:item.Id;RefreshTools();ResizeToolPanel();
            Dispatcher.BeginInvoke(()=>{if(clipboardScroll?.Content is Panel content)foreach(FrameworkElement part in content.Children)if(part.Tag as string=="clip-detail"){part.BringIntoView();break;}});
        });
        System.Windows.Automation.AutomationProperties.SetAutomationId(view,"clipboard-view:"+kind.Kind);
        view.Content=layout;view.Padding=new(6,5,6,5);view.Margin=new(0);view.MinHeight=48;view.HorizontalContentAlignment=HorizontalAlignment.Stretch;view.Tag=new CornerRadius(12);
        view.Background=selectedClipId==item.Id?UI.Brush("#1AFFFFFF"):Brushes.Transparent;view.BorderThickness=new(0);view.ToolTip=Localization.Text("Show details");
        var tile=new Grid{Margin=new(0,0,0,2),Background=Brushes.Transparent};tile.Children.Add(view);
        bool selected=selectedClipId==item.Id;
        var solid=UI.Brush("#F21F2127");
        var actions=new Border{CornerRadius=new(10),Padding=new(1),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=picture?VerticalAlignment.Top:VerticalAlignment.Center,Margin=picture?new(0,10,10,0):new(0,0,4,0)};
        var row=new StackPanel{Orientation=Orientation.Horizontal};actions.Child=row;
        var extra=new System.Collections.Generic.List<Button>();
        Button? copy=null;var done=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1.4)};
        copy=IslandPages.IconAction("copy","Quick copy "+kind.Kind.ToString().ToLowerInvariant(),()=>
        {
            bool copied=p.TryCopyClip(item);
            copy!.ToolTip=copied?Localization.Text("Copied"):Localization.Text("Clipboard is busy. Try again.");
            if(copied){copy.Content=Icons.Create("check",15);done.Stop();done.Start();}
        },28);
        done.Tick+=(_,_)=>{done.Stop();copy.Content=Icons.Create("copy",15);};
        copy.ToolTip=Localization.Text("Copy");row.Children.Add(copy);
        if(kind.Kind==SmartClipKind.Link&&Uri.TryCreate(item.Text.Trim(),UriKind.Absolute,out var address)&&(address.Scheme==Uri.UriSchemeHttp||address.Scheme==Uri.UriSchemeHttps))
        {
            var open=IslandPages.IconAction("arrow","Quick open link",()=>ShortcutService.Open(new(){Target=address.AbsoluteUri}),28);
            open.ToolTip=Localization.Text("Open link");row.Children.Add(open);extra.Add(open);
        }
        if(!p.IsTemporaryClip(item))
        {
            var pin=IslandPages.IconAction("settings-pin",item.Pinned?"Quick unpin":"Quick pin",()=>MutateUtility(()=>p.ToggleClipPin(item.Id)),28);
            pin.ToolTip=Localization.Text(item.Pinned?"Unpin":"Pin");row.Children.Add(pin);if(!item.Pinned)extra.Add(pin);
        }
        var remove=IslandPages.IconAction("x","Quick remove",()=>MutateUtility(()=>p.RemoveClip(item.Id)),28);remove.ToolTip=Localization.Text("Remove");row.Children.Add(remove);extra.Add(remove);
        tile.Children.Add(actions);
        // Copy is always in reach; the rest appears for the row under the pointer, focused or opened.
        void Show()
        {
            bool on=selected||tile.IsMouseOver||tile.IsKeyboardFocusWithin;
            foreach(var button in extra)button.Visibility=on?Visibility.Visible:Visibility.Collapsed;
            actions.Background=on||picture?solid:Brushes.Transparent;
        }
        Show();tile.MouseEnter+=(_,_)=>Show();tile.MouseLeave+=(_,_)=>Show();tile.GotKeyboardFocus+=(_,_)=>Show();tile.LostKeyboardFocus+=(_,_)=>Show();
        if(image!=null)thumbnails.Add(tile,image,pixels=>Task.FromResult(p.LoadClipImage(item,pixels)));
        return tile;
    }
}
