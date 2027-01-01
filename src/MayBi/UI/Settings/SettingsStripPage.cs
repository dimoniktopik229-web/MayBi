using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace MayBi;

// The MayFinder page while one of the strip styles is chosen: the rows follow the style, as in the approved prototype.
public sealed partial class SettingsWindow
{
    private static readonly (string Layout,string Name,string Note)[] FinderLayouts=
    [
        (MayFinderLayout.Capsules,"Ours¦finder","Two capsules¦finder"),(MayFinderLayout.Line,"Line¦finder","One line¦finder"),
        (MayFinderLayout.Wings,"Wings¦finder","Grow from the island¦finder"),(MayFinderLayout.Plates,"Plates¦finder","You move them¦finder")
    ];

    private UniformGrid FinderStyles(Settings s)
    {
        var grid=new UniformGrid{Columns=4,Margin=new(0,0,-8,-8)};UI.LocalizedName(grid,"MayFinder style¦card");
        foreach(var (layout,name,note) in FinderLayouts)
        {
            string chosen=layout;
            var tile=PetTile(PanelSettingPreviewScene.FinderLayoutArt(s,layout),name,note,s.MayFinderLayout==layout,()=>
            {
                if(s.MayFinderLayout==chosen)return;
                s.MayFinderLayout=chosen;Save();Navigate("MayFinder");
            },captionLeft:true);
            AutomationProperties.SetAutomationId(tile,"finder-layout-"+layout);AutomationProperties.SetItemStatus(tile,s.MayFinderLayout==layout?Localization.Text("Selected"):"");
            grid.Children.Add(tile);
        }
        return grid;
    }

    private void StripSettings(Settings s)
    {
        string layout=s.MayFinderLayout;var look=MayFinderLayout.Look(s);
        page.Children.Add(TaggedCard("MayFinder appearance",PageCard("MayFinder style¦card",CardBlock("How MayFinder looks","The settings below follow the style.",FinderStyles(s)))));

        string[] places=["Corner","Finder","Dock"],corners=["BottomLeft","BottomRight"];
        var start=new List<UIElement>
        {
            CardRow("Where Start stands¦strip","The same setting as on the MayBi Start page.",StartChoice("Where Start opens",["In the corner¦strip","In MayFinder¦strip","In the dock¦strip"],Math.Max(0,Array.IndexOf(places,s.StartPlace)),index=>
            {
                s.StartPlace=places[index];
                // The strip keeps the top corners for itself.
                if(s.StartPlace=="Corner"&&s.StartMenuCorner.StartsWith("Top",StringComparison.Ordinal))s.StartMenuCorner=s.StartMenuCorner.Replace("Top","Bottom");
                Dispatcher.BeginInvoke(()=>{if(current=="MayFinder")Navigate("MayFinder");});
            }))
        };
        if(s.StartPlace=="Corner")start.Add(CardRow("Which corner¦strip","The strip takes the top corners.",StartChoice("Start corner",["Bottom left¦strip","Bottom right¦strip"],Math.Max(0,Array.IndexOf(corners,s.StartMenuCorner)),index=>s.StartMenuCorner=corners[index])));
        if(s.StartPlace!="Corner")start.Add(SearchBesideRow(s));
        start.Add(CardRow("Start icon¦strip","The other icons are on the MayBi Start page.",StartChoice("Start icon",["As now¦strip","White¦strip"],s.StartMenuIconStyle=="WindowsWhite"?1:0,index=>
        {
            if(index==1){if(s.StartMenuIconStyle!="WindowsWhite")s.StartMenuIconBefore=s.StartMenuIconStyle;s.StartMenuIconStyle="WindowsWhite";}
            else s.StartMenuIconStyle=s.StartMenuIconBefore;
        })));
        page.Children.Add(TaggedCard("Start on the strip",PageCard("MayBi Start",start.ToArray())));

        var items=new List<UIElement>{CardBlock("What to show¦strip",layout==MayFinderLayout.Plates?"Drag the items on the screen to change their places.":"The three strip styles share this choice.",StripItems(s))};
        if(layout==MayFinderLayout.Plates)items.Add(CardRow("Join into a line","When a window fills the screen.",GestureSwitch("Join the plates into a line",s.MayFinderPlatesJoin,on=>s.MayFinderPlatesJoin=on)));
        if(layout==MayFinderLayout.Wings)items.Add(CardRow("Unfold under the pointer","Without the pointer the wings are shorter.",GestureSwitch("Unfold the wings under the pointer",s.MayFinderWingsGrow,on=>s.MayFinderWingsGrow=on)));
        if(layout!=MayFinderLayout.Wings)items.Add(CardRow("Windows below the strip","A maximized window does not cover it.",GestureSwitch("Keep windows below the strip",look.Reserve,on=>MayFinderLayout.Edit(s).Reserve=on)));
        items.Add(CardRow("Window buttons¦strip","Beside the name of a maximized program: minimize, restore, close.",GestureSwitch("Window buttons on the strip",s.MayFinderWindowButtons,on=>s.MayFinderWindowButtons=on)));
        items.Add(CardRow("Gestures on an empty place","A double click shows the desktop, the wheel turns the desktops.",GestureSwitch("Gestures on the empty strip",s.MayFinderGestures,on=>s.MayFinderGestures=on)));
        page.Children.Add(TaggedCard("On the strip",PageCard("On the strip¦card",items.ToArray())));

        string[] styles=["Glass","Dark","Light","System"];
        var view=new List<UIElement>
        {
            CardRow("Look¦finder","",StartChoice("MayFinder look",["Glass¦finder","Black¦finder","White¦finder","Like Windows¦finder"],Math.Max(0,Array.IndexOf(styles,s.MayFinderStyle)),index=>s.MayFinderStyle=styles[index])),
            CardRow("Strip transparency","The panels that open stay glass.",TrackNumber("Strip transparency","finder-strip-clear",look.Transparency,0,100,MayFinderLayout.Usual(layout).Transparency," %",value=>MayFinderLayout.Edit(s).Transparency=(int)value,5)),
            SmartClearRow(s),
            CardRow("Hide until needed¦strip","It slides out from the top edge.",GestureSwitch("Hide the strip until needed",look.Hide,on=>MayFinderLayout.Edit(s).Hide=on)),
            CardRow("On which screens¦strip","",StartChoice("Screens of the strip",["Main¦screens","All¦screens"],s.MayFinderAllScreens?1:0,index=>s.MayFinderAllScreens=index==1))
        };
        if(layout!=MayFinderLayout.Wings)view.Add(CardRow("Strip height","",TrackNumber("Strip height","finder-strip-height",look.Height,MayFinderLayout.LowestHeight,MayFinderLayout.TallestHeight,MayFinderLayout.UsualHeight," px",value=>MayFinderLayout.Edit(s).Height=(int)value)));
        page.Children.Add(TaggedCard("Strip look",PageCard("Look and behavior¦strip",view.ToArray())));
        page.Children.Add(new Border{Tag="Edge monitoring",Child=FinderRare(s)});
    }

    // One switch for both places of the magnifier; the MayBi Start page shows the same one.
    private Border SearchBesideRow(Settings s,string? note=null)=>CardRow("Search beside Start",note??(s.StartPlace=="Dock"?"The magnifier stands in the dock, left of the programs.":"The magnifier stands on the strip."),GestureSwitch("Search beside the Start icon",s.StartSearchBeside,on=>s.StartSearchBeside=on));

    private Border SmartClearRow(Settings s)=>CardRow("Smart transparency","Under a maximized window it turns to glass by itself.",GestureSwitch("Glass under a maximized window",s.MayFinderSmartClear,on=>s.MayFinderSmartClear=on));

    private UniformGrid StripItems(Settings s)
    {
        var grid=new UniformGrid{Columns=3,Margin=new(0,0,-8,-8)};
        foreach(string id in MayFinderLayout.Items)
        {
            string item=id,name=MayFinderWindow.StripItemName(id);
            var words=UI.Caption(name,12.5,SettingsTheme.Bone);words.TextWrapping=TextWrapping.NoWrap;words.TextTrimming=TextTrimming.CharacterEllipsis;
            var mark=Icons.Create("check",13,SettingsTheme.NeutralAccent);DockPanel.SetDock(mark,Dock.Right);
            var tile=UI.CaptionButton(name,()=>{});tile.Content=new DockPanel{Children={mark,words}};
            tile.HorizontalContentAlignment=HorizontalAlignment.Stretch;tile.Padding=new(12,8,11,9);tile.MinHeight=38;tile.Margin=new(0,0,8,8);tile.Tag=new CornerRadius(11);tile.Background=SettingsTheme.CardRaised;
            void Show(){bool on=MayFinderLayout.Shows(s,item);MarkTile(tile,on);mark.Visibility=on?Visibility.Visible:Visibility.Hidden;words.Foreground=on?SettingsTheme.Bone:SettingsTheme.Quiet;AutomationProperties.SetItemStatus(tile,Localization.Text(on?"Selected":"Not selected"));}
            tile.Click+=(_,_)=>
            {
                bool on=MayFinderLayout.Shows(s,item);
                s.MayFinderStripItems=MayFinderLayout.NormalizeItems(on?string.Join(",",s.MayFinderStripItems.Split(',').Where(other=>other!=item)):s.MayFinderStripItems+","+item);
                Show();Save();
            };
            AutomationProperties.SetAutomationId(tile,"finder-item:"+item);MayFinderAppearance.Preserve(tile);Show();grid.Children.Add(tile);
        }
        return grid;
    }
}
