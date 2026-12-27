using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MayBi;

// The Cursors page of mockup mk22-17: the chosen set on a podium, big tiles around it that switch between the
// sets, the size and the trail, and the cards of the chosen group under it. Windows changes only after Apply.
public sealed partial class SettingsWindow
{
    private static readonly string[] CursorPreviewRoles=["Arrow","Hand","IBeam","Wait","AppStarting","Help","SizeAll","Crosshair","No"];
    private static readonly Dictionary<(string,string,int,bool),BitmapSource> cursorPictures=new();
    private string cursorTab="sets";
    private Action<DependencyObject>? cursorReveal;

    private static BitmapSource CursorSetPicture(string id,string role,int size,bool shadow)
    {
        if(!cursorPictures.TryGetValue((id,role,size,shadow),out var picture))
            cursorPictures[(id,role,size,shadow)]=picture=CursorSets.Render(id,role,size,shadow);
        return picture;
    }

    // One cursor as the draft would give it to Windows. "Windows" shows a plain white one.
    private BitmapSource CursorPicture(Settings s,string role,int size,string? style=null)
    {
        style??=CursorScheme.Style(s);
        if(CursorSets.Has(style))return CursorSetPicture(style,role,size,s.CursorShadow);
        if(style==CursorSets.OwnStyle&&s.CursorOwnFiles.TryGetValue(role,out var name)&&CursorOwn.ValidName(name))
            try{return CursorOwn.Preview(System.IO.Path.Combine(CursorOwn.Folder(app.Store.DirectoryPath),name),size);}
            catch(Exception error) when(error is not OutOfMemoryException){}
        bool drawn=CursorArt.Shapes.Any(shape=>shape.Id==style);
        return CursorArt.Render(role,CursorArt.ShapeFor(drawn?style:"Classic"),CursorArt.PaletteFor(drawn?s.CursorPalette:"Glass"),size,s.CursorShadow,CursorController.Accent(s));
    }

    // The real pointer in the chosen look, for trying on inside this window.
    private Cursor? CursorPointer(Settings s,string style)
    {
        try
        {
            if(style=="Windows")return Cursors.Arrow;
            if(style==CursorSets.OwnStyle&&s.CursorOwnFiles.TryGetValue("Arrow",out var name)&&CursorOwn.ValidName(name)&&!name.EndsWith(".png",StringComparison.OrdinalIgnoreCase))
                return new Cursor(System.IO.Path.Combine(CursorOwn.Folder(app.Store.DirectoryPath),name),true);
            byte[] data=CursorSets.Has(style)?CursorSets.CursorFile(style,"Arrow",s.CursorSize,s.CursorShadow).Data
                :CursorArt.Cursor([CursorPicture(s,"Arrow",s.CursorSize,style)],CursorArt.Roles.First(item=>item.Role=="Arrow").Hotspot);
            return new Cursor(new MemoryStream(data),true);
        }
        catch(Exception error) when(error is ArgumentException or IOException or System.ComponentModel.Win32Exception or InvalidDataException){return null;}
    }

    private static Image CursorImage(BitmapSource? picture,double size)=>new(){Source=picture,Width=size,Height=size,IsHitTestVisible=false};

    private void CursorsPage()
    {
        var s=Draft;
        var groups=new Dictionary<string,StackPanel>(StringComparer.Ordinal);
        var navs=new Dictionary<string,Button>(StringComparer.Ordinal);
        void Choose(string style){Draft.CursorStyle=style;Save();QueueAppearanceRebuild();}

        // ---- Podium
        string worn=CursorScheme.Style(s);
        var hand=CursorImage(CursorPicture(s,"Hand",128),68);
        var arrow=CursorImage(CursorPicture(s,"Arrow",256),128);
        var beam=CursorImage(CursorPicture(s,"IBeam",128),62);
        var caption=UI.Text("",13,SettingsTheme.Bone);
        var trail=new CursorTrailPreview(CursorTrailLook.From(s,CursorController.Accent(s)));
        UI.LocalizedName(trail,"Cursor trail preview");AutomationProperties.SetAutomationId(trail,"cursor-trail-preview");
        string? trying=null;
        void Describe()
        {
            caption.Text=cursorTab switch
            {
                "size"=>Localization.Format("{0} px¦cursors",s.CursorSize),
                "trail"=>Localization.Text(s.CursorTrailEnabled||trying!=null?CursorTrailPresets.For(trying??s.CursorTrailPreset).Title:"No trail¦cursors"),
                _=>CursorTitle(s)
            };
            trail.Look=CursorTrailLook.From(s,CursorController.Accent(s),trying);
            trail.Visibility=cursorTab=="trail"&&(s.CursorTrailEnabled||trying!=null)?Visibility.Visible:Visibility.Collapsed;
        }
        void Wear(string style)
        {
            hand.Source=CursorPicture(s,"Hand",128,style);arrow.Source=CursorPicture(s,"Arrow",256,style);beam.Source=CursorPicture(s,"IBeam",128,style);
        }
        void Repaint(){Wear(worn);Describe();}

        // ---- Sets
        Button SetTile(string style,string title,string? note,Color tint)
        {
            var scene=PetScene(tint,74,(CursorImage(CursorPicture(s,"Arrow",64,style),32),-30,-2),(CursorImage(CursorPicture(s,"Hand",64,style),30),3,0),(CursorImage(CursorPicture(s,"IBeam",64,style),26),32,0));
            var tile=PetTile(scene,title,note,style==s.CursorStyle,()=>Choose(style),captionLeft:true);
            AutomationProperties.SetAutomationId(tile,"cursor-style-"+style);
            // The pointer over a tile becomes this cursor, and the podium shows it large.
            tile.MouseEnter+=(_,_)=>{if(tile.Cursor==Cursors.Hand)tile.Cursor=CursorPointer(s,style)??Cursors.Hand;Wear(style);caption.Text=Localization.Text(title);};
            tile.MouseLeave+=(_,_)=>Repaint();
            return tile;
        }
        TextBlock Group(string title){var label=UI.Caption(title,12,SettingsTheme.Quiet);label.FontWeight=FontWeights.SemiBold;label.Margin=new(0,8,0,8);return label;}
        Color[] tints=[Color.FromRgb(58,64,92),Color.FromRgb(88,58,76),Color.FromRgb(44,78,84),Color.FromRgb(78,74,62),Color.FromRgb(66,58,98),Color.FromRgb(46,78,68)];
        var gallery=new StackPanel();
        gallery.Children.Add(Group("Mine¦cursors"));
        var mine=new UniformGrid{Columns=6};
        if(s.CursorOwnFiles.Count>0)mine.Children.Add(SetTile(CursorSets.OwnStyle,"My cursor¦cursors","Added from files¦cursors",tints[0]));
        var add=PetTile(PetScene(Color.FromRgb(46,50,58),74,(new TextBlock{Text="+",FontSize=30,Foreground=SettingsTheme.NeutralAccent},0,-3)),"Add your own¦cursors",".cur, .ani or .png¦cursors",false,()=>Show("own"),captionLeft:true);
        AutomationProperties.SetAutomationId(add,"cursor-add");
        mine.Children.Add(add);
        gallery.Children.Add(mine);
        foreach(string group in CursorSets.Groups)
        {
            var line=new UniformGrid{Columns=6};
            foreach(var (set,index) in CursorSets.All.Where(set=>set.Group==group).Select((set,index)=>(set,index)))line.Children.Add(SetTile(set.Id,set.Title,null,tints[index%tints.Length]));
            gallery.Children.Add(Group(group+"¦cursors"));gallery.Children.Add(line);
        }
        var states=new UniformGrid{Columns=9,Margin=new(RowTextInset,12,0,2)};
        foreach(string role in CursorPreviewRoles)
        {
            var name=UI.Caption(CursorRoleName(role),10,SettingsTheme.Bone);name.HorizontalAlignment=HorizontalAlignment.Center;name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.WrapWithOverflow;name.Margin=new(0,8,0,0);
            var cell=new Border{Margin=new(0,0,8,0),Padding=new(2,12,2,9),CornerRadius=new(12),BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1),
                Background=Accessibility.HighContrast?SystemColors.WindowBrush:new RadialGradientBrush(Color.FromRgb(58,62,78),Color.FromRgb(36,38,48)),
                Child=new StackPanel{Children={CursorImage(CursorPicture(s,role,64),32),name}}};
            AutomationProperties.SetName(cell,CursorRoleName(role));MayFinderAppearance.Preserve(cell);states.Children.Add(cell);
        }
        var shapes=new UniformGrid{Columns=6};
        foreach(var (shape,index) in CursorArt.Shapes.Select((shape,index)=>(shape,index)))shapes.Children.Add(SetTile(shape.Id,shape.Title,null,tints[index%tints.Length]));
        var palettes=new UniformGrid{Columns=6};
        bool drawnNow=CursorArt.Shapes.Any(shape=>shape.Id==s.CursorStyle);
        foreach(var palette in CursorArt.Palettes)
        {
            var sample=CursorArt.Render("Arrow",CursorArt.ShapeFor(drawnNow?s.CursorStyle:"Classic"),palette,64,true,CursorController.Accent(s));
            var tile=PetTile(PetScene(tints[0],58,(CursorImage(sample,30),0,0)),palette.Title,null,palette.Id==s.CursorPalette,()=>{Draft.CursorPalette=palette.Id;Save();QueueAppearanceRebuild();},captionLeft:true);
            AutomationProperties.SetAutomationId(tile,"cursor-palette-"+palette.Id);palettes.Children.Add(tile);
        }
        var colors=CardBlock("Colors¦cursors","For the shapes above.",palettes);colors.IsEnabled=drawnNow;colors.Opacity=drawnNow?1:.45;
        groups["sets"]=new StackPanel{Children=
        {
            PageCard("Sets¦cursors",CardBlock("16 sets and your own","Point at a set and the real pointer turns into it. The sets are open and free.",gallery)),
            PageCard("The whole chosen set¦cursors",CardRow(new StackPanel{Children={RowHeading(RowBadge("Every state of the cursor"),RowTitle(Localization.Format("{0}: every state",CursorTitle(s))),"What Windows shows at different moments."),states}})),
            RareSettings("Shapes drawn by MayBi","2 rare settings: the shape drawn by MayBi and its color",PageCard(null,CardBlock("Shape¦cursors","Drawn by MayBi, any of them in any color.",shapes),colors))
        }};

        // ---- Own files: any state may have its own picture, the rest stay as in Windows
        var files=new UniformGrid{Columns=5};
        foreach(string role in CursorPreviewRoles)
        {
            bool has=s.CursorOwnFiles.ContainsKey(role);
            FrameworkElement art=has?CursorImage(CursorPicture(s,role,64,CursorSets.OwnStyle),38):new TextBlock{Text="+",FontSize=28,Foreground=SettingsTheme.NeutralAccent};
            var tile=PetTile(PetScene(has?tints[2]:Color.FromRgb(46,50,58),74,(art,0,has?0:-3)),CursorRoleKey(role),has?"Your file¦cursors":"As in Windows¦cursors",has,()=>PickOwnCursor(role),captionLeft:true);
            AutomationProperties.SetAutomationId(tile,"cursor-own-"+role);
            files.Children.Add(tile);
        }
        var use=GestureSwitch("Use my cursors",s.CursorStyle==CursorSets.OwnStyle,on=>{Draft.CursorStyle=on?CursorSets.OwnStyle:"Windows";QueueAppearanceRebuild();});
        use.IsEnabled=s.CursorOwnFiles.Count>0;
        var forget=StartPill("Remove my cursors","Remove¦cursors",()=>{Draft.CursorOwnFiles=new();if(Draft.CursorStyle==CursorSets.OwnStyle)Draft.CursorStyle="Windows";Save();QueueAppearanceRebuild();});
        forget.IsEnabled=s.CursorOwnFiles.Count>0;
        groups["own"]=new StackPanel{Children={PageCard("Own set¦cursors",
            CardBlock("Files for each state","Press a picture and choose a .cur, .ani or .png file.",files),
            CardRow("Use my cursors","States without a file stay as in Windows.",use),
            CardRow("Remove my cursors","Forgets the chosen files. The originals stay where they were.",forget))}};

        // ---- Size
        var sizes=new UniformGrid{Columns=4};
        var sizeTiles=new List<(Button Tile,int Size)>();
        Slider? exact=null;
        void Sized(){foreach(var (tile,size) in sizeTiles)MarkTile(tile,size==s.CursorSize);Describe();}
        foreach(var (size,title) in new[]{(32,"Usual¦cursor size"),(48,"Larger¦cursor size"),(64,"Big¦cursor size"),(96,"Huge¦cursor size")})
        {
            // Drawn at the size it has on the screen.
            var tile=PetTile(PetScene(tints[0],108,(CursorImage(CursorPicture(s,"Arrow",size*2),size),0,0)),title,null,size==s.CursorSize,()=>exact!.Value=size,captionLeft:true);
            var note=UI.Text(Localization.Format("{0} px¦cursors",size),11,SettingsTheme.Quiet);note.Margin=new(10,-6,6,8);((StackPanel)tile.Content).Children.Add(note);
            AutomationProperties.SetAutomationId(tile,"cursor-size-"+size);
            sizeTiles.Add((tile,size));sizes.Children.Add(tile);
        }
        var precise=TrackNumber("Cursor size",nameof(Settings.CursorSize),s.CursorSize,Settings.MinCursorSize,Settings.MaxCursorSize,32,"px¦size",v=>{s.CursorSize=(int)v;Sized();});
        exact=SettingTree(precise).OfType<Slider>().First();
        groups["size"]=new StackPanel{Children={PageCard("Size and shadow¦cursors",
            CardBlock("How large the cursor is","A picture shows it in its real size.",sizes),
            CardRow("Exact size¦cursors","",precise),
            CardRow("Soft shadow","",GestureSwitch("Soft shadow",s.CursorShadow,v=>{s.CursorShadow=v;Repaint();})),
            CardRow("Return Windows cursors","MayBi also returns them when it closes or is removed.",StartPill("Return Windows cursors","Return¦cursors",()=>Choose("Windows"))))}};

        // ---- Trail
        groups["trail"]=CursorTrailCards(s,Describe,id=>{trying=id;Describe();});

        // ---- Around the podium
        void Show(string group)
        {
            cursorTab=group;
            foreach(var pair in groups)pair.Value.Visibility=pair.Key==group?Visibility.Visible:Visibility.Collapsed;
            foreach(var pair in navs)MarkTile(pair.Value,pair.Key==group);
            Describe();
        }
        Button Nav(string group,string title,Border scene)
        {
            var tile=PetTile(scene,title,null,false,()=>Show(group));
            AutomationProperties.SetAutomationId(tile,"cursor-tab:"+group);tile.Margin=new(0,0,0,12);navs[group]=tile;return tile;
        }
        Button Act(string style,string title,string help,Border scene,Action action)
        {
            var tile=PetTile(scene,title,null,false,action);tile.ToolTip=Localization.Text(help);
            AutomationProperties.SetAutomationId(tile,"cursor-pick:"+style);tile.Margin=new(0,0,0,12);
            if(s.CursorStyle==style){MarkTile(tile,true);AutomationProperties.SetItemStatus(tile,Localization.Text("Selected"));}
            return tile;
        }
        FrameworkElement Spots()
        {
            var dots=new Canvas{Width=30,Height=30};
            foreach(var (x,y,size) in new[]{(2d,2d,9d),(12,11,7),(22,19,5)}){var dot=new Ellipse{Width=size,Height=size,Fill=new SolidColorBrush(Color.FromRgb(255,214,224))};Canvas.SetLeft(dot,x);Canvas.SetTop(dot,y);dots.Children.Add(dot);}
            return dots;
        }
        BitmapSource Sample(string set,string role)=>CursorSetPicture(set,role,96,true);
        var left=new StackPanel{Children=
        {
            Nav("sets","Sets¦cursors",PetScene(Color.FromRgb(122,92,170),94,(CursorImage(Sample("BibataAmber","Arrow"),42),-20,0),(CursorImage(Sample("BibataIce","Hand"),36),22,2))),
            Nav("size","Size¦cursors",PetScene(Color.FromRgb(196,116,58),94,(CursorImage(Sample("BibataIce","Arrow"),24),-24,10),(CursorImage(Sample("BibataIce","Arrow"),52),14,-2))),
            Nav("trail","Trail¦cursors",PetScene(Color.FromRgb(176,72,104),94,(CursorImage(Sample("BibataClassic","Arrow"),40),-6,-10),(Spots(),22,22)))
        }};
        var chance=CursorSets.All[Random.Shared.Next(CursorSets.All.Length)].Id;
        var right=new StackPanel{Children=
        {
            Nav("own","Own set¦cursors",PetScene(Color.FromRgb(38,128,122),94,(new TextBlock{Text="+",FontSize=38,FontWeight=FontWeights.Light,Foreground=Brushes.White},0,-4))),
            Act("Windows","As in Windows¦cursors","The cursors you had before MayBi",PetScene(Color.FromRgb(58,84,168),94,(CursorImage(CursorPicture(s,"Arrow",96,"Windows"),42),2,0)),()=>Choose("Windows")),
            Act(CursorSets.RandomStyle,"Random¦cursors","A new set after every start of MayBi",PetScene(Color.FromRgb(104,102,96),94,(CursorImage(Sample(s.CursorStyle==CursorSets.RandomStyle?worn:chance,"Arrow"),40),0,0)),
                ()=>{CursorSets.Shuffle();Choose(CursorSets.RandomStyle);})
        }};

        var (light,side,rim,top)=Podium(new GradientStop(Color.FromArgb(110,255,214,170),0),new GradientStop(Color.FromArgb(14,255,214,170),1));
        void Stand(FrameworkElement part,double x,double bottom)
        {
            part.HorizontalAlignment=HorizontalAlignment.Center;part.VerticalAlignment=VerticalAlignment.Bottom;part.Margin=new(0,0,0,bottom);part.RenderTransform=new TranslateTransform(x,0);
        }
        Stand(hand,-92,84);Stand(arrow,8,88);Stand(beam,100,84);
        var spot=new Ellipse{Width=6,Height=6,Fill=SettingsTheme.NeutralAccent,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,8,0)};
        var chip=new Border{Child=new StackPanel{Orientation=Orientation.Horizontal,Children={spot,caption}},Background=SettingsTheme.FloatingSurface,CornerRadius=new(10),Padding=new(12,6,12,7),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new(14),IsHitTestVisible=false};
        AutomationProperties.SetAutomationId(caption,"cursor-caption");
        // For a few seconds the pointer in this window is the chosen cursor.
        var trial=new DispatcherTimer{Interval=TimeSpan.FromSeconds(8)};
        void EndTrial(){trial.Stop();Mouse.OverrideCursor=null;}
        trial.Tick+=(_,_)=>EndTrial();
        var tryOn=PagePill("Try with the mouse¦cursors",()=>
        {
            if(trial.IsEnabled){EndTrial();return;}
            Mouse.OverrideCursor=CursorPointer(s,worn);trial.Start();
        });
        tryOn.HorizontalAlignment=HorizontalAlignment.Center;tryOn.VerticalAlignment=VerticalAlignment.Bottom;tryOn.Margin=new(0,0,0,14);
        AutomationProperties.SetAutomationId(tryOn,"cursor-try");
        if(!Accessibility.HighContrast)
        {
            tryOn.Content=UI.Text(Localization.Text("Try with the mouse¦cursors"),13,new SolidColorBrush(Color.FromRgb(58,32,22)));
            tryOn.Background=SettingsTheme.NeutralAccent;tryOn.Padding=new(18,8,18,8);MayFinderAppearance.Preserve(tryOn);
        }
        var stage=new Border{Height=417,CornerRadius=new(24),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=PetStudio.EmbeddedStageSurface(),
            ClipToBounds=true,Child=new Grid{Children={light,side,rim,top,hand,arrow,beam,trail,chip,tryOn}}};
        stage.Unloaded+=(_,_)=>{if(trial.IsEnabled)EndTrial();};
        AutomationProperties.SetAutomationId(stage,"cursor-stage");MayFinderAppearance.Preserve(stage);

        var room=new Grid{Margin=new(0,4,0,4)};
        room.ColumnDefinitions.Add(new(){Width=new GridLength(124)});room.ColumnDefinitions.Add(new());room.ColumnDefinitions.Add(new(){Width=new GridLength(124)});
        Grid.SetColumn(stage,1);stage.Margin=new(12,0,12,0);Grid.SetColumn(right,2);
        room.Children.Add(left);room.Children.Add(stage);room.Children.Add(right);
        page.Children.Add(room);
        foreach(var group in groups.Values)page.Children.Add(group);
        page.Children.Add(CompactReset(()=>ResetPreferences(current),"category-reset"));

        cursorReveal=target=>{foreach(var pair in groups)if(SettingTree(pair.Value).Contains(target)){Show(pair.Key);return;}};
        Show(groups.ContainsKey(cursorTab)?cursorTab:"sets");
    }

    private void PickOwnCursor(string role)
    {
        var dialog=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Choose a cursor file"),Filter=Localization.Text("Cursors")+"|*.cur;*.ani;*.png"};
        if(dialog.ShowDialog(this)!=true)return;
        try{SetOwnCursor(role,dialog.FileName);}
        catch(Exception error) when(error is InvalidDataException or IOException or UnauthorizedAccessException){SetSaveFeedback(error.Message);}
    }
    private void SetOwnCursor(string role,string file)
    {
        string name=CursorOwn.Import(app.Store.DirectoryPath,file);
        Draft.CursorOwnFiles=new(Draft.CursorOwnFiles){[role]=name};Draft.CursorStyle=CursorSets.OwnStyle;
        Save();QueueAppearanceRebuild();
    }

    private static string CursorTitle(Settings s)
    {
        string Name(string style)=>style=="Windows"?"As in Windows¦cursors":style==CursorSets.OwnStyle?"My cursor¦cursors":CursorSets.Has(style)?CursorSets.Find(style).Title:CursorArt.ShapeFor(style).Title;
        string name=Localization.Text(Name(CursorScheme.Style(s)));
        return s.CursorStyle==CursorSets.RandomStyle?Localization.Text("Random¦cursors")+" · "+name:name;
    }

    private static string CursorRoleKey(string role)=>role switch
    {
        "Arrow"=>"Usual¦cursor","Hand"=>"Link¦cursor","IBeam"=>"Text¦cursor","Wait"=>"Waiting¦cursor","AppStarting"=>"Busy¦cursor","Help"=>"Help¦cursor",
        "SizeAll"=>"Moving¦cursor","Crosshair"=>"Precise choice¦cursor","No"=>"Not allowed¦cursor",_=>role
    };
    private static string CursorRoleName(string role)=>Localization.Text(CursorRoleKey(role));
}
