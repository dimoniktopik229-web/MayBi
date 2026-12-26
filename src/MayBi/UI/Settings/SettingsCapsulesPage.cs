using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace MayBi;

// The page "Activity capsules" of mockup mk31-caps (with mk34-caps-order, -jump, -move): the look of a capsule,
// how it appears, where it stands, and what goes to the island, to a capsule or nowhere.
public sealed partial class SettingsWindow
{
    private static readonly (string Label,string[] Sections)[] CapsuleTabs=
    [
        ("Look¦caps",["General","Activity capsules"]),
        ("Entrance¦caps",[]),
        ("Place¦caps",[]),
        ("What to show¦caps",["Left capsule","Activity capsule on the right"])
    ];
    private int capsuleTab;
    private Action<int>? selectCapsuleTab;
    private CardScene? capsuleStage;
    private Canvas? capsuleDesk;
    // What was moved last on "What to show"; the picture above says where it went.
    private string capsuleMoved="downloads";

    private void ActivityCapsulesSettings()
    {
        capsuleStage=null;capsuleDesk=null;
        var strip=new SettingsTabStrip();
        var views=new[]{CapsuleLookTab(),CapsuleEntranceTab(),CapsulePlaceTab(),CapsuleShowTab()};
        for(int i=0;i<views.Length;i++)
        {
            int tab=i;
            strip.Add(CapsuleTabs[i].Label,"capsule-tab:"+i,()=>selectCapsuleTab?.Invoke(tab));
            page.Children.Add(views[i]);
        }
        pageTabsHost.Content=strip;
        selectCapsuleTab=selected=>
        {
            capsuleTab=selected;
            for(int i=0;i<views.Length;i++)views[i].Visibility=i==selected?Visibility.Visible:Visibility.Collapsed;
            strip.Select(selected);
            ShowCapsuleStage();
        };
        selectCapsuleTab(capsuleTab);
        page.Children.Add(CompactReset(()=>ResetPreferences(current),"category-reset"));
    }

    private void RevealCapsuleTab(string section)
    {
        int tab=Array.FindIndex(CapsuleTabs,item=>item.Sections.Contains(section));
        if(tab>=0)selectCapsuleTab?.Invoke(tab);
    }

    // ---- The four tabs

    private StackPanel CapsuleLookTab()
    {
        var s=Draft;
        (string Id,string Title,string Note)[] shapes=
            [("Island","Like the island¦caps","Continues the island¦caps"),("Pill","Capsule¦caps","Round ends¦caps"),("Plate","Plate¦caps","Almost square¦caps"),("Tab","Tab¦caps","Hangs from the edge¦caps"),("Dot","Circle¦caps","The picture only¦caps")];
        var forms=StageTiles("Capsule shape",shapes.Select(shape=>(shape.Title,(string?)shape.Note,(FrameworkElement)CapsuleBeside(()=>With(to=>to.CapsuleShape=shape.Id),"timer"),
            (Func<bool>)(()=>s.CapsuleShape==shape.Id),(Action)(()=>{s.CapsuleShape=shape.Id;ShowCapsuleStage();}))).ToArray());
        (string Id,string Title,string? Note)[] timers=
            [("Ring","Ring¦caps","Runs out around¦caps"),("Drop","Drop¦caps","The water goes down¦caps"),("Line","Line¦caps","Gets shorter to the end¦caps"),("Time","Time only¦caps",null)];
        var looks=StageTiles("Timer look",timers.Select(timer=>(timer.Title,timer.Note,(FrameworkElement)CapsuleAlone(()=>With(to=>to.TimerLook=timer.Id),"timer"),
            (Func<bool>)(()=>s.TimerLook==timer.Id),(Action)(()=>{s.TimerLook=timer.Id;ShowCapsuleStage();}))).ToArray());
        for(int i=0;i<shapes.Length;i++)AutomationProperties.SetAutomationId(forms.Children[i],"capsule-shape:"+shapes[i].Id);
        for(int i=0;i<timers.Length;i++)AutomationProperties.SetAutomationId(looks.Children[i],"capsule-timer:"+timers[i].Id);
        string[] doubles=["Open","Next","None"];
        return new StackPanel{Children={TaggedCard("Activity capsules",new Border{Child=new StackPanel{Children=
        {
            // Mockup mk31-caps: the way to the island style sits at the right of the heading row.
            PageCard("Shape¦caps",CardRow("Capsule shapes¦caps","Colour and style come from the island.¦caps",StartPill("Open island style","Island style¦caps",()=>Navigate("Appearance"))),forms),
            PageCard("Timer¦caps",CardBlock("What the timer looks like¦caps","",looks)),
            PageCard("Several capsules¦caps",
                CardRow("Scroll with the mouse wheel¦caps","The main one on top, the others under it.¦caps",GestureSwitch("Scroll capsules with the wheel",s.CapsuleWheel,on=>s.CapsuleWheel=on)),
                CardRow("Double press¦caps","",StartChoice("Activity capsule double click",["Open¦caps","Next¦caps","Nothing¦caps"],Math.Max(0,Array.IndexOf(doubles,s.ActivityDoubleClick)),index=>s.ActivityDoubleClick=doubles[index])),
                CardRow("Background glow¦caps","A soft light around the capsule.¦caps",GestureSwitch("Capsule lighting",s.CapsuleAmbient,on=>{s.CapsuleAmbient=on;ShowCapsuleStage();})))
        }}})}};
    }

    private StackPanel CapsuleEntranceTab()
    {
        var s=Draft;
        (string Id,string Title,string Note)[] kinds=
            [("Out","Comes out of the island¦caps","The edge stretches and lets go¦caps"),("Drop","Drop¦motion","Stretches, then tears off¦caps"),("Fall","Slides from above¦caps","From behind the screen edge¦caps"),("Side","Slides from the side¦caps","From the right¦caps"),
             ("Grow","Grows from a point¦caps","Right at the edge¦caps"),("Spring","Springs¦caps","With a light bounce¦caps"),("Fade","Appears¦caps","In its place¦caps"),("None","At once¦caps","Without movement¦caps")];
        var grid=new UniformGrid{Columns=4};UI.LocalizedName(grid,"Capsule entrance");
        var tiles=new List<Button>();
        foreach(var (id,title,note) in kinds)
        {
            var (picture,play,rest)=CapsuleMoment(With(to=>to.CapsuleAppear=id),id);
            var tile=PetTile(picture,title,note,s.CapsuleAppear==id,()=>
            {
                s.CapsuleAppear=id;Save();
                for(int i=0;i<tiles.Count;i++)MarkTile(tiles[i],kinds[i].Id==s.CapsuleAppear);
                ShowCapsuleStage();
            },captionLeft:true);
            AutomationProperties.SetAutomationId(tile,"capsule-motion:"+id);
            tile.MouseEnter+=(_,_)=>play();tile.MouseLeave+=(_,_)=>rest();
            tiles.Add(tile);grid.Children.Add(tile);
        }
        grid.SizeChanged+=(_,_)=>grid.Columns=grid.ActualWidth<560*Accessibility.TextScale?2:4;
        return new StackPanel{Children={PageCard("Movement¦caps",
            CardBlock("How a capsule appears¦caps","It leaves the same way, backwards.¦caps",grid),
            CardRow("How long it takes¦caps","Under 200 ms the movement is hardly seen.¦caps",
                TrackNumber("Capsule entrance time",nameof(Settings.CapsuleAppearMs),s.CapsuleAppearMs,CapsuleMotion.ShortestMs,CapsuleMotion.LongestMs,CapsuleMotion.DefaultMs,"ms¦caps",value=>{s.CapsuleAppearMs=(int)Math.Round(value);ShowCapsuleStage();},20)))}};
    }

    private StackPanel CapsulePlaceTab()
    {
        var s=Draft;
        Button back=null!;
        back=StartPill("Reset capsule positions","Bring back¦caps",()=>{s.CapsulePositions.Clear();back.IsEnabled=false;Save();ShowCapsuleStage();});
        back.Background=SettingsTheme.NeutralAccent;back.Foreground=SettingsTheme.NeutralAccentInk;back.IsEnabled=s.CapsulePositions.Count>0;
        return new StackPanel{Children={PageCard("Place on the screen¦caps",
            CardRow("Bring the capsules back to the island¦caps","A capsule that stands apart does not follow the island.¦caps",back),
            CardRow("Move with the mouse¦caps","The same switch as in the right-click menu.¦caps",GestureSwitch("Move capsules with the mouse",s.CapsuleMove,on=>{s.CapsuleMove=on;ShowCapsuleStage();})),
            CardRow("Stick back¦caps","Bring a capsule near the island and it takes its place again.¦caps",GestureSwitch("Stick back to the island",s.CapsuleSnap,on=>s.CapsuleSnap=on)),
            CardRow("Distance from the island¦caps","",TrackNumber("Distance from the island",nameof(Settings.CapsuleGap),s.CapsuleGap,0,40,8,"px¦caps",value=>{s.CapsuleGap=Math.Round(value);ShowCapsuleStage();})))}};
    }

    private StackPanel CapsuleShowTab()
    {
        var s=Draft;
        var rows=new UniformGrid{Columns=2};UI.LocalizedName(rows,"Activity priority");
        void Order()
        {
            rows.Children.Clear();
            var order=ActivityOrder.Rows(s);
            for(int i=0;i<order.Length;i++)rows.Children.Add(CapsuleOrderRow(order[i],i,Order));
        }
        Order();
        rows.SizeChanged+=(_,_)=>rows.Columns=rows.ActualWidth<560*Accessibility.TextScale?1:2;
        var view=new StackPanel();
        view.Children.Add(PageCard(null,CardBlock("Who comes first when there are several¦caps","Drag a row. The others are scrolled with the wheel.¦caps",rows)));
        // The choices themselves live on "Show and hide" (mockup mk34-caps-jump): one row that leads there.
        var go=UI.Button(Localization.Text("Go¦jump"),()=>JumpTo("Content places","Visibility","Content places","content-timer"));
        AutomationProperties.SetAutomationId(go,"capsule-content-jump");
        go.Background=SettingsTheme.ButtonFace;go.BorderBrush=SettingsTheme.ButtonEdge;go.BorderThickness=new(1);go.Padding=new(16,7,16,7);
        view.Children.Add(PageCard(null,CardRow("What to show in the island and what in a capsule","Chosen on \u201CShow and hide\u201D: the island, a capsule or nowhere.",go)));

        // Everything the mockup does not show: the left capsule and the event countdown.
        var more=new List<UIElement>();
        var tool=app.Tools.ActivityPage(draft:Draft,stage:Save,refresh:()=>Navigate(current));
        if(tool is StackPanel parts)
        {
            var left=new StackPanel();
            var editor=parts.Children.OfType<Border>().FirstOrDefault(item=>SettingTree(item).OfType<FrameworkElement>().Any(e=>AutomationProperties.GetAutomationId(e)=="CapsuleLeftActive"));
            if(editor?.Child is Panel inside)
            {
                foreach(var part in inside.Children.OfType<FrameworkElement>().ToList()){inside.Children.Remove(part);left.Children.Add(part);}
                DressToolRows(left);more.Add(PageCard("In the left capsule¦card",left));
            }
        }
        more.Add(PageCard(null,CardRow("Countdown to an event¦caps","",StartPill("Set up an event countdown","Set up¦caps",()=>app.Tools.OpenPage("tools-event")))));
        view.Children.Add(TaggedCard("Left capsule",new Border{Child=RareSettings("Rare capsule settings","Rare settings: the left capsule and the event countdown¦caps",more.ToArray())}));
        return view;
    }

    private Border CapsuleOrderRow(string kind,int place,Action redraw)
    {
        var s=Draft;
        var (title,note)=kind switch
        {
            "downloads"=>("Downloads¦caps","The main one stands by the island¦caps"),"timer"=>("Timer¦caps","Timer, pomodoro¦caps"),
            "record"=>("Screen recording¦caps","How long it records¦caps"),"event"=>("Event¦caps","How long until the meeting¦caps"),
            "copy"=>("Copying files¦caps","Files on the computer¦caps"),_=>("Sending to the phone¦caps","Files to the phone¦caps")
        };
        var grip=UI.Caption("⠿",16,SettingsTheme.Quiet);grip.VerticalAlignment=VerticalAlignment.Center;grip.Margin=new(0,0,10,0);
        var art=CapsuleAlone(()=>Draft,kind,64,.86);art.Width=104;art.CornerRadius=new(10);art.Margin=new(0,0,12,0);
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var name=UI.Caption(Localization.Text(title),13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.Wrap;
        var said=UI.Caption(Localization.Text(note),11.5,SettingsTheme.Quiet);said.TextWrapping=TextWrapping.Wrap;
        words.Children.Add(name);words.Children.Add(said);
        var number=UI.Caption((place+1).ToString(Localization.DisplayCulture),12.5,place==0?SettingsTheme.NeutralAccent:SettingsTheme.Quiet);
        number.FontWeight=FontWeights.Bold;number.VerticalAlignment=VerticalAlignment.Center;number.Margin=new(8,0,4,0);
        var line=new DockPanel();
        DockPanel.SetDock(grip,Dock.Left);DockPanel.SetDock(art,Dock.Left);DockPanel.SetDock(number,Dock.Right);
        line.Children.Add(grip);line.Children.Add(art);line.Children.Add(number);line.Children.Add(words);
        var row=new Border{Child=line,CornerRadius=new(14),Padding=new(10,8,10,8),Margin=new(0,0,8,8),Background=SettingsTheme.CardRaised,
            BorderBrush=place==0?SettingsTheme.NeutralAccent:SettingsTheme.LineSoft,BorderThickness=new(place==0?1.5:1),Focusable=true,AllowDrop=true,Cursor=Cursors.SizeAll,Tag="capsule-order"};
        AutomationProperties.SetAutomationId(row,"capsule-order:"+kind);
        AutomationProperties.SetName(row,(place+1)+". "+Localization.Text(title));
        void Move(string what,int to){ActivityOrder.Move(s,what,to);Save();redraw();ShowCapsuleStage();}
        Point? from=null;
        row.PreviewMouseLeftButtonDown+=(_,e)=>from=e.GetPosition(row);
        row.PreviewMouseMove+=(_,e)=>
        {
            if(from is not {} start||e.LeftButton!=MouseButtonState.Pressed)return;
            var moved=e.GetPosition(row)-start;
            if(Math.Abs(moved.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(moved.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            from=null;DragDrop.DoDragDrop(row,new DataObject("maybi-capsule-kind",kind),DragDropEffects.Move);
        };
        row.DragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent("maybi-capsule-kind")?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;};
        row.Drop+=(_,e)=>{if(e.Data.GetData("maybi-capsule-kind") is string dragged&&dragged!=kind)Move(dragged,place);e.Handled=true;};
        row.KeyDown+=(_,e)=>
        {
            int step=e.Key is Key.Up or Key.Left?-1:e.Key is Key.Down or Key.Right?1:0;
            if(step==0)return;
            Move(kind,place+step);e.Handled=true;
        };
        return row;
    }

    // Where every kind of content shows: on the island, in a capsule or nowhere. The same cards as on "Show and hide".
    private StackPanel ContentPlaceCards(Action<string> moved)
    {
        var s=Draft;
        (string Title,string Row,int Columns,(string Kind,string Name)[] Kinds)[] groups=
        [
            ("Time and plans¦caps","content-time",2,[("timer","Timer¦caps"),("power","Turning off the PC¦caps"),("event","Event¦caps"),("task","Nearest task¦caps")]),
            ("Files and windows¦caps","content-files",2,[("copy","Copying files¦caps"),("downloads","Downloads¦caps"),("transfer","Sending to the phone¦caps"),("workspace","Window sets¦caps")]),
            ("Sound and recording¦caps","content-sound",2,[("music","Music¦caps"),("lyrics","Lyrics¦caps"),("record","Screen recording¦caps"),("mic","Microphone and camera¦caps")]),
            ("Computer¦caps","content-computer",3,[("weather","Weather¦caps"),("battery","Battery¦caps"),("headphones","Headphones¦caps"),("network","Network speed¦caps"),("load","Processor and memory¦caps"),("messages","New messages¦caps")])
        ];
        var view=new StackPanel();
        foreach(var (title,row,columns,kinds) in groups)
        {
            var grid=new UniformGrid{Columns=columns};
            foreach(var (kind,name) in kinds)grid.Children.Add(ContentPlaceTile(kind,name,moved));
            grid.SizeChanged+=(_,_)=>grid.Columns=grid.ActualWidth<520*Accessibility.TextScale?Math.Min(2,columns):columns;
            view.Children.Add(PageCard(null,CardBlock(title,"",grid)));
        }
        return view;
    }

    private Border ContentPlaceTile(string kind,string name,Action<string> moved)
    {
        var s=Draft;
        string[] places=[ContentPlaces.Island,ContentPlaces.Capsule,ContentPlaces.Nowhere];
        var picture=new Border{Height=78};
        void Paint()=>picture.Child=ContentPicture(kind,ContentPlaces.Of(s,kind));
        Paint();
        var title=UI.Caption(Localization.Text(name),13,SettingsTheme.Bone);title.FontWeight=FontWeights.SemiBold;title.Margin=new(10,8,10,6);title.TextWrapping=TextWrapping.Wrap;
        var choice=StartChoice(name,["Island¦caps","Capsule¦place","Nowhere¦caps"],Math.Max(0,Array.IndexOf(places,ContentPlaces.Of(s,kind))),index=>
        {
            ContentPlaces.Set(s,kind,places[index]);Paint();moved(kind);
        });
        AutomationProperties.SetAutomationId(choice,ContentPlaces.Prefix+kind);
        ShowSegments(choice);// three buttons, not a list
        choice.HorizontalAlignment=HorizontalAlignment.Stretch;choice.Margin=new(8,0,8,8);
        choice.SizeChanged+=(_,e)=>
        {
            if(!e.WidthChanged)return;
            for(int i=0;i<choice.Items.Count;i++)
                if(choice.ItemContainerGenerator.ContainerFromIndex(i) is FrameworkElement part)part.Width=Math.Max(0,Math.Floor((e.NewSize.Width-8)/choice.Items.Count));
        };
        var tile=new Border{CornerRadius=new(16),Margin=new(0,0,8,8),Background=SettingsTheme.CardRaised,BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,
            Child=new StackPanel{Children={picture,title,choice}}};
        return tile;
    }

    // ---- The picture above the settings

    private void ShowCapsuleStage()
    {
        if(current is not ("ActivityCapsules" or "Visibility"))return;
        if(capsuleStage==null)
        {
            capsuleDesk=new Canvas{IsHitTestVisible=false};
            capsuleStage=new CardScene(capsuleDesk){Background=Brushes.Transparent,OwnCaption=true,Height=CardSceneHeight};
            AutomationProperties.SetAutomationId(capsuleStage,"capsule-preview");
            capsuleStage.Stage.SizeChanged+=(_,e)=>{if(e.WidthChanged)DrawCapsuleStage();};
        }
        desktopOverviewScene=capsuleStage;
        appearancePreviewBody.Child=capsuleStage;
        appearancePreviewName.Text=desktopOverviewTitle=Localization.Text(current=="Visibility"?"Content places":"Activity capsules");
        appearancePreviewValue.Text="";
        DrawCapsuleStage();
    }

    private void DrawCapsuleStage()
    {
        if(capsuleStage==null||capsuleDesk is not {} desk)return;
        double width=capsuleStage.Stage.ActualWidth;if(width<100)return;
        var s=Draft;
        desk.Children.Clear();
        int tab=current=="Visibility"?3:capsuleTab;
        var island=CapsuleIsland(s,tab==3&&ContentPlaces.Of(s,"music")==ContentPlaces.Island);
        // On "Content places" the last choice is seen on the island itself, with the music beside it.
        bool placed=current=="Visibility"&&ContentPlaces.Of(s,capsuleMoved)==ContentPlaces.Island;
        if(placed)island=(IslandHolding(s,capsuleMoved,250),new Size(250,Math.Clamp(s.Height,30,44)));
        // Room on the right for the capsules and the preview buttons above them.
        const double large=1.3;
        double left=(width-island.Size.Width*large)/2-110,edge=left+island.Size.Width*large;
        island.Island.LayoutTransform=new ScaleTransform(large,large);
        Put(desk,island.Island,left,0);
        var form=CapsuleForm.Beside(s.CapsuleShape,island.Size.Height);
        void Stand(FrameworkElement body,double x,double y,double opacity=1)
        {
            body.LayoutTransform=new ScaleTransform(large,large);body.Opacity=opacity;Put(desk,body,x,y);
        }
        double beside=edge+form.Gap(s.CapsuleGap)*large;
        if(tab==0)
        {
            var first=CapsuleBody(s,"timer");Stand(first.Body,beside,form.Top*large);
            var second=CapsuleBody(s,"downloads",CapsuleForm.Row);Stand(second.Body,beside,(island.Size.Height+6)*large,.92);
            var third=CapsuleBody(s,"event",CapsuleForm.Row);Stand(third.Body,beside,(island.Size.Height*2+8)*large,.6);
            var mouse=new Grid{Width=24,Height=36,Children=
            {
                new Border{CornerRadius=new(12),BorderBrush=Brushes.White,BorderThickness=new(1.6),Background=UI.Brush("#99181A1F")},
                new Border{Width=4,Height=9,CornerRadius=new(2),Background=Brushes.White,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,6,0,0)}
            }};
            Put(desk,mouse,beside+Math.Max(first.Width,Math.Max(second.Width,third.Width))*large+14,(island.Size.Height+6)*large);
        }
        else if(tab==1)
        {
            // The chosen movement, played once each time it is chosen.
            var view=CapsuleView(s,s.CapsuleAppear,island.Size,edge/large,out var holder);
            holder.LayoutTransform=new ScaleTransform(large,large);Put(desk,holder,0,0);
            if(s.CapsuleAppear!="None")
                view.BeginAnimation(CapsuleMotionView.TimeProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(s.CapsuleAppearMs)){BeginTime=TimeSpan.FromMilliseconds(350)});
        }
        else if(tab==2)
        {
            var empty=CapsuleBody(s,"timer");
            var outline=new System.Windows.Shapes.Path{Data=SurfaceBorder.Outline(empty.Width,form.Height,form.Corners(s.Radius),form.Contour),Stroke=Brushes.White,StrokeThickness=1.4,StrokeDashArray=new([4,3]),Opacity=.8};
            Stand(outline,beside,form.Top*large);
            var away=CapsuleBody(s,"timer",CapsuleForm.Free(s.CapsuleShape,island.Size.Height));
            double x=width*.17,y=CardScene.DesignHeight*.62;
            var path=new System.Windows.Shapes.Path{Stroke=SettingsTheme.NeutralAccent,StrokeThickness=2.4,StrokeDashArray=new([1,2.2]),StrokeDashCap=PenLineCap.Round,
                Data=new PathGeometry([new PathFigure(new(x+away.Width*large*.6,y),[new QuadraticBezierSegment(new((x+beside)/2+60,y-70),new(beside+10,(form.Height+14)*large),true)],false)])};
            Put(desk,path,0,0);
            var tip=new Point(beside+10,(form.Height+14)*large);
            var from=tip-new Point((x+beside)/2+60,y-70);from.Normalize();
            var side=new Vector(-from.Y,from.X);
            Put(desk,new System.Windows.Shapes.Path{Fill=SettingsTheme.NeutralAccent,Data=new PathGeometry([new PathFigure(tip+from*4,
                [new LineSegment(tip-from*8+side*6,true),new LineSegment(tip-from*8-side*6,true)],true)])},0,0);
            Stand(away.Body,x,y);
            var pointer=new System.Windows.Shapes.Path{Data=Geometry.Parse("M0 0 L0 17 L4.5 13 L7.5 20 L10.5 18.6 L7.6 12 L13 12 Z"),Fill=Brushes.White,Stroke=Brushes.Black,StrokeThickness=1};
            Put(desk,pointer,x+away.Width*large*.62,y+form.Height*large*.55);
            var menu=CapsuleMenu(s);Put(desk,menu,Math.Max(x+away.Width*large+26,Math.Min(width-232,beside+44)),62);
        }
        else
        {
            string place=ContentPlaces.Of(s,capsuleMoved);
            if(place==ContentPlaces.Capsule){var moved=CapsuleBody(s,capsuleMoved);Stand(moved.Body,beside,form.Top*large);}
            else if(placed&&capsuleMoved!="music")Stand(CapsuleBody(s,"music").Body,beside,form.Top*large);
            var chip=CardScene.Chip("⇄  "+Localization.Format(place switch{ContentPlaces.Capsule=>"{0}: now in the capsule, taken off the island¦caps",ContentPlaces.Island=>placed&&capsuleMoved!="music"?"{0}: now on the island, the capsule is gone¦caps":"{0}: now on the island¦caps",_=>"{0}: shown nowhere¦caps"},Localization.Text(CapsuleKindName(capsuleMoved))));
            chip.Measure(new(width,200));Put(desk,chip,(width-chip.DesiredSize.Width)/2,132);
        }
    }

    private static string CapsuleKindName(string kind)=>kind switch
    {
        "timer"=>"Timer¦caps","power"=>"Turning off the PC¦caps","event"=>"Event¦caps","task"=>"Nearest task¦caps","copy"=>"Copying files¦caps","downloads"=>"Downloads¦caps",
        "transfer"=>"Sending to the phone¦caps","workspace"=>"Window sets¦caps","music"=>"Music¦caps","lyrics"=>"Lyrics¦caps","record"=>"Screen recording¦caps","mic"=>"Microphone and camera¦caps",
        "weather"=>"Weather¦caps","battery"=>"Battery¦caps","headphones"=>"Headphones¦caps","network"=>"Network speed¦caps","load"=>"Processor and memory¦caps",_=>"New messages¦caps"
    };

    // The menu a right press on a capsule opens, drawn still.
    private Border CapsuleMenu(Settings s)
    {
        var list=new StackPanel{Width=200};
        TextBlock Words(string text,double size=12)=>new(){Text=Localization.Text(text),FontSize=size,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center};
        void Line(string text,bool? on=null,string? glyph=null)
        {
            var row=new DockPanel{Margin=new(0,5,0,5)};
            if(on is {} state)
            {
                var knob=new Border{Width=12,Height=12,CornerRadius=new(6),Background=Brushes.White,HorizontalAlignment=state?HorizontalAlignment.Right:HorizontalAlignment.Left,Margin=new(2)};
                var track=new Border{Width=30,Height=16,CornerRadius=new(8),Background=state?SettingsTheme.NeutralAccent:UI.Brush("#40FFFFFF"),Child=knob};
                DockPanel.SetDock(track,Dock.Right);row.Children.Add(track);
            }
            if(glyph!=null){var icon=Icons.Create(glyph,13,Brushes.White);icon.Margin=new(0,0,8,0);row.Children.Add(icon);}
            row.Children.Add(Words(text));list.Children.Add(row);
        }
        var head=Words("Capsules¦caps",13);head.FontWeight=FontWeights.Bold;
        var badge=new Border{Width=18,Height=18,CornerRadius=new(5),Background=UI.Brush("#3E80BE"),Margin=new(0,0,8,0),Child=Icons.Create("settings-capsule",11,Brushes.White)};
        list.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,0,0,4),Children={badge,head}});
        Line("Right capsule¦caps",true);
        Line("Move with the mouse¦caps",s.CapsuleMove);
        list.Children.Add(new Border{Height=1,Background=UI.Brush("#26FFFFFF"),Margin=new(0,4,0,4)});
        Line("Back to the island¦caps",glyph:"link");
        Line("Capsule settings¦caps",glyph:"windows-settings");
        var menu=new Border{Child=list,CornerRadius=new(12),Padding=new(12,10,12,8),Background=UI.Brush("#F2181A1F"),BorderBrush=UI.Brush("#26FFFFFF"),BorderThickness=new(1)};
        MayFinderAppearance.Preserve(menu);
        return menu;
    }

    // ---- Pieces of the pictures

    private Settings With(Action<Settings> change){var copy=PreferenceReset.CloneOf(Draft);change(copy);return copy;}

    private (Grid Island,Size Size) CapsuleIsland(Settings s,bool music)
    {
        if(!music)return ClosedWeatherIsland(s,false,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter);
        var sample=MusicSettings(s);sample.LiveActivity=true;sample.ClosedMediaIcon="Album artwork";sample.ClosedMediaContent="Waveform";
        return MusicIsland(sample,new(Math.Clamp(sample.Width,230,300),Math.Clamp(sample.Height,30,40)),true,surface=>
            new IslandProfilePreview(sample,true,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter,SampleSleeve()).Closed(surface.Width,surface.Height,sample.PanelWidth,surface.Notch,(width,height,slender)=>
            {
                var wave=new ActivityVisual{Width=width,Height=height,WaveOnly=true,Slender=slender};
                for(int step=0;step<30;step++)SongWave(wave,sample,step/30d);
                return wave;
            }));
    }

    private static readonly Brush capsuleBlue=UI.Brush("#7FC4FF"),capsuleRed=UI.Brush("#FF6B63"),capsulePeach=UI.Brush("#F2A07C");

    // The icon and the few words a capsule of this kind carries; the pet's island draws the same beside its clock.
    private static StackPanel CapsuleWords(Settings s,string kind,string look,bool alone=false)
    {
        var ink=SettingEffectPreview.CapsuleInk(s,true);
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        string value=Localization.Text(kind switch
        {
            "timer"=>"12:00¦caps","power"=>"45 min¦caps","event"=>"15 min¦caps","task"=>"Report¦caps","copy" or "downloads"=>"62 %¦caps","transfer"=>"48 %¦caps",
            "workspace"=>"3 of 5¦caps","music"=>"","lyrics"=>"The lighthouse light¦caps","record"=>"00:18¦caps","mic"=>"On¦caps","weather"=>"22°¦caps",
            "battery"=>"54 %¦caps","headphones"=>"80 %¦caps","network"=>"3.4 MB/s¦caps","load"=>"34 %  62 %¦caps",_=>"3 new¦caps"
        });
        FrameworkElement? icon=kind switch
        {
            "timer" when look=="Ring"=>new CapsuleRing{Paint=capsuleBlue,Share=.66,VerticalAlignment=VerticalAlignment.Center},
            "timer" or "lyrics"=>null,
            "record"=>new Ellipse{Width=11,Height=11,Fill=capsuleRed,VerticalAlignment=VerticalAlignment.Center},
            _=>Icons.Create(kind switch{"power"=>"power","event"=>"calendar","task"=>"check","copy"=>"folder","downloads"=>"downloads","transfer"=>"phone","workspace"=>"layers","music"=>"music",
                "mic"=>"mic","weather"=>"weather","battery"=>"battery","headphones"=>"headphones","network"=>"network-speed","load"=>"chip",_=>"chat"},14,kind=="power"?capsulePeach:ink)
        };
        if(kind=="music"&&!alone)
        {
            var wave=new ActivityVisual{Width=24,Height=14,WaveOnly=true,Margin=new(7,0,0,0),VerticalAlignment=VerticalAlignment.Center};
            for(int step=0;step<30;step++)SongWave(wave,s,step/30d);
            row.Children.Add(new Border{Width=20,Height=20,CornerRadius=new(5),Background=SampleSleeve()});
            row.Children.Add(wave);
            return row;
        }
        if(kind is "event" or "mic"&&icon!=null)icon=Icons.Create(kind=="event"?"calendar":"mic",14,kind=="event"?capsuleBlue:capsulePeach);
        if(kind=="weather")icon=new WeatherArtwork{Code=2,Width=20,Height=18,DecorativeMotion=false};
        if(kind=="load"&&!alone)
        {
            foreach(var (percent,share,paint) in new[]{("34 %",.34,capsuleBlue),("62 %",.62,capsulePeach)})
            {
                row.Children.Add(new CapsuleRing{Paint=paint,Share=share,Margin=new(row.Children.Count>0?10:0,0,5,0),VerticalAlignment=VerticalAlignment.Center});
                row.Children.Add(new TextBlock{Text=percent,FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=ink,VerticalAlignment=VerticalAlignment.Center});
            }
            return row;
        }
        if(icon!=null){icon.VerticalAlignment=VerticalAlignment.Center;if(value.Length>0&&!alone)icon.Margin=new(0,0,7,0);row.Children.Add(icon);}
        if(value.Length>0&&!alone)row.Children.Add(new TextBlock{Text=value,FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=ink,VerticalAlignment=VerticalAlignment.Center});
        return row;
    }

    // One capsule in the draft's shape, painted like the island.
    private (Grid Body,double Width) CapsuleBody(Settings s,string kind,CapsuleForm? given=null)
    {
        var form=given??CapsuleForm.Beside(s.CapsuleShape,Math.Clamp(s.Height,30,44));
        var words=CapsuleWords(s,kind,s.TimerLook,form.PictureOnly);
        words.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
        double width=form.PictureOnly?form.Height:Math.Clamp(words.DesiredSize.Width+2*form.Side,form.Minimum,Math.Max(form.Maximum,words.DesiredSize.Width+2*form.Side));
        var surface=new IslandSurface();IslandProfilePreview.ApplySurface(surface,s,true,"Top");
        var outline=SurfaceBorder.Outline(width,form.Height,form.Corners(s.Radius),form.Contour);
        var body=new Grid{Width=width,Height=form.Height,IsHitTestVisible=false};
        if(s.CapsuleAmbient)body.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(0x7F,0xC4,0xFF),BlurRadius=18,ShadowDepth=0,Opacity=.7};
        body.Children.Add(new System.Windows.Shapes.Path{Data=outline,Fill=surface.Fill});
        var inside=new Grid{Clip=outline};
        if(kind=="timer"&&s.TimerLook=="Drop")inside.Children.Add(new CapsuleWater{Paint=CapsuleTimerPaint.Line(Color.FromRgb(0x7F,0xC4,0xFF)),Share=.55});
        inside.Children.Add(words);
        if(!form.PictureOnly&&(kind is "downloads" or "copy" or "transfer"||kind=="timer"&&s.TimerLook=="Line"))
        {
            double room=width-2*form.LineInset,share=kind=="transfer"?.48:.62;
            var bar=new Grid{Width=room,Height=2.5,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,0,3)};
            bar.Children.Add(new Border{Background=UI.Brush("#33FFFFFF"),CornerRadius=new(1.25)});
            bar.Children.Add(new Border{Background=CapsuleTimerPaint.Line(Color.FromRgb(0x7F,0xC4,0xFF)),CornerRadius=new(1.25),Width=room*share,HorizontalAlignment=HorizontalAlignment.Left});
            inside.Children.Add(bar);
        }
        body.Children.Add(inside);
        MayFinderAppearance.Preserve(body);
        return (body,width);
    }

    // The character's end of the island with a capsule beside it, filling the top of a tile.
    private Border CapsuleBeside(Func<Settings> sample,string kind,double height=86)
    {
        var s=sample();
        var island=CapsuleIsland(s,false);
        var form=CapsuleForm.Beside(s.CapsuleShape,island.Size.Height);
        var (body,wide)=CapsuleBody(s,kind,form);
        var desk=new Canvas{IsHitTestVisible=false,Children={island.Island,body}};
        const double shown=78;
        double gap=form.Gap(s.CapsuleGap);
        Canvas.SetLeft(island.Island,shown-island.Size.Width);
        Canvas.SetLeft(body,shown+gap);Canvas.SetTop(body,form.Top);
        return CapsuleFrame(desk,height,shown+gap+wide+6,false);
    }

    // A capsule by itself, hanging in the middle of a tile.
    private Border CapsuleAlone(Func<Settings> sample,string kind,double height=92,double share=.74)
    {
        var s=sample();
        var (body,wide)=CapsuleBody(s,kind,CapsuleForm.Beside("Island",Math.Clamp(s.Height,30,44)));
        var desk=new Canvas{IsHitTestVisible=false,Children={body}};
        return CapsuleFrame(desk,height,wide/share,true,wide);
    }

    // A wallpaper frame that scales its drawing to the given width of island pixels.
    private static Border CapsuleFrame(Canvas desk,double height,double span,bool middle,double content=0)
    {
        var picture=new Border{Child=desk,Height=height,ClipToBounds=true,CornerRadius=new(13,13,0,0),Background=PreviewCardWallpaper,IsHitTestVisible=false};
        picture.SizeChanged+=(_,_)=>
        {
            if(picture.ActualWidth<=0)return;
            double scale=Math.Min(1.5,picture.ActualWidth/span);
            desk.RenderTransform=new TransformGroup{Children={new ScaleTransform(scale,scale),new TranslateTransform(middle?(picture.ActualWidth-content*scale)/2:0,0)}};
        };
        return picture;
    }

    // The movement itself, the way the real capsule draws it.
    private CapsuleMotionView CapsuleView(Settings s,string kind,Size island,double edge,out Canvas holder)
    {
        var form=CapsuleForm.Beside(s.CapsuleShape,island.Height);
        var words=CapsuleWords(s,"timer",s.TimerLook,form.PictureOnly);
        words.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
        double wide=form.PictureOnly?form.Height:Math.Max(form.Minimum,words.DesiredSize.Width+2*form.Side);
        var content=new Grid{Width=wide,Height=form.Height,Children={words}};
        content.Measure(new(wide,form.Height));content.Arrange(new(0,0,wide,form.Height));
        var ink=new RenderTargetBitmap((int)Math.Ceiling(wide*3),(int)Math.Ceiling(form.Height*3),288,288,PixelFormats.Pbgra32);ink.Render(content);ink.Freeze();
        var surface=new IslandSurface{SharedMaterial=true,Width=island.Width,Height=island.Height};
        IslandProfilePreview.ApplySurface(surface,s,true,"Top");
        surface.BeginUpdate();surface.SurfaceWidth=island.Width;surface.SurfaceHeight=island.Height;surface.EndUpdate();surface.Refresh();
        var view=new CapsuleMotionView{Kind=kind,Form=form,Wide=wide,IslandWidth=island.Width,Radius=s.Radius,Gap=s.CapsuleGap-(form.Contour?12:0),Content=ink,Paint=surface,
            Edge=new(edge,0),Width=edge+wide+90,Height=island.Height*1.35+6,Time=1};
        holder=new Canvas{IsHitTestVisible=false,Children={view}};
        return view;
    }

    // A tile that rests in the middle of its movement and plays it while the mouse is over it.
    private (Border Picture,Action Play,Action Still) CapsuleMoment(Settings s,string kind)
    {
        var island=CapsuleIsland(s,false);
        const double shown=78;
        var view=CapsuleView(s,kind,island.Size,shown,out var holder);
        double still=kind switch{"Out"=>.45,"Drop"=>.6,"Fall"=>.5,"Side"=>.45,"Grow"=>.82,"Spring"=>.34,"Fade"=>.5,_=>1};
        view.Time=still;
        Canvas.SetLeft(island.Island,shown-island.Size.Width);holder.Children.Insert(0,island.Island);
        var picture=CapsuleFrame(holder,86,shown+s.CapsuleGap+view.Wide+10,false);
        void Play()
        {
            if(kind=="None"||Motion.SimplifyEffects)return;
            view.BeginAnimation(CapsuleMotionView.TimeProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(Math.Max(s.CapsuleAppearMs,CapsuleMotion.ShortestMs))));
        }
        void Rest(){view.BeginAnimation(CapsuleMotionView.TimeProperty,null);view.Time=still;}
        return (picture,Play,Rest);
    }

    // Where one kind of content stands: inside the island, beside it, or faded when it shows nowhere.
    // The closed island with the time and one kind of content on it.
    private Grid IslandHolding(Settings s,string kind,double wide)
    {
        double height=Math.Clamp(s.Height,30,44);
        var surface=new IslandSurface{IsHitTestVisible=false,SharedMaterial=true,Width=wide,Height=height};
        var look=PreferenceReset.CloneOf(s);look.DockEdge="Top";if(look.Preset!="Mac"){look.AlwaysTucked=false;look.SetIslandShape("Drop");}
        IslandProfilePreview.ApplySurface(surface,look,true,"Top");
        surface.BeginUpdate();surface.SurfaceWidth=wide;surface.SurfaceHeight=height;surface.EndUpdate();surface.Refresh();
        var line=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        if(kind!="downloads")line.Children.Add(new TextBlock{Text=Localization.Text("12:30¦caps"),FontSize=13,FontWeight=FontWeights.Bold,Foreground=SettingEffectPreview.CapsuleInk(s,true),VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,18,0)});
        var words=CapsuleWords(s,kind,s.TimerLook);
        line.Children.Add(words);
        var inner=new Grid{Clip=surface.Contour,Children={line}};
        if(kind is "downloads" or "copy"&&words.Children.OfType<TextBlock>().FirstOrDefault() is {} said)
        {
            if(kind=="downloads")said.Text=Localization.Text("62 % · Photo.zip¦caps");
            inner.Children.Add(new Border{Width=wide*.5,Height=3,CornerRadius=new(1.5),Background=UI.Brush("#40FFFFFF"),VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,0,3),
                Child=new Border{Width=wide*.31,CornerRadius=new(1.5),Background=capsuleBlue,HorizontalAlignment=HorizontalAlignment.Left}});
        }
        if(app.Assistant.Options.Enabled&&app.Assistant.Options.IslandCharacter)
        {
            double size=IslandPanelPresentation.CharacterSize(height);
            inner.Children.Add(new AssistantOrb{PreviewSettings=look,Character=look.PetCharacter,PreviewMode=true,Width=size,Height=size,TrackPointerLocally=false,ReduceMotion=true,
                SparkHeadMagnification=AssistantOrb.IslandHeadMagnification,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,12,0)});
            line.Margin=new(0,0,size,0);
        }
        var island=new Grid{Width=wide,Height=height,Children={surface,inner}};
        MayFinderAppearance.Preserve(island);
        return island;
    }

    private Border ContentPicture(string kind,string place)
    {
        var s=Draft;
        if(place!=ContentPlaces.Island)
        {
            var frame=CapsuleBeside(()=>s,kind,78);
            if(place==ContentPlaces.Nowhere&&frame.Child is Canvas {Children.Count:2} desk)desk.Children[1].Opacity=.45;
            return frame;
        }
        const double wide=230;
        var island=IslandHolding(s,kind,wide);
        var inside=new Canvas{IsHitTestVisible=false,Children={island}};
        return CapsuleFrame(inside,78,wide+24,true,wide);
    }
}
