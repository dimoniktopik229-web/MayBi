using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
namespace MayBi;
internal sealed partial class MayBiTools
{
    private FrameworkElement LeftCapsuleEditor(ToolPageNavigation? navigation,Settings settings,Action? stage,Action refresh)
    {
        var p=new StackPanel();p.Children.Add(ToolText("Left capsule",14));
        var active=new ComboBox{SelectedValuePath="Tag",Margin=new(0,3,0,8)};
        foreach(var source in MayFinderSlotSettings.Sources)active.Items.Add(new ComboBoxItem{Tag=source,Content=Localization.Text(MayFinderSlotSettings.Caption(source))});
        active.SelectedValue=MayFinderSlotSettings.ActiveSource(settings);UI.LocalizedName(active,"Left capsule content");AutomationProperties.SetAutomationId(active,"CapsuleLeftActive");
        void Save(){if(stage==null)App.ChangeSettings();else stage();refresh();}
        active.SelectionChanged+=(_,_)=>{if(active.SelectedValue is string source){MayFinderSlotSettings.Select(settings,source);Save();}};p.Children.Add(SecondaryRow(navigation!=null,UI.Caption("Show now",11,UI.Muted),active));
        p.Children.Add(ToolText(stage==null?"Content order for Next item. Editing the current item also updates the capsule.":"Content order for Next item. Apply to update the capsule.",11,true));
        var available=MayFinderSlotSettings.Sources.Where(id=>id!="Hidden").ToArray();
        foreach(var source in settings.CapsuleLeftOrder.ToArray())
        {
            var row=new DockPanel();
            var remove=ToolButton("−",()=>{MayFinderSlotSettings.Remove(settings,source);Save();});remove.Width=30;remove.IsEnabled=settings.CapsuleLeftOrder.Count>1;UI.Named(remove,Localization.Text("Remove content")+": "+Localization.Text(MayFinderSlotSettings.Caption(source)));AutomationProperties.SetAutomationId(remove,"CapsuleLeftRemove:"+source);DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);
            var up=ToolButton("↑",()=>{var current=settings.CapsuleLeftOrder;int i=current.IndexOf(source);if(i<=0)return;(current[i-1],current[i])=(current[i],current[i-1]);Save();});up.Width=30;up.IsEnabled=settings.CapsuleLeftOrder.IndexOf(source)>0;UI.Named(up,Localization.Text("Move content up")+": "+Localization.Text(MayFinderSlotSettings.Caption(source)));AutomationProperties.SetAutomationId(up,"CapsuleLeftUp:"+source);DockPanel.SetDock(up,Dock.Right);row.Children.Add(up);
            var choice=new ComboBox{ItemsSource=available.Select(id=>Localization.Text(MayFinderSlotSettings.Caption(id))).ToArray(),SelectedIndex=Array.IndexOf(available,source),Margin=new(0,5,6,5)};UI.Named(choice,Localization.Text("Left capsule content ")+(settings.CapsuleLeftOrder.IndexOf(source)+1));AutomationProperties.SetAutomationId(choice,"CapsuleLeftItem:"+source);
            choice.SelectionChanged+=(_,_)=>{if(choice.SelectedIndex<0)return;MayFinderSlotSettings.Replace(settings,source,available[choice.SelectedIndex]);Save();};row.Children.Add(choice);p.Children.Add(row);
        }
        var add=ToolButton("Add content",()=>{var current=settings.CapsuleLeftOrder;string? next=available.FirstOrDefault(id=>!current.Contains(id));if(next==null)return;current.Add(next);Save();});add.IsEnabled=available.Any(id=>!settings.CapsuleLeftOrder.Contains(id));AutomationProperties.SetAutomationId(add,"CapsuleLeftAdd");add.HorizontalAlignment=HorizontalAlignment.Left;add.HorizontalContentAlignment=HorizontalAlignment.Center;add.Padding=new(16,6,16,7);add.BorderBrush=MayFinderAppearance.Line;add.BorderThickness=new(1);p.Children.Add(add);
        void ActionChoice(string caption,string[] ids,string[] labels,string selected,Action<string> set){var box=new ComboBox{ItemsSource=labels.Select(Localization.Text).ToArray(),SelectedIndex=Math.Max(0,Array.IndexOf(ids,selected)),Margin=new(0,3,0,8)};UI.LocalizedName(box,caption);AutomationProperties.SetAutomationId(box,"CapsuleAction:"+caption);box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex<0)return;set(ids[box.SelectedIndex]);if(stage==null)App.ChangeSettings();else stage();};p.Children.Add(SecondaryRow(navigation!=null,UI.Caption(caption,11,UI.Muted),box));}
        string[] actions=["Open","Mixer","Next","None"],labels=["Open content","Mixer","Next item","None"];
        ActionChoice("Left capsule click",actions,labels,settings.CapsuleLeftClick,v=>settings.CapsuleLeftClick=v);ActionChoice("Left capsule double click",actions,labels,settings.CapsuleLeftDoubleClick,v=>settings.CapsuleLeftDoubleClick=v);ActionChoice("Left capsule wheel",["Volume","Next","None"],["Volume","Next item","None"],settings.CapsuleLeftWheel,v=>settings.CapsuleLeftWheel=v);
        return ToolCard(p);
    }
}
