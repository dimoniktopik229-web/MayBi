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
        var rows=new StackPanel();
        var add=GeneralAction("Add pinned setting","Add",()=>{});
        AutomationProperties.SetAutomationId(add,"home-pins:add");
        ToolTipService.SetShowOnDisabled(add,true);
        add.Click+=(_,_)=>OpenHomePinsMenu(add,UpdateRows);

        var heading=UI.Caption("Pinned settings",12,SettingsTheme.Quiet);
        heading.FontFamily=SettingsTheme.Display;
        heading.FontWeight=FontWeights.SemiBold;
        AutomationProperties.SetHeadingLevel(heading,AutomationHeadingLevel.Level2);
        var header=new DockPanel();
        DockPanel.SetDock(add,Dock.Right);
        add.Margin=new(12,0,0,0);
        header.Children.Add(add);
        header.Children.Add(heading);

        var card=new Border
        {
            Background=HomeSurface(),BorderBrush=SettingsTheme.Line,BorderThickness=new(1),
            CornerRadius=new(11),Padding=new(12,8,12,8),Margin=new(0,0,0,12),
            Child=new StackPanel{Children={header,rows}}
        };
        UI.LocalizedName(card,"Pinned settings");

        void UpdateRows(string? focusedId,int direction)
        {
            var ids=Draft.HomePinnedSettings;
            rows.Children.Clear();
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
                actions.Margin=new(8,0,0,0);
                actions.VerticalAlignment=VerticalAlignment.Center;
                var row=new Grid();
                row.ColumnDefinitions.Add(new());
                row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
                row.Children.Add(HomePinEditor(pin));
                Grid.SetColumn(actions,1);
                row.Children.Add(actions);
                rows.Children.Add(new Border
                {
                    Child=row,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(0,1,0,0),Padding=new(0,4,0,4)
                });
            }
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
                var check=Check(pin.Title,toggle.Get(Draft),value=>toggle.Set(Draft,value));
                AutomationProperties.SetAutomationId(check,"home-pins:edit:"+pin.Id);
                return check;
            case HomePinSlider slider:
                var sliderRow=new StackPanel();
                AddSlider(sliderRow,pin.Title,slider.Get(Draft),slider.Min,slider.Max,value=>slider.Set(Draft,value),
                    Localization.Text(slider.Unit),slider.Step);
                var sliderControl=SettingTree(sliderRow).OfType<Slider>().Single();
                AutomationProperties.SetAutomationId(sliderControl,"home-pins:edit:"+pin.Id);
                var exactValue=SettingTree(sliderRow).OfType<TextBox>().Single();
                UI.Named(exactValue,Localization.Text(pin.Title)+Localization.Text(" value"));
                return sliderRow;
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
