using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// One alert shown the way MayBi really delivers it: the island grows into the alert card
// (as OverlayWindow.OpenNotice builds it) and, when routed there, a Windows toast in the corner.
// Kind is the uppercase label over the title; Source names another app, otherwise the pet sends it.
internal sealed record StudioNotice(string Kind,string Title,string Detail,bool Island=true,bool Windows=false,
    string? File=null,string? Source=null,int Queued=1);

internal sealed partial class StudioDesktop
{
    private StudioNotice? sampleNotice;
    private Rect? NoticeIslandRect;

    internal StudioNotice? Notice
    {
        set{sampleNotice=value;NoticeIslandRect=null;if(draft!=null)Paint(draft);}
    }

    private bool PaintNoticeIsland(Settings s,IslandProfilePreview presentation)
    {
        NoticeIslandRect=null;
        if(sampleNotice is not {Island:true} n||state!="closed")return false;
        IslandProfilePreview.ApplySurface(surface,s,false,s.DockEdge);
        surface.GlassLift=1;
        double width=Math.Max(260,Math.Min(s.HoverWidth,screenWidth-24));
        var card=NoticeCard(s,n,width-(surface.Notch?64:32),presentation);
        card.Measure(new Size(card.Width,double.PositiveInfinity));
        double height=Math.Min(screenHeight-16,card.DesiredSize.Height+32);
        var rect=Placed(s,width,height);
        NoticeIslandRect=rect;
        surface.BeginUpdate();surface.Width=surface.SurfaceWidth=rect.Width;surface.Height=surface.SurfaceHeight=rect.Height;surface.EndUpdate();surface.Refresh();
        island.Width=content.Width=rect.Width;island.Height=content.Height=rect.Height;
        content.Clip=surface.Contour;
        content.Children.Clear();
        Canvas.SetLeft(card,(rect.Width-card.Width)/2);Canvas.SetTop(card,16);
        content.Children.Add(card);
        island.Opacity=Accessibility.HighContrast?1:s.Opacity;
        Canvas.SetLeft(island,rect.X);Canvas.SetTop(island,rect.Y);
        return true;
    }

    // The same parts as the real alert: sender and kind, title, text, the accent line, file actions and the alert actions.
    private static FrameworkElement NoticeCard(Settings s,StudioNotice n,double width,IslandProfilePreview presentation)
    {
        var root=new StackPanel{Width=Math.Max(120,width)};
        presentation.Scope(root,false);
        bool light=ThemeInk.GetTone(root)==Tone.Light&&!Accessibility.HighContrast;
        Brush ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:light?UI.Brush("#1C1C1E"):Brushes.White;
        Brush muted=Accessibility.HighContrast?SystemColors.GrayTextBrush:light?UI.Brush("#99000000"):UI.Brush("#B3FFFFFF");
        TextBlock Line(string text,double size,Brush brush){var line=new TextBlock{Text=text,FontSize=size,Foreground=brush,TextWrapping=TextWrapping.Wrap};return line;}

        var header=new DockPanel{Margin=new(0,0,0,12)};
        if(n.Queued>1)
        {
            var queue=Line(n.Queued+Localization.Text(" queued"),10,muted);queue.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(queue,Dock.Right);header.Children.Add(queue);
        }
        var avatar=Avatar(s,n,30);avatar.Margin=new(0,0,10,0);
        header.Children.Add(avatar);
        var kind=Line(n.Kind,10,muted);kind.VerticalAlignment=VerticalAlignment.Center;
        header.Children.Add(kind);
        root.Children.Add(header);
        var title=Line(n.Title,18,ink);title.FontWeight=FontWeights.SemiBold;title.Margin=new(0,0,0,6);
        root.Children.Add(title);
        var detail=Line(n.Detail,12,muted);detail.LineHeight=18;
        root.Children.Add(detail);
        root.Children.Add(new Border{Height=2,CornerRadius=new(1),Margin=new(0,15,0,4),
            Background=new LinearGradientBrush(UI.Brush("#C4C9D2").Color,UI.Brush("#30343C").Color,0)});
        if(n.File!=null)
        {
            var thumb=new Border{Width=32,Height=32,CornerRadius=new(6),Margin=new(0,0,10,0),Background=UI.Brush(light?"#14000000":"#22FFFFFF"),
                Child=Icons.Create("downloads",18,muted)};
            var row=new DockPanel{Margin=new(0,10,0,8)};
            row.Children.Add(thumb);
            row.Children.Add(Pill(root,n.File,false));
            root.Children.Add(row);
            root.Children.Add(Pills(root,"Open downloaded file","Show in folder","Add to shelf"));
        }
        var actions=Pills(root,"Dismiss","Next","Clear all","View all");
        actions.Margin=new(0,10,0,0);
        root.Children.Add(actions);
        return root;
    }

    private static FrameworkElement Avatar(Settings s,StudioNotice n,double size)
    {
        if(n.Source==null)return NoticeAvatar.CreatePet(size,s);
        var circle=new Grid{Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
        circle.Children.Add(new Ellipse{Fill=UI.Brush(NoticeAvatar.Color(n.Source))});
        var letter=new TextBlock{Text=NoticeAvatar.Initial(n.Source),FontSize=size*.42,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        circle.Children.Add(letter);
        return circle;
    }

    private static WrapPanel Pills(FrameworkElement scope,params string[] captions)
    {
        var row=new WrapPanel();
        foreach(string caption in captions){var pill=Pill(scope,Localization.Text(caption),true);pill.Margin=new(0,0,6,6);row.Children.Add(pill);}
        return row;
    }

    // A still copy of the island's caption buttons, in the island's own control colours.
    private static Border Pill(FrameworkElement scope,string text,bool centered)
    {
        Brush Resource(string key,string fallback)=>scope.TryFindResource(key) as Brush??scope.Resources[key] as Brush??UI.Brush(fallback);
        var label=new TextBlock{Text=text,FontSize=11,Foreground=Resource("ControlText","#FFFFFF"),TextTrimming=TextTrimming.CharacterEllipsis,
            HorizontalAlignment=centered?HorizontalAlignment.Center:HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
        return new Border{Child=label,MinHeight=30,Padding=new(9,4,9,4),CornerRadius=new(8),BorderThickness=new(1),
            Background=Resource("ControlFill","#2A2D33"),BorderBrush=Resource("ControlBorder","#40FFFFFF")};
    }

    // Windows 11 toast: app line on top, then the sender picture beside the title and text.
    private bool PaintNoticeToast(Settings s)
    {
        if(sampleNotice is not {} n){return false;}
        toast.Visibility=n.Windows?Visibility.Visible:Visibility.Collapsed;
        notice.Visibility=Visibility.Collapsed;
        if(!n.Windows)return true;
        var white=Brushes.White;var muted=UI.Brush("#B3FFFFFF");
        var app=new DockPanel{Margin=new(0,0,0,10)};
        var close=new TextBlock{Text="···    ✕",FontSize=11,Foreground=muted};DockPanel.SetDock(close,Dock.Right);app.Children.Add(close);
        var small=NoticeAvatar.CreatePet(16,s);small.Margin=new(0,0,8,0);app.Children.Add(small);
        app.Children.Add(new TextBlock{Text=n.Source??"MayBi",FontSize=11,Foreground=muted,VerticalAlignment=VerticalAlignment.Center});
        var picture=Avatar(s,n,44);picture.Margin=new(0,0,12,0);picture.VerticalAlignment=VerticalAlignment.Top;
        var title=new TextBlock{Text=n.Title,FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=white,TextWrapping=TextWrapping.Wrap};
        var body=new TextBlock{Text=n.Detail,FontSize=12,Foreground=muted,TextWrapping=TextWrapping.Wrap,Margin=new(0,2,0,0)};
        toast.Width=364;toast.Padding=new(16,12,16,14);toast.CornerRadius=new(8);
        toast.Background=UI.Brush("#F22B2B2B");toast.BorderBrush=UI.Brush("#30FFFFFF");toast.BorderThickness=new(1);
        toast.Child=new StackPanel{Children={app,new DockPanel{Children={picture,new StackPanel{Children={title,body}}}}}};
        toast.Measure(new Size(toast.Width,double.PositiveInfinity));
        Canvas.SetLeft(toast,screenWidth-toast.Width-16);
        Canvas.SetTop(toast,screenHeight-toast.DesiredSize.Height-(s.MayDockEnabled&&s.DockEdge=="Bottom"?96:20));
        return true;
    }
}
