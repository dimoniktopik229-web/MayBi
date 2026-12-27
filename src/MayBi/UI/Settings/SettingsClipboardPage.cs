using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// The page "Clipboard" of mockup v3-22 (mk20-22-clipboard): the history, what is pinned and what is never kept.
// The preview is the island's own clipboard tab.
public sealed partial class SettingsWindow
{
    private static readonly int[] ClipboardCounts=[20,50,100,200];
    private ContentStage? clipboardStage;

    private void ClipboardPage()
    {
        var s=Draft;clipboardStage=null;
        bool custom=!ClipboardCounts.Contains(s.ClipboardKeepCount);
        var own=CardRow("Own number¦clipboard","From 5 to 500.",TrackNumber("Clipboard items to keep","clipboard-count",s.ClipboardKeepCount,
            Settings.ClipboardKeepMinimum,Settings.ClipboardKeepMaximum,50,"",value=>s.ClipboardKeepCount=(int)value,5));
        own.Visibility=custom?Visibility.Visible:Visibility.Collapsed;
        var count=StartChoice("How many clipboard items to keep",["20","50","100","200","Own¦clipboard"],custom?ClipboardCounts.Length:Array.IndexOf(ClipboardCounts,s.ClipboardKeepCount),index=>
        {
            bool typed=index==ClipboardCounts.Length;
            own.Visibility=typed?Visibility.Visible:Visibility.Collapsed;
            if(typed)return;
            s.ClipboardKeepCount=ClipboardCounts[index];
            foreach(var slider in SettingTree(own).OfType<RangeBase>())slider.Value=s.ClipboardKeepCount;
        });
        page.Children.Add(TaggedCard("Clipboard history",PageCard("History¦clipboard",
            CardRow("Remember what is copied¦clipboard","Stays on this computer only. Switching it off erases the history.",GestureSwitch("Save text & image history locally",s.ClipboardHistory,value=>{s.ClipboardHistory=value;ShowClipboardStage();})),
            CardRow("How much to remember¦clipboard","The oldest items go first.",count),
            own,
            CardRow("Pictures too¦clipboard","",GestureSwitch("Keep copied pictures",s.ClipboardKeepImages,value=>{s.ClipboardKeepImages=value;ShowClipboardStage();})),
            CardRow("Clear the history¦clipboard","Pinned items stay.",ClearClipboardButton()))));
        page.Children.Add(TaggedCard("Pinned clipboard items",PageCard("Pinned¦clipboard",
            CardBlock("Always at hand¦clipboard","Press the pin on an item and it will not disappear.",PinnedClips()))));
        page.Children.Add(TaggedCard("Clipboard exclusions",PageCard("Do not remember¦clipboard",
            CardRow("Passwords¦clipboard","From password managers and hidden fields.",GestureSwitch("Skip copied passwords",s.ClipboardSkipPasswords,value=>s.ClipboardSkipPasswords=value)),
            CardBlock("From these programs¦clipboard","",ProgramChips("Add a program whose copies are not kept",s.ClipboardExcludedApps,
                shortcut=>shortcut.AppId!=null?null:WorkspaceService.MatchExecutable(shortcut.Target),program=>(ProgramTitle(program),new Shortcut{Name=ProgramTitle(program),Target=program}))))));
        int[] minutes=[5,10,30];
        page.Children.Add(RareSettings("Rare clipboard settings","2 rare settings: temporary clipboard",PageCard("Temporary clipboard",
            CardRow("How long it lasts¦clipboard","Copies made in this mode are removed from MayBi afterwards.",StartChoice("Temporary clipboard duration",minutes.Select(n=>Localization.Format("{0} min",n)).ToArray(),
                Array.IndexOf(minutes,ProductivityService.TemporaryMinutes(s.ClipboardTemporaryMinutes)),index=>s.ClipboardTemporaryMinutes=minutes[index])),
            CardRow("End when Windows is locked¦clipboard","",GestureSwitch("End temporary clipboard on Windows lock",s.ClipboardTemporaryClearOnLock,value=>s.ClipboardTemporaryClearOnLock=value)))));
    }

    // Clearing cannot be undone, so the button asks once more in its own place.
    private Button ClearClipboardButton()
    {
        Button button=null!;bool sure=false;
        void Paint()
        {
            int loose=app.Productivity.Clips.Count(clip=>!clip.Pinned);
            if(loose==0)sure=false;
            button.IsEnabled=loose>0;
            button.Content=sure?Localization.Format("Erase {0}?",loose):Localization.Text("Clear¦clipboard");
        }
        button=StartPill("Clear clipboard history","Clear¦clipboard",()=>
        {
            if(sure){sure=false;app.Productivity.ClearUnpinnedClips();Accessibility.Announce(status,Localization.Text("Clipboard history cleared"));}
            else sure=true;
            Paint();
        });
        AutomationProperties.SetAutomationId(button,"clipboard-clear");
        button.LostKeyboardFocus+=(_,_)=>{sure=false;Paint();};
        WhileShown(button,Paint);
        return button;
    }

    // Follows the real history for as long as the part is on the page.
    private void WhileShown(FrameworkElement part,Action paint)
    {
        bool listening=false;
        part.Loaded+=(_,_)=>{if(!listening){listening=true;app.Productivity.Changed+=paint;}paint();};
        part.Unloaded+=(_,_)=>{listening=false;app.Productivity.Changed-=paint;};
        paint();
    }

    private FrameworkElement PinnedClips()
    {
        var grid=new UniformGrid{Columns=3,Margin=new(-5,0,-5,0)};
        var empty=UI.Caption("Nothing is pinned yet. Open the clipboard in the island and press the pin on an item.",12.5,SettingsTheme.Quiet);
        empty.TextWrapping=TextWrapping.Wrap;empty.HorizontalAlignment=HorizontalAlignment.Left;
        var host=new StackPanel{Children={grid,empty}};
        AutomationProperties.SetAutomationId(host,"clipboard-pinned");
        string shown="?";
        WhileShown(host,()=>
        {
            var pinned=app.Productivity.Clips.Where(clip=>clip.Pinned).ToArray();
            string next=string.Join("|",pinned.Select(clip=>clip.Id));
            if(next==shown)return;
            shown=next;grid.Children.Clear();
            foreach(var clip in pinned)grid.Children.Add(PinnedClip(clip));
            grid.Visibility=pinned.Length>0?Visibility.Visible:Visibility.Collapsed;
            empty.Visibility=pinned.Length>0?Visibility.Collapsed:Visibility.Visible;
        });
        return host;
    }

    private Border PinnedClip(ClipItem item)
    {
        var kind=SmartClipboard.Classify(item);
        var (name,glyph,color)=kind.Kind switch
        {
            SmartClipKind.Link=>("Link","link","#249A5B"),SmartClipKind.Image=>("Image","image","#D0862C"),SmartClipKind.Color=>("Color","droplet","#7C57CF"),_=>("Text","file-text","#4482D6")
        };
        var badge=new Border{Width=20,Height=20,CornerRadius=new(6),Background=UI.Brush(color),Child=Icons.Create(glyph,12,Brushes.White),Margin=new(0,0,8,0)};
        var title=UI.Text(Localization.Text(name),12,SettingsTheme.Quiet);title.FontWeight=FontWeights.SemiBold;title.VerticalAlignment=VerticalAlignment.Center;
        var pin=UI.CaptionButton("Unpin",()=>app.Productivity.ToggleClipPin(item.Id));
        pin.Content=Icons.Create("settings-pin",13,SettingsTheme.NeutralAccentInk);pin.Background=SettingsTheme.NeutralAccent;pin.BorderThickness=new(0);pin.Tag=new CornerRadius(8);
        pin.Width=pin.Height=26;pin.MinHeight=0;pin.MinWidth=0;pin.Padding=new(0);pin.Margin=new(0);pin.Cursor=Cursors.Hand;pin.ToolTip=Localization.Text("Unpin");
        AutomationProperties.SetAutomationId(pin,"clipboard-unpin:"+item.Id);MayFinderAppearance.Preserve(pin);
        var head=new DockPanel{Margin=new(0,0,0,9)};
        DockPanel.SetDock(pin,Dock.Right);DockPanel.SetDock(badge,Dock.Left);
        head.Children.Add(pin);head.Children.Add(badge);head.Children.Add(title);

        FrameworkElement content;
        if(kind.Kind==SmartClipKind.Image)
            content=new Border{Height=54,CornerRadius=new(8),Background=app.Productivity.LoadClipImage(item,420) is {} picture?new ImageBrush(picture){Stretch=Stretch.UniformToFill}:SettingsTheme.CardRaised};
        else if(kind.Kind==SmartClipKind.Color)
        {
            var code=UI.Text(kind.Hex,13,SettingsTheme.Bone);code.FontWeight=FontWeights.SemiBold;code.VerticalAlignment=VerticalAlignment.Center;
            content=new StackPanel{Orientation=Orientation.Horizontal,Children={new Border{Width=44,Height=44,CornerRadius=new(10),Background=UI.Brush(kind.Hex),BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1),Margin=new(0,0,10,0)},code}};
        }
        else
        {
            bool link=kind.Kind==SmartClipKind.Link;
            var (host,tail)=link?SmartClipboard.LinkParts(item.Text):("","");
            string words=host.Length>0?host+tail:item.Text.Length>200?item.Text[..200]:item.Text;
            var text=UI.Text(words.Replace("\r"," ").Replace("\n"," ").Trim(),13,link?UI.Brush(MayFinderAppearance.Light?"#1F5FA8":"#8CB8FF"):SettingsTheme.Bone);
            text.TextWrapping=TextWrapping.Wrap;text.TextTrimming=TextTrimming.CharacterEllipsis;text.LineHeight=18;text.MaxHeight=54;text.VerticalAlignment=VerticalAlignment.Top;
            content=text;
        }
        var card=new Border{MinHeight=112,Margin=new(5,0,5,10),Padding=new(12,10,10,12),CornerRadius=new(12),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.Void,
            Child=new StackPanel{Children={head,content}}};
        MayFinderAppearance.Preserve(card);
        return card;
    }

    private void ShowClipboardStage()
    {
        if(current!="Clipboard")return;
        clipboardStage??=new(app,"settings-clipboard-preview");
        clipboardStage.Scene.Height=CardSceneHeight;
        clipboardStage.Show(Draft,"clips");
        desktopOverviewScene=clipboardStage.Scene;
        appearancePreviewBody.Child=clipboardStage.Scene;
        appearancePreviewName.Text=desktopOverviewTitle=Localization.Text("Clipboard");
        appearancePreviewValue.Text="";
    }
}
