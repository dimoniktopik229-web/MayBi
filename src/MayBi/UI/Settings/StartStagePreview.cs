using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// The preview of the MayBi Start page (mockup v3-05): the menu itself, large in the middle of the wallpaper,
// with its character in the corner it opens from. A row under the pointer outlines its part of the menu.
internal static partial class PanelSettingPreviewScene
{
    internal sealed class StartStage
    {
        private readonly Grid root;
        private readonly Border outline=new(){CornerRadius=new(13),BorderThickness=new(2.5),BorderBrush=SettingsTheme.NeutralAccent,Background=UI.Brush("#14F2A07C"),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,Visibility=Visibility.Collapsed,Tag="MayFinderPreserve"};
        private readonly Dictionary<string,FrameworkElement> parts=new(StringComparer.Ordinal);
        private string? shown;

        internal StartStage(Grid root)
        {
            this.root=root;root.Children.Add(outline);Panel.SetZIndex(outline,10);
            root.SizeChanged+=(_,_)=>Place();root.Loaded+=(_,_)=>Place();
        }

        internal void Add(string id,FrameworkElement? part){if(part!=null)parts[id]=part;}
        internal FrameworkElement? Part(string id)=>parts.GetValueOrDefault(id);
        internal void Highlight(string? id){shown=id;Place();}

        private void Place()
        {
            outline.Visibility=Visibility.Collapsed;
            if(shown==null||!parts.TryGetValue(shown,out var part)||!part.IsVisible||part.ActualHeight<4||!part.IsDescendantOf(root))return;
            var bounds=part.TransformToAncestor(root).TransformBounds(new Rect(part.RenderSize));
            bounds.Inflate(8,5);bounds.Intersect(new Rect(3,3,Math.Max(1,root.ActualWidth-6),Math.Max(1,root.ActualHeight-6)));
            if(bounds.IsEmpty)return;
            outline.Margin=new(bounds.X,bounds.Y,0,0);outline.Width=bounds.Width;outline.Height=bounds.Height;
            outline.Visibility=Visibility.Visible;
        }
    }

    internal const string StartLookSection="Start look",StartPetSection="Start pet",StartPinsSection="Start pins";

    // "Side" is the wallpaper kept free beside the menu; the small style pictures keep almost none.
    internal static StartStage DrawStartStage(Canvas canvas,Settings s,string section,Action<string> pickCorner,ImageSource? picture=null,double side=300)
    {
        bool look=section==StartLookSection,pins=section==StartPinsSection;
        const double radius=22;
        double width=CornerStartVisual.MaximumViewport.Width;
        var palette=MayFinderAppearance.For(s);
        var root=new Grid{Width=width,MinHeight=pins?330:430,IsHitTestVisible=false,Focusable=false};
        KeyboardNavigation.SetTabNavigation(root,KeyboardNavigationMode.None);
        System.Windows.Automation.AutomationProperties.SetAutomationId(root,CardPartPrefix+"StartMenu");
        // The wallpaper would shine through the menu's glass without the blur of the real one.
        var paper=new Border{CornerRadius=new(radius),Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(palette.Light?"#D0F1F2F4":"#C4121519"),Tag="MayFinderPreserve"};
        var skin=new Border{CornerRadius=new(radius),Background=CornerStartVisual.Surface(palette,s),BorderBrush=CornerStartVisual.Line(palette,s),BorderThickness=new(1),Tag="MayFinderPreserve"};
        // Where the look is chosen, the real wallpaper shows how much of the desktop the glass lets through.
        Border? desktop=null;
        if(look&&palette.Style=="Glass"&&!s.StartBackgroundSolid&&!Accessibility.HighContrast)
        {
            desktop=new Border{Background=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill},Tag="MayFinderPreserve"};
            double strength=double.IsFinite(s.StartBackdropBlur)?Math.Clamp(s.StartBackdropBlur,0,1):.35;
            if(strength>0)desktop.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=36*strength,RenderingBias=System.Windows.Media.Effects.RenderingBias.Performance};
            root.Children.Add(new Canvas{Children={desktop}});
        }
        else root.Children.Add(paper);
        root.Children.Add(skin);
        var photo=StartBackground.Surface(s,picture);photo.Margin=new(51,0,0,0);photo.VerticalAlignment=VerticalAlignment.Top;root.Children.Add(photo);

        var stage=new StartStage(root);
        var body=new Grid();
        for(int row=0;row<4;row++)body.RowDefinitions.Add(new());
        var header=CornerStartVisual.Header(UI.Caption(Localization.Text("Good evening.").TrimEnd('.'),21,palette.Ink),
            UI.Caption(DateTime.Now.ToString("dddd, d MMMM",Localization.DisplayCulture),11.5,palette.Muted),new(),new(1,1),palette,()=>{});
        header.Face.Visibility=s.StartShowGreeting&&!pins?Visibility.Visible:Visibility.Hidden;
        body.Children.Add(header.Header);stage.Add("greeting",header.Face);
        bool searching=section=="Start search";
        var (search,placeholder)=CornerStartVisual.Search(UI.Input("Search MayBi Start",searching?Localization.Text("Plan¦search"):"","Search pinned apps and tools"),palette);
        placeholder.Visibility=searching?Visibility.Hidden:Visibility.Visible;
        body.Children.Add(search);stage.Add("search",search);
        var (rail,dock,_)=CornerStartVisual.Footer(palette,null,s);
        body.Children.Add(rail);
        var list=new StackPanel();
        if(searching)StartResults(list,s,palette,stage);
        else
        {
            var pinned=CornerStartWindow.PinnedPreview(s,Math.Max(64,width-87),palette);
            list.Children.Add(pinned);stage.Add("pinned",pinned);
            // The shortcuts page shows only the pinned part.
            var recent=pins?null:CornerStartWindow.StartContentVisual(startExamples,s,palette);
            if(recent!=null){list.Children.Add(recent);stage.Add("recent",recent);}
            if(!pins&&s.StartShowMonitoring){var meters=StartMonitoringPreview(s);list.Children.Add(meters);stage.Add("monitoring",meters);}
            if(s.StartShowTools&&!pins)
            {
                var chips=new Grid{Margin=new(0,10,0,0)};CornerStartWindow.FillChips(chips,palette,null);
                list.Children.Add(chips);stage.Add("tools",chips);
            }
        }
        body.Children.Add(list);
        CornerStartVisual.Layout(body,header.Header,search,rail,list);
        if(!s.StartShowSearch&&!searching&&!pins)search.Visibility=Visibility.Collapsed;
        if(!searching&&!pins)ArrangeStart(body,list,header.Header,search,stage,s.StartSectionOrder);
        root.Children.Add(body);
        root.Opacity=s.StartMenuEnabled||look||pins?1:.4;

        // The menu takes the height of what is in it; the scene fits it between the edges.
        bool phone=section=="MayBi Start"&&s.StartMenuEnabled&&s.StartMenuPhonePanel;
        FrameworkElement? companion=null;
        if(phone)
        {
            companion=StartCompanionPanel.PhonePreview(L("Phone¦sample"),palette,430,s);
            companion.IsHitTestVisible=false;canvas.Children.Add(companion);
        }
        canvas.Children.Add(root);
        void Fit()
        {
            double height=Math.Max(root.ActualHeight,root.MinHeight);
            double total=width+(phone?StartCompanionPanel.Gap*3+StartCompanionPanel.PanelWidth:0);
            double zoom=Math.Min(1.15,Math.Min(canvas.Height*.93/height,(canvas.Width-side)/total));
            double x=(canvas.Width-total*zoom)/2,y=(canvas.Height-height*zoom)/2;
            root.RenderTransform=new ScaleTransform(zoom,zoom);Canvas.SetLeft(root,x);Canvas.SetTop(root,y);
            root.Clip=new RectangleGeometry(new Rect(0,0,width,height),radius,radius);
            if(desktop!=null)
            {
                desktop.Width=canvas.Width/zoom;desktop.Height=canvas.Height/zoom;
                Canvas.SetLeft(desktop,-x/zoom);Canvas.SetTop(desktop,-y/zoom);
            }
            if(companion==null)return;
            companion.Height=height;companion.RenderTransform=new ScaleTransform(zoom,zoom);
            Canvas.SetLeft(companion,x+(width+StartCompanionPanel.Gap*3)*zoom);Canvas.SetTop(companion,y);
        }
        Fit();root.SizeChanged+=(_,_)=>Fit();

        if(s.StartMenuEnabled&&!look&&!pins)
        {
            const double zoom=1.25;
            var size=StartPreviewFaceSize(s);
            var pet=StartDrop(s,size,0,0,false);
            var at=CornerStartLayout.Position(new Rect(12,4,canvas.Width-24,canvas.Height-8),zoom,size.Width,size.Height,s.StartMenuCorner);
            // The top corners hold the caption and the preview buttons.
            if(CornerStartLayout.Top(s.StartMenuCorner))at.Y=Math.Min(76,Math.Max(0,canvas.Height-size.Height*zoom));
            PlaceFinderVisual(canvas,pet,at,zoom);
        }
        if(section=="Start position"&&s.StartMenuEnabled)
            foreach(string corner in CornerStartLayout.Corners)
                if(corner!=s.StartMenuCorner)canvas.Children.Add(CornerTarget(canvas,corner,pickCorner));
        return stage;
    }

    // The person's own order of the parts, as in the real menu: what leads stays above the list, the rest follows in it.
    private static void ArrangeStart(Grid body,StackPanel list,FrameworkElement header,FrameworkElement search,StartStage stage,string order)
    {
        var plan=StartSections.Arrange(order);
        FrameworkElement? Element(string id)=>id switch{"Greeting"=>header,"Search"=>search,_=>stage.Part(id.ToLowerInvariant())};
        for(int row=0;row<plan.Top.Length;row++)Grid.SetRow(Element(plan.Top[row])!,row);
        list.Children.Clear();
        foreach(string id in plan.ToolsFixed?[..plan.List,"Tools"]:plan.List)
        {
            if(Element(id) is not {} element)continue;
            if(id is "Greeting" or "Search"){body.Children.Remove(element);element.Margin=new(0,6,0,8);}
            list.Children.Add(element);
        }
    }

    // What one query finds: programs, files and the web, each only while its source is on.
    private static void StartResults(StackPanel list,Settings s,MayFinderAppearance.Palette palette,StartStage stage)
    {
        StackPanel Group(string id,string title,string icon,string name,string detail,bool on=true)
        {
            var group=new StackPanel{Margin=new(0,8,0,4),Visibility=on?Visibility.Visible:Visibility.Collapsed};
            var heading=UI.Caption(title,11,palette.Muted);heading.FontWeight=FontWeights.SemiBold;heading.Margin=new(2,0,0,6);group.Children.Add(heading);
            var line=new DockPanel();
            var glyph=StartLineIcons.Create(icon,20,palette.Ink);glyph.Margin=new(0,0,11,0);glyph.VerticalAlignment=VerticalAlignment.Center;line.Children.Add(glyph);
            var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            words.Children.Add(Line(name,13,palette.Ink));words.Children.Add(Line(detail,10.5,palette.Muted));line.Children.Add(words);
            group.Children.Add(new Border{Child=line,Background=palette.Tile,BorderBrush=palette.Line,BorderThickness=new(.7),CornerRadius=new(12),Padding=new(13,8,13,9)});
            list.Children.Add(group);stage.Add(id,group);
            return group;
        }
        TextBlock Line(string text,double size,Brush ink)
        {
            var line=UI.Text(text,size,ink);line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;return line;
        }
        Group("apps","Applications","grid",L("Plan Board"),L("Program¦result"),s.StartSearchApps);
        Group("files","Files","notes",L("Plan.pdf"),L("Documents"),s.StartSearchEverything);
        string browser=s.StartBrowsers.Find(item=>item.Path==s.StartSearchBrowser)?.Name??L("System default");
        var web=Group("web","Internet","search",Localization.Format("Search {0} for “Plan”",L(s.StartSearchEngine)),"Ctrl + Enter · "+browser,s.StartSearchWeb);
        web.Children.Add(new Border{Child=Line(StartWebSearch.Url(s.StartSearchEngine,Localization.Text("Plan¦search")),10.5,palette.Muted),Margin=new(3,6,0,0)});
    }

    private static Border CornerTarget(Canvas canvas,string corner,Action<string> pick)
    {
        // Two targets share one side, so both must fit under the caption of a low preview.
        const double width=132,top=74,bottom=20;
        double height=Math.Clamp((canvas.Height-top-bottom-12)/2,34,92);
        var name=UI.Caption(corner switch{"BottomLeft"=>"Bottom left","TopRight"=>"Top right","TopLeft"=>"Top left",_=>"Bottom right"},14,Brushes.White);
        name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.Wrap;name.TextAlignment=TextAlignment.Center;
        name.HorizontalAlignment=HorizontalAlignment.Center;name.VerticalAlignment=VerticalAlignment.Center;name.MaxWidth=height<56?width-12:84;
        var frame=new Rectangle{RadiusX=18,RadiusY=18,Stroke=UI.Brush("#C8FFFFFF"),StrokeThickness=2,StrokeDashArray=[4,3],Fill=UI.Brush("#26101418")};
        var target=new Border{Width=width,Height=height,Background=Brushes.Transparent,Cursor=Cursors.Hand,Tag="MayFinderPreserve",
            Child=new Grid{Children={frame,name}}};
        System.Windows.Automation.AutomationProperties.SetAutomationId(target,"start-corner-target:"+corner);
        target.MouseEnter+=(_,_)=>frame.Fill=UI.Brush("#50F2A07C");
        target.MouseLeave+=(_,_)=>frame.Fill=UI.Brush("#26101418");
        target.MouseLeftButtonUp+=(_,args)=>{args.Handled=true;pick(corner);};
        Canvas.SetLeft(target,CornerStartLayout.Left(corner)?26:canvas.Width-width-26);
        Canvas.SetTop(target,CornerStartLayout.Top(corner)?top:canvas.Height-height-bottom);
        return target;
    }
}
