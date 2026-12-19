using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
namespace MayBi;
public sealed partial class SettingsWindow
{
    // Built from the shared rows, so each reason reads as a switch row and its limit as a dial (template v3).
    private void SmartWarningsSettings()
    {
        var s=Draft;var body=new System.Windows.Controls.StackPanel();
        AddSlider(body,"Free space below, GB",s.SmartDiskFreeGb,1,1000,v=>s.SmartDiskFreeGb=v,"",1);
        AddSlider(body,"Memory usage above, %",s.SmartRamPercent,30,99,v=>s.SmartRamPercent=(int)v,"",1);
        body.Children.Add(UI.Caption("Warnings appear inside the island. The cooldown applies separately to each reason.",11,UI.Muted));
        body.Children.Add(Check("Low disk space",s.SmartDiskWarnings,v=>s.SmartDiskWarnings=v));
        body.Children.Add(Check("Memory almost full",s.SmartRamWarnings,v=>s.SmartRamWarnings=v));
        body.Children.Add(Check("App not responding",s.SmartHungWarnings,v=>s.SmartHungWarnings=v));
        AddSlider(body,"Not responding, seconds",s.SmartHungSeconds,5,300,v=>s.SmartHungSeconds=(int)v,"",1);
        AddSlider(body,"Warning cooldown, minutes",s.SmartWarningCooldownMinutes,1,1440,v=>s.SmartWarningCooldownMinutes=(int)v,"",1);
        page.Children.Add(Section("Smart warnings",body));
    }
    // The capsule editor comes from the tools page; here it is laid out as template v3:
    // one tab per capsule, each switch and list as a row with a colored icon.
    private void ActivityCapsulesSettings()
    {
        var tool=app.Tools.ActivityPage(draft:Draft,stage:Save,refresh:()=>Navigate(current));
        if(tool is not StackPanel right){page.Children.Add(Section("Activity capsules",tool));return;}
        var general=new StackPanel();var left=new StackPanel();
        var items=right.Children.OfType<FrameworkElement>().ToList();
        int index=0;
        foreach(var item in items)
        {
            bool leftEditor=SettingTree(item).OfType<FrameworkElement>().Any(e=>AutomationProperties.GetAutomationId(e)=="CapsuleLeftActive");
            if(leftEditor && item is Border{Child:Panel editor}){right.Children.Remove(item);foreach(var part in editor.Children.OfType<FrameworkElement>().ToList()){editor.Children.Remove(part);left.Children.Add(part);}DressToolRows(left);}
            else if(index<3){right.Children.Remove(item);general.Children.Add(item);}
            index++;
        }
        DressToolRows(general);DressToolRows(right);
        page.Children.Add(Section("General",general));
        page.Children.Add(Section("Left capsule",left));
        page.Children.Add(Section("Activity capsule on the right",right));
    }

    // Tool pages build cards, captions over lists and up/down rows; settings show them as rows.
    private void DressToolRows(StackPanel panel)
    {
        foreach(var item in panel.Children.OfType<FrameworkElement>().ToList())
        {
            int at=panel.Children.IndexOf(item);
            FrameworkElement? replacement=null;
            switch(item)
            {
                case TextBlock {FontSize: >=13.5}:panel.Children.Remove(item);continue;
                case Border {Child:CheckBox check} card:
                    card.Child=null;replacement=SwitchRow(check,"");break;
                case Border {Child:DockPanel line} card when line.Children.OfType<CheckBox>().FirstOrDefault() is {} kind:
                    card.Child=null;line.Children.Remove(kind);
                    var moves=line.Children.OfType<FrameworkElement>().ToList();line.Children.Clear();
                    var controls=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
                    foreach(var part in moves.SelectMany(m=>m is Panel group?group.Children.OfType<FrameworkElement>().ToList():new System.Collections.Generic.List<FrameworkElement>{m})){if(part.Parent is Panel owner)owner.Children.Remove(part);part.Margin=new(0,0,6,0);controls.Children.Add(part);}
                    string title=kind.Content as string??AutomationProperties.GetName(kind);kind.Content=null;kind.Margin=new(8,0,0,0);controls.Children.Add(kind);
                    replacement=RowFrame(RowLayout(RowHeading(RowBadge(AutomationProperties.GetName(kind)),RowTitle(title),""),controls));break;
                case Panel {Children.Count:2} pair when pair.Children[0] is TextBlock caption && pair.Children[1] is ComboBox choice:
                    pair.Children.Clear();
                    string name=AutomationProperties.GetAutomationId(choice) is {Length:>0} id?id:caption.Text;
                    choice.Margin=new(0);
                    replacement=RowFrame(RowLayout(RowHeading(RowBadge(name),RowTitle(caption.Text),""),choice));break;
                case DockPanel order when order.Children.OfType<ComboBox>().FirstOrDefault() is {} slot:
                    // One line of the left capsule's order: the choice, then move and remove.
                    order.Margin=new(RowTextInset+2,2,0,2);order.HorizontalAlignment=HorizontalAlignment.Left;slot.Width=280;slot.HorizontalAlignment=HorizontalAlignment.Left;break;
            }
            if(replacement==null)continue;
            panel.Children.RemoveAt(at);panel.Children.Insert(at,replacement);
        }
    }

    private FrameworkElement SwitchRow(CheckBox check,string help)
    {
        string title=check.Content as string??AutomationProperties.GetName(check);
        check.Content=null;check.Margin=new(0);
        return RowFrame(RowLayout(RowHeading(RowBadge(AutomationProperties.GetName(check)),RowTitle(title),help),check));
    }
}
