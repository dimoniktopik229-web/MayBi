using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Cards that open from a dock icon: an app folder with its icons (approved
// mockup dk-group) and the recycle bin (dk-trash). They use the surface of the
// dock menu, so theme, shadow, place and closing are the same.
internal sealed partial class MayDockWindow
{
    private void OpenFolderCard(Button button,string id)
    {
        if(coordinator.Fixture||DockAppGroupPolicy.Find(app.Settings,id) is not {} group)return;
        PresentMenu(button,BuildFolderCard(group,(item,size)=>DockAppGroupArtwork.AppIcon(app,item,size,SurfaceSettings)));
    }
    internal ContextMenu BuildFolderCard(MayDockAppGroup group,Func<Shortcut,double,FrameworkElement> iconFor)
    {
        const double cell=62,icon=40;
        string id=DockAppGroupPolicy.Identity(group);
        var menu=MayDockMenuLook.CardMenu();var members=DockAppGroupPolicy.Members(app.Settings,group);
        void Then(Action action){menu.IsOpen=false;action();}
        var card=new StackPanel{Margin=new(14,5,14,6)};
        var head=new DockPanel{Margin=new(6,0,0,9)};
        Border Tool(string glyph,string name,Action action)
        {
            var tool=MayDockMenuLook.Tile(MayDockMenuLook.Glyph(glyph,15),Localization.Text(name),()=>Then(action),13);
            tool.Width=tool.Height=26;tool.ToolTip=Localization.Text(name);DockPanel.SetDock(tool,System.Windows.Controls.Dock.Right);return tool;
        }
        head.Children.Add(Tool("menu-sliders","Edit",()=>coordinator.EditAppGroup(this,group.Kind,id)));
        if(members.Count>1)head.Children.Add(Tool("media-play","Open all",()=>coordinator.LaunchAppGroup(id)));
        var title=new TextBlock{Text=DockPersonalization.Name(SurfaceSettings,id,group.Name),FontSize=14,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new(0,0,8,0)};
        title.SetResourceReference(TextBlock.ForegroundProperty,"DockMenuInk");head.Children.Add(title);card.Children.Add(head);
        if(members.Count==0)
        {
            var empty=new TextBlock{Text=Localization.Text("This folder is empty."),FontSize=12,Margin=new(6,0,6,6)};
            empty.SetResourceReference(TextBlock.ForegroundProperty,"DockMenuMuted");card.Children.Add(empty);
        }
        else
        {
            var grid=new WrapPanel{ItemWidth=cell,Width=cell*4,HorizontalAlignment=HorizontalAlignment.Left};
            foreach(var member in members)
            {
                string name=DockPersonalization.Name(SurfaceSettings,DockPinPolicy.Identity(member),member.Name);
                var stack=new StackPanel{Margin=new(3,6,3,5)};
                var art=iconFor(member,icon);art.HorizontalAlignment=HorizontalAlignment.Center;stack.Children.Add(art);
                var label=new TextBlock{Text=name,FontSize=11,Margin=new(0,5,0,0),TextAlignment=TextAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
                label.SetResourceReference(TextBlock.ForegroundProperty,"DockMenuInk");stack.Children.Add(label);
                var tile=MayDockMenuLook.Tile(stack,name,()=>Then(()=>coordinator.Open(member)));tile.ToolTip=name;
                WireLook(tile,()=>member,members,()=>menu.IsOpen=false);grid.Children.Add(tile);
            }
            // Five rows, then the card scrolls.
            card.Children.Add(members.Count<=20?grid:new ScrollViewer{Content=grid,MaxHeight=400,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        }
        menu.Items.Add(MayDockMenuLook.Block(card));return menu;
    }

    private void OpenBinCard()
    {
        if(coordinator.Fixture)return;
        if(!utilityItems.TryGetValue("utility:recycle",out var anchor)){coordinator.OpenRecycleBin();return;}
        PresentMenu(anchor,BuildBinCard(RecycleBin.ReadAsync,RecycleBin.EmptyAsync));
    }
    internal ContextMenu BuildBinCard(Func<Task<RecycleBin.Contents>> read,Func<Task<bool>> empty)
    {
        var menu=MayDockMenuLook.CardMenu();
        var card=new StackPanel{Margin=new(16,8,16,8)};
        var head=new DockPanel();
        var picture=new ContentControl{Width=46,Height=46,Focusable=false,Margin=new(0,0,13,0),Content=DockUtilityArtwork.Create("utility:recycle",46)};DockPanel.SetDock(picture,System.Windows.Controls.Dock.Left);head.Children.Add(picture);
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};head.Children.Add(words);
        var title=new TextBlock{Text=ItemName("utility:recycle","Recycle bin"),FontSize=15.5,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis};title.SetResourceReference(TextBlock.ForegroundProperty,"DockMenuInk");
        var line=new TextBlock{Text="…",FontSize=12.5,Margin=new(0,2,0,0),TextWrapping=TextWrapping.Wrap};line.SetResourceReference(TextBlock.ForegroundProperty,"DockMenuInk2");
        words.Children.Add(title);words.Children.Add(line);card.Children.Add(head);
        var buttons=new Grid{Margin=new(0,14,0,0)};
        buttons.ColumnDefinitions.Add(new());buttons.ColumnDefinitions.Add(new(){Width=new(8)});buttons.ColumnDefinitions.Add(new());card.Children.Add(buttons);
        var state=default(RecycleBin.Contents);bool busy=false;Border? clear=null;
        void Buttons(FrameworkElement left,Border right)
        {
            buttons.Children.Clear();Grid.SetColumn(right,2);buttons.Children.Add(left);buttons.Children.Add(right);
        }
        void Calm()
        {
            clear=MayDockMenuLook.TextButton(Localization.Text("Empty bin"),Ask,danger:true);clear.IsEnabled=!busy&&state.Count>0;
            Buttons(MayDockMenuLook.TextButton(Localization.Text("Open"),()=>{menu.IsOpen=false;coordinator.OpenRecycleBin();}),clear);
        }
        // Emptying cannot be undone, so the same card asks once more.
        void Ask()
        {
            line.Text=Localization.Text("Delete everything for good?");
            var cancel=MayDockMenuLook.TextButton(Localization.Text("Cancel"),()=>{Show();Calm();});
            Buttons(cancel,MayDockMenuLook.TextButton(Localization.Text("Delete all"),Clear,danger:true));cancel.Focus();
        }
        void Show()
        {
            line.Text=state.Known?MayDockMenuLook.BinSummary(state.Bytes,state.Count):Localization.Text("Size unavailable");
            picture.Content=DockUtilityArtwork.Create("utility:recycle",46,sampleFull:state.Count>0);
        }
        async void Clear()
        {
            busy=true;Calm();line.Text=Localization.Text("Emptying…");
            bool done;try{done=await empty();}catch(Exception ex){app.Store.Log(ex);done=false;}
            busy=false;await Read();
            if(!done&&state.Count>0)line.Text=Localization.Text("Windows could not delete some files.");
        }
        async Task Read()
        {
            try{state=await read();}catch(Exception ex){app.Store.Log(ex);state=default;}
            if(busy)return;Show();Calm();
        }
        Calm();menu.Items.Add(MayDockMenuLook.Block(card));
        menu.Opened+=async(_,_)=>await Read();
        return menu;
    }
}
