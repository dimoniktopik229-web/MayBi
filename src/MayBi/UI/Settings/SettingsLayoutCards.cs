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
                    ("Left",null,MiniIsland(.02)),("Center",null,MiniIsland(.5)),("Right",null,MiniIsland(.98))
                },index=>Math.Abs(s.Horizontal-index*50)<.5,index=>
                {
                    s.Horizontal=index*50;Save();syncPlacement();composer.Select("horizontal");
                },"layout-control:spot");

                var camera=LayoutTile("Camera","Green dot on the island",MiniIsland(.5,dot:PrivacyDotPolicy.ColorFor(true)),s.PrivacyDotEnabled,"layout-control:privacy");
                var microphone=LayoutTile("Microphone","A second dot while the microphone listens",MiniIsland(.5,dot:PrivacyDotPolicy.ColorFor(false)),s.PrivacyDotEnabled&&s.PrivacyDotMicrophone,"layout-control:privacyMic");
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
                var dotsHead=LayoutHeading("privacy","A dot when you are seen or heard","Outlined choices are on.",composer,out var dotsSelector);
                var dotsBlock=new Border{Child=new StackPanel{Children={dotsHead,dots}},Padding=new(2,10,0,2),Background=Brushes.Transparent};
                composer.Register("privacy",dotsBlock,dotsSelector);
                composer.Register("privacyMic",new Border(),new Button());

                string[] clocks=Settings.ClosedClockPositions;
                var clockHead=LayoutHeading("clock","Where the clock stands","Automatic: the clock steps aside when music or a timer is on the island.",composer,out var clockSelector);
                var clockTiles=LayoutTiles(4,new (string,string?,FrameworkElement)[]
                {
                    ("Auto¦clock",null,MiniIsland(.5,clock:1,music:true)),("Left",null,MiniIsland(.5,clock:0)),
                    ("Center",null,MiniIsland(.5,clock:.5)),("Right",null,MiniIsland(.5,clock:1))
                },index=>s.ClosedClockPosition==clocks[index],index=>{s.ClosedClockPosition=clocks[index];Save();composer.Select("clock");},"layout-control:clock");
                var clockBlock=new Border{Child=new StackPanel{Children={clockHead,clockTiles}},Padding=new(2,10,0,2),Background=Brushes.Transparent};
                composer.Register("clock",clockBlock,clockSelector);
                editors["clock"]=new(clockTiles,()=>Localization.Text(s.ClosedClockPosition=="Automatic"?"Auto¦clock":s.ClosedClockPosition));

                return
                [
                    LayoutCard("Size¦card",CardRow("Preset size","One choice sets width, height and radius at once.",sizes),DialPair(width,height),radius),
                    LayoutCard("Place¦card",CardBlock("Where the island stands","For an exact spot use the Move tab.",places)),
                    LayoutCard("On the island¦card",dotsBlock,clockBlock)
                ];
            }
            case "Open panel":
            {
                var width=LayoutDial(composer,editors,"panelWidth","Manual width","Used when automatic size is off.",s.PanelWidth,300,960,"px",v=>s.PanelWidth=v);
                var height=LayoutDial(composer,editors,"panelHeight","Manual height","Extra content scrolls inside.",s.PanelMaxHeight,240,1100,"px",v=>s.PanelMaxHeight=v);
                return
                [
                    LayoutCard("Panel¦card",composer.Row("compact"),composer.Row("auto"),DialPair(width,height)),
                    LayoutCard("Inside¦card",composer.Row("padding"),composer.Row("scale"),composer.Row("gap"))
                ];
            }
            case "Hover preview":
                return [LayoutCard("Size on hover¦card",composer.Row("hoverWidth"),composer.Row("hoverHeight"))];
            case "Display":
                return
                [
                    LayoutCard("Which screen¦card",composer.Row("display"),composer.Row("monitor")),
                    LayoutCard("Moving¦card",composer.Row("slide"),composer.Row("slideDuration"))
                ];
            case "Dock placement":
            {
                var vertical=LayoutDial(composer,editors,"vertical","Along the edge","Higher or lower along the side.",s.DockVertical,0,100,"%",v=>s.DockVertical=v);
                var inset=LayoutDial(composer,editors,"inset","From the edge","How far the island stands from the frame.",s.DockInset,0,200,"px",v=>s.DockInset=v);
                return [LayoutCard("Screen edge¦card",composer.Row("edge")),LayoutCard("Fine-tune¦card",DialPair(vertical,inset),composer.Row("floatingTop"))];
            }
            case "Move & resize":
                return
                [
                    LayoutCard("By hand¦card",composer.Row("unlocked"),composer.Row("placement"),composer.Row("horizontal"),composer.Row("top")),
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
        selector.Content=DialText(RowBadge(label),label,Localization.Text(help));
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

    // A small desktop with the closed island: where it stands (0 left, 1 right) and where its clock is.
    private Border MiniIsland(double place,double clock=0,Color? dot=null,bool music=false)
    {
        const double width=118,height=24;
        var island=new Grid{Width=width,Height=height,Clip=IslandGeometry.Create(width,height,11,true),
            Background=Accessibility.HighContrast?SystemColors.WindowTextBrush:IslandPalette.CustomColors(Draft)?IslandPalette.Fill(Draft,true):MayFinderAppearance.Island,
            VerticalAlignment=VerticalAlignment.Top};
        var ink=SettingEffectPreview.CapsuleInk(Draft,true);
        var time=UI.Text("12:30",10,ink);time.FontWeight=FontWeights.SemiBold;time.VerticalAlignment=VerticalAlignment.Center;
        time.HorizontalAlignment=clock<.3?HorizontalAlignment.Left:clock>.7?HorizontalAlignment.Right:HorizontalAlignment.Center;
        time.Margin=new(16,0,16,0);
        island.Children.Add(time);
        if(music)
            for(int i=0;i<4;i++)
                island.Children.Add(new System.Windows.Shapes.Rectangle{Width=2.5,Height=new double[]{7,13,9,11}[i],Fill=SettingsTheme.NeutralAccent,
                    HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Margin=new(18+i*5,0,0,0)});
        if(dot is {} color)
            island.Children.Add(new System.Windows.Shapes.Ellipse{Width=7,Height=7,Fill=new SolidColorBrush(color),
                HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,20,0)});
        var desk=new Canvas{Children={island}};
        desk.SizeChanged+=(_,e)=>Canvas.SetLeft(island,Math.Max(0,(e.NewSize.Width-width)*place));
        return new Border{Child=desk,Height=72,ClipToBounds=true,CornerRadius=new(14),Background=PreviewCardWallpaper,IsHitTestVisible=false};
    }
}
