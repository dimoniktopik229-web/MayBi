using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// The shortcuts page of mockup v3-08: the pinned icons as tiles that are dragged into order, or onto one
// another to make a folder. A click on a tile opens the same actions as buttons, for the keyboard too.
public sealed partial class SettingsWindow
{
    private const int ShortcutLimit=40;

    private void LaunchSettings()
    {
        var pinned=new Border();
        Shortcut? chosen=null;
        void Commit(){Save();Show();}
        void Show()
        {
            var tiles=ShortcutFolders.Group(Draft.Shortcuts);
            if(chosen!=null&&!Draft.Shortcuts.Contains(chosen))chosen=null;
            var grid=new UniformGrid{Columns=4,Margin=new(0,0,-10,0)};
            UI.LocalizedName(grid,"Pinned shortcuts");
            var buttons=new List<Button>();
            for(int i=0;i<tiles.Count;i++)
            {
                var tile=tiles[i];
                var button=ShortcutTile(tile,chosen!=null&&tile.Items.Contains(chosen),()=>
                {
                    chosen=chosen!=null&&tile.Items.Contains(chosen)?null:tile.Items[0];Show();
                });
                buttons.Add(button);grid.Children.Add(button);
            }
            for(int i=0;i<buttons.Count;i++)DragShortcut(grid,buttons,tiles,i,Commit);
            grid.Children.Add(AddShortcutTile(PickInstalledApp));
            var body=new StackPanel{Children={grid}};
            if(chosen!=null&&tiles.FindIndex(tile=>tile.Items.Contains(chosen)) is var at and >=0)
                body.Children.Add(ShortcutEditor(tiles,at,Commit));
            pinned.Child=PageCard(Localization.Format("Pinned · {0} of {1}",Draft.Shortcuts.Count,ShortcutLimit),
                CardBlock("Drag to change the order","An icon dropped on another one makes a folder.",body));
        }
        bool AddShortcut(Shortcut shortcut)
        {
            if(Draft.Shortcuts.Count>=ShortcutLimit){Accessibility.Announce(status,Localization.Text("You can add up to 40 shortcuts."));return false;}
            Draft.Shortcuts.Add(shortcut);Commit();return true;
        }
        void PickInstalledApp()=>new AppPicker(this,shortcut=>AddShortcut(shortcut)).ShowDialog();
        Show();
        page.Children.Add(TaggedCard("Shortcuts",pinned));
        page.Children.Add(ManualShortcutCard(PickInstalledApp,AddShortcut));
        page.Children.Add(TaggedCard("Launch display",new Border{Child=RareSettings("Rare shortcut settings","1 rare setting: shortcuts in the island",PageCard(null,
            CardRow("Shortcuts in the island","How they look on the panel of the island.",LaunchLook())))}));
    }

    private ComboBox LaunchLook()
    {
        string[] styles=["IconsLabels","Icons","Text"];
        return StartChoice("Launch appearance",["Icons + labels","Icons only","Text only"],Math.Max(0,Array.IndexOf(styles,Draft.LaunchStyle)),i=>Draft.LaunchStyle=styles[i]);
    }

    private Border ManualShortcutCard(Action pick,Func<Shortcut,bool> add)
    {
        var name=UI.Input("Shortcut name","");name.Width=250;name.Margin=new(0);
        var target=UI.Input("Shortcut destination","","Application path, folder, or https:// URL");target.Width=200;target.Margin=new(0,0,8,0);
        void Chosen(string path)
        {
            target.Text=path;
            if(string.IsNullOrWhiteSpace(name.Text))name.Text=System.IO.Path.GetFileNameWithoutExtension(path.TrimEnd('\\'));
        }
        var file=StartPill("Choose file","Choose file",()=>
        {
            var dialog=new Microsoft.Win32.OpenFileDialog{Filter=Localization.Text("Applications & files")+"|*.*"};
            if(dialog.ShowDialog(this)==true)Chosen(dialog.FileName);
        });
        var folder=StartPill("Choose folder","Folder",()=>
        {
            var dialog=new Microsoft.Win32.OpenFolderDialog();
            if(dialog.ShowDialog(this)==true)Chosen(dialog.FolderName);
        });
        folder.Margin=new(8,0,0,0);
        var installed=UI.CaptionButton("Add installed app",pick,true);installed.Content=Localization.Text("Choose");installed.Margin=new(0);installed.Padding=file.Padding;installed.FontWeight=FontWeights.SemiBold;
        void Add()
        {
            if(string.IsNullOrWhiteSpace(name.Text)||string.IsNullOrWhiteSpace(target.Text)){Accessibility.Announce(status,Localization.Text("Enter a name and destination first."));return;}
            if(add(new(){Name=name.Text.Trim(),Target=target.Text.Trim()}))name.Text=target.Text="";
        }
        var save=UI.CaptionButton("Add shortcut",Add,true);save.Margin=new(RowTextInset+2,6,0,8);save.HorizontalAlignment=HorizontalAlignment.Left;save.FontWeight=FontWeights.SemiBold;
        void Ready()=>save.Visibility=string.IsNullOrWhiteSpace(target.Text)?Visibility.Collapsed:Visibility.Visible;
        target.TextChanged+=(_,_)=>Ready();Ready();
        target.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){Add();args.Handled=true;}};
        var card=PageCard("Add by hand",
            CardRow("From installed programs","A list with the real icons.",installed),
            CardRow("Shortcut name¦row","",Hinted(name,"e.g. Browser")),
            CardRow("Program, folder or link","",new StackPanel{Orientation=Orientation.Horizontal,Children={Hinted(target,"Path or link"),file,folder}}));
        ((Panel)card.Child).Children.Add(save);
        return card;
    }

    // Grey words inside an empty field.
    private static Grid Hinted(TextBox box,string hint)
    {
        var words=UI.Caption(hint,12.5,SettingsTheme.Quiet);
        words.IsHitTestVisible=false;words.VerticalAlignment=VerticalAlignment.Center;words.TextTrimming=TextTrimming.CharacterEllipsis;
        words.Margin=new(box.Margin.Left+12,0,box.Margin.Right+8,0);
        AutomationProperties.SetHelpText(box,Localization.Text(hint));
        void Show()=>words.Visibility=box.Text.Length>0?Visibility.Collapsed:Visibility.Visible;
        box.TextChanged+=(_,_)=>Show();Show();
        return new Grid{Children={box,words}};
    }

    // ---- Tiles

    private static string ShortcutKind(Shortcut shortcut)
    {
        string target=shortcut.Target;
        if(StartGlyphs.Kind(shortcut,"")=="settings")return "Windows¦shortcut";
        if(target.StartsWith("http://",StringComparison.OrdinalIgnoreCase)||target.StartsWith("https://",StringComparison.OrdinalIgnoreCase))return "Link¦shortcut";
        return shortcut.AppId==null&&target.Contains('\\')&&!System.IO.Path.HasExtension(target)?"Folder":"Program¦result";
    }

    private static Grid ShortcutArt(Shortcut shortcut,double size)
    {
        var glyph=StartGlyphs.Create(StartGlyphs.Kind(shortcut,"arrow"),size);
        var art=new Grid{Width=size,Height=size,Children={glyph}};
        if(StartGlyphs.Custom(shortcut))return art;
        var icon=new ShortcutIcon(shortcut){Width=size,Height=size};
        icon.AvailabilityChanged+=found=>glyph.Visibility=found?Visibility.Collapsed:Visibility.Visible;
        art.Children.Add(icon);
        return art;
    }

    private static Button ShortcutTile(ShortcutFolders.Tile tile,bool chosen,Action action)
    {
        FrameworkElement art;
        if(tile.IsFolder)
        {
            var small=new UniformGrid{Rows=2,Columns=2,Margin=new(4)};
            foreach(var item in tile.Items.Take(4)){var icon=ShortcutArt(item,15);icon.HorizontalAlignment=HorizontalAlignment.Center;icon.VerticalAlignment=VerticalAlignment.Center;small.Children.Add(icon);}
            art=new Border{Width=44,Height=44,CornerRadius=new(12),Background=SettingsTheme.IconSurface,Child=small,Tag="MayFinderPreserve"};
        }
        else art=ShortcutArt(tile.Items[0],40);
        art.HorizontalAlignment=HorizontalAlignment.Center;
        string title=tile.IsFolder?tile.Folder:ShortcutFolders.Caption(tile.Items[0]);
        string kind=tile.IsFolder?Localization.Format("Folder · {0}",tile.Items.Count):Localization.Text(ShortcutKind(tile.Items[0]));
        var name=UI.Text(title,13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.Margin=new(8,9,8,0);
        var note=UI.Text(kind,11,SettingsTheme.Quiet);note.Margin=new(8,3,8,12);
        foreach(var line in new[]{name,note}){line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;line.TextAlignment=TextAlignment.Center;}
        var frame=new Grid{Height=44,Margin=new(0,14,0,0),Children={art}};
        var button=UI.Button(title,action);
        button.Content=new StackPanel{Children={frame,name,note},IsHitTestVisible=false};
        AutomationProperties.SetName(button,title+", "+kind);
        button.ToolTip=tile.IsFolder?string.Join(", ",tile.Items.Select(ShortcutFolders.Caption)):tile.Items[0].Target;
        ShapeShortcutTile(button);MarkTile(button,chosen);
        return button;
    }

    private static void ShapeShortcutTile(Button button)
    {
        button.Padding=new(0);button.Margin=new(0,0,10,10);button.Tag=new CornerRadius(12);button.MinHeight=118;
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.VerticalContentAlignment=VerticalAlignment.Center;
        button.Background=SettingsTheme.CardRaised;button.Cursor=Cursors.Hand;
        MayFinderAppearance.Preserve(button);
    }

    private static Button AddShortcutTile(Action action)
    {
        var plus=Icons.Create("plus",20,SettingsTheme.Bone);plus.HorizontalAlignment=HorizontalAlignment.Center;
        var name=UI.Caption("Add",13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.TextAlignment=TextAlignment.Center;name.Margin=new(0,9,0,0);
        var button=UI.Button(Localization.Text("Add"),action);
        ShapeShortcutTile(button);
        button.Background=Brushes.Transparent;button.BorderThickness=new(0);
        button.Content=new Grid
        {
            MinHeight=118,
            Children=
            {
                new Rectangle{RadiusX=12,RadiusY=12,Stroke=SettingsTheme.Quiet,StrokeThickness=1,StrokeDashArray=[4,3],Opacity=.7},
                new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={plus,name}}
            }
        };
        UI.LocalizedName(button,"Add a program to Start");
        return button;
    }

    // ---- Moving

    private static void ReorderShortcuts(List<ShortcutFolders.Tile> tiles,int from,int to)
    {
        var moved=tiles[from];tiles.RemoveAt(from);tiles.Insert(Math.Clamp(to,0,tiles.Count),moved);
    }

    private void StoreShortcuts(IEnumerable<ShortcutFolders.Tile> tiles)
    {
        var order=tiles.SelectMany(tile=>tile.Items).ToList();
        Draft.Shortcuts.Clear();Draft.Shortcuts.AddRange(order);
    }

    // The middle of another tile makes a folder, its left or right part takes the place beside it.
    private void DragShortcut(UniformGrid grid,List<Button> buttons,List<ShortcutFolders.Tile> tiles,int index,Action done)
    {
        var button=buttons[index];
        Point? start=null;bool moving=false;int target=-1,side=0;
        void Mark(int next,int at)
        {
            if(target==next&&side==at)return;
            if(target>=0){MarkTile(buttons[target],false);buttons[target].Opacity=1;}
            (target,side)=(next,at);
            if(target<0)return;
            buttons[target].BorderBrush=SettingsTheme.NeutralAccent;
            buttons[target].BorderThickness=side==0?new(2):side<0?new(4,1,1,1):new(1,1,4,1);
        }
        void Finish()
        {
            Mark(-1,0);start=null;moving=false;
            button.RenderTransform=Transform.Identity;button.Opacity=1;Panel.SetZIndex(button,0);
        }
        button.PreviewMouseLeftButtonDown+=(_,args)=>start=args.GetPosition(grid);
        button.PreviewMouseMove+=(_,args)=>
        {
            if(start is not {} origin||args.LeftButton!=MouseButtonState.Pressed)return;
            var now=args.GetPosition(grid);
            if(!moving&&Math.Abs(now.X-origin.X)<SystemParameters.MinimumHorizontalDragDistance+2&&Math.Abs(now.Y-origin.Y)<SystemParameters.MinimumVerticalDragDistance+2)return;
            moving=true;button.CaptureMouse();
            button.RenderTransform=new TranslateTransform(now.X-origin.X,now.Y-origin.Y);button.Opacity=.8;Panel.SetZIndex(button,5);
            for(int i=0;i<buttons.Count;i++)
            {
                if(i==index)continue;
                var spot=buttons[i].TransformToAncestor(grid).TransformBounds(new Rect(buttons[i].RenderSize));
                if(!spot.Contains(now))continue;
                double part=(now.X-spot.X)/Math.Max(1,spot.Width);
                bool joins=!tiles[index].IsFolder&&part is >.28 and <.72;
                Mark(i,joins?0:part<.5?-1:1);
                return;
            }
            Mark(-1,0);
        };
        button.PreviewMouseLeftButtonUp+=(_,args)=>
        {
            if(!moving){start=null;return;}
            args.Handled=true;
            var (to,how)=(target,side);
            Finish();button.ReleaseMouseCapture();
            if(to<0)return;
            if(how==0)
            {
                ShortcutFolders.Merge(tiles[index].Items[0],tiles[to].Items[0],Localization.Text("New folder"));
                StoreShortcuts(ShortcutFolders.Group(Draft.Shortcuts));
            }
            else
            {
                int place=to+(how>0?1:0);
                ReorderShortcuts(tiles,index,place>index?place-1:place);StoreShortcuts(tiles);
            }
            done();
        };
        button.LostMouseCapture+=(_,_)=>{if(moving)Finish();};
        button.PreviewKeyDown+=(_,args)=>
        {
            if(Keyboard.Modifiers!=ModifierKeys.Alt||args.SystemKey is not (Key.Left or Key.Right))return;
            int to=index+(args.SystemKey==Key.Left?-1:1);
            args.Handled=true;
            if(to<0||to>=tiles.Count)return;
            ReorderShortcuts(tiles,index,to);StoreShortcuts(tiles);done();
        };
    }

    // ---- The chosen tile

    private Border ShortcutEditor(List<ShortcutFolders.Tile> tiles,int at,Action done)
    {
        var tile=tiles[at];
        var body=new StackPanel();
        Button Pill(string identity,string caption,Action action)
        {
            var pill=StartPill(identity,caption,action);pill.Margin=new(0,0,8,0);return pill;
        }
        var left=Pill("Move up","Left¦shortcut",()=>{ReorderShortcuts(tiles,at,at-1);StoreShortcuts(tiles);done();});left.IsEnabled=at>0;
        var right=Pill("Move down","Right¦shortcut",()=>{ReorderShortcuts(tiles,at,at+1);StoreShortcuts(tiles);done();});right.IsEnabled=at<tiles.Count-1;
        var actions=new WrapPanel{Margin=new(0,12,0,0),Children={left,right}};
        if(tile.IsFolder)actions.Children.Add(Pill("Take the folder apart","Take the folder apart",()=>{foreach(var item in tile.Items)item.Folder=null;done();}));
        actions.Children.Add(Pill("Remove",tile.IsFolder?"Remove the folder":"Remove",()=>{foreach(var item in tile.Items)Draft.Shortcuts.Remove(item);done();}));

        var folder=UI.Input("Shortcut folder",tile.Folder);folder.Width=220;folder.Margin=new(0);folder.MaxLength=40;
        void Rename()
        {
            string next=folder.Text.Trim();
            if(next==tile.Folder)return;
            if(next.Length==0&&tile.IsFolder){folder.Text=tile.Folder;return;}
            foreach(var item in tile.Items)item.Folder=next;
            StoreShortcuts(ShortcutFolders.Group(Draft.Shortcuts));done();
        }
        folder.LostKeyboardFocus+=(_,_)=>{if(folder.IsLoaded)Rename();};
        folder.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){Rename();args.Handled=true;}};
        var title=UI.Text(tile.IsFolder?Localization.Text("Folder name"):ShortcutFolders.Caption(tile.Items[0]),13,SettingsTheme.Bone);
        title.FontWeight=FontWeights.SemiBold;title.VerticalAlignment=VerticalAlignment.Center;title.TextTrimming=TextTrimming.CharacterEllipsis;title.TextWrapping=TextWrapping.NoWrap;
        var head=new DockPanel();
        var field=Hinted(folder,"Folder name");DockPanel.SetDock(field,Dock.Right);head.Children.Add(field);head.Children.Add(title);
        body.Children.Add(head);
        if(tile.IsFolder)
            foreach(var item in tile.Items)
            {
                var line=new DockPanel{Margin=new(0,8,0,0)};
                var take=StartPill("Take out of the folder","Take out¦shortcut",()=>{item.Folder=null;StoreShortcuts(ShortcutFolders.Group(Draft.Shortcuts));done();});
                DockPanel.SetDock(take,Dock.Right);line.Children.Add(take);
                var icon=ShortcutArt(item,22);icon.Margin=new(0,0,10,0);icon.VerticalAlignment=VerticalAlignment.Center;line.Children.Add(icon);
                var name=UI.Text(ShortcutFolders.Caption(item),12.5,SettingsTheme.Bone);name.VerticalAlignment=VerticalAlignment.Center;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;line.Children.Add(name);
                body.Children.Add(line);
            }
        body.Children.Add(actions);
        var card=new Border{Child=body,CornerRadius=new(12),Padding=new(14,12,14,12),Margin=new(0,2,0,2),Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1)};
        MayFinderAppearance.Preserve(card);
        return card;
    }
}
