using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

// "Position and size" as in mockup v3-01: each tab is a few titled cards with dials and small pictures.
public sealed partial class SettingsWindow
{
    private static readonly (string Name,double Width,double Height,double Radius)[] IslandSizes=
        [("Narrow¦size",190,30,15),("Regular¦size",228,32,16),("Wide¦size",320,36,18)];

    private UIElement[]? LayoutCards(AppearanceGroup group,GeometryComposer composer,Dictionary<string,AppearanceEditor> editors,Action syncPlacement)
    {
        var s=Draft;
        switch(group.Section)
        {
            case "Closed island":
            {
                // One choice sets width, height and corner radius; any other combination reads as "Custom".
                var sizes=new ComboBox{ItemsSource=IslandSizes.Select(size=>Localization.Text(size.Name)).Append(Localization.Text("Custom¦size")).ToArray()};
                UI.LocalizedName(sizes,"Preset size");
                AutomationProperties.SetAutomationId(sizes,"layout-control:size");
                bool applying=false;
                void ShowSize()
                {
                    if(applying)return;
                    applying=true;
                    int at=Array.FindIndex(IslandSizes,size=>size.Width==s.Width&&size.Height==s.Height&&size.Radius==s.Radius);
                    sizes.SelectedIndex=at<0?IslandSizes.Length:at;
                    applying=false;
                }
                ShowSize();
                var width=LayoutDial(composer,editors,"width","Width¦dial","Or drag the island's side in the preview.",s.Width,Settings.ClosedWidthMin,Settings.ClosedWidthMax,"px",v=>{s.Width=v;ShowSize();});
                var height=LayoutDial(composer,editors,"height","Height¦dial","Or drag the bottom handle.",s.Height,28,72,"px",v=>{s.Height=v;ShowSize();});
                var radius=composer.Row("radius");
                var radiusSlider=SettingTree(editors["radius"].View).OfType<Slider>().Single();
                radiusSlider.ValueChanged+=(_,_)=>ShowSize();
                sizes.SelectionChanged+=(_,_)=>
                {
                    if(applying||sizes.SelectedIndex<0||sizes.SelectedIndex>=IslandSizes.Length)return;
                    var size=IslandSizes[sizes.SelectedIndex];
                    applying=true;
                    SettingTree(editors["width"].View).OfType<Slider>().Single().Value=size.Width;
                    SettingTree(editors["height"].View).OfType<Slider>().Single().Value=size.Height;
                    radiusSlider.Value=size.Radius;
                    applying=false;
                    composer.Select("width");
                };

                var places=LayoutTiles(3,new (string,string?,FrameworkElement)[]
                {
                    ("Left",null,MiniIsland(.02,dock:true)),("Center",null,MiniIsland(.5,dock:true)),("Right",null,MiniIsland(.98,dock:true))
                },index=>Math.Abs(s.Horizontal-index*50)<.5,index=>
                {
                    s.Horizontal=index*50;Save();syncPlacement();composer.Select("horizontal");
                },"layout-control:spot");

                string[] shapes=["Pill","Drop","Strip"];
                var shapeHead=LayoutHeading("shapes","Shape of the island","How the island comes out of the screen edge.",composer,out _);
                var shapeTiles=LayoutTiles(3,new (string,string?,FrameworkElement)[]
                {
                    ("Pill¦island","Hangs apart from the edge",MiniIsland(.5,shape:"Pill")),
                    ("Drop from the edge","Flows smoothly out of the frame",MiniIsland(.5,shape:"Drop")),
                    ("Thin strip","Opens when you point at it",MiniIsland(.5,shape:"Strip"))
                },index=>s.GetIslandShape()==shapes[index],index=>{s.SetIslandShape(shapes[index]);Save();composer.Select("radius");},"layout-control:shape");
                var shapeBlock=new Border{Child=new StackPanel{Children={shapeHead,shapeTiles}},Padding=new(2,10,0,2),Background=Brushes.Transparent};
                var show=PagePill("Show¦on screen",()=>app.ShowIslandOnScreen(s));
                AutomationProperties.SetAutomationId(show,"layout-control:show");

                var camera=LayoutTile("Camera","Green dot on the island",MiniIsland(.5,dot:PrivacyDotPolicy.ColorFor(true),wide:true,below:CallCard()),s.PrivacyDotEnabled,"layout-control:privacy");
                var microphone=LayoutTile("Microphone","Orange, blinks while recording",MiniIsland(.5,dot:PrivacyDotPolicy.ColorFor(false),wide:true,below:RecordCard()),s.PrivacyDotEnabled&&s.PrivacyDotMicrophone,"layout-control:privacyMic");
                microphone.IsEnabled=s.PrivacyDotEnabled;
                camera.Click+=(_,_)=>
                {
                    s.PrivacyDotEnabled=!s.PrivacyDotEnabled;Save();
                    MarkTile(camera,s.PrivacyDotEnabled);MarkTile(microphone,s.PrivacyDotEnabled&&s.PrivacyDotMicrophone);
                    microphone.IsEnabled=s.PrivacyDotEnabled;composer.Select("privacy");
                };
                microphone.Click+=(_,_)=>
                {
                    s.PrivacyDotMicrophone=!s.PrivacyDotMicrophone;Save();
                    MarkTile(microphone,s.PrivacyDotMicrophone);composer.Select("privacyMic");
                };
                editors["privacy"]=new(camera,()=>Localization.Text(s.PrivacyDotEnabled?"On":"Off"));
                editors["privacyMic"]=new(microphone,()=>Localization.Text(s.PrivacyDotMicrophone?"On":"Off"));
                var dots=new UniformGrid{Columns=2,Margin=new(RowTextInset,10,-8,0),Children={camera,microphone}};
                var dotsHead=LayoutHeading("privacy","A dot when you are seen or heard","The dot lights up on outlined choices.",composer,out var dotsSelector);
                var dotsBlock=new Border{Child=new StackPanel{Children={dotsHead,dots}},Padding=new(2,10,0,2),Background=Brushes.Transparent};
                composer.Register("privacy",dotsBlock,dotsSelector);
                composer.Register("privacyMic",new Border(),new Button());

                string[] clocks=Settings.ClosedClockPositions;
                var clockHead=LayoutHeading("clock","Where the clock stands","Automatic: the clock steps aside when music or a timer is on the island.",composer,out var clockSelector);
                var clockTiles=LayoutTiles(4,new (string,string?,FrameworkElement)[]
                {
                    ("Auto¦clock",null,MiniIsland(.5,"Automatic",music:true)),("Left",null,MiniIsland(.5,"Left")),
                    ("Center",null,MiniIsland(.5,"Center")),("Right",null,MiniIsland(.5,"Right"))
                },index=>s.ClosedClockPosition==clocks[index],index=>{s.ClosedClockPosition=clocks[index];Save();composer.Select("clock");},"layout-control:clock");
                var clockBlock=new Border{Child=new StackPanel{Children={clockHead,clockTiles}},Padding=new(2,10,0,2),Background=Brushes.Transparent};
                composer.Register("clock",clockBlock,clockSelector);
                editors["clock"]=new(clockTiles,()=>Localization.Text(s.ClosedClockPosition=="Automatic"?"Auto¦clock":s.ClosedClockPosition));

                return
                [
                    LayoutCard("Size¦card",CardRow("Preset size","One choice sets width, height and radius at once.",sizes),DialPair(width,height),radius,shapeBlock),
                    LayoutCard("Place¦card",CardBlock("Where the island stands","For an exact spot use the Move tab or drag the island in the preview.",places),
                        CardRow("Show on my screen","The island stands on your real screen for 3 seconds with this size.",show)),
                    LayoutCard("On the island¦card",dotsBlock,clockBlock)
                ];
            }
            case "Open panel":
            {
                var width=LayoutDial(composer,editors,"panelWidth","Manual width","Used when automatic size is off.",s.PanelWidth,300,960,"px",v=>s.PanelWidth=v);
                var height=LayoutDial(composer,editors,"panelHeight","Manual height","Extra content scrolls inside.",s.PanelMaxHeight,240,1100,"px",v=>s.PanelMaxHeight=v);
                // The manual numbers wait until automatic sizing is off; they stay editable meanwhile.
                void Wait(){width.Opacity=height.Opacity=s.PanelAutoHeight?.5:1;}
                Wait();
                if(SettingTree(editors["auto"].View).OfType<CheckBox>().FirstOrDefault() is {} automatic){automatic.Checked+=(_,_)=>Wait();automatic.Unchecked+=(_,_)=>Wait();}
                return
                [
                    LayoutCard("Panel¦card",composer.Row("compact"),composer.Row("auto"),DialPair(width,height)),
                    LayoutCard("Inside¦card",InsideTiles(
                        InsideTile(composer,editors,"padding","Content inset","Inset¦inside","From the edge of the panel to its content.","px"),
                        InsideTile(composer,editors,"scale","Content size","Size¦inside","Text and buttons inside the panel.","%"),
                        InsideTile(composer,editors,"gap","Section spacing","Between blocks","Air between the parts of the panel.","px")))
                ];
            }
            case "Hover preview":
                return [LayoutCard("Size on hover¦card",composer.Row("hoverWidth"),composer.Row("hoverHeight"))];
            case "Display":
            {
                // The chosen screen matters only in its own mode; picking one there switches to that mode.
                var chosen=composer.Row("monitor");
                void Use()=>chosen.Opacity=s.DisplayMode=="Selected"?1:.5;
                Use();
                if(editors["display"].View is ComboBox mode)mode.SelectionChanged+=(_,_)=>Use();
                return
                [
                    LayoutCard("Which screen¦card",composer.Row("display"),chosen),
                    LayoutCard("Moving¦card",composer.Row("slide"),composer.Row("slideDuration"))
                ];
            }
            case "Dock placement":
            {
                var vertical=LayoutDial(composer,editors,"vertical","Along the edge","Higher or lower along the side.",s.DockVertical,0,100,"%",v=>s.DockVertical=v);
                var inset=LayoutDial(composer,editors,"inset","From the edge","How far the island stands from the frame.",s.DockInset,0,200,"px",v=>s.DockInset=v);
                // The edge itself is picked on the screen above; this line explains it and is what search finds.
                var hint=UI.Caption("To move the island, press a place right on the screen above. At the top the island touches the frame, so there is nothing to adjust there.",12,SettingsTheme.Quiet);
                hint.TextWrapping=TextWrapping.Wrap;
                var pick=UI.Button(Localization.Text("Dock side"),()=>composer.Select("edge"));
                pick.Background=Brushes.Transparent;pick.BorderThickness=new(0);pick.Padding=new(2,6,2,6);pick.Margin=new(0);pick.HorizontalContentAlignment=HorizontalAlignment.Left;pick.Content=hint;
                AutomationProperties.SetAutomationId(pick,"layout-row:edge");
                var line=new Border{Child=pick};
                composer.Register("edge",line,pick);
                return [LayoutCard("Fine-tune¦card",DialPair(vertical,inset),composer.Row("floatingTop")),line];
            }
            case "Move & resize":
                var across=composer.Row("horizontal");
                // On the notch preset the top offset steps aside, so the row above it closes the card.
                if(s.Preset=="Mac"&&s.DockEdge!="Floating")DropLastLine(across);
                return
                [
                    LayoutCard("By hand¦card",composer.Row("unlocked"),composer.Row("placement"),across,composer.Row("top")),
                    LayoutCard("Layout¦card",composer.Row("profile"))
                ];
            default:return null;
        }
    }

    private static Border LayoutCard(string title,params UIElement[] parts)
    {
        var heading=UI.Text(Localization.Text(title).ToUpper(System.Globalization.CultureInfo.CurrentCulture),11,SettingsTheme.NeutralAccent);
        heading.FontWeight=FontWeights.SemiBold;heading.Margin=new(2,2,0,6);
        AutomationProperties.SetName(heading,Localization.Text(title));AutomationProperties.SetHeadingLevel(heading,AutomationHeadingLevel.Level2);
        MayFinderAppearance.Preserve(heading);
        var body=new StackPanel{Children={heading}};
        foreach(var part in parts)body.Children.Add(part);
        DropLastLine(parts.LastOrDefault(part=>part.Visibility==Visibility.Visible));
        var card=new Border{Child=body,CornerRadius=new(18),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.Card,Padding=new(16,12,16,12),Margin=new(0,8,0,8)};
        MayFinderAppearance.Preserve(card);
        return card;
    }

    // A dial card that is also the row of its setting, so search and the live preview can find it.
    private Border LayoutDial(GeometryComposer composer,Dictionary<string,AppearanceEditor> editors,string id,string label,string help,
        double value,double min,double max,string unit,Action<double> stage)
    {
        var dial=new ArcDial{Minimum=min,Maximum=max,Value=value,TickFrequency=1,IsSnapToTickEnabled=true,SmallChange=1,LargeChange=5,
            Unit=Localization.Text(unit),Label=label,Foreground=MayFinderAppearance.Ink};
        UI.LocalizedName(dial,label);
        AutomationProperties.SetAutomationId(dial,"layout-control:"+id);
        AutomationProperties.SetHelpText(dial,Localization.Text(help));
        dial.SetValue(PrecisePreviewAttachedProperty,true);
        var selector=UI.Button(Localization.Text(label),()=>composer.Select(id));
        selector.Background=Brushes.Transparent;selector.BorderThickness=new(0);selector.Padding=new(0);selector.Margin=new(0);
        selector.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        selector.Content=DialText(RowBadge(LayoutGroups.SelectMany(group=>group.Options).First(option=>option.Id==id).Title),label,Localization.Text(help));
        AutomationProperties.SetAutomationId(selector,"layout-row:"+id);
        var card=new Border{Child=DialLayout(dial,selector)};
        StyleDialCard(card,dial);
        dial.ValueChanged+=(_,_)=>{if(syncingGeometryInputs)return;stage(dial.Value);Save();};
        dial.GotKeyboardFocus+=(_,_)=>composer.Select(id);
        editors[id]=new(card,()=>dial.Value.ToString("0.#",Localization.DisplayCulture)+" "+Localization.Text(unit));
        composer.Register(id,card,selector);
        return card;
    }

    private Grid LayoutHeading(string id,string name,string help,GeometryComposer composer,out Button selector)
    {
        selector=UI.Button(Localization.Text(name),()=>composer.Select(id));
        selector.Background=Brushes.Transparent;selector.BorderThickness=new(0);selector.Padding=new(0);selector.Margin=new(0);
        selector.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        selector.Content=RowHeading(RowBadge(name),RowTitle(name),Localization.Text(help));
        AutomationProperties.SetAutomationId(selector,"layout-row:"+id);
        return new Grid{Children={selector}};
    }

    private static Button LayoutTile(string title,string? note,FrameworkElement art,bool chosen,string identity)
    {
        var tile=PetTile(art,title,note,chosen,()=>{},captionLeft:true);
        AutomationProperties.SetAutomationId(tile,identity);
        return tile;
    }

    private static UniformGrid LayoutTiles(int columns,(string Title,string? Note,FrameworkElement Art)[] choices,Func<int,bool> chosen,Action<int> choose,string identity)
    {
        var grid=new UniformGrid{Columns=columns,Margin=new(RowTextInset,10,-8,0)};
        var tiles=new List<Button>();
        for(int i=0;i<choices.Length;i++)
        {
            int at=i;
            var tile=LayoutTile(choices[i].Title,choices[i].Note,choices[i].Art,chosen(i),identity+":"+i);
            tile.Click+=(_,_)=>{choose(at);for(int other=0;other<tiles.Count;other++)MarkTile(tiles[other],chosen(other));};
            tiles.Add(tile);grid.Children.Add(tile);
        }
        return grid;
    }

    // Three numbers of the open panel, each under a picture of what it changes.
    private static Grid InsideTiles(params Border[] tiles)
    {
        var grid=new Grid();
        bool? wide=null;
        void Arrange()
        {
            bool next=grid.ActualWidth<=0||grid.ActualWidth>=600*Accessibility.TextScale;
            if(wide==next)return;
            wide=next;grid.ColumnDefinitions.Clear();grid.RowDefinitions.Clear();
            for(int i=0;i<tiles.Length;i++)
            {
                if(next)grid.ColumnDefinitions.Add(new());else grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
                Grid.SetColumn(tiles[i],next?i:0);Grid.SetRow(tiles[i],next?0:i);
                tiles[i].Margin=next?new(i==0?0:5,0,i==tiles.Length-1?0:5,4):new(0,0,0,10);
            }
        }
        foreach(var tile in tiles)grid.Children.Add(tile);
        Arrange();grid.SizeChanged+=(_,_)=>Arrange();
        return grid;
    }

    private Border InsideTile(GeometryComposer composer,Dictionary<string,AppearanceEditor> editors,string id,string name,string caption,string help,string unit)
    {
        // The number field of the row stays the editor; here it stands beside the caption and the line goes under the text.
        var editor=(Grid)editors[id].View;
        editor.Width=double.NaN;editor.HorizontalAlignment=HorizontalAlignment.Stretch;
        var slider=SettingTree(editor).OfType<ArcDial>().Single();
        slider.Label=name;UI.LocalizedName(slider,name);
        AutomationProperties.SetAutomationId(slider,"layout-control:"+id);AutomationProperties.SetHelpText(slider,Localization.Text(help));
        var art=new ContentControl{Focusable=false,IsHitTestVisible=false,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        void Paint()=>art.Content=InsideArt(id);
        Paint();slider.ValueChanged+=(_,_)=>Paint();
        var badge=RowBadge(name);badge.Margin=new(0,0,10,0);
        var head=new DockPanel();DockPanel.SetDock(badge,Dock.Left);head.Children.Add(badge);head.Children.Add(RowTitle(caption));
        var note=UI.Caption(help,12,SettingsTheme.Quiet);note.TextWrapping=TextWrapping.Wrap;note.Margin=new(0,7,0,0);
        var selector=UI.Button(Localization.Text(name),()=>composer.Select(id));
        selector.Background=Brushes.Transparent;selector.BorderThickness=new(0);selector.Padding=new(0);selector.Margin=new(0);selector.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        selector.Content=new StackPanel{Children={head,note}};
        AutomationProperties.SetAutomationId(selector,"layout-row:"+id);
        editor.Margin=new(-8,6,0,0);
        var text=new StackPanel{Margin=new(14,12,14,10),Children={selector,editor}};
        var tile=new Border{CornerRadius=new(16),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.CardRaised,Child=new StackPanel{Children={art,text}}};
        MayFinderAppearance.Preserve(tile);
        slider.GotKeyboardFocus+=(_,_)=>composer.Select(id);
        composer.Register(id,tile,selector);
        return tile;
    }

    // What the number changes, drawn on a small open panel: the hatch is the space being set.
    private Border InsideArt(string id)
    {
        var s=Draft;
        var accent=SettingsTheme.NeutralAccent;
        Brush hatch=new DrawingBrush(new GeometryDrawing(null,new Pen(accent,2.2),Geometry.Parse("M-2,10 L10,-2 M4,16 L16,4")))
            {TileMode=TileMode.Tile,Viewport=new(0,0,8,8),ViewportUnits=BrushMappingMode.Absolute,Viewbox=new(0,0,12,12),ViewboxUnits=BrushMappingMode.Absolute};
        hatch.Freeze();
        const double width=176,height=98;
        Brush ink=SettingEffectPreview.CapsuleInk(s,true);
        TextBlock Word(string text,double size,double opacity=1){var word=UI.Text(Localization.Text(text),size,ink);word.FontWeight=FontWeights.SemiBold;word.Opacity=opacity;word.TextWrapping=TextWrapping.NoWrap;word.VerticalAlignment=VerticalAlignment.Center;return word;}
        Border Cover(double size)=>new(){Width=size,Height=size,CornerRadius=new(size*.2),Background=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill},VerticalAlignment=VerticalAlignment.Center};
        FrameworkElement inside;
        if(id=="padding")
        {
            double inset=4+(s.PanelPadding-16)/24*22;
            var track=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Children={Cover(28),new Border{Width=8},Word("Quiet road",10.5)}};
            inside=new Border{Background=hatch,Child=new Border{Margin=new(inset+12,inset*.55,inset+12,inset*.7),CornerRadius=new(8),BorderBrush=accent,BorderThickness=new(1.5),Background=IslandFill(s),Child=track}};
        }
        else if(id=="scale")
        {
            var frame=new Grid{Margin=new(8,0,8,0),VerticalAlignment=VerticalAlignment.Center,Children={
                new System.Windows.Shapes.Rectangle{Stroke=accent,StrokeThickness=1.4,StrokeDashArray=new([3,2.4]),RadiusX=7,RadiusY=7},new Border{Padding=new(6,2,6,3),Child=Word("Aa",22*s.PanelScale)}}};
            inside=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Children={Word("Aa",22*.72,.4),frame,Word("Aa",22*1.35,.4)}};
        }
        else
        {
            Border Block(params UIElement[] parts){var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(8,0,8,0)};foreach(var part in parts)row.Children.Add(part);return new(){Height=26,CornerRadius=new(7),Background=UI.Brush("#1FFFFFFF"),Child=row};}
            inside=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(28,0,28,0),Children={
                Block(Cover(17),new Border{Width=7},Word("Quiet road",10)),new Border{Height=3+(s.SectionGap-8)/20*20,Background=hatch,Margin=new(0,2,0,2)},Timed()}};
            Border Timed()
            {
                var row=Block(Word("Timer",10));
                var time=Word("04:12",10);time.Foreground=accent;time.HorizontalAlignment=HorizontalAlignment.Right;time.Margin=new(0,0,9,0);
                var words=row.Child;row.Child=null;
                row.Child=new Grid{Children={words,time}};
                return row;
            }
        }
        var panel=new Grid{Width=width,Height=height,Clip=IslandGeometry.Create(width,height,16,true),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,
            Background=IslandFill(s),Children={inside}};
        return new Border{Child=panel,Height=116,ClipToBounds=true,CornerRadius=new(15,15,0,0),Background=PreviewCardWallpaper,IsHitTestVisible=false};
    }
    private static Brush IslandFill(Settings s)=>Accessibility.HighContrast?SystemColors.WindowBrush:IslandPalette.CustomColors(s)?IslandPalette.Fill(s,true):MayFinderAppearance.Island;

    // A small desktop with the person's own closed island: its colors, pet and clock, only smaller.
    // Place is where it stands along the top edge (0 left, 1 right).
    // What makes the dot light up: a video call for the camera, a recording for the microphone.
    private static Border CallCard()
    {
        var face=new Canvas{Width=26,Height=26,Clip=new RectangleGeometry(new(0,0,26,26),9,9),Background=new LinearGradientBrush(Color.FromRgb(122,168,216),Color.FromRgb(60,92,138),70)};
        foreach(var (shape,color) in new[]{("M8.4,10.5 a4.6,4.6 0 1 1 9.2,0 a4.6,4.6 0 1 1 -9.2,0Z","#F1CDAE"),("M8.3,9.4 C8.3,3.4 17.7,3.4 17.7,9.4 C15.7,7.6 11.7,7 8.3,9.4Z","#4A2F22"),("M4.5,26 C5,19 8.5,16.5 13,16.5 S21,19 21.5,26Z","#E8E4DE")})
            face.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(shape),Fill=UI.Brush(color)});
        return UseCard(face,UI.Text(Localization.Text("Video call"),11.5,Brushes.White),"02:14");
    }
    private static Border RecordCard()
    {
        var mark=new Border{Width=26,Height=26,CornerRadius=new(9),Background=UI.Brush("#E5484D"),
            Child=new System.Windows.Shapes.Ellipse{Width=9,Height=9,Fill=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
        var bars=new StackPanel{Orientation=Orientation.Horizontal,Height=18};
        foreach(int height in new[]{6,11,16,9,14,7,12,5,9,4})
            bars.Children.Add(new System.Windows.Shapes.Rectangle{Width=2.6,Height=height,RadiusX=1.3,RadiusY=1.3,Fill=UI.Brush("#FF6F61"),Margin=new(0,0,2.4,0),VerticalAlignment=VerticalAlignment.Center});
        return UseCard(mark,bars,"0:07");
    }
    private static Border UseCard(FrameworkElement mark,FrameworkElement body,string time)
    {
        var clock=UI.Text(time,11.5,UI.Brush("#A9ADB5"));
        DockPanel.SetDock(mark,Dock.Left);DockPanel.SetDock(clock,Dock.Right);
        body.Margin=new(8,0,8,0);body.HorizontalAlignment=HorizontalAlignment.Left;
        if(body is TextBlock words){words.FontWeight=FontWeights.SemiBold;words.TextWrapping=TextWrapping.NoWrap;}
        foreach(var part in new[]{mark,body,clock})part.VerticalAlignment=VerticalAlignment.Center;
        return new Border{Width=200,Height=36,CornerRadius=new(12),Background=UI.Brush("#E816181D"),BorderBrush=UI.Brush("#24FFFFFF"),BorderThickness=new(1),Padding=new(4,0,9,0),
            Child=new DockPanel{Children={mark,clock,body}}};
    }

    private Border MiniIsland(double place,string clock="Left",Color? dot=null,bool music=false,string? shape=null,bool wide=false,Border? below=null,bool dock=false)
    {
        var s=PreferenceReset.CloneOf(Draft);
        s.ClosedClockPosition=clock;s.ShowDate=false;s.Width=wide?260:shape==null?214:228;s.Height=34;s.Radius=16;s.DockEdge="Top";
        s.ClosedMediaIcon="Artwork";s.ClosedMediaContent="Waveform";
        if(shape!=null){s.AlwaysTucked=false;s.SetIslandShape(shape);}
        else if(s.Preset!="Mac"){s.AlwaysTucked=false;s.SetIslandShape("Drop");}
        double scale=wide?.92:shape==null?.62:.72,width=s.Width,height=s.Height;
        var waves=new List<ActivityVisual>();
        ActivityVisual Wave(double w,double h,bool slender){var wave=new ActivityVisual{Width=w,Height=h,WaveOnly=true,Slender=slender};waves.Add(wave);return wave;}
        var surface=new IslandSurface{IsHitTestVisible=false,SharedMaterial=true,Width=width,Height=height};
        IslandProfilePreview.ApplySurface(surface,s,true,"Top");
        surface.BeginUpdate();surface.SurfaceWidth=width;surface.SurfaceHeight=height;surface.EndUpdate();surface.Refresh();
        var content=new IslandProfilePreview(s,music,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter).Closed(width,height,s.PanelWidth,surface.Notch,Wave);
        content.Clip=surface.Contour;
        // The thin strip is only its lower edge: nothing of the clock or the pet peeks out of it (mockup mk11-01).
        if(shape=="Strip")content.Visibility=Visibility.Collapsed;
        foreach(var wave in waves)wave.Pose();
        var island=new Grid{Width=width,Height=height,LayoutTransform=new ScaleTransform(scale,scale),Children={surface,content}};
        if(dot is {} color)
            island.Children.Add(new System.Windows.Shapes.Ellipse{Width=8,Height=8,Fill=new SolidColorBrush(color),
                HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,app.Assistant.Options.IslandCharacter?66:26,0)});
        var desk=new Canvas{Children={island}};
        // The strip shows only its lower edge; the pill hangs a little below the frame.
        Canvas.SetTop(island,shape=="Strip"?-height*scale+7:shape=="Pill"?9:0);
        desk.SizeChanged+=(_,e)=>Canvas.SetLeft(island,Math.Max(0,(e.NewSize.Width-width*scale)*place));
        if(dock)
        {
            // A small dock at the bottom shows that the tile is the whole screen (mockup v3 page 1).
            var icons=new StackPanel{Orientation=Orientation.Horizontal};
            foreach(string tint in new[]{"#5AA8FF","#79D88B","#F4C04E","#F28AA0","#B18CF2"})
                icons.Children.Add(new Border{Width=8,Height=8,CornerRadius=new(2),Margin=new(2,0,2,0),Background=UI.Brush(tint)});
            var bar=new Border{Width=72,Height=16,CornerRadius=new(6),Background=UI.Brush("#52FFFFFF"),Padding=new(6,4,6,4),Child=icons};
            desk.Children.Add(bar);Canvas.SetTop(bar,57);
            desk.SizeChanged+=(_,e)=>Canvas.SetLeft(bar,Math.Max(0,(e.NewSize.Width-bar.Width)/2));
        }
        if(below!=null)
        {
            desk.Children.Add(below);Canvas.SetTop(below,46);
            desk.SizeChanged+=(_,e)=>Canvas.SetLeft(below,Math.Max(0,(e.NewSize.Width-below.Width)/2));
        }
        return new Border{Child=desk,Height=wide?96:78,ClipToBounds=true,CornerRadius=new(14),Background=PreviewCardWallpaper,IsHitTestVisible=false};
    }
}
