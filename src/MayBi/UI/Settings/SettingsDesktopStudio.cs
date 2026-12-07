using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// Full-screen desktop preview: the person's desktop fills the window, the island and the dock can be
// dragged into place, and a glass settings panel (movable, resizable) floats on the left. Before/after
// splits the screen between the applied settings and the draft.
public sealed partial class SettingsWindow
{
    private Window? desktopStudio;
    // Where the person last left the studio panel, for the rest of this app session.
    private static Rect? studioPanelBounds;

    private static string StudioPartFor(string category)=>category switch
    {
        "MayDock" or "MayStage"=>StudioDesktop.DockPart,
        "Notifications"=>"notifications",
        _=>StudioDesktop.IslandPart
    };

    private void OpenDesktopStudio()
    {
        if(desktopStudio!=null){desktopStudio.Activate();return;}
        string part=StudioPartFor(current);
        bool assistant=app.Assistant.Options.Enabled,character=app.Assistant.Options.IslandCharacter;
        var draftScene=new StudioDesktop(true,assistant,character);
        var appliedScene=new StudioDesktop(false,assistant,character){Visibility=Visibility.Collapsed,IsHitTestVisible=false};
        bool comparing=false,dark=false;
        double cut=.55;

        var window=new Window
        {
            Owner=this,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
            Background=Brushes.Black,Title=Localization.Text("Desktop preview"),
            Left=Left,Top=Top,Width=Math.Max(640,ActualWidth),Height=Math.Max(400,ActualHeight)
        };
        AutomationProperties.SetAutomationId(window,"desktop-studio");
        var root=new Grid();
        var scenes=new Grid{Children={appliedScene,draftScene}};
        root.Children.Add(scenes);

        // Before/after divider.
        var divider=new Thumb{Width=34,Cursor=Cursors.SizeWE,HorizontalAlignment=HorizontalAlignment.Left,Visibility=Visibility.Collapsed,
            Template=DividerTemplate()};
        AutomationProperties.SetName(divider,Localization.Text("Before / after"));
        var nowTag=StudioTag("Now");var draftTag=StudioTag("Draft");
        nowTag.HorizontalAlignment=HorizontalAlignment.Left;draftTag.HorizontalAlignment=HorizontalAlignment.Right;
        root.Children.Add(divider);root.Children.Add(nowTag);root.Children.Add(draftTag);

        var overlay=new Canvas();
        root.Children.Add(overlay);
        var panelBody=new StackPanel{Margin=new(14,0,14,12)};
        var tabs=new WrapPanel{Margin=new(14,4,14,6)};
        var toggles=new WrapPanel{Margin=new(14,0,14,8)};
        var bodyScroll=UI.Scroll(panelBody);
        bodyScroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        var grab=new Thumb{Height=22,Cursor=Cursors.SizeAll,Template=GrabTemplate()};
        AutomationProperties.SetName(grab,Localization.Text("Move the panel"));
        var corner=new Thumb{Width=20,Height=20,Cursor=Cursors.SizeNWSE,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,
            Template=CornerTemplate()};
        AutomationProperties.SetName(corner,Localization.Text("Resize the panel"));
        var title=UI.Caption("Desktop preview",10.5,SettingsTheme.Quiet);
        title.FontFamily=SettingsTheme.Display;title.FontWeight=FontWeights.Bold;title.Margin=new(14,0,14,6);
        var done=UI.CaptionButton("Done",()=>window.Close());
        var apply=UI.CaptionButton("Apply changes",()=>{CommitSettings();Repaint();},true);
        foreach(var button in new[]{done,apply}){button.MinHeight=38;button.Margin=new(0,0,8,0);button.Tag=new CornerRadius(12);}
        var footer=new UniformGrid{Columns=2,Margin=new(14,8,6,14),Children={done,apply}};
        var layout=new DockPanel{LastChildFill=true};
        DockPanel.SetDock(grab,Dock.Top);DockPanel.SetDock(title,Dock.Top);DockPanel.SetDock(tabs,Dock.Top);DockPanel.SetDock(toggles,Dock.Top);DockPanel.SetDock(footer,Dock.Bottom);
        layout.Children.Add(grab);layout.Children.Add(title);layout.Children.Add(tabs);layout.Children.Add(toggles);layout.Children.Add(footer);layout.Children.Add(bodyScroll);
        var panel=new Border
        {
            CornerRadius=new(18),BorderThickness=new(1),BorderBrush=UI.Brush("#24FFFFFF"),
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#D9141518"),
            Child=new Grid{Children={layout,corner}},Width=360,
            Effect=Accessibility.HighContrast?null:new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=30,ShadowDepth=8,Direction=270,Opacity=.45,Color=Colors.Black}
        };
        AutomationProperties.SetAutomationId(panel,"desktop-studio-panel");
        ThemeInk.SetTone(panel,Tone.Dark);
        overlay.Children.Add(panel);
        Canvas.SetLeft(panel,studioPanelBounds?.X??16);Canvas.SetTop(panel,studioPanelBounds?.Y??16);
        if(studioPanelBounds is {} remembered){panel.Width=remembered.Width;panel.Height=remembered.Height;}
        void RememberPanel()=>studioPanelBounds=new Rect(Canvas.GetLeft(panel),Canvas.GetTop(panel),panel.ActualWidth,panel.ActualHeight);
        window.Content=root;

        void Repaint()
        {
            draftScene.Paint(Draft);
            appliedScene.Paint(app.Settings);
            draftScene.DarkWallpaper=appliedScene.DarkWallpaper=dark;
        }
        void Split()
        {
            double width=root.ActualWidth;
            appliedScene.Visibility=divider.Visibility=nowTag.Visibility=draftTag.Visibility=comparing?Visibility.Visible:Visibility.Collapsed;
            draftScene.Clip=comparing&&width>0?new RectangleGeometry(new Rect(width*cut,0,Math.Max(0,width*(1-cut)),root.ActualHeight)):null;
            divider.Margin=new(width*cut-divider.Width/2,0,0,0);
            nowTag.Margin=new(Canvas.GetLeft(panel)+panel.ActualWidth+16,16,0,0);
            draftTag.Margin=new(0,16,16,0);
        }
        void Show(string next)
        {
            part=next;
            draftScene.Selected=appliedScene.Selected=next=="notifications"?StudioDesktop.IslandPart:next;
            if(next!=StudioDesktop.IslandPart)draftScene.State=appliedScene.State="closed";
            draftScene.ShowNotifications=appliedScene.ShowNotifications=next=="notifications";
            tabs.Children.Clear();
            foreach(var (id,caption) in new[]{(StudioDesktop.IslandPart,"Island"),(StudioDesktop.DockPart,"MayDock"),("notifications","Notifications")})
                tabs.Children.Add(StudioPill(caption,id==part,()=>Show(id)));
            toggles.Children.Clear();
            toggles.Children.Add(StudioPill("Before / after",comparing,()=>{comparing=!comparing;Show(part);Split();}));
            toggles.Children.Add(StudioPill("Dark wallpaper",dark,()=>{dark=!dark;Repaint();Show(part);}));
            panelBody.Children.Clear();
            if(part==StudioDesktop.IslandPart)
            {
                var states=new WrapPanel{Margin=new(0,0,0,8)};
                foreach(var (id,caption) in new[]{("closed","Closed view"),("hover","Hover view"),("open","Open view")})
                    states.Children.Add(StudioPill(caption,draftScene.State==id,()=>{draftScene.State=appliedScene.State=id;Show(part);}));
                panelBody.Children.Add(states);
            }
            foreach(var element in StudioEditors(part,draftScene.State,Repaint))panelBody.Children.Add(element);
        }

        draftScene.Picked+=picked=>{if(picked!=part&&!(part=="notifications"&&picked==StudioDesktop.IslandPart))Show(picked);};
        draftScene.Settled+=()=>{Save();Show(part);};
        divider.DragDelta+=(_,e)=>{if(root.ActualWidth>0){cut=Math.Clamp(cut+e.HorizontalChange/root.ActualWidth,.05,.95);Split();}};
        grab.DragDelta+=(_,e)=>
        {
            Canvas.SetLeft(panel,Math.Clamp(Canvas.GetLeft(panel)+e.HorizontalChange,0,Math.Max(0,overlay.ActualWidth-panel.ActualWidth)));
            Canvas.SetTop(panel,Math.Clamp(Canvas.GetTop(panel)+e.VerticalChange,0,Math.Max(0,overlay.ActualHeight-panel.ActualHeight)));
            Split();RememberPanel();
        };
        bool panelSized=studioPanelBounds!=null;
        corner.DragDelta+=(_,e)=>
        {
            panelSized=true;
            panel.Width=Math.Clamp(panel.ActualWidth+e.HorizontalChange,280,Math.Max(280,overlay.ActualWidth-Canvas.GetLeft(panel)-8));
            panel.Height=Math.Clamp(panel.ActualHeight+e.VerticalChange,260,Math.Max(260,overlay.ActualHeight-Canvas.GetTop(panel)-8));
            Split();RememberPanel();
        };
        root.SizeChanged+=(_,_)=>
        {
            if(!panelSized||panel.Height>root.ActualHeight-32)panel.Height=Math.Max(260,root.ActualHeight-32);
            // A remembered spot from a larger screen is pulled back inside this one.
            Canvas.SetLeft(panel,Math.Clamp(Canvas.GetLeft(panel),0,Math.Max(0,root.ActualWidth-panel.Width)));
            Canvas.SetTop(panel,Math.Clamp(Canvas.GetTop(panel),0,Math.Max(0,root.ActualHeight-panel.Height)));
            Split();
        };
        window.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){window.Close();e.Handled=true;}};
        window.Closed+=(_,_)=>{desktopStudio=null;Navigate(current);};
        window.SourceInitialized+=(_,_)=>window.WindowState=WindowState.Maximized;
        desktopStudio=window;
        Repaint();
        Show(part);
        window.Show();
    }



    private FrameworkElement[] StudioEditors(string part,string state,Action repaint)
    {
        var s=Draft;
        FrameworkElement Row(string title,string help,FrameworkElement editor)
        {
            var stack=new StackPanel();
            var heading=UI.Caption(title,13,SettingsTheme.Bone);heading.FontWeight=FontWeights.SemiBold;
            stack.Children.Add(heading);
            if(help.Length>0){var note=UI.Caption(help,11.5,SettingsTheme.Quiet);note.TextWrapping=TextWrapping.Wrap;note.Margin=new(0,2,0,0);stack.Children.Add(note);}
            editor.Margin=new(0,8,0,0);stack.Children.Add(editor);
            return new Border{Child=stack,Padding=new(12,10,12,12),Margin=new(0,0,0,8),CornerRadius=new(14),
                Background=UI.Brush("#0DFFFFFF"),BorderBrush=UI.Brush("#14FFFFFF"),BorderThickness=new(1)};
        }
        FrameworkElement Slider(double value,double min,double max,string unit,Action<double> stage)=>
            IllustratedSlider(value,min,max,unit,v=>{stage(v);repaint();},1,null,adaptive:true);
        FrameworkElement Choice(string selected,(string Id,string Caption)[] options,Action<string> stage)
        {
            var wrap=new WrapPanel();
            var pills=new System.Collections.Generic.List<(Button Pill,string Id)>();
            foreach(var (id,caption) in options)
            {
                var pill=StudioPill(caption,id==selected,()=>{stage(id);Save();repaint();foreach(var (b,value) in pills)PaintStudioPill(b,value==id);});
                pills.Add((pill,id));wrap.Children.Add(pill);
            }
            return wrap;
        }
        return part switch
        {
            StudioDesktop.DockPart=>
            [
                Row("Screen edge","Drag the dock to any screen edge.",Choice(s.MayDockEdge,
                    [("Bottom","Bottom"),("Left","Left"),("Right","Right"),("Top","Top")],v=>s.MayDockEdge=v)),
                Row("Icon size","",Slider(s.MayDockIconSize,28,76,"px",v=>s.MayDockIconSize=(int)v))
            ],
            "notifications"=>
            [
                Row("Notification delivery","",Choice(s.NotificationDelivery,
                    [("Both","Island and Windows"),("Notch","Island only"),("Windows","Windows only"),("Off","No notification pop-ups")],v=>s.NotificationDelivery=v))
            ],
            _ when state=="hover"=>
            [
                Row("Preview width","",Slider(s.HoverWidth,300,760,"px",v=>s.HoverWidth=v)),
                Row("Preview height","",Slider(s.HoverHeight,184,440,"px",v=>s.HoverHeight=v))
            ],
            _ when state=="open"=>
            [
                Row("Panel width","",Slider(s.PanelWidth,300,960,"px",v=>s.PanelWidth=v)),
                Row("Maximum panel height",s.PanelAutoHeight?"The example shows the manual dimensions. On the real island they take effect when automatic sizing is off.":"",
                    Slider(s.PanelMaxHeight,240,1100,"px",v=>s.PanelMaxHeight=v))
            ],
            _=>
            [
                Row("Island width","Drag the island to move it. Pull its side handles to change the width.",
                    Slider(s.Width,Settings.ClosedWidthMin,Settings.ClosedWidthMax,"px",v=>s.Width=v)),
                s.DockEdge is "Left" or "Right"
                    ?Row("Vertical position","",Slider(s.DockVertical,0,100,"%",v=>s.DockVertical=v))
                    :Row("Horizontal position","",Slider(s.Horizontal,0,100,"%",v=>s.Horizontal=v)),
                Row("Height","",Slider(s.Height,28,72,"px",v=>s.Height=v))
            ]
        };
    }

    private static Button StudioPill(string caption,bool selected,Action click)
    {
        var button=UI.CaptionButton(caption,click);
        button.Tag=new CornerRadius(12);
        button.MinHeight=32;button.Padding=new(12,5,12,6);button.Margin=new(0,0,6,6);
        PaintStudioPill(button,selected);
        return button;
    }

    private static void PaintStudioPill(Button button,bool selected)
    {
        button.Background=selected?SettingsTheme.Bone:UI.Brush("#12FFFFFF");
        button.Foreground=selected?UI.Brush("#121316"):SettingsTheme.Bone;
        button.BorderBrush=selected?SettingsTheme.Bone:UI.Brush("#1FFFFFFF");
        if(button.Content is TextBlock text)text.Foreground=button.Foreground;
        AutomationProperties.SetItemStatus(button,selected?Localization.Text("Selected"):"");
    }

    private static Border StudioTag(string caption)
    {
        var text=UI.Caption(caption,10,Brushes.White);text.FontFamily=SettingsTheme.Display;text.FontWeight=FontWeights.Bold;
        return new Border{Child=text,Padding=new(10,5,10,5),CornerRadius=new(12),VerticalAlignment=VerticalAlignment.Top,
            Background=UI.Brush("#73000000"),BorderBrush=UI.Brush("#2EFFFFFF"),BorderThickness=new(1),Visibility=Visibility.Collapsed,IsHitTestVisible=false};
    }

    private static ControlTemplate DividerTemplate()
    {
        var root=new FrameworkElementFactory(typeof(Grid));
        root.SetValue(Panel.BackgroundProperty,Brushes.Transparent);
        var line=new FrameworkElementFactory(typeof(Border));
        line.SetValue(WidthProperty,2.0);line.SetValue(Border.BackgroundProperty,Brushes.White);
        line.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
        var knob=new FrameworkElementFactory(typeof(Border));
        knob.SetValue(WidthProperty,32.0);knob.SetValue(HeightProperty,32.0);knob.SetValue(Border.CornerRadiusProperty,new CornerRadius(16));
        knob.SetValue(Border.BackgroundProperty,Brushes.White);knob.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
        var arrows=new FrameworkElementFactory(typeof(TextBlock));
        arrows.SetValue(TextBlock.TextProperty,"⇆");arrows.SetValue(TextBlock.ForegroundProperty,Brushes.Black);arrows.SetValue(TextBlock.FontSizeProperty,15.0);
        arrows.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);arrows.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
        knob.AppendChild(arrows);
        root.AppendChild(line);root.AppendChild(knob);
        return new ControlTemplate(typeof(Thumb)){VisualTree=root};
    }

    private static ControlTemplate GrabTemplate()
    {
        var root=new FrameworkElementFactory(typeof(Grid));
        root.SetValue(Panel.BackgroundProperty,Brushes.Transparent);
        var bar=new FrameworkElementFactory(typeof(Border));
        bar.SetValue(WidthProperty,44.0);bar.SetValue(HeightProperty,4.0);bar.SetValue(Border.CornerRadiusProperty,new CornerRadius(2));
        bar.SetValue(Border.BackgroundProperty,UI.Brush("#47FFFFFF"));
        bar.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);bar.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
        root.AppendChild(bar);
        return new ControlTemplate(typeof(Thumb)){VisualTree=root};
    }

    private static ControlTemplate CornerTemplate()
    {
        var root=new FrameworkElementFactory(typeof(Grid));
        root.SetValue(Panel.BackgroundProperty,Brushes.Transparent);
        var mark=new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
        mark.SetValue(System.Windows.Shapes.Path.DataProperty,Geometry.Parse("M 15,5 L 5,15 M 15,10 L 10,15"));
        mark.SetValue(System.Windows.Shapes.Shape.StrokeProperty,UI.Brush("#66FFFFFF"));
        mark.SetValue(System.Windows.Shapes.Shape.StrokeThicknessProperty,1.5);
        root.AppendChild(mark);
        return new ControlTemplate(typeof(Thumb)){VisualTree=root};
    }
}
