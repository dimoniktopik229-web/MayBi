using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MayDockWindow
{
    private readonly Button recentButton;
    private readonly ScaleTransform recentArrowHoverScale=new(1,1);
    private string recentArrowEdge="";
    private bool HasRecentLip=>SurfaceSettings.MayDockRecentDockSide=="Center"&&recentButton.Visibility==Visibility.Visible;
    private bool ShowsRecentLip=>HasRecentLip&&recentButton.Opacity>0;

    internal (bool Horizontal,int Segments,int Recent,double IconWidth,double IndicatorOpacity,double IndicatorWidth,double IndicatorHeight) DiagnosticPanelOptions()
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();
        var tile=tiles.Values.FirstOrDefault(t=>t.Entry.Windows.Length>0);
        return(horizontal,SurfaceSettings.MayDockSegmented?railSegmentCount:0,recentButton.Visibility==Visibility.Visible?1:0,tile?.ArtworkWidth??0,tile?.IndicatorOpacity??0,tile?.IndicatorWidth??0,tile?.IndicatorHeight??0);
    }
    private int railSegmentCount;
    internal bool DiagnosticRecentContinuity()
    {
        if(!coordinator.Fixture||!recentButton.IsVisible)return false;
        var glyph=recentButton.TranslatePoint(new(recentButton.ActualWidth/2,recentButton.ActualHeight/2),rail);
        double axis=horizontal?glyph.X:glyph.Y,cross=horizontal?glyph.Y:glyph.X;
        double padding=HasRecentLip&&SurfaceSettings.MayDockEdge is "Bottom" or "Right"?RecentFilesArrowVisual.LipReserve:0;
        double target=railCross/2+padding;
        for(double point=Math.Min(cross,target);point<=Math.Max(cross,target);point+=.5)
            if(!rail.Data.FillContains(horizontal?new Point(axis,point):new Point(point,axis)))return false;
        return true;
    }
    internal bool DiagnosticRecentClearOfTiles()
    {
        if(!coordinator.Fixture||!recentButton.IsVisible||recentButton.Content is not Visual glyph)return false;
        var arrowGlyph=Diagnostics.Descendants(glyph).OfType<System.Windows.Shapes.Path>().LastOrDefault();
        if(arrowGlyph==null)return false;
        glyph=arrowGlyph;
        var glyphBounds=glyph.TransformToAncestor(surface).TransformBounds(VisualTreeHelper.GetDescendantBounds(glyph));
        return motionItems.Where(item=>item.Size>0).All(item=>
        {
            var tile=item.Element.TransformToAncestor(surface).TransformBounds(VisualTreeHelper.GetDescendantBounds(item.Element));
            var overlap=Rect.Intersect(glyphBounds,tile);
            return overlap.IsEmpty||overlap.Width<=0||overlap.Height<=0
                ||!DockPanelOptionsDiagnostics.DrawingsOverlap(glyph,item.Element,surface,overlap);
        });
    }
    internal (string? Count,int Windows,bool Halo,bool TopBadge) DiagnosticRichIndicator()
        =>coordinator.Fixture?tiles.Values.MaxBy(tile=>tile.Entry.Windows.Length)?.IndicatorPresentation??default:default;
    private Button CreateRecentArrow()
    {
        var button=CreateButton(Localization.Text("Recent files"),20,20);
        button.Margin=new(0);button.Visibility=Visibility.Collapsed;
        button.Click+=(_,_)=>{if(button.ContextMenu?.IsOpen==true)button.ContextMenu.IsOpen=false;else RecentFilesMenu(button);};
        button.MouseEnter+=(_,_)=>SetRecentArrowHover(true);
        button.MouseLeave+=(_,_)=>SetRecentArrowHover(false);
        button.IsVisibleChanged+=(_,_)=>SetRecentArrowHover(button.IsMouseOver);
        button.GotKeyboardFocus+=(_,_)=>RefreshRecentFocus();button.LostKeyboardFocus+=(_,_)=>RefreshRecentFocus();
        button.PreviewMouseRightButtonUp+=(_,e)=>{var menu=new ContextMenu();menu.Items.Add(RecentShapeMenu());menu.Items.Add(Menu("Hide recent files addon",()=>{SurfaceSettings.MayDockRecentFilesEnabled=false;app.ChangeSettings();}));PresentMenu(button,menu);e.Handled=true;};
        return button;
    }
    private void RefreshRecentFocus()=>UpdateMagnification(surface.IsMouseOver?Mouse.GetPosition(line):null,invalidate:true);
    private void SetRecentArrowHover(bool hovered)
        =>RecentFilesArrowVisual.SetHover(recentArrowHoverScale,hovered&&recentButton.IsVisible&&recentButton.Opacity>0);

    private void ConfigureRecentArrow()
    {
        var s=SurfaceSettings;
        recentButton.Visibility=s.MayDockRecentFilesEnabled?Visibility.Visible:Visibility.Collapsed;
        if(!s.MayDockRecentFilesEnabled&&recentButton.ContextMenu is {IsOpen:true} open)open.IsOpen=false;
        string look=$"{s.MayDockEdge}/{s.MayDockRecentDockSide}/{s.MayDockCornerRadius}/{MayFinderAppearance.EffectiveStyle}/{Accessibility.HighContrast}";
        if(look==recentArrowEdge)
        {
            SetRecentArrowHover(recentButton.IsMouseOver);
            if(recentButton.ContextMenu is {IsOpen:true,IsLoaded:true} menu
                &&menu.Template?.FindName("RecentFilesChevron",menu) is FrameworkElement {RenderTransform:ScaleTransform scale}
                &&menu.Template.FindName("CloseRecentFiles",menu) is Button close)
                RecentFilesArrowVisual.SetHover(scale,close.IsMouseOver);
            return;
        }
        recentArrowEdge=look;
        if(recentButton.ContextMenu is {IsOpen:true} previous)previous.IsOpen=false;
        recentButton.Opacity=1;
        RefreshRecentGlyph(false);
        SetRecentArrowHover(recentButton.IsMouseOver);
        SetTooltip(recentButton,Localization.Text("Recent files"));
    }
    private void RefreshRecentGlyph(bool open)
    {
        string edge=SurfaceSettings.MayDockEdge;
        if(open)edge=edge switch{"Top"=>"Bottom","Bottom"=>"Top","Left"=>"Right",_=>"Left"};
        recentButton.Content=SurfaceSettings.MayDockRecentDockSide=="Corner"
            ?RecentFilesArrowVisual.CreateCorner(SurfaceSettings.MayDockEdge,MayFinderAppearance.Ink,SurfaceSettings.MayDockCornerRadius,open,recentArrowHoverScale)
            :RecentFilesArrowVisual.Create(edge,15,MayFinderAppearance.Ink,recentArrowHoverScale);
    }
    private void PositionRecentArrow()
    {
        bool center=SurfaceSettings.MayDockRecentDockSide=="Center",far=SurfaceSettings.MayDockEdge is "Top" or "Left";
        double length=center?58:RecentFilesArrowVisual.CornerLength;
        double insetDepth=center?20:RecentFilesArrowVisual.CornerDepth;
        recentButton.Width=horizontal?length:insetDepth;
        recentButton.Height=horizontal?insetDepth:length;
        recentButton.HorizontalAlignment=horizontal?(center?HorizontalAlignment.Center:HorizontalAlignment.Right):(far?HorizontalAlignment.Right:HorizontalAlignment.Left);
        recentButton.VerticalAlignment=horizontal?(far?VerticalAlignment.Bottom:VerticalAlignment.Top):(center?VerticalAlignment.Center:VerticalAlignment.Bottom);
        double lift=center?(far?9:-9):0;
        recentButton.RenderTransform=center?new TranslateTransform(horizontal?0:lift,horizontal?lift:0):Transform.Identity;
    }
    private MenuItem RecentShapeMenu()
    {
        var parent=new MenuItem{Header=Localization.Text("Recent arrow shape")};
        var s=SurfaceSettings;
        void Add(string label,string side)
        {
            var item=Menu(label,()=>{s.MayDockRecentDockSide=side;s.MayDockRecentFilesEnabled=true;app.ChangeSettings();});
            item.IsCheckable=true;item.IsChecked=s.MayDockRecentFilesEnabled&&s.MayDockRecentDockSide==side;
            parent.Items.Add(item);
        }
        Add("Soft lip","Center");Add("Corner cut","Corner");
        return parent;
    }
    private async void RecentFilesMenu(FrameworkElement anchor)
    {
        var menu=new ContextMenu{MaxHeight=480,MinWidth=220,MaxWidth=360};
        ConfigureRecentPanel(menu);
        var loading=RecentStatus(menu,"Loading recent files…");PresentMenu(anchor,menu);
        if(coordinator.Fixture)
        {
            menu.Items.Remove(loading);
            foreach(var name in new[]{"План.md","Эскиз.png","Отчёт.pdf","Архив.zip","Фото.jpg"})
                AddRecentRow(menu,new Shortcut{Name=name,Target=@"D:\Fixture\"+name},false);
            return;
        }
        try
        {
            var files=await DockRecentFiles.ReadAsync();if(!menu.IsOpen)return;menu.Items.Remove(loading);
            if(files.Length==0)RecentStatus(menu,"No recent local files.");
            foreach(var file in files)
            {
                AddRecentRow(menu,file,true);
            }
        }
        catch{if(menu.IsOpen){menu.Items.Clear();RecentStatus(menu,"Recent files could not be read.");}}
    }
    private MenuItem RecentStatus(ContextMenu menu,string caption)
    {
        var panel=new FrameworkElementFactory(typeof(StackPanel));menu.ItemsPanel=new ItemsPanelTemplate(panel);
        var item=new MenuItem{Header=new TextBlock{Text=Localization.Text(caption),TextWrapping=TextWrapping.Wrap,MaxWidth=260,Margin=new Thickness(4)},IsEnabled=false};menu.Items.Add(item);return item;
    }
    private void ConfigureRecentPanel(ContextMenu menu)
    {
        bool center=SurfaceSettings.MayDockRecentDockSide=="Center";
        int columns=center?5:3;
        menu.MinWidth=0;menu.MaxWidth=460;menu.Width=center?Math.Clamp(railWidth,300,460):285;
        var grid=new FrameworkElementFactory(typeof(System.Windows.Controls.Primitives.UniformGrid));
        grid.SetValue(System.Windows.Controls.Primitives.UniformGrid.ColumnsProperty,columns);
        menu.ItemsPanel=new ItemsPanelTemplate(grid);
        menu.Tag=menu.ItemsPanel;
        var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(14));border.SetValue(Border.PaddingProperty,new Thickness(8));border.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.SetBinding(Border.BorderBrushProperty,new System.Windows.Data.Binding("BorderBrush"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        var body=new FrameworkElementFactory(typeof(StackPanel));
        var heading=new FrameworkElementFactory(typeof(TextBlock));heading.SetValue(TextBlock.TextProperty,Localization.Text("Recent files"));heading.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);heading.SetValue(FrameworkElement.MarginProperty,new Thickness(4,2,4,8));
        body.AppendChild(heading);body.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));border.AppendChild(body);
        if(center)
        {
            string edge=SurfaceSettings.MayDockEdge;
            border.SetValue(FrameworkElement.MarginProperty,edge switch
            {
                "Top"=>new Thickness(0,0,0,9),
                "Left"=>new Thickness(0,0,9,0),
                "Right"=>new Thickness(9,0,0,0),
                _=>new Thickness(0,9,0,0)
            });
            var shell=new FrameworkElementFactory(typeof(Grid));shell.AppendChild(border);
            var lipHost=new FrameworkElementFactory(typeof(Grid));
            lipHost.SetValue(FrameworkElement.WidthProperty,60d);
            lipHost.SetValue(FrameworkElement.HeightProperty,12d);
            lipHost.SetValue(FrameworkElement.HorizontalAlignmentProperty,edge switch{"Left"=>HorizontalAlignment.Right,"Right"=>HorizontalAlignment.Left,_=>HorizontalAlignment.Center});
            lipHost.SetValue(FrameworkElement.VerticalAlignmentProperty,edge switch{"Top"=>VerticalAlignment.Bottom,"Bottom"=>VerticalAlignment.Top,_=>VerticalAlignment.Center});
            lipHost.SetValue(FrameworkElement.LayoutTransformProperty,new RotateTransform(edge switch{"Top"=>180,"Left"=>90,"Right"=>-90,_=>0}));
            shell.AppendChild(lipHost);
            var lip=new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
            const string curve="M 1,9.5 C 14,9.5 17,2 30,2 C 43,2 46,9.5 59,9.5";
            lip.SetValue(System.Windows.Shapes.Path.DataProperty,Geometry.Parse(curve+" L 59,11 L 1,11 Z"));
            lip.SetBinding(System.Windows.Shapes.Path.FillProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
            lipHost.AppendChild(lip);
            var outline=new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
            outline.SetValue(System.Windows.Shapes.Path.DataProperty,Geometry.Parse(curve));
            outline.SetValue(System.Windows.Shapes.Path.StrokeThicknessProperty,1d);
            outline.SetBinding(System.Windows.Shapes.Path.StrokeProperty,new System.Windows.Data.Binding("BorderBrush"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
            lipHost.AppendChild(outline);
            var panelArrowHoverScale=new ScaleTransform(1,1);
            var chevron=new FrameworkElementFactory(typeof(System.Windows.Shapes.Path),"RecentFilesChevron");
            chevron.SetValue(System.Windows.Shapes.Path.DataProperty,Geometry.Parse("M 1,1 L 4.5,4.5 L 8,1"));
            chevron.SetValue(System.Windows.Shapes.Path.StrokeThicknessProperty,1.25);
            chevron.SetValue(System.Windows.Shapes.Path.StrokeStartLineCapProperty,PenLineCap.Round);
            chevron.SetValue(System.Windows.Shapes.Path.StrokeEndLineCapProperty,PenLineCap.Round);
            chevron.SetValue(System.Windows.Shapes.Path.StrokeLineJoinProperty,PenLineJoin.Round);
            chevron.SetValue(FrameworkElement.WidthProperty,9d);chevron.SetValue(FrameworkElement.HeightProperty,6d);
            chevron.SetValue(FrameworkElement.MarginProperty,new Thickness(0,4,0,0));
            chevron.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);chevron.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Top);
            chevron.SetValue(FrameworkElement.RenderTransformOriginProperty,new Point(.5,.5));
            chevron.AddHandler(LoadedEvent,new RoutedEventHandler((sender,_)=>((FrameworkElement)sender).RenderTransform=panelArrowHoverScale));
            chevron.SetBinding(System.Windows.Shapes.Path.StrokeProperty,new System.Windows.Data.Binding("Foreground"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
            lipHost.AppendChild(chevron);
            var clickTarget=new FrameworkElementFactory(typeof(Border));
            clickTarget.SetValue(Border.BackgroundProperty,Brushes.Transparent);
            var close=new FrameworkElementFactory(typeof(Button),"CloseRecentFiles");
            close.SetValue(Control.TemplateProperty,new ControlTemplate(typeof(Button)){VisualTree=clickTarget});
            close.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,Localization.Text("Close recent files"));
            close.AddHandler(Mouse.MouseEnterEvent,new MouseEventHandler((_,_)=>RecentFilesArrowVisual.SetHover(panelArrowHoverScale,true)));
            close.AddHandler(Mouse.MouseLeaveEvent,new MouseEventHandler((_,_)=>RecentFilesArrowVisual.SetHover(panelArrowHoverScale,false)));
            close.AddHandler(Button.ClickEvent,new RoutedEventHandler((_,_)=>{menu.IsOpen=false;recentButton.Focus();}));
            lipHost.AppendChild(close);
            menu.Template=new ControlTemplate(typeof(ContextMenu)){VisualTree=shell};
        }
        else
        {
            menu.Template=new ControlTemplate(typeof(ContextMenu)){VisualTree=border};
            // The open menu captures the mouse while the corner arrow stays on the dock.
            menu.PreviewMouseMove+=(_,e)=>SetRecentArrowHover(new Rect(recentButton.RenderSize).Contains(e.GetPosition(recentButton)));
        }
        menu.Placement=PlacementMode.Custom;
            menu.CustomPopupPlacementCallback=(popup,target,offset)=>
            {
                double x=center?(target.Width-popup.Width)/2:target.Width-popup.Width;
                double y=SurfaceSettings.MayDockEdge=="Top"?target.Height+8:-popup.Height-8;
                if(!horizontal)return [new(new Point(SurfaceSettings.MayDockEdge=="Left"?target.Width+8:-popup.Width-8,center?(target.Height-popup.Height)/2:target.Height-popup.Height),PopupPrimaryAxis.Vertical)];
                return [new(new Point(x,y),PopupPrimaryAxis.Horizontal)];
            };
        string arrowLook=recentArrowEdge;
        bool OwnsArrow()=>ReferenceEquals(recentButton.ContextMenu,menu)&&recentArrowEdge==arrowLook;
        menu.Closed+=(_,_)=>{
            if(!OwnsArrow()||menu.IsOpen)return;
            recentButton.Opacity=1;
            RefreshRecentGlyph(false);
            SetRecentArrowHover(recentButton.IsMouseOver);
            RefreshRecentRail();
        };
        menu.Opened+=(_,_)=>
        {
            if(!OwnsArrow()||!menu.IsOpen)return;
            RefreshRecentGlyph(true);
            recentButton.Opacity=center?0:1;
            SetRecentArrowHover(recentButton.IsMouseOver);
            RefreshRecentRail();
            if(Motion.Enabled&&!Motion.SimplifyEffects)menu.BeginAnimation(OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(0,1,TimeSpan.FromMilliseconds(140)));
        };
        menu.PreviewKeyDown+=(_,e)=>
        {
            int step=e.Key switch{System.Windows.Input.Key.Left=>-1,System.Windows.Input.Key.Right=>1,System.Windows.Input.Key.Up=>-columns,System.Windows.Input.Key.Down=>columns,_=>0};
            if(step==0)return;
            var items=menu.Items.OfType<MenuItem>().Where(x=>x.IsEnabled).ToArray();if(items.Length==0)return;
            int current=Array.FindIndex(items,x=>x.IsKeyboardFocusWithin);
            items[Math.Clamp(current<0?0:current+step,0,items.Length-1)].Focus();e.Handled=true;
        };
    }
    private void AddRecentRow(ContextMenu menu,Shortcut file,bool canOpen)
    {
        if(menu.Tag is ItemsPanelTemplate panel)menu.ItemsPanel=panel;
        string glyph=Path.GetExtension(file.Target).ToLowerInvariant() switch{".png" or ".jpg" or ".jpeg"=>"image",_=>"file-text"};
        var row=new MenuItem{Header=file.Name.Length>48?file.Name[..45]+"…":file.Name,ToolTip=file.Target,Icon=SurfaceSettings.MayDockRecentFileIcons?Icons.Create(glyph,14,MayFinderAppearance.Ink):null};
        var content=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(2,5,2,5)};
        var artwork=row.Icon as FrameworkElement;row.Icon=null;
        if(artwork!=null){artwork.Margin=new Thickness(0,0,4,0);content.Children.Add(artwork);}
        content.Children.Add(new TextBlock{Text=file.Name,FontSize=11,MaxWidth=SurfaceSettings.MayDockRecentDockSide=="Center"?66:68,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center});
        row.Header=content;System.Windows.Automation.AutomationProperties.SetName(row,file.Name);
        var box=new FrameworkElementFactory(typeof(Border),"RecentItemChrome");box.SetValue(Border.CornerRadiusProperty,new CornerRadius(6));box.SetValue(Border.PaddingProperty,new Thickness(1));box.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(ContentPresenter.ContentSourceProperty,"Header");box.AppendChild(presenter);
        var template=new ControlTemplate(typeof(MenuItem)){VisualTree=box};
        var highlighted=new Trigger{Property=MenuItem.IsHighlightedProperty,Value=true};highlighted.Setters.Add(new Setter(Border.BackgroundProperty,Accessibility.HighContrast?SystemColors.HighlightBrush:MayFinderAppearance.Capsule,"RecentItemChrome"));template.Triggers.Add(highlighted);
        row.Template=template;
        row.Click+=(_,_)=>{if(canOpen)coordinator.Open(file);};menu.Items.Add(row);
    }
    internal (bool Open,int Files,bool GlyphVisible) DiagnosticRecentMenu()=>coordinator.Fixture
        ?(recentButton.ContextMenu?.IsOpen==true,recentButton.ContextMenu?.Items.OfType<MenuItem>().Count(x=>x.IsEnabled)??0,recentButton.IsVisible&&recentButton.Opacity>0)
        :default;
    internal bool DiagnosticShowsRecentLip()=>coordinator.Fixture&&ShowsRecentLip;
    internal (bool Fits,string Detail) DiagnosticRecentFits()
    {
        if(!coordinator.Fixture||!recentButton.IsVisible||recentButton.Content is not FrameworkElement artwork)
            return (false,"arrow unavailable");
        UpdateLayout();
        MayFinderGlass.Shape(this);
        var glyph=Diagnostics.Descendants(artwork).OfType<System.Windows.Shapes.Path>().LastOrDefault();
        if(glyph==null)return (false,"glyph unavailable");
        var ink=VisualTreeHelper.GetContentBounds(glyph);
        if(ink.IsEmpty)return (false,"empty glyph");
        var railInk=rail.RenderedGeometry.GetRenderBounds(new Pen(rail.Stroke,rail.StrokeThickness));
        var view=new Rect(0,0,ActualWidth,ActualHeight);
        var paintedRail=rail.TransformToAncestor(this).TransformBounds(railInk);
        // The along-row ends can paint a fraction of a DIP past the Path.
        // Both ends have free space in the window. Check the cross-axis slot
        // separately to catch a lip painted beyond its assigned layout.
        double crossStart=horizontal?railInk.Top:railInk.Left;
        double crossEnd=horizontal?railInk.Bottom:railInk.Right;
        double crossSize=railCross+(HasRecentLip?RecentFilesArrowVisual.LipReserve:0);
        bool railFits=crossStart>=-.05&&crossEnd<=crossSize+.05&&view.Contains(paintedRail);
        var inkOnDock=glyph.TransformToAncestor(this).TransformBounds(ink);
        var corners=new[]{inkOnDock.TopLeft,inkOnDock.TopRight,inkOnDock.BottomLeft,inkOnDock.BottomRight};
        int nativeCorners=corners.Count(point=>MayFinderGlass.Contains(this,point));
        var clippedAncestors=new List<string>();
        for(Visual? node=glyph;node!=null&&!ReferenceEquals(node,this);node=VisualTreeHelper.GetParent(node) as Visual)
        {
            if(VisualTreeHelper.GetClip(node) is not {} clip)continue;
            var local=ReferenceEquals(node,glyph)?ink:glyph.TransformToAncestor(node).TransformBounds(ink);
            if(!clip.FillContains(new RectangleGeometry(local)))clippedAncestors.Add(node.GetType().Name);
        }
        bool fits=railFits&&view.Contains(inkOnDock)&&nativeCorners==corners.Length&&clippedAncestors.Count==0;
        return (fits,$"rail cross {crossStart:F2}…{crossEnd:F2}/{crossSize:F2}, rail {paintedRail}, glyph {inkOnDock}, window {view}, native {nativeCorners}/4, clips {string.Join(",",clippedAncestors)}");
    }
    internal void DiagnosticRecentCapture(string path)
    {
        if(!coordinator.Fixture||recentButton.ContextMenu is not {IsOpen:true} menu)throw new InvalidOperationException();
        menu.UpdateLayout();StartVisualDiagnostics.Save(menu,path);
    }
    internal void DiagnosticRecentToggle()
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();
        if(recentButton.ContextMenu?.IsOpen==true){recentButton.ContextMenu.IsOpen=false;recentButton.Focus();}
        else recentButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    private void UpdateSegmentedRail()
    {
        // The pinned/running boundary is a cue on the shared glass, not a cut in it.
        // Only explicit custom dividers may split a segmented rail.
        RailSlot[] slots=SurfaceSettings.MayDockSegmented?motionItems.Select(item=>new RailSlot(item.Center,item.Length,
            customDividers.Values.Contains(item.Element))).ToArray():[];
        var body=CreateRailGeometry(SurfaceSettings,horizontal,railWidth,railCross,RailContentStart(),slots);
        railSegmentCount=body.Children.Count;
        if(!HasRecentLip){rail.Data=body;return;}
        Geometry shape=ShowsRecentLip
            ?new CombinedGeometry(GeometryCombineMode.Union,body,CreateRecentLipGeometry(SurfaceSettings,horizontal,railWidth,railCross))
            :body.Clone();
        if(SurfaceSettings.MayDockEdge is "Bottom" or "Right")
        {
            double padding=RecentFilesArrowVisual.LipReserve;
            shape.Transform=new TranslateTransform(horizontal?0:padding,horizontal?padding:0);
        }
        shape.Freeze();
        rail.Data=shape;
    }
    private void RefreshRecentRail()
    {
        UpdateSegmentedRail();
        RefreshRailBackdrop();
        MayFinderGlass.QueueShape(this);
    }
    internal readonly record struct RailSlot(double Center,double Length,bool Divider);

    internal static GeometryGroup CreateRailGeometry(IMayDockSurfaceSettings settings,bool horizontal,double length,double cross,
        double contentStart,IReadOnlyList<RailSlot> slots)
    {
        var group=new GeometryGroup{FillRule=FillRule.Nonzero};
        if(!double.IsFinite(length)||!double.IsFinite(cross)||length<=0||cross<=0)return group;
        double segmentStart=0;
        void Segment(double end)
        {
            double from=segmentStart,to=end;
            if(to-from<2)return;
            var rect=horizontal?new Rect(from,.5,to-from,cross-1):new Rect(.5,from,cross-1,to-from);
            double radius=Math.Min(cross/2,settings.MayDockCornerRadius);
            group.Children.Add(new RectangleGeometry(rect,radius,radius));
        }
        if(settings.MayDockSegmented)
        {
            foreach(var slot in slots)
            {
                if(!slot.Divider)continue;
                double gap=Math.Max(8,slot.Length),center=contentStart+slot.Center;
                double from=Math.Max(0,center-gap/2),to=Math.Min(length,center+gap/2);
                if(to<=from)continue;
                // Keep enough continuous glass around the handle for its outline and hit area.
                if(settings.MayDockRecentFilesEnabled&&
                   (settings.MayDockRecentDockSide=="Center"
                       ?from<length/2+12&&to>length/2-12
                       :to>length-RecentFilesArrowVisual.CornerLength))continue;
                if(to<=segmentStart)continue;
                Segment(Math.Max(from,segmentStart));segmentStart=to;
            }
        }
        Segment(length);group.Freeze();
        return group;
    }
    private double RailContentStart()
    {
        double axis=horizontal?Width:Height,offset=horizontal?scroll.HorizontalOffset:scroll.VerticalOffset;
        return reserve-offset-(axis-railWidth)/2;
    }
    private MenuItem PanelOptionsMenu()
    {
        var menu=new MenuItem{Header=Localization.Text("Dock layout and motion")};
        var edges=new MenuItem{Header=Localization.Text("Dock screen edge")};
        foreach(string edge in DockPlacement.Edges)
        {
            var selected=edge;var item=Menu(edge,()=>{SurfaceSettings.MayDockEdge=selected;app.ChangeSettings();});item.IsCheckable=true;item.IsChecked=SurfaceSettings.MayDockEdge==edge;edges.Items.Add(item);
        }
        menu.Items.Add(edges);
        void Toggle(string label,bool value,Action<bool> set){var item=new MenuItem{Header=Localization.Text(label),IsCheckable=true,IsChecked=value};item.Click+=(_,_)=>{set(item.IsChecked);app.ChangeSettings();};menu.Items.Add(item);}
        Toggle("Segmented dock",SurfaceSettings.MayDockSegmented,v=>SurfaceSettings.MayDockSegmented=v);
        Toggle("Recent files arrow addon",SurfaceSettings.MayDockRecentFilesEnabled,v=>SurfaceSettings.MayDockRecentFilesEnabled=v);
        menu.Items.Add(RecentShapeMenu());
        Toggle("Preview folders on hover",SurfaceSettings.MayDockFolderHoverPreview,v=>SurfaceSettings.MayDockFolderHoverPreview=v);
        menu.Items.Add(Menu("Reset dock position",()=>{SurfaceSettings.MayDockOffsetX=SurfaceSettings.MayDockOffsetY=0;app.ChangeSettings();}));
        return menu;
    }
}
