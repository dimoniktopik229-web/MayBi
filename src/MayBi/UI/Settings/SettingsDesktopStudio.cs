using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// Full-screen desktop preview: the person's desktop fills the window, the island and the dock can be
// dragged into place, and a movable, resizable settings panel floats on the left. Before/after
// splits the screen between the applied settings and the draft.
public sealed partial class SettingsWindow
{
    private Window? desktopStudio;
    // Where the person last left the studio panel; kept in a small file so it survives restarts.
    private static Rect? studioPanelBounds;
    private const string StagePart="MayStage",FinderPart="MayFinder",StartPart="StartMenu";

    private string StudioPanelFile=>System.IO.Path.Combine(app.Store.DirectoryPath,"studio-panel.txt");

    private Rect? LoadStudioPanel()
    {
        try
        {
            var parts=System.IO.File.ReadAllText(StudioPanelFile).Split(',');
            if(parts.Length==4&&parts.Select(p=>double.TryParse(p,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out _)).All(ok=>ok))
            {
                var v=parts.Select(p=>double.Parse(p,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                if(v[2]>=280&&v[3]>=260)return new Rect(v[0],v[1],v[2],v[3]);
            }
        }
        catch(Exception error) when (error is System.IO.IOException or UnauthorizedAccessException){}
        return null;
    }

    private void SaveStudioPanel(Rect bounds)
    {
        try{System.IO.File.WriteAllText(StudioPanelFile,string.Join(",",new[]{bounds.X,bounds.Y,bounds.Width,bounds.Height}.Select(v=>Math.Round(v).ToString(System.Globalization.CultureInfo.InvariantCulture))));}
        catch(Exception error) when (error is System.IO.IOException or UnauthorizedAccessException){}
    }

    // The draft values the studio edits, for undo and redo.
    private sealed record StudioSnapshot(double Width,double Height,double Horizontal,double DockVertical,double HoverWidth,double HoverHeight,
        double PanelWidth,double PanelMaxHeight,string MayDockEdge,int MayDockIconSize,string NotificationDelivery,string MayStageEdge,string StartMenuCorner)
    {
        internal static StudioSnapshot Of(Settings s)=>new(s.Width,s.Height,s.Horizontal,s.DockVertical,s.HoverWidth,s.HoverHeight,
            s.PanelWidth,s.PanelMaxHeight,s.MayDockEdge,s.MayDockIconSize,s.NotificationDelivery,s.MayStageEdge,s.StartMenuCorner);
        internal void ApplyTo(Settings s)
        {
            s.Width=Width;s.Height=Height;s.Horizontal=Horizontal;s.DockVertical=DockVertical;s.HoverWidth=HoverWidth;s.HoverHeight=HoverHeight;
            s.PanelWidth=PanelWidth;s.PanelMaxHeight=PanelMaxHeight;s.MayDockEdge=MayDockEdge;s.MayDockIconSize=MayDockIconSize;
            s.NotificationDelivery=NotificationDelivery;s.MayStageEdge=MayStageEdge;s.StartMenuCorner=StartMenuCorner;
        }
    }

    private static string StudioPartFor(string category)=>category switch
    {
        "MayDock"=>StudioDesktop.DockPart,
        "MayStage"=>StagePart,"MayFinder"=>FinderPart,"StartMenu"=>StartPart,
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
        // MayStage, MayFinder and Start sit on the desktop too, where they really appear.
        void Decorate(StudioDesktop scene)=>scene.Decorate=(layer,s)=>
        {
            if(s.MayStageEnabled)PanelSettingPreviewScene.DrawStageOn(layer,s,s,1);
            PanelSettingPreviewScene.DrawFinderOn(layer,s,scene.IslandBounds);
            PanelSettingPreviewScene.DrawStartOn(layer,s);
        };
        Decorate(draftScene);Decorate(appliedScene);
        // The alert of the open tab stands at its true size on this screen.
        if(current is "Notifications" or "SmartWarnings")
        {
            string kind=NoticeStageKind;var (notice,_)=NoticeSample(kind);bool external=notice.Kind=="external";
            var route=InternalNotifications.Route(Draft.NotificationDelivery,false);
            draftScene.Notice=new(external?notice.Source!.ToUpperInvariant():NotificationCenterText.Kind(notice).ToUpper(Localization.DisplayCulture),notice.Title,
                external&&!Draft.ExternalNotificationText?Localization.Text("New notification"):notice.Detail,route.Notch&&NoticePlaceOf(Draft,kind)!=NoticeLook.Nowhere,route.Windows&&!external,Source:external?notice.Source:null);
        }
        studioPanelBounds??=LoadStudioPanel();
        var undo=new System.Collections.Generic.List<StudioSnapshot>();
        var redo=new System.Collections.Generic.List<StudioSnapshot>();
        DateTime lastPush=DateTime.MinValue;
        bool comparing=false,dark=false;
        double cut=.55;

        var window=new Window
        {
            Owner=this,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
            Title=Localization.Text("Desktop preview"),
            Left=Left,Top=Top,Width=Math.Max(640,ActualWidth),Height=Math.Max(400,ActualHeight)
        };
        SettingsDialogChrome.Configure(window);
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
        var bodyScroll=UI.Scroll(new StackPanel{Children={tabs,toggles,panelBody}});
        bodyScroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        var grab=new Thumb{Height=22,Cursor=Cursors.SizeAll,Template=GrabTemplate()};
        AutomationProperties.SetName(grab,Localization.Text("Move the panel"));
        var corner=new Thumb{Width=20,Height=20,Cursor=Cursors.SizeNWSE,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,
            Template=CornerTemplate()};
        AutomationProperties.SetName(corner,Localization.Text("Resize the panel"));
        var title=SettingsDialogChrome.Title(window.Title);
        title.Margin=new(16,0,16,8);
        var done=SettingsDialogChrome.ActionButton("Done",window.Close);
        var apply=SettingsDialogChrome.ActionButton("Apply changes",()=>{CommitSettings();Repaint();},true);
        var history=new WrapPanel{Margin=new(4,0,0,0)};
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Children={done,apply}};
        var footer=SettingsDialogChrome.Footer(new StackPanel{Children={history,actions}});
        var layout=new DockPanel{LastChildFill=true};
        DockPanel.SetDock(grab,Dock.Top);DockPanel.SetDock(title,Dock.Top);DockPanel.SetDock(footer,Dock.Bottom);
        layout.Children.Add(grab);layout.Children.Add(title);layout.Children.Add(footer);layout.Children.Add(bodyScroll);
        var panel=new Border
        {
            CornerRadius=new(18),BorderThickness=new(1),BorderBrush=SettingsTheme.Line,
            Background=SettingsTheme.FloatingSurface,
            Child=new Grid{Children={layout,corner}},Width=360
        };
        if(!Accessibility.HighContrast&&!Motion.SimplifyEffects&&SettingsTheme.Void is SolidColorBrush shadow)
            panel.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=30,ShadowDepth=8,Direction=270,Opacity=.45,Color=shadow.Color};
        AutomationProperties.SetAutomationId(panel,"desktop-studio-panel");
        overlay.Children.Add(panel);
        Canvas.SetLeft(panel,studioPanelBounds?.X??16);Canvas.SetTop(panel,studioPanelBounds?.Y??16);
        if(studioPanelBounds is {} remembered){panel.Width=remembered.Width;panel.Height=remembered.Height;}
        void RememberPanel()=>studioPanelBounds=new Rect(Canvas.GetLeft(panel),Canvas.GetTop(panel),panel.ActualWidth,panel.ActualHeight);
        void Push()
        {
            undo.Add(StudioSnapshot.Of(Draft));redo.Clear();
            if(undo.Count>100)undo.RemoveAt(0);
            lastPush=DateTime.UtcNow;
        }
        void Step(System.Collections.Generic.List<StudioSnapshot> from,System.Collections.Generic.List<StudioSnapshot> to)
        {
            if(from.Count==0)return;
            to.Add(StudioSnapshot.Of(Draft));
            from[^1].ApplyTo(Draft);from.RemoveAt(from.Count-1);
            Save();Repaint();Show(part);
        }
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
            draftScene.Selected=appliedScene.Selected=next=="notifications"?StudioDesktop.IslandPart:next is StagePart or FinderPart or StartPart?"":next;
            if(next!=StudioDesktop.IslandPart)draftScene.State=appliedScene.State="closed";
            draftScene.ShowNotifications=appliedScene.ShowNotifications=next=="notifications";
            tabs.Children.Clear();
            foreach(var (id,caption) in new[]{(StudioDesktop.IslandPart,"Island"),(StudioDesktop.DockPart,"MayDock"),(StagePart,"MayStage"),
                (FinderPart,"MayFinder"),(StartPart,"MayBi Start"),("notifications","Notifications")})
                tabs.Children.Add(StudioPill(caption,id==part,()=>Show(id)));
            history.Children.Clear();
            var back=StudioPill("↶ "+Localization.Text("Undo"),false,()=>Step(undo,redo));back.IsEnabled=undo.Count>0;
            var again=StudioPill("↷ "+Localization.Text("Redo"),false,()=>Step(redo,undo));again.IsEnabled=redo.Count>0;
            back.ToolTip="Ctrl+Z";again.ToolTip="Ctrl+Y";
            history.Children.Add(back);history.Children.Add(again);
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
            foreach(var element in StudioEditors(part,draftScene.State,Repaint,()=>{if((DateTime.UtcNow-lastPush).TotalMilliseconds>700)Push();else lastPush=DateTime.UtcNow;}))
                panelBody.Children.Add(element);
        }

        draftScene.Picked+=picked=>{if(picked!=part&&!(part=="notifications"&&picked==StudioDesktop.IslandPart))Show(picked);};
        draftScene.Settled+=()=>{Save();Show(part);};
        draftScene.Changing+=Push;
        divider.DragDelta+=(_,e)=>{if(root.ActualWidth>0){cut=Math.Clamp(cut+e.HorizontalChange/root.ActualWidth,.05,.95);Split();}};
        grab.DragDelta+=(_,e)=>
        {
            Canvas.SetLeft(panel,Math.Clamp(Canvas.GetLeft(panel)+e.HorizontalChange,0,Math.Max(0,overlay.ActualWidth-panel.ActualWidth)));
            Canvas.SetTop(panel,Math.Clamp(Canvas.GetTop(panel)+e.VerticalChange,0,Math.Max(0,overlay.ActualHeight-panel.ActualHeight)));
            Split();RememberPanel();
        };
        grab.DragCompleted+=(_,_)=>{if(studioPanelBounds is {} b)SaveStudioPanel(b);};
        corner.DragCompleted+=(_,_)=>{if(studioPanelBounds is {} b)SaveStudioPanel(b);};
        bool panelSized=studioPanelBounds!=null;
        corner.DragDelta+=(_,e)=>
        {
            panelSized=true;panel.MaxHeight=double.PositiveInfinity;
            panel.Width=Math.Clamp(panel.ActualWidth+e.HorizontalChange,280,Math.Max(280,overlay.ActualWidth-Canvas.GetLeft(panel)-8));
            panel.Height=Math.Clamp(panel.ActualHeight+e.VerticalChange,260,Math.Max(260,overlay.ActualHeight-Canvas.GetTop(panel)-8));
            Split();RememberPanel();
        };
        root.SizeChanged+=(_,_)=>
        {
            // Until it is resized by hand, the panel is only as tall as its controls, up to the screen.
            if(!panelSized){panel.Height=double.NaN;panel.MaxHeight=Math.Max(260,root.ActualHeight-32);}
            else if(panel.Height>root.ActualHeight-32)panel.Height=Math.Max(260,root.ActualHeight-32);
            // A remembered spot from a larger screen is pulled back inside this one.
            Canvas.SetLeft(panel,Math.Clamp(Canvas.GetLeft(panel),0,Math.Max(0,root.ActualWidth-panel.Width)));
            Canvas.SetTop(panel,Math.Clamp(Canvas.GetTop(panel),0,Math.Max(0,root.ActualHeight-(double.IsNaN(panel.Height)?panel.ActualHeight:panel.Height))));
            Split();
        };
        // Esc closes; Ctrl+Z / Ctrl+Y undo and redo; arrows move the selected element; C compares, D darkens.
        window.PreviewKeyDown+=(_,e)=>
        {
            bool control=(Keyboard.Modifiers&ModifierKeys.Control)!=0,shift=(Keyboard.Modifiers&ModifierKeys.Shift)!=0;
            bool typing=Keyboard.FocusedElement is TextBox or Slider;
            if(e.Key==Key.Escape){window.Close();e.Handled=true;}
            else if(control&&e.Key==Key.Z){Step(shift?redo:undo,shift?undo:redo);e.Handled=true;}
            else if(control&&e.Key==Key.Y){Step(redo,undo);e.Handled=true;}
            else if(!typing&&!control&&e.Key is Key.Left or Key.Right or Key.Up or Key.Down&&draftScene.Nudge(e.Key,shift))e.Handled=true;
            else if(!typing&&!control&&e.Key==Key.C){comparing=!comparing;Show(part);Split();e.Handled=true;}
            else if(!typing&&!control&&e.Key==Key.D){dark=!dark;Repaint();Show(part);e.Handled=true;}
        };
        window.Closed+=(_,_)=>{desktopStudio=null;Navigate(current);};
        window.SourceInitialized+=(_,_)=>window.WindowState=WindowState.Maximized;
        desktopStudio=window;
        Repaint();
        Show(part);
        window.Show();
    }



    private FrameworkElement[] StudioEditors(string part,string state,Action repaint,Action changing)
    {
        var s=Draft;
        FrameworkElement Row(string title,string help,FrameworkElement editor)
        {
            var stack=new StackPanel();
            var heading=UI.Caption(title,13,SettingsTheme.Bone);heading.FontWeight=FontWeights.Bold;
            stack.Children.Add(heading);
            if(help.Length>0){var note=UI.Caption(help,11.5,SettingsTheme.Quiet);note.TextWrapping=TextWrapping.Wrap;note.Margin=new(0,2,0,0);stack.Children.Add(note);}
            editor.Margin=new(0,8,0,0);stack.Children.Add(editor);
            return new Border{Child=stack,Padding=new(12,10,12,12),Margin=new(0,0,0,8),CornerRadius=new(14),
                Background=SettingsTheme.Card,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1)};
        }
        FrameworkElement Slider(double value,double min,double max,string unit,Action<double> stage)=>
            IllustratedSlider(value,min,max,unit,v=>{changing();stage(v);repaint();},1,null,adaptive:true);
        FrameworkElement Choice(string selected,(string Id,string Caption)[] options,Action<string> stage)
        {
            var wrap=new WrapPanel();
            var pills=new System.Collections.Generic.List<(Button Pill,string Id)>();
            foreach(var (id,caption) in options)
            {
                var pill=StudioPill(caption,id==selected,()=>{changing();stage(id);Save();repaint();foreach(var (b,value) in pills)PaintStudioPill(b,value==id);});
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
            StagePart=>
            [
                Row("MayStage side","Window thumbnails gather along this edge.",Choice(s.MayStageEdge,
                    [("Left","Left"),("Right","Right")],v=>s.MayStageEdge=v))
            ],
            StartPart=>
            [
                Row("Screen corner","",Choice(s.StartMenuCorner,
                    [("TopLeft","Top left"),("TopRight","Top right"),("BottomLeft","Bottom left"),("BottomRight","Bottom right")],v=>s.StartMenuCorner=v))
            ],
            FinderPart=>
            [
                Row("MayFinder","The capsules follow the island. Their content and sizes are on the MayFinder page.",new Border())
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
        button.Tag=new CornerRadius(10);
        button.BorderThickness=new(1);
        button.MinHeight=32;button.Padding=new(12,5,12,6);button.Margin=new(0,0,6,6);
        PaintStudioPill(button,selected);
        return button;
    }

    private static void PaintStudioPill(Button button,bool selected)
    {
        button.Background=selected?SettingsTheme.SelectionSurface:SettingsTheme.Card;
        button.Foreground=selected&&Accessibility.HighContrast?SettingsTheme.NeutralAccentInk:SettingsTheme.Bone;
        button.BorderBrush=selected?SettingsTheme.NeutralAccent:SettingsTheme.Line;
        button.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
        if(button.Content is TextBlock text)text.Foreground=button.Foreground;
        AutomationProperties.SetItemStatus(button,selected?Localization.Text("Selected"):"");
    }

    private static Border StudioTag(string caption)
    {
        var text=UI.Caption(caption,12,SettingsTheme.Bone);text.FontFamily=SettingsTheme.Display;text.FontWeight=FontWeights.Bold;
        return new Border{Child=text,Padding=new(10,5,10,5),CornerRadius=new(10),VerticalAlignment=VerticalAlignment.Top,
            Background=SettingsTheme.FloatingSurface,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),Visibility=Visibility.Collapsed,IsHitTestVisible=false};
    }

    private static ControlTemplate DividerTemplate()
    {
        var root=new FrameworkElementFactory(typeof(Grid));
        root.SetValue(Panel.BackgroundProperty,Brushes.Transparent);
        var line=new FrameworkElementFactory(typeof(Border));
        line.SetValue(WidthProperty,2.0);line.SetValue(Border.BackgroundProperty,SettingsTheme.NeutralAccent);
        line.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
        var knob=new FrameworkElementFactory(typeof(Border));
        knob.SetValue(WidthProperty,32.0);knob.SetValue(HeightProperty,32.0);knob.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
        knob.SetValue(Border.BackgroundProperty,SettingsTheme.NeutralAccent);knob.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
        var arrows=new FrameworkElementFactory(typeof(TextBlock));
        arrows.SetValue(TextBlock.TextProperty,"⇆");arrows.SetValue(TextBlock.ForegroundProperty,SettingsTheme.NeutralAccentInk);arrows.SetValue(TextBlock.FontSizeProperty,15.0);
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
        bar.SetValue(Border.BackgroundProperty,SettingsTheme.Quiet);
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
        mark.SetValue(System.Windows.Shapes.Shape.StrokeProperty,SettingsTheme.Quiet);
        mark.SetValue(System.Windows.Shapes.Shape.StrokeThicknessProperty,1.5);
        root.AppendChild(mark);
        return new ControlTemplate(typeof(Thumb)){VisualTree=root};
    }
}
