using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// What an alert looks like: its color, its sign and the words on it. The island and the separate card share this.
internal static class NoticeLook
{
    internal const string Glow="Glow",Calm="Calm",Line="Line",Island="Island",Card="Card";
    internal static string Normalize(string? look)=>look is Calm or Line?look:Glow;
    internal const string Nowhere="Nowhere";
    // Every kind of alert has its own place; a kind that is not named here goes to the island.
    internal static readonly string[] Kinds=["message","timer","focus","event","download","update","error","rain","disk","memory","hung"];
    internal static string Kind(InternalNotice notice)=>notice.Kind switch
    {
        "external"=>"message","timer"=>"timer","focus"=>"focus","event" or "event-complete"=>"event","downloads"=>"download","updates"=>"update","failure"=>"error","weather"=>"rain",
        "smart-warning"=>Reason(notice) switch{"disk"=>"disk","ram"=>"memory","hung"=>"hung",_=>""},
        _=>""
    };
    // A program with a place of its own follows it; "List" means the alert waits in the notification center.
    internal const string List="List";
    internal static string Place(Settings settings,InternalNotice notice)=>
        notice.Kind=="external"&&AppPlace(settings,notice.Source) is {} own?own==List?Nowhere:own:settings.NoticePlaces.GetValueOrDefault(Kind(notice),Island);
    internal static string? AppPlace(Settings settings,string? app)=>app==null?null:
        settings.ExternalNotificationPlaces.FirstOrDefault(pair=>string.Equals(pair.Key,app,StringComparison.OrdinalIgnoreCase)).Value;
    internal static Dictionary<string,string> AppPlaces(Dictionary<string,string>? places)=>
        (places??new()).Where(pair=>!string.IsNullOrWhiteSpace(pair.Key)&&pair.Value is Island or Card or List)
            .GroupBy(pair=>pair.Key.Trim(),StringComparer.OrdinalIgnoreCase).TakeLast(1000).ToDictionary(group=>group.Key,group=>group.Last().Value,StringComparer.Ordinal);
    // Mirrored alerts pop up when all of them may, or when this very program was given a place.
    internal static bool PopsUp(Settings settings,InternalNotice notice)=>
        AppPlace(settings,notice.Source) is {} own?own!=List:settings.ExternalNotificationPopup&&Place(settings,notice)!=Nowhere;
    internal static Dictionary<string,string> Places(Dictionary<string,string>? places)=>
        (places??new()).Where(pair=>Kinds.Contains(pair.Key)&&pair.Value is Island or Card or Nowhere).ToDictionary(pair=>pair.Key,pair=>pair.Value,StringComparer.Ordinal);
    // The settings page draws the same alert from an unsaved draft.
    private static readonly Color blue=Rgb(0x5B8CFF),violet=Rgb(0x8F7BFF),orange=Rgb(0xFF9D5C),red=Rgb(0xFF6B62),green=Rgb(0x5FD08A),teal=Rgb(0x4FC3D0);
    private static Color Rgb(int value)=>Color.FromRgb((byte)(value>>16),(byte)(value>>8),(byte)value);

    // Null icon: the alert is shown by a face (a sender, an app or the MayBi pet).
    internal static (Color Tint,string? Icon) For(InternalNotice notice)=>notice.Kind switch
    {
        // The settings sample is a chat program, and those are blue.
        "external" when notice.AppId=="Sample.Chat"=>(blue,null),
        "external"=>(ExternalAppIcons.Tint(notice.AppId)??(Color)ColorConverter.ConvertFromString(NoticeAvatar.Color(notice.Source??"App")),null),
        "timer"=>(orange,"timer"),
        "focus"=>(green,"target"),
        "event" or "event-complete"=>(red,"calendar"),
        "downloads"=>(blue,"downloads"),
        "updates"=>(teal,"refresh"),
        "weather"=>(blue,"rain"),
        "game"=>(violet,"gamepad"),
        "smart-warning"=>Reason(notice) switch{"disk"=>(orange,"drive"),"ram"=>(violet,"chip"),"hung"=>(red,"hourglass"),_=>(orange,"warning-triangle")},
        "rights"=>(green,"shield-check"),
        // Something the person has to do; Reason names the sign.
        "action"=>(teal,Reason(notice) is "refresh"?"arrow-sync":Reason(notice)),
        "failure"=>(red,"error-circle"),
        _=>(blue,null)
    };
    // "disk:C:\" and "hung:1234" name the thing the warning is about.
    internal static string Reason(InternalNotice notice)=>notice.Reason?.Split(':')[0]??"";
    internal static string Subject(InternalNotice notice){string reason=notice.Reason??"";int at=reason.IndexOf(':');return at<0?"":reason[(at+1)..];}

    private static readonly string[] messengers=["telegram","whatsapp","discord","slack","teams","viber","signal","messenger","skype","vkontakte","icq","max","wechat","line","element"];
    // Only in a messenger is the headline a person.
    internal static bool Messenger(InternalNotice notice)
    {
        if(notice.Kind!="external")return false;
        // Whole words, so that "SignalRGB" or "Online" are not taken for a chat.
        var words=(notice.Source??"").Split([' ','-','_','.','(',')'],StringSplitOptions.RemoveEmptyEntries);
        return words.Any(word=>messengers.Contains(word,StringComparer.OrdinalIgnoreCase));
    }

    internal static (string Title,string Detail) Words(InternalNotice notice)
    {
        string detail=Localization.Text(notice.Detail);
        if(notice.Kind=="downloads"&&notice.Files is [var path])
        {
            try
            {
                var file=new FileInfo(path);
                if(file.Exists)
                    return(Localization.Format("{0} is downloaded",file.Name),Localization.Format("{0}, folder “{1}”",ProgressText.Bytes(file.Length),file.Directory?.Name??""));
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){/* The plain words below still say what arrived. */}
        }
        return(Localization.Text(notice.Title),detail);
    }

    internal static Brush Shade(Color tint,double opacity){var brush=new SolidColorBrush(Color.FromArgb((byte)Math.Round(opacity*255),tint.R,tint.G,tint.B));brush.Freeze();return brush;}
    // Light of the alert's color from the lower left corner.
    internal static Brush Light(Color tint)
    {
        Color At(double opacity)=>Color.FromArgb((byte)Math.Round(opacity*255),tint.R,tint.G,tint.B);
        var brush=new RadialGradientBrush{Center=new(.08,1.1),GradientOrigin=new(.08,1.1),RadiusX=1.2,RadiusY=1.5,
            GradientStops=new(){new(At(.34),0),new(At(.16),.31),new(At(0),.62)}};
        brush.Freeze();return brush;
    }
}

internal sealed record NoticeButton(string Caption,Action Run,bool Primary);
// The corner of a request: how many more wait (a click shows the next one) and whether it has a cross.
internal sealed record NoticeCorner(int More,bool Cross,Action Next);

// The alert itself, without the surface it lies on.
internal sealed class NoticeCard
{
    internal const double Body=340,LineBody=298;
    private const double FaceSize=42,LineFace=26;
    private readonly TextBlock body;
    private readonly FrameworkElement? unfold;
    private readonly Border more;
    private readonly TextBlock time,moreText;
    private readonly Button close;
    private readonly bool line;
    // A picture and one button on the same row, as "GIF copied" on mockup mk42-gif.
    private readonly bool picture;
    internal const double PictureBody=392;
    // A request stays until it is answered: no time, and the corner does not change under the pointer.
    private readonly bool steady;
    private bool open;
    internal Border Root {get;}
    internal double Width=>picture?PictureBody:line?LineBody:Body;
    internal event Action? Activated;

    internal NoticeCard(InternalNotice notice,string look,bool hideText,IReadOnlyList<NoticeButton> buttons,double side,Action dismiss,NoticeCorner? fixedCorner=null)
    {
        var (tint,icon)=NoticeLook.For(notice);var (headline,detail)=NoticeLook.Words(notice);
        if(hideText)detail=Localization.Text("New notification");
        steady=fixedCorner!=null;picture=notice.Kind=="gif";line=!picture&&look==NoticeLook.Line;
        var row=new Grid{MinHeight=line?LineFace:picture?30:44};
        row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var face=Face(notice,tint,icon,line?LineFace:FaceSize);face.Margin=new(0,0,line?9:12,0);face.VerticalAlignment=line||picture?VerticalAlignment.Center:VerticalAlignment.Top;row.Children.Add(face);
        var title=IslandNoticeStyle.Text(headline,line||picture?13:14.5);title.TextWrapping=TextWrapping.NoWrap;
        body=IslandNoticeStyle.Text(detail,line?13:picture?11.5:12.5,true);body.FontWeight=FontWeights.Normal;
        body.LineHeight=17*Accessibility.TextScale;body.Visibility=detail.Length>0?Visibility.Visible:Visibility.Collapsed;
        if(line)
        {
            // Name first, then as much of the message as fits on the same line.
            var words=new DockPanel{VerticalAlignment=VerticalAlignment.Center};title.MaxWidth=LineBody*.5;title.Margin=new(0,0,8,0);
            words.Children.Add(title);words.Children.Add(body);Grid.SetColumn(words,1);row.Children.Add(words);
        }
        else
        {
            var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};words.Children.Add(title);body.Margin=new(0,1,0,0);words.Children.Add(body);Grid.SetColumn(words,1);row.Children.Add(words);
        }
        time=IslandNoticeStyle.Text(Localization.Text("now"),11,true);time.FontWeight=FontWeights.Normal;time.Opacity=Accessibility.HighContrast?1:.55;
        moreText=IslandNoticeStyle.Text("",11);moreText.FontWeight=FontWeights.Bold;
        more=new Border{Child=moreText,CornerRadius=new(9),Padding=new(8,1,8,2),Background=UI.Brush("#1FFFFFFF"),Visibility=Visibility.Collapsed};
        close=UI.CaptionButton("Dismiss",dismiss);close.Content=Icons.Create("x",10);close.Tag=new CornerRadius(10);
        close.Width=close.Height=20;close.MinWidth=close.MinHeight=0;close.Padding=new(0);close.Margin=new(0);close.Visibility=Visibility.Collapsed;
        var corner=new Grid{Margin=new(8,line?0:2,0,0),VerticalAlignment=line?VerticalAlignment.Center:VerticalAlignment.Top};
        if(!line)corner.Children.Add(time);corner.Children.Add(more);corner.Children.Add(close);
        foreach(FrameworkElement part in corner.Children)part.HorizontalAlignment=HorizontalAlignment.Right;
        if(fixedCorner!=null)Steady(row,corner,title,fixedCorner);
        else{Grid.SetColumn(corner,2);row.Children.Add(corner);}
        if(picture)
        {
            corner.VerticalAlignment=VerticalAlignment.Center;corner.Children.Remove(time);
            row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            foreach(var action in buttons)
            {
                var button=ActionButton(action,tint);button.Height=30;button.MinHeight=0;button.Tag=new CornerRadius(15);button.Padding=new(14,0,14,0);button.Margin=new(10,0,0,0);button.FontSize=12;button.VerticalAlignment=VerticalAlignment.Center;
                if(!Accessibility.HighContrast)button.Background=UI.Brush("#24FFFFFF");
                Grid.SetColumn(button,3);row.Children.Add(button);
            }
        }
        var content=new StackPanel{Margin=new(side+(line?9:14),line?7:picture?9:14,side+(line?12:picture?14:16),line?7:picture?9:14)};content.Children.Add(row);
        if(buttons.Count>0&&!picture)
        {
            var actions=new Grid{Margin=new(0,line?10:14,0,line?3:0)};
            for(int i=0;i<buttons.Count;i++)
            {
                if(i>0)actions.ColumnDefinitions.Add(new(){Width=new(8)});
                actions.ColumnDefinitions.Add(new());
                var button=ActionButton(buttons[i],tint);Grid.SetColumn(button,i*2);actions.Children.Add(button);
            }
            content.Children.Add(actions);
            if(line){actions.Visibility=Visibility.Collapsed;unfold=actions;}
        }
        Root=new Border{Child=content,Cursor=steady?Cursors.Arrow:Cursors.Hand,Background=look==NoticeLook.Glow&&!picture&&!Accessibility.HighContrast?NoticeLook.Light(tint):Brushes.Transparent};
        // Letters as wide as the font draws them: the reason of a request fits on one line.
        if(steady){body.Margin=new(0,line?0:1,line?0:-4,0);TextOptions.SetTextFormattingMode(Root,TextFormattingMode.Ideal);TextOptions.SetTextRenderingMode(Root,TextRenderingMode.Grayscale);}
        AutomationProperties.SetName(Root,NotificationCenterText.Kind(notice)+": "+headline);
        Root.MouseLeftButtonUp+=(_,e)=>{if(e.OriginalSource is DependencyObject source&&Inside<Button>(source))return;e.Handled=true;Activated?.Invoke();};
        Root.MouseEnter+=(_,_)=>Unfold(true);Root.MouseLeave+=(_,_)=>Unfold(false);
        Unfold(false);
    }
    // How many more requests wait, and the cross; the text below uses the whole width.
    private void Steady(Grid row,Grid corner,TextBlock title,NoticeCorner fixedCorner)
    {
        corner.Children.Clear();
        var parts=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(8,0,-5,0),VerticalAlignment=VerticalAlignment.Top};
        if(fixedCorner.More>0)
        {
            moreText.Text="+"+fixedCorner.More;moreText.TextWrapping=TextWrapping.NoWrap;more.Padding=new(7,1,7,1);more.Visibility=Visibility.Visible;more.VerticalAlignment=VerticalAlignment.Top;more.Margin=new(0,0,fixedCorner.Cross?8:5,0);
            more.Cursor=Cursors.Hand;more.ToolTip=Localization.Text("Click for the next");more.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;fixedCorner.Next();};
            parts.Children.Add(more);
        }
        if(fixedCorner.Cross)
        {
            close.Visibility=Visibility.Visible;close.Content=Icons.Create("x",18,Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#9A9DA4"));
            close.ToolTip=Localization.Text("Do not remind again");close.Background=Brushes.Transparent;close.BorderThickness=new(0);parts.Children.Add(close);
        }
        if(parts.Children.Count==0)return;
        if(line||title.Parent is not StackPanel words){Grid.SetColumn(parts,2);row.Children.Add(parts);return;}
        var head=new DockPanel();words.Children.Remove(title);DockPanel.SetDock(parts,Dock.Right);head.Children.Add(parts);head.Children.Add(title);words.Children.Insert(0,head);
    }
    // Waiting alerts are a number here and the edge of the next card below.
    internal void Waiting(int count)
    {
        if(steady)return;
        moreText.Text=count>0?Localization.Format("{0} more",count):"";
        more.Visibility=count>0&&!open?Visibility.Visible:Visibility.Collapsed;
        time.Visibility=count>0||open?Visibility.Collapsed:Visibility.Visible;
    }
    // Pointing at the alert shows the whole message, a close button and, on one line, the buttons.
    internal void Unfold(bool value)
    {
        open=value;
        body.TextWrapping=line&&!value?TextWrapping.NoWrap:TextWrapping.Wrap;
        body.MaxHeight=body.LineHeight*(value?6:line?1:2);
        if(!steady)close.Visibility=value?Visibility.Visible:Visibility.Collapsed;
        if(unfold!=null){unfold.Visibility=value?Visibility.Visible:Visibility.Collapsed;if(value&&Motion.Enabled)Motion.Fade(unfold,1,160);}
        if(steady)return;
        bool waiting=moreText.Text.Length>0;more.Visibility=waiting&&!value?Visibility.Visible:Visibility.Collapsed;time.Visibility=waiting||value?Visibility.Collapsed:Visibility.Visible;
    }

    private static Button ActionButton(NoticeButton action,Color tint)
    {
        var button=UI.CaptionButton(action.Caption,action.Run);
        IslandNoticeStyle.Pill(button,action.Primary);
        button.Tag=new CornerRadius(12);button.Margin=new(0);button.Padding=new(8,0,8,0);button.HorizontalAlignment=HorizontalAlignment.Stretch;button.MinWidth=0;button.FontSize=12.5;
        if(!Accessibility.HighContrast)
        {
            button.Background=action.Primary?NoticeLook.Shade(tint,.34):UI.Brush("#14FFFFFF");
            button.Foreground=action.Primary?Brushes.White:UI.Brush("#E6E7EA");
        }
        return button;
    }

    // The first picture of the file, 47 by 29 as on the mockup.
    private static FrameworkElement Thumbnail(string? path)
    {
        var tile=new Border{Width=47,Height=29,CornerRadius=new(8),Background=UI.Brush("#1FFFFFFF")};
        try
        {
            if(path!=null&&File.Exists(path))
            {
                using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                var image=new System.Windows.Media.Imaging.BitmapImage();image.BeginInit();image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;image.DecodePixelHeight=87;image.StreamSource=file;image.EndInit();image.Freeze();
                tile.Background=new ImageBrush(image){Stretch=Stretch.UniformToFill};
            }
        }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or System.Runtime.InteropServices.COMException){/* A plain tile stays. */}
        return tile;
    }
    // The approved alerts draw the timer, the meeting and the error as solid signs.
    private static FrameworkElement? Filled(string icon,double size,Brush ink)
    {
        string? data=icon switch
        {
            "timer"=>"F0 M10,1.5 H14 V3.5 H10 Z M12,4.5 A8.5,8.5 0 1 1 11.99,4.5 Z M11.1,8 V13.6 H12.9 V8 Z",
            "calendar"=>"F0 M7,2 H9 V4 H15 V2 H17 V4 H18 A3,3 0 0 1 21,7 V19 A3,3 0 0 1 18,22 H6 A3,3 0 0 1 3,19 V7 A3,3 0 0 1 6,4 H7 Z M5,9.5 V19 A1,1 0 0 0 6,20 H18 A1,1 0 0 0 19,19 V9.5 Z M7,12 H9 V14 H7 Z M11,12 H13 V14 H11 Z M15,12 H17 V14 H15 Z M7,16 H9 V18 H7 Z M11,16 H13 V18 H11 Z",
            "error-circle"=>"F0 M12,2 A10,10 0 1 1 11.99,2 Z M11,6.5 V13.5 H13 V6.5 Z M11,15.5 V17.5 H13 V15.5 Z",
            "downloads"=>"M11,3 H13 V13.6 L16.8,9.8 L18.2,11.2 L12,17.4 L5.8,11.2 L7.2,9.8 L11,13.6 Z M5,19 H19 V21 H5 Z",
            // Fluent UI System Icons, arrow_sync_24_regular.
            "arrow-sync"=>"F1 M16.25 5.18c-.25.33-.19.8.14 1.05a7.24 7.24 0 0 1-3.6 12.98l.68-.68a.75.75 0 0 0-.98-1.13l-.08.07-2 2a.75.75 0 0 0-.07.98l.07.08 2 2a.75.75 0 0 0 1.13-.98l-.07-.08-.75-.75A8.75 8.75 0 0 0 17.3 5.04a.75.75 0 0 0-1.05.14m-5.72-3.71c-.3.3-.3.77 0 1.06l.75.75a8.75 8.75 0 0 0-4.85 15.47.75.75 0 1 0 .96-1.16A7.23 7.23 0 0 1 11.2 4.8l-.68.68a.75.75 0 1 0 1.06 1.06l2-2c.3-.3.3-.77 0-1.06l-2-2a.75.75 0 0 0-1.06 0",
            "chat"=>"M12,2 A10,10 0 1 1 7,20.7 L2,22 L3.3,17 A10,10 0 0 1 12,2 Z M7.5,9 H16.5 V11 H7.5 Z M7.5,13 H13.5 V15 H7.5 Z",
            _=>null
        };
        return data==null?null:new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Fill=ink,Width=size,Height=size,Stretch=Stretch.Uniform};
    }
    private static FrameworkElement Face(InternalNotice notice,Color tint,string? icon,double size)
    {
        if(notice.Kind=="gif")return Thumbnail(notice.Files?.FirstOrDefault());
        if(icon!=null)
        {
            var sign=Filled(icon,size*.5,new SolidColorBrush(tint))??Icons.Create(icon,size*.5,new SolidColorBrush(tint));sign.HorizontalAlignment=HorizontalAlignment.Center;sign.VerticalAlignment=VerticalAlignment.Center;
            return new Border{Width=size,Height=size,CornerRadius=new(Math.Round(size*.36)),Background=Accessibility.HighContrast?Brushes.Transparent:NoticeLook.Shade(tint,.22),Child=sign};
        }
        if(!NoticeLook.Messenger(notice))return NoticeAvatar.Create(notice,size);
        // A person: their initial, with the messenger on the corner.
        var host=new Grid{Width=size,Height=size};
        host.Children.Add(new Ellipse{Fill=Person(notice.Title)});
        var letter=UI.Text(NoticeAvatar.Initial(notice.Title),size*.42);letter.FontWeight=FontWeights.Bold;letter.Foreground=Brushes.White;letter.HorizontalAlignment=HorizontalAlignment.Center;host.Children.Add(letter);
        double badge=Math.Round(size*.43);
        FrameworkElement logo=ExternalAppIcons.Get(notice.AppId) is {} image
            ?new Image{Source=image,Stretch=Stretch.Uniform,Width=badge-2,Height=badge-2}:Filled("chat",badge*.62,Brushes.White)!;
        logo.HorizontalAlignment=HorizontalAlignment.Center;logo.VerticalAlignment=VerticalAlignment.Center;
        host.Children.Add(new Border
        {
            Width=badge+4,Height=badge+4,CornerRadius=new(badge*.35+2),BorderThickness=new(2),BorderBrush=UI.Brush("#1C1D1F"),Child=logo,
            Background=ExternalAppIcons.Get(notice.AppId)==null?NoticeLook.Shade(tint,1):UI.Brush("#2A2D33"),
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,-5,-5)
        });
        return host;
    }
    private static readonly (int Light,int Deep)[] people=[(0xFFB38A,0xE0708F),(0x8FC7FF,0x5B7BE0),(0xA6E3B0,0x3F9E7C),(0xD9B3FF,0x8A63D2),(0xFFD98A,0xE08A4F),(0x8FE3E3,0x3E8FB0)];
    private static Brush Person(string name)
    {
        int hash=0;foreach(char c in name.ToLowerInvariant())hash=unchecked(hash*31+c);
        var (light,deep)=people[(int)((uint)hash%(uint)people.Length)];
        Color At(int value)=>Color.FromRgb((byte)(value>>16),(byte)(value>>8),(byte)value);
        var brush=new LinearGradientBrush(At(light),At(deep),new Point(.2,0),new Point(.8,1));brush.Freeze();return brush;
    }
    private static bool Inside<T>(DependencyObject source) where T:DependencyObject
    {for(DependencyObject? node=source;node!=null;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))if(node is T)return true;return false;}
}
