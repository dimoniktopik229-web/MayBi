using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class MayFinderDesktopIconLayoutsPanel
{
    internal static FrameworkElement Build(App app,Func<DesktopIconLayouts> layouts,CancellationToken token)
    {
        var header=new Expander{Header=Localization.Text("Desktop icon layouts"),Margin=new(0,4,0,4)};
        var panel=new StackPanel{Margin=new(0,3,0,3)};header.Content=panel;
        panel.Children.Add(UI.Caption("Save icon positions for your displays. Applying a preview saves the current layout for undo.",11,MayFinderAppearance.Muted));
        var name=UI.Input("Desktop icon layout name","");name.MaxLength=80;panel.Children.Add(name);
        var list=new ComboBox{DisplayMemberPath=nameof(DesktopIconLayoutSnapshot.Name),Margin=new(0,4,0,4)};
        UI.LocalizedName(list,"Saved desktop icon layouts");panel.Children.Add(list);
        var commands=new WrapPanel();panel.Children.Add(commands);
        var save=Button("Save icon positions",commands);var preview=Button("Preview positions",commands);
        var undo=Button("Preview undo",commands);var delete=Button("Remove saved icon layout",commands);
        var confirmation=new WrapPanel();panel.Children.Add(confirmation);
        var apply=Button("Apply icon positions",confirmation);var confirmDelete=Button("Confirm removal",confirmation);var cancel=Button("Cancel",confirmation);
        var status=UI.Text("",11,MayFinderAppearance.Muted);status.TextWrapping=TextWrapping.Wrap;panel.Children.Add(status);
        var mapLabel=UI.Caption("Current positions · planned positions",10,MayFinderAppearance.Muted);mapLabel.Visibility=Visibility.Collapsed;panel.Children.Add(mapLabel);
        var map=new IconMap{Height=94,Visibility=Visibility.Collapsed};UI.LocalizedName(map,"Icon layout preview");panel.Children.Add(map);
        var rows=new ListBox{MaxHeight=145,Visibility=Visibility.Collapsed};UI.LocalizedName(rows,"Desktop icon placement results");panel.Children.Add(rows);

        bool ready=false,busy=false,refreshing=false;
        string? pendingDelete=null;
        DesktopIconPlan? plan=null;
        DesktopIconLayoutSnapshot? Selected()=>list.SelectedItem as DesktopIconLayoutSnapshot;
        void Update()
        {
            bool active=ready&&!busy&&!token.IsCancellationRequested;
            save.IsEnabled=active;preview.IsEnabled=delete.IsEnabled=active&&Selected()!=null;
            undo.IsEnabled=active&&layouts().Undo!=null;
            apply.Visibility=plan?.CanApply==true?Visibility.Visible:Visibility.Collapsed;
            confirmDelete.Visibility=pendingDelete!=null?Visibility.Visible:Visibility.Collapsed;
            cancel.Visibility=plan!=null||pendingDelete!=null?Visibility.Visible:Visibility.Collapsed;
            apply.IsEnabled=confirmDelete.IsEnabled=cancel.IsEnabled=active;
        }
        void Refresh(string? preferred=null)
        {
            refreshing=true;
            string? id=preferred??Selected()?.Id;
            var entries=layouts().Saved;
            list.ItemsSource=entries;
            list.SelectedItem=entries.FirstOrDefault(item=>item.Id==id)??entries.FirstOrDefault();
            refreshing=false;Update();
        }
        void ClearPreview()
        {
            plan=null;pendingDelete=null;rows.ItemsSource=null;rows.Visibility=map.Visibility=mapLabel.Visibility=Visibility.Collapsed;
            map.ShowPlan(null);Update();
        }
        async Task Run(Func<Task> action)
        {
            if(!ready||busy||token.IsCancellationRequested)return;
            busy=true;Update();
            try{await action();}
            catch(OperationCanceledException) when(token.IsCancellationRequested){}
            catch(Exception error)
            {
                app.Store.Log(error);
                if(!token.IsCancellationRequested)status.Text=Localization.Text("Could not read or apply Windows desktop icon positions.");
            }
            finally{busy=false;Update();}
        }

        header.Expanded+=(_,_)=>
        {
            if(ready)return;
            try{_=layouts();ready=true;Refresh();}
            catch(Exception error){app.Store.Log(error);status.Text=Localization.Text("Could not load saved desktop icon layouts.");}
        };
        list.SelectionChanged+=(_,_)=>{if(!refreshing){ClearPreview();status.Text="";}};
        save.Click+=async(_,_)=>await Run(async()=>
        {
            ClearPreview();
            if(!DesktopIconLayouts.ValidName(name.Text)){status.Text=Localization.Text("Enter a name for the desktop icon layout.");return;}
            var captured=await layouts().Capture(name.Text,token);
            if(token.IsCancellationRequested)return;
            status.Text=captured==null?Localization.Text("Remove a saved layout before adding another."):Localization.Format("Icon positions saved: {0}",captured.Icons.Length);
            Refresh(captured?.Id);
        });
        async Task Preview(bool forUndo)
        {
            ClearPreview();
            var inspected=await layouts().Preview(Selected()?.Id,forUndo,token);
            if(inspected==null||token.IsCancellationRequested)return;
            plan=inspected;
            status.Text=!inspected.Current.Visible?Localization.Text("Show Windows desktop icons before applying positions."):
                inspected.Current.AutoArrange?Localization.Text("Windows auto-arrange is enabled. Disable it in Explorer before applying positions."):
                Localization.Format("Icons to move: {0} · skipped: {1}",inspected.Rows.Count(row=>row.Status==DesktopIconPlanStatus.Move),inspected.Rows.Count(row=>row.Status is not (DesktopIconPlanStatus.Move or DesktopIconPlanStatus.Unchanged)));
            rows.ItemsSource=inspected.Rows.Select(row=>$"{row.Saved.Name} · {Localization.Text(row.Status switch
            {
                DesktopIconPlanStatus.Move=>"Will move",DesktopIconPlanStatus.Unchanged=>"Already in place",DesktopIconPlanStatus.Missing=>"Icon missing",
                DesktopIconPlanStatus.UnavailableDisplay=>"Disconnected display",_=>"Position conflict"
            })}").ToArray();
            rows.Visibility=map.Visibility=mapLabel.Visibility=Visibility.Visible;map.ShowPlan(inspected);Update();
        }
        preview.Click+=async(_,_)=>await Run(()=>Preview(false));
        undo.Click+=async(_,_)=>await Run(()=>Preview(true));
        apply.Click+=async(_,_)=>await Run(async()=>
        {
            if(plan is not {CanApply:true} approved)return;
            ClearPreview();
            var result=await layouts().Apply(approved,token);
            if(token.IsCancellationRequested)return;
            status.Text=result.Stale?Localization.Text("Desktop icons changed. Preview the layout again."):
                Localization.Format("Positions confirmed: {0} of {1} · other items changed: {2}",result.Confirmed,result.Requested,result.OtherMoved);
        });
        delete.Click+=(_,_)=>
        {
            if(busy||Selected() is not {} selection)return;
            ClearPreview();pendingDelete=selection.Id;
            status.Text=Localization.Format("Remove the saved layout {0}? Desktop icons stay in place.",selection.Name);Update();
        };
        confirmDelete.Click+=async(_,_)=>await Run(async()=>
        {
            if(pendingDelete is not {} id)return;
            ClearPreview();
            if(await layouts().Remove(id,token)&&!token.IsCancellationRequested)status.Text=Localization.Text("Saved icon layout removed.");
            if(!token.IsCancellationRequested)Refresh();
        });
        cancel.Click+=(_,_)=>{ClearPreview();status.Text="";};
        Update();return header;
    }

    private static Button Button(string caption,Panel holder)
    {
        var button=new Button{Content=Localization.Text(caption),Margin=new(0,2,4,2)};
        UI.LocalizedName(button,caption);Motion.Button(button);holder.Children.Add(button);return button;
    }

    private sealed class IconMap:FrameworkElement
    {
        private DesktopIconPlan? plan;
        internal void ShowPlan(DesktopIconPlan? value){plan=value;InvalidateVisual();}
        protected override void OnRender(DrawingContext drawing)
        {
            base.OnRender(drawing);
            if(plan is not {} preview||preview.Current.Displays.Length==0||ActualWidth<20||ActualHeight<15)return;
            var union=preview.Current.Displays.Select(monitor=>monitor.Bounds).Aggregate(Rect.Union);
            if(union.IsEmpty||union.Width<=0||union.Height<=0)return;
            double half=(ActualWidth-8)/2,scale=Math.Min((half-4)/union.Width,(ActualHeight-4)/union.Height);
            var positions=preview.Rows.Where(row=>row.Status==DesktopIconPlanStatus.Move).ToDictionary(row=>row.Saved.Key,StringComparer.OrdinalIgnoreCase);
            var pen=new Pen(MayFinderAppearance.Line,1);
            for(int pane=0;pane<2;pane++)
            {
                double offset=pane*(half+8)+(half-union.Width*scale)/2,y=(ActualHeight-union.Height*scale)/2;
                Point Map(Point point)=>new(offset+(point.X-union.X)*scale,y+(point.Y-union.Y)*scale);
                foreach(var screen in preview.Current.Displays)
                    drawing.DrawRoundedRectangle(MayFinderAppearance.Surface,pen,new Rect(Map(screen.Bounds.TopLeft),new Size(screen.Bounds.Width*scale,screen.Bounds.Height*scale)),3,3);
                foreach(var icon in preview.Current.Icons)
                {
                    bool moving=positions.TryGetValue(icon.Key,out var target);
                    var point=pane==1&&moving?target!.Target:icon.Position;
                    drawing.DrawEllipse(moving?MayFinderAppearance.Ink:MayFinderAppearance.Muted,null,Map(point),moving?2.8:1.6,moving?2.8:1.6);
                }
            }
        }
    }
}
