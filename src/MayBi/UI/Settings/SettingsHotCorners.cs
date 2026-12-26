using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// Mockup mk59-corner: six places on a picture of the screen, each with its own action, and how they answer.
public sealed partial class SettingsWindow
{
    private string hotCornerMonitor="";

    private static Border CornerLight(HorizontalAlignment across,VerticalAlignment down)
    {
        var centre=new Point(across==HorizontalAlignment.Left?0:1,down==VerticalAlignment.Top?0:down==VerticalAlignment.Bottom?1:.5);
        var accent=SettingsTheme.NeutralAccent is SolidColorBrush solid?solid.Color:Color.FromRgb(0xF2,0xA0,0x7B);
        var fade=new RadialGradientBrush{Center=centre,GradientOrigin=centre,RadiusX=1,RadiusY=down==VerticalAlignment.Center?.5:1};
        fade.GradientStops.Add(new(Color.FromArgb(230,accent.R,accent.G,accent.B),0));
        fade.GradientStops.Add(new(Color.FromArgb(70,accent.R,accent.G,accent.B),.55));
        fade.GradientStops.Add(new(Color.FromArgb(0,accent.R,accent.G,accent.B),1));
        return new Border{Width=down==VerticalAlignment.Center?70:110,Height=down==VerticalAlignment.Center?150:110,
            HorizontalAlignment=across,VerticalAlignment=down,Background=fade,IsHitTestVisible=false};
    }

    private Border HotCornersCard(Settings shared)
    {
        var rows=new StackPanel();
        void Fill()
        {
            rows.Children.Clear();
            var monitors=System.Windows.Forms.Screen.AllScreens;
            if(monitors.All(m=>m.DeviceName!=hotCornerMonitor))hotCornerMonitor=(monitors.FirstOrDefault(m=>m.Primary)??monitors[0]).DeviceName;
            bool own=shared.HotCornersPerMonitor&&monitors.Length>1;
            // The picture keeps the shape of a screen.
            var stage=new Grid{Height=520};
            stage.SizeChanged+=(_,e)=>
            {
                if(!e.WidthChanged)return;
                stage.Height=Math.Round(e.NewSize.Width/1.6);
                stage.Clip=new RectangleGeometry(new Rect(0,0,e.NewSize.Width,stage.Height),16,16);
            };
            foreach(var (corner,caption,across,down) in new[]{
                (HotCorner.TopLeft,"Top left corner",HorizontalAlignment.Left,VerticalAlignment.Top),(HotCorner.TopRight,"Top right corner",HorizontalAlignment.Right,VerticalAlignment.Top),
                (HotCorner.LeftMiddle,"Middle of the left edge",HorizontalAlignment.Left,VerticalAlignment.Center),(HotCorner.RightMiddle,"Middle of the right edge",HorizontalAlignment.Right,VerticalAlignment.Center),
                (HotCorner.BottomLeft,"Bottom left corner",HorizontalAlignment.Left,VerticalAlignment.Bottom),(HotCorner.BottomRight,"Bottom right corner",HorizontalAlignment.Right,VerticalAlignment.Bottom)})
            {
                var pick=HotCornerPick(shared,corner,caption,own?hotCornerMonitor:null,Fill);
                pick.HorizontalAlignment=across;pick.VerticalAlignment=down;pick.Margin=new(16);
                // A corner that does something is lit.
                if(System.Windows.Automation.AutomationProperties.GetItemStatus(pick)!=Localization.Text("Switched off"))stage.Children.Insert(0,CornerLight(across,down));
                stage.Children.Add(pick);
            }
            var screen=new Border{Child=stage,CornerRadius=new(16),Background=PreviewCardWallpaper,Margin=new(33,4,33,8)};
            MayFinderAppearance.Preserve(screen);
            var below=new StackPanel();
            if(own)
            {
                var names=monitors.Select((m,i)=>Localization.Format("Display {0}",i+1)).ToArray();
                below.Children.Add(CardRow("Corners of which monitor¦corners","",StartChoice("Corners of which monitor¦corners",names,Math.Max(0,Array.FindIndex(monitors,m=>m.DeviceName==hotCornerMonitor)),
                    index=>{hotCornerMonitor=monitors[index].DeviceName;Fill();})));
            }
            below.Children.Add(screen);
            below.Children.Add(CardRow("How long to hold the mouse","So it does not fire by accident.",TrackNumber("Corner hold time","corner-hold",shared.HotCornerDelayMs,0,1500,400," ms",value=>shared.HotCornerDelayMs=(int)value,50)));
            string[] triggers=["Hover","Ctrl","Click"],effects=["Drop","Glow","Wave","None"];
            below.Children.Add(CardRow("When it fires¦corners","A key saves from accidental firing.",StartChoice("When it fires¦corners",["Just point¦corners","With Ctrl held¦corners","On a click¦corners"],
                Math.Max(0,Array.IndexOf(triggers,shared.HotCornerTrigger)),index=>shared.HotCornerTrigger=triggers[index])));
            below.Children.Add(CardRow("How it answers¦corners","",StartChoice("How it answers¦corners",["Drop¦corners","Glow¦corners","Wave¦corners","No effect¦corners"],
                Math.Max(0,Array.IndexOf(effects,shared.HotCornerEffect)),index=>shared.HotCornerEffect=effects[index])));
            below.Children.Add(CardRow("Corner size","",TrackNumber("Corner size","corner-size",shared.HotCornerSize,2,30,6," px",value=>shared.HotCornerSize=(int)value,1)));
            below.Children.Add(CardRow("Own corners on each monitor","",GestureSwitch("Own corners on each monitor",shared.HotCornersPerMonitor,on=>{shared.HotCornersPerMonitor=on;Dispatcher.BeginInvoke(new Action(Fill));})));
            below.Children.Add(CardRow("Keep away in full screen¦corners","Corners do nothing in games and video.",GestureSwitch("Pause in fullscreen apps and games",shared.HotCornersPauseInFullscreen,on=>shared.HotCornersPauseInFullscreen=on)));
            RuleRows(below,screen);
            void Follow(){below.IsEnabled=shared.HotCornersEnabled;below.Opacity=shared.HotCornersEnabled?1:.5;}
            rows.Children.Add(CardRow("Hot corners","Move the mouse into a corner or the middle of an edge, and an action runs.",
                GestureSwitch("Run actions in screen corners",shared.HotCornersEnabled,on=>{shared.HotCornersEnabled=on;Follow();})));
            rows.Children.Add(below);Follow();
        }
        Fill();
        return PageCard("Hot corners",rows);
    }

    // Thin lines between rows kept in a panel of their own, as a card draws them between its own.
    private static void RuleRows(Panel rows,UIElement? bare=null)
    {
        for(int i=rows.Children.Count-1;i>0;i--)
        {
            if(rows.Children[i]==bare)continue;
            var line=new Border{Height=1,Margin=new(RowTextInset+2,2,0,2),Background=SettingsTheme.LineSoft,IsHitTestVisible=false};
            MayFinderAppearance.Preserve(line);rows.Children.Insert(i,line);
        }
    }

    // One place: its action on a dark plate; the list is grouped as in the mockup.
    private Button HotCornerPick(Settings shared,HotCorner corner,string caption,string? monitor,Action refresh)
    {
        HotCornerSet? Own()
        {
            if(monitor==null)return null;
            if(!shared.HotCornerMonitors.TryGetValue(monitor,out var set))
                shared.HotCornerMonitors[monitor]=set=new(){TopLeft=shared.HotCornerTopLeft,TopRight=shared.HotCornerTopRight,BottomLeft=shared.HotCornerBottomLeft,BottomRight=shared.HotCornerBottomRight,Left=shared.HotCornerLeft,Right=shared.HotCornerRight};
            return set;
        }
        string action=monitor!=null&&shared.HotCornerMonitors.ContainsKey(monitor)?HotCornerPolicy.Action(shared,corner,monitor):HotCornerPolicy.Action(shared,corner);
        void Set(string value)
        {
            var own=Own();
            switch(corner)
            {
                case HotCorner.TopLeft:if(own!=null)own.TopLeft=value;else shared.HotCornerTopLeft=value;break;
                case HotCorner.TopRight:if(own!=null)own.TopRight=value;else shared.HotCornerTopRight=value;break;
                case HotCorner.BottomLeft:if(own!=null)own.BottomLeft=value;else shared.HotCornerBottomLeft=value;break;
                case HotCorner.BottomRight:if(own!=null)own.BottomRight=value;else shared.HotCornerBottomRight=value;break;
                case HotCorner.LeftMiddle:if(own!=null)own.Left=value;else shared.HotCornerLeft=value;break;
                default:if(own!=null)own.Right=value;else shared.HotCornerRight=value;break;
            }
            Save();Dispatcher.BeginInvoke(refresh);
        }
        var (id,detail)=HotCornerPolicy.Split(action);bool off=id=="None";
        string said=Localization.Text(HotCornerPolicy.Actions.FirstOrDefault(a=>a.Id==id).Caption??"Switched off");
        if(detail.Length>0)said=id=="Open"?Path.GetFileNameWithoutExtension(detail):detail;
        System.Windows.Shapes.Path Glyph(Geometry data,Brush ink,double size)=>new(){Data=data,Fill=ink,Width=size,Height=size,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
        var icon=Glyph(off?Geometry.Parse("M18 10a8 8 0 1 1-16 0 8 8 0 0 1 16 0m-1.5 0c0-1.52-.53-2.93-1.4-4.04L5.96 15.1A6.5 6.5 0 0 0 16.5 10M4.9 14.04l9.14-9.14a6.5 6.5 0 0 0-9.13 9.13"):HotCornerIcons.For(action),off?UI.Brush("#B8B4AE"):SettingsTheme.NeutralAccent,14);icon.Margin=new(0,0,9,0);
        var words=UI.Text(said,12.5,off?UI.Brush("#B8B4AE"):Brushes.White);words.FontWeight=FontWeights.SemiBold;words.TextTrimming=TextTrimming.CharacterEllipsis;words.TextWrapping=TextWrapping.NoWrap;words.VerticalAlignment=VerticalAlignment.Center;
        MayFinderAppearance.Preserve(words);
        var arrow=Glyph(Geometry.Parse("M15.8 7.73c.28.3.27.78-.03 1.06l-5.25 5a.75.75 0 0 1-1.04 0l-5.25-5a.75.75 0 0 1 1.04-1.08L10 12.2l4.73-4.5a.75.75 0 0 1 1.06.02"),Brushes.White,10);arrow.Margin=new(8,0,0,0);
        var line=new DockPanel();DockPanel.SetDock(icon,Dock.Left);DockPanel.SetDock(arrow,Dock.Right);line.Children.Add(icon);line.Children.Add(arrow);line.Children.Add(words);
        Button? plate=null;
        plate=UI.CaptionButton(caption,()=>
        {
            var menu=new ContextMenu{PlacementTarget=plate,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
            foreach(var group in HotCornerPolicy.Groups)
            {
                if(menu.Items.Count>0)menu.Items.Add(new Separator());
                menu.Items.Add(new MenuItem{Header=Localization.Text(group.Caption),IsEnabled=false});
                foreach(var (chosen,title) in group.Actions)
                {
                    var item=new MenuItem{Header=Localization.Text(title),IsChecked=chosen==id,Icon=Glyph(HotCornerIcons.For(chosen),SettingsTheme.NeutralAccent,14)};
                    item.Click+=(_,_)=>
                    {
                        if(chosen=="Open")
                        {
                            if(app.DiagnosticMode)return;
                            var picker=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Open a program"),Filter="*.exe;*.lnk|*.exe;*.lnk|*.*|*.*",DereferenceLinks=false};
                            if(picker.ShowDialog(this)==true)Set("Open:"+picker.FileName);
                        }
                        else if(chosen=="Keys")CatchShortcut(plate!,words,value=>Set("Keys:"+value),refresh);
                        else Set(chosen);
                    };
                    menu.Items.Add(item);
                }
            }
            menu.IsOpen=true;
        });
        plate.Content=line;plate.Width=256;plate.Padding=new(12,8,12,9);plate.MinHeight=0;plate.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        plate.Background=UI.Brush("#E61C1A18");plate.BorderBrush=UI.Brush("#30FFFFFF");plate.BorderThickness=new(1);plate.Tag=new CornerRadius(12);plate.ToolTip=Localization.Text(caption);
        MayFinderAppearance.Preserve(plate);
        System.Windows.Automation.AutomationProperties.SetItemStatus(plate,said);
        return plate;
    }

    // "Press a shortcut": the next keys pressed on the plate become the action; Escape leaves it as it was.
    private static void CatchShortcut(Button plate,TextBlock words,Action<string> chosen,Action cancel)
    {
        words.Text=Localization.Text("Press the keys…¦corners");
        KeyEventHandler? down=null;
        down=(_,args)=>
        {
            args.Handled=true;var key=args.Key==Key.System?args.SystemKey:args.Key;
            if(key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)return;
            var held=new List<string>();
            if((Keyboard.Modifiers&ModifierKeys.Control)!=0)held.Add("Ctrl");
            if((Keyboard.Modifiers&ModifierKeys.Alt)!=0)held.Add("Alt");
            if((Keyboard.Modifiers&ModifierKeys.Shift)!=0)held.Add("Shift");
            if(Keyboard.IsKeyDown(Key.LWin)||Keyboard.IsKeyDown(Key.RWin))held.Add("Win");
            string name=key is >=Key.D0 and <=Key.D9?((int)(key-Key.D0)).ToString():key switch{Key.Return=>"Enter",Key.Back=>"Backspace",Key.Prior=>"PageUp",Key.Next=>"PageDown",Key.Snapshot=>"PrintScreen",_=>key.ToString()};
            held.Add(name);
            bool leave=key==Key.Escape&&held.Count==1;
            if(!leave&&KeyChord.Clean(string.Join('+',held)) is null)return;
            plate.PreviewKeyDown-=down;
            if(leave)cancel();else chosen(KeyChord.Clean(string.Join('+',held))!);
        };
        plate.PreviewKeyDown+=down;plate.Focus();
    }
}
