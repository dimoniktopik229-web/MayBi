using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private Border HomePinnedSettingsCard()
    {
        // A row of toggles only needs its own height, even when the previous row holds dials.
        var rows=new WrapPanel{Margin=new(0,0,-10,-10)};
        // Two cards to a row; a toggle left alone on the last row takes the whole row and stays low.
        void Arrange(double width)
        {
            if(width<=0)return;
            int columns=width<660*Accessibility.TextScale?1:2;
            for(int index=0;index<rows.Children.Count;index++)
            {
                var child=(FrameworkElement)rows.Children[index];
                bool wide=child.Tag is "wide" && index==rows.Children.Count-1 && index%columns==0;
                child.Width=Math.Max(0,Math.Floor(width/(wide?1:columns))-child.Margin.Right);
            }
        }
        rows.SizeChanged+=(_,e)=>{if(e.WidthChanged)Arrange(e.NewSize.Width);};
        var add=GeneralAction("Add pinned setting","Add",()=>{});
        add.Content=UI.Text("+ "+Localization.Text("Add"),13,SettingsTheme.NeutralAccent);
        add.Background=System.Windows.Media.Brushes.Transparent;add.BorderThickness=new(0);
        MayFinderAppearance.Preserve(add);
        AutomationProperties.SetAutomationId(add,"home-pins:add");
        add.MinHeight=28;add.Padding=new(10,3,10,4);
        ToolTipService.SetShowOnDisabled(add,true);

        var heading=HomeSectionHeading("Pinned");
        heading.Margin=new(2,0,10,0);
        var hint=UI.Caption("Changes apply right here",13,SettingsTheme.Quiet);
        hint.VerticalAlignment=VerticalAlignment.Center;
        var header=new DockPanel{Margin=new(0,22,0,10)};
        DockPanel.SetDock(add,Dock.Right);
        add.Margin=new(12,0,0,0);
        header.Children.Add(add);
        DockPanel.SetDock(heading,Dock.Left);
        header.Children.Add(heading);
        header.Children.Add(hint);
        var empty=UI.Caption("Pin the settings you change often; they will be here.",12,SettingsTheme.Quiet);
        empty.Margin=new(2,8,0,0);

        var card=new Border
        {
            Child=new StackPanel{Children={header,empty,rows}}
        };
        UI.LocalizedName(card,"Pinned settings");

        add.Click+=(_,_)=>OpenHomePinsMenu(add,UpdateRows);
        void UpdateRows(string? focusedId,int direction)
        {
            var ids=Draft.HomePinnedSettings;
            rows.Children.Clear();
            empty.Visibility=ids.Count==0?Visibility.Visible:Visibility.Collapsed;
            add.IsEnabled=ids.Count<HomePinRegistry.Limit;
            add.ToolTip=Localization.Text(add.IsEnabled?"Add pinned setting":"You can pin up to 8 settings.");
            AutomationProperties.SetHelpText(add,(string)add.ToolTip);
            Button? focus=null;

            for(int index=0;index<ids.Count;index++)
            {
                var pin=HomePinRegistry.Get(ids[index]);
                void Move(int step)
                {
                    if(!HomePinRegistry.Move(Draft.HomePinnedSettings,pin.Id,step))return;
                    Save();
                    UpdateRows(pin.Id,step);
                }
                var up=HomePinAction(pin,"widget-up","Move up",()=>Move(-1));
                var down=HomePinAction(pin,"widget-down","Move down",()=>Move(1));
                var remove=HomePinAction(pin,"x","Unpin from Home",()=>
                {
                    if(!Draft.HomePinnedSettings.Remove(pin.Id))return;
                    Save();
                    UpdateRows(null,0);
                    add.Focus();
                });
                up.IsEnabled=index>0;
                down.IsEnabled=index+1<ids.Count;
                if(pin.Id==focusedId)
                    focus=direction switch { -1=>up.IsEnabled?up:down, 1=>down.IsEnabled?down:up, _=>remove };

                var actions=UI.Row(up,down,remove);
                actions.HorizontalAlignment=HorizontalAlignment.Right;
                actions.VerticalAlignment=VerticalAlignment.Top;
                FrameworkElement body;
                if(pin is HomePinSlider slider)
                {
                    // The same dial as on its own page; the caption row keeps room for the pin buttons.
                    var dialCard=ArcDialCard(slider.Title,slider.Get(Draft),slider.Min,slider.Max,value=>{slider.Set(Draft,value);homeHeroPaint?.Invoke();},slider.Unit,slider.Step,Localization.Text(HomePinPlace(pin)),
                        pin.Id is "dock.library-icon-size" or "appearance.island-opacity"?slider.Title+"¦home":null);
                    AutomationProperties.SetAutomationId(SettingTree(dialCard).OfType<ArcDial>().Single(),"home-pins:edit:"+pin.Id);
                    actions.Margin=new(0,4,6,0);
                    // Mockup v3-8: the same full-size dial card as on its own page, however many pins there are.
                    body=new Grid{Children={dialCard,actions}};
                }
                else
                {
                    actions.Margin=new(0,2,6,0);
                    var editorCard=new Border
                    {
                        Background=HomeSurface(),BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1),CornerRadius=new(16),Padding=new(16,7,16,7),
                        Child=HomePinEditor(pin)
                    };
                    body=new Grid{Children={editorCard,actions},Tag="wide"};
                }
                // Reorder and unpin stay out of the way until the card is pointed at or tabbed into.
                actions.Opacity=0;
                var card=body;
                void Reveal()=>actions.Opacity=card.IsMouseOver||actions.IsKeyboardFocusWithin?1:0;
                card.MouseEnter+=(_,_)=>Reveal();card.MouseLeave+=(_,_)=>Reveal();actions.IsKeyboardFocusWithinChanged+=(_,_)=>Reveal();
                body.Margin=new(0,0,10,10);body.VerticalAlignment=VerticalAlignment.Top;
                rows.Children.Add(body);
            }
            Arrange(rows.ActualWidth);
            if(focus!=null)
            {
                if(direction==0)
                    focus.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,()=>focus.Focus());
                else
                    focus.Focus();
            }
        }

        UpdateRows(null,0);
        return card;
    }

    // The sidebar group a pinned value belongs to, shown under its name.
    private static string HomePinPlace(HomePin pin)
    {
        string page=pin.Id=="appearance.island-opacity"?"Layout":pin.Area switch
        {
            "Island" or "Capsules"=>"Layout","MayBi Start" or "MayDock and Library"=>"MayDock",
            "Notifications"=>"Notifications",_=>"Appearance"
        };
        return SidebarGroupLabel(page)!;
    }

    private void OpenHomePinsMenu(Button add,Action<string?,int> updateRows)
    {
        if(Draft.HomePinnedSettings.Count>=HomePinRegistry.Limit)return;
        var menu=new ContextMenu{PlacementTarget=add,Placement=PlacementMode.Bottom};
        UI.LocalizedName(menu,"Add pinned setting");
        foreach(var area in HomePinRegistry.All.Where(pin=>!Draft.HomePinnedSettings.Contains(pin.Id)).GroupBy(pin=>pin.Area))
        {
            var group=new MenuItem{Header=Localization.Text(area.Key)};
            foreach(var pin in area)
            {
                var item=new MenuItem{Header=Localization.Text(pin.Title)};
                AutomationProperties.SetAutomationId(item,"home-pins:add:"+pin.Id);
                item.Click+=(_,_) =>
                {
                    var ids=Draft.HomePinnedSettings;
                    if(ids.Count>=HomePinRegistry.Limit || ids.Contains(pin.Id))return;
                    ids.Add(pin.Id);
                    Save();
                    updateRows(ids.Count==HomePinRegistry.Limit?pin.Id:null,0);
                };
                group.Items.Add(item);
            }
            menu.Items.Add(group);
        }
        menu.IsOpen=true;
    }

    private static Button HomePinAction(HomePin pin,string icon,string caption,Action action)
    {
        var button=BuilderIconButton(icon,caption,action);
        button.Margin=new(2,0,0,0);
        AutomationProperties.SetAutomationId(button,"home-pins:"+icon+":"+pin.Id);
        AutomationProperties.SetName(button,Localization.Format("{0}: {1}",Localization.Text(caption),Localization.Text(pin.Title)));
        return button;
    }

    private FrameworkElement HomePinEditor(HomePin pin)
    {
        switch(pin)
        {
            case HomePinToggle toggle:
                var check=Check(pin.Title,toggle.Get(Draft),value=>{toggle.Set(Draft,value);homeHeroPaint?.Invoke();});
                AutomationProperties.SetAutomationId(check,"home-pins:edit:"+pin.Id);
                // A switch pin reads like a dial card's head: badge, name and note, the switch on the right.
                string note=SettingDescription(pin.Title);
                check.Content=null;check.Margin=new(0);check.VerticalAlignment=VerticalAlignment.Center;
                var switchRow=RowLayout(RowHeading(RowBadge(pin.Title),RowTitle(pin.Title),note),check);
                switchRow.Margin=new(0,10,0,10);
                return switchRow;
            case HomePinChoice choice:
                var choiceRow=new StackPanel{Margin=new(0,4,0,4)};
                choiceRow.Children.Add(UI.Caption(pin.Title,12));
                var combo=IllustratedChoice(choice.Options,choice.Get(Draft),value=>choice.Set(Draft,value));
                combo.Margin=new(0,4,0,0);
                UI.LocalizedName(combo,pin.Title);
                AutomationProperties.SetAutomationId(combo,"home-pins:edit:"+pin.Id);
                choiceRow.Children.Add(combo);
                return choiceRow;
            default:
                throw new InvalidOperationException(pin.Id);
        }
    }
}
