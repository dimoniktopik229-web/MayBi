using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace MayBi;
internal sealed partial class MayBiTools
{
    // Keep the focused controls while producers publish new elapsed times.
    internal sealed class ActivityRows
    {
        internal readonly StackPanel Body=new();
        private readonly List<Row> rows=new();
        private readonly Action<MayBiActivity>? open;
        internal ActivityRows(Action<MayBiActivity>? open = null) { this.open = open; }
        private sealed class Row
        {
            internal MayBiActivity Activity;
            internal readonly Button Open,Cancel;
            internal Row(MayBiActivity activity, Action<MayBiActivity>? open)
            {
                Activity=activity;Open=ToolButton("",()=>{if(open==null)Activity.Open();else open(Activity);},authored:false);
                Cancel=ToolButton("",()=>Activity.Cancel?.Invoke(),authored:false);
            }
        }
        internal void Update(MayBiActivity[] activities)
        {
            bool structural=rows.Count!=activities.Length||rows.Where((row,index)=>row.Activity.Id!=activities[index].Id||(row.Activity.Cancel==null)!=(activities[index].Cancel==null)).Any();
            if(structural)
            {
                var previous=rows.ToDictionary(row=>row.Activity.Id,StringComparer.Ordinal);rows.Clear();Body.Children.Clear();
                foreach(var activity in activities)
                {
                    var row=previous.GetValueOrDefault(activity.Id)??new Row(activity,open);row.Activity=activity;rows.Add(row);Body.Children.Add(row.Open);if(activity.Cancel!=null)Body.Children.Add(row.Cancel);
                }
                if(activities.Length==0)Body.Children.Add(ToolText("No active events.",11,true));
            }
            else if(activities.Length==0&&Body.Children.Count==0)Body.Children.Add(ToolText("No active events.",11,true));
            for(int i=0;i<rows.Count;i++)
            {
                var row=rows[i];row.Activity=activities[i];string caption=row.Activity.Title+" · "+row.Activity.Value;
                if(!Equals(row.Open.Content,caption)){row.Open.Content=caption;UI.Named(row.Open,caption);}
                string cancel=Localization.Text("Cancel")+": "+row.Activity.Title;
                if(!Equals(row.Cancel.Content,cancel)){row.Cancel.Content=cancel;UI.Named(row.Cancel,cancel);}
            }
        }
    }
    private static readonly string[] ActivityToolKinds=["record","event","power","workspace","transfer"];
    internal static string ActivityKindCaption(string kind)=>Localization.Text(kind switch{"record"=>"Screen recording","event"=>"Event countdown","power"=>"Power countdown","transfer"=>"Phone transfer","workspace"=>"Restore workspace",_=>"Activity capsule"});
    internal FrameworkElement ActivityPage(ToolPageNavigation? navigation=null,Settings? draft=null,Action? stage=null,Action? refresh=null)
    {
        var settings=draft??App.Settings;
        void Save(){if(stage!=null)stage();else{App.ChangeSettings();RaiseChanged();}}
        void RefreshEditor(){if(refresh!=null)refresh();else if(navigation==null)App.ShowSettings("ActivityCapsules");else navigation.RefreshCurrent();}
        var p=new StackPanel();
        var light=new CheckBox{Content=Localization.Text("Capsule lighting"),IsChecked=settings.CapsuleAmbient};
        UI.Named(light,"Capsule lighting");
        light.Click+=(_,_)=>{settings.CapsuleAmbient=light.IsChecked==true;Save();};
        p.Children.Add(ToolCard(light));
        p.Children.Add(ToolText("Uses background lighting when enabled. The same switch is in Appearance, Glow. Drag the dots on a capsule to move it.",11,true));
        p.Children.Add(ToolButton("Reset capsule positions",()=>{settings.CapsulePositions.Clear();Save();}));
        p.Children.Add(LeftCapsuleEditor(navigation,settings,stage,RefreshEditor));p.Children.Add(ToolText("Activity capsule on the right",14));p.Children.Add(ToolText("The right capsule appears during an event countdown, power countdown, recording, workspace restore or file transfer. It hides when there are no active items.",11,true));p.Children.Add(ToolText("One capsule beside the pet. Click for a compact vertical carousel; scroll up or down to change the front capsule.",11,true));
        p.Children.Add(ToolButton("Set up an event countdown",()=>Navigate(navigation,"tools-event")));
        foreach(var kind in settings.ActivityKindOrder.Where(ActivityToolKinds.Contains).ToArray())
        {
            var row=new DockPanel{Margin=new(0,5,0,5)};var actions=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(actions,Dock.Right);row.Children.Add(actions);
            foreach(int delta in new[]{-1,1}){int direction=delta;var move=ToolButton(delta<0?"↑":"↓",()=>{var order=settings.ActivityKindOrder;int i=order.IndexOf(kind),next=i+direction;if(next<0||next>=order.Count)return;(order[i],order[next])=(order[next],order[i]);Save();RefreshEditor();});move.Width=32;move.MinHeight=28;move.Padding=new(3);UI.Named(move,(delta<0?"Raise priority: ":"Lower priority: ")+ActivityKindCaption(kind));actions.Children.Add(move);}
            var check=new CheckBox{Content=ActivityKindCaption(kind),IsChecked=settings.ActivityEnabledKinds.Contains(kind),VerticalAlignment=VerticalAlignment.Center};UI.Named(check,"Show "+ActivityKindCaption(kind));check.Click+=(_,_)=>{if(check.IsChecked==true){if(!settings.ActivityEnabledKinds.Contains(kind))settings.ActivityEnabledKinds.Add(kind);}else settings.ActivityEnabledKinds.Remove(kind);Save();};row.Children.Add(check);p.Children.Add(ToolCard(row));
        }
        var doubleClick=new ComboBox{ItemsSource=new[]{Localization.Text("Open activity"),Localization.Text("Next activity"),Localization.Text("None")},SelectedIndex=settings.ActivityDoubleClick switch{"Next"=>1,"None"=>2,_=>0},Margin=new(0,3,0,10)};UI.Named(doubleClick,"Activity capsule double click");doubleClick.SelectionChanged+=(_,_)=>{settings.ActivityDoubleClick=new[]{"Open","Next","None"}[Math.Max(0,doubleClick.SelectedIndex)];Save();};
        p.Children.Add(SecondaryRow(navigation!=null,UI.Caption("Double click",11,UI.Muted),doubleClick));
        var active=new ActivityRows(navigation==null?null:activity=>
        {
            if(!navigation.IsCurrent)return;
            string? route=activity.Id switch{"record"=>"tools-record","event-countdown"=>"tools-event","workspace-restore"=>"tools-workspaces","phone-transfer"=>"tools-phone",_=>null};
            if(route==null)activity.Open();else navigation.Navigate(route);
        });p.Children.Add(active.Body);void Refresh()=>active.Update(ActivityRegistry.Ordered(App.Settings));
        p.Loaded+=(_,_)=>{Changed-=Refresh;Changed+=Refresh;Refresh();};p.Unloaded+=(_,_)=>Changed-=Refresh;Refresh();return p;
    }
}
