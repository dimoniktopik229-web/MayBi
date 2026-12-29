using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace MayBi;

public sealed record DailyPlanItem(string Id,string Text,bool Done);

public sealed class DailyPlanDocument
{
    public DateOnly Day {get;set;}
    public int ChangeHour {get;set;}
    public List<DailyPlanItem> Today {get;set;}=[];
    public List<DailyPlanItem> ToCarry {get;set;}=[];

    internal void Normalize()
    {
        ChangeHour=Math.Clamp(ChangeHour,0,23);
        static IEnumerable<DailyPlanItem> Valid(IEnumerable<DailyPlanItem>? rows)=>(rows??[])
            .Where(item=>item!=null&&!string.IsNullOrEmpty(item.Id)&&!string.IsNullOrWhiteSpace(item.Text)).DistinctBy(item=>item.Id).Take(3);
        Today=Valid(Today).ToList();ToCarry=Valid(ToCarry).Where(item=>!item.Done&&!Today.Any(today=>today.Id==item.Id)).ToList();
    }
    // An entry follows the task it was made from: its text and whether it is done now. The entry of a deleted task
    // stays in today's plan as a line of its own, but nothing offers to carry it over to another day.
    internal bool Sync(IEnumerable<TaskItem> tasks)
    {
        var known=tasks.DistinctBy(task=>task.Id).ToDictionary(task=>task.Id);
        DailyPlanItem Current(DailyPlanItem item)=>known.TryGetValue(item.Id,out var task)?item with{Text=task.Text,Done=task.Done}:item;
        var today=Today.Select(Current).ToList();
        var carry=ToCarry.Where(item=>known.ContainsKey(item.Id)).Select(Current).Where(item=>!item.Done).ToList();
        if(today.SequenceEqual(Today)&&carry.SequenceEqual(ToCarry))return false;
        Today=today;ToCarry=carry;return true;
    }
    // Tasks that could not be read are not deleted ones: then only the day moves on.
    internal bool Follow(ProductivityService service,DateTime local)
    {
        var tasks=service.TasksKnown?service.Tasks:null;
        return (tasks!=null&&Sync(tasks))|Advance(local,tasks);
    }
    internal bool Advance(DateTime local,IReadOnlyCollection<TaskItem>? tasks=null)
    {
        var next=DateOnly.FromDateTime(local.AddHours(-ChangeHour));
        if(next<=Day)return false;
        if(tasks!=null)Sync(tasks);
        // Preserve explicit carry choices until a newer day has unfinished items.
        var unfinished=Today.Where(item=>!item.Done&&(tasks==null||tasks.Any(task=>task.Id==item.Id))).ToList();
        if(unfinished.Count>0)ToCarry=unfinished;
        Today=[];Day=next;return true;
    }
    internal bool Add(DailyPlanItem item)
    {
        if(Today.Count>=3||Today.Any(today=>today.Id==item.Id))return false;
        Today.Add(item);ToCarry.RemoveAll(row=>row.Id==item.Id);return true;
    }
}

internal sealed partial class MayBiTools
{
    private FrameworkElement DailyPlanPage()
    {
        const string dragFormat="MayBi.DailyPlanTaskId";
        const string storeKey="daily-plan";
        var plan=App.Store.Load<DailyPlanDocument>(storeKey);plan.Normalize();
        var content=new StackPanel();var date=UI.Text("",14);content.Children.Add(date);
        var cards=new StackPanel();
        var drop=new Border{AllowDrop=true,Child=cards,CornerRadius=new(10),Padding=new(9),Margin=new(0,5,0,7),
            BorderThickness=new(1),BorderBrush=MayFinderAppearance.Line,Background=MayFinderAppearance.Tile};
        content.Children.Add(drop);
        var status=UI.Text("",11,UI.Muted);Accessibility.Live(status);
        var available=new ListBox{MaxHeight=116,DisplayMemberPath=nameof(TaskItem.Text),Margin=new(0,4,0,6)};
        UI.LocalizedName(available,"Tasks to add to today");
        var yesterday=new StackPanel{Margin=new(0,6,0,8)};content.Children.Add(yesterday);
        content.Children.Add(UI.Caption("Choose or drag up to three tasks",11,UI.Muted));content.Children.Add(available);
        content.Children.Add(UI.CaptionButton("Add selected task to today",()=>{if(available.SelectedItem is TaskItem item)Add(item);}));
        var dayChange=new ComboBox{ItemsSource=Enumerable.Range(0,24).Select(h=>new TimeOnly(h,0).ToString("HH:mm",Localization.DisplayCulture)).ToArray(),
            SelectedIndex=plan.ChangeHour,Margin=new(0,6,0,5)};
        UI.LocalizedName(dayChange,"Start of the planning day");
        content.Children.Add(UI.Caption("Start of the planning day",11,UI.Muted));content.Children.Add(dayChange);content.Children.Add(status);

        void Save()
        {
            try{App.Store.Save(storeKey,plan);status.Text="";}
            catch(Exception ex){App.Store.Log(ex);status.Text=Localization.Text("Could not save today's plan.");}
        }
        (string Id,string Text)[] offered=[];
        TaskItem[] Offer()=>App.Productivity.Tasks.Where(task=>!task.Done&&!plan.Today.Any(item=>item.Id==task.Id)).ToArray();
        // A task may be finished, renamed or deleted on the island, in a widget or here; the plan's own changes find nothing left to do.
        void Refresh()
        {
            bool changed=plan.Follow(App.Productivity,DateTime.Now);
            if(changed)Save();
            if(changed||!Offer().Select(task=>(task.Id,task.Text)).SequenceEqual(offered))Draw();
        }
        void Draw()
        {
            date.Text=plan.Day.ToString("dddd, d MMMM",Localization.DisplayCulture);
            cards.Children.Clear();
            if(plan.Today.Count==0)cards.Children.Add(UI.Caption("Drop a task here or select one below.",12,UI.Muted));
            foreach(var item in plan.Today)
            {
                var row=new DockPanel{Margin=new(0,0,0,4)};
                var remove=UI.CaptionButton("Remove from today",()=>{plan.Today.RemoveAll(task=>task.Id==item.Id);Save();Draw();});
                DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);
                var text=UI.Text(item.Text,12);if(item.Done)text.TextDecorations=TextDecorations.Strikethrough;
                var done=new CheckBox{IsChecked=item.Done,Content=text,VerticalAlignment=VerticalAlignment.Center};
                System.Windows.Automation.AutomationProperties.SetName(done,item.Text);
                done.Click+=(_,_)=>
                {
                    int index=plan.Today.FindIndex(task=>task.Id==item.Id);
                    if(index<0)return;
                    bool complete=done.IsChecked==true;
                    plan.Today[index]=item with{Done=complete};
                    App.Productivity.SetTaskDone(item.Id,complete);
                    text.TextDecorations=complete?TextDecorations.Strikethrough:null;Save();
                };
                row.Children.Add(done);cards.Children.Add(row);
            }
            yesterday.Children.Clear();
            if(plan.ToCarry.Count>0)
            {
                yesterday.Children.Add(UI.Caption("Unfinished from a previous day",11,UI.Muted));
                foreach(var item in plan.ToCarry)
                {
                    var row=new DockPanel();
                    var carry=UI.CaptionButton("Move to today",()=>{if(plan.Add(item)){Save();Draw();}else Full();});
                    DockPanel.SetDock(carry,Dock.Right);row.Children.Add(carry);row.Children.Add(UI.Text(item.Text,12));yesterday.Children.Add(row);
                }
                yesterday.Children.Add(UI.CaptionButton("Dismiss previous plan",()=>{plan.ToCarry.Clear();Save();Draw();}));
            }
            var chosen=(available.SelectedItem as TaskItem)?.Id;var tasks=Offer();offered=tasks.Select(task=>(task.Id,task.Text)).ToArray();
            available.ItemsSource=tasks;available.SelectedItem=tasks.FirstOrDefault(task=>task.Id==chosen);
        }
        void Full()=>status.Text=Localization.Text("Today's plan has three items. Remove one to add another.");
        void Add(TaskItem task)
        {
            if(plan.Add(new(task.Id,task.Text,task.Done))){Save();Draw();}else Full();
        }
        Point? press=null;
        available.PreviewMouseLeftButtonDown+=(_,e)=>press=e.GetPosition(available);
        available.PreviewMouseLeftButtonUp+=(_,_)=>press=null;
        available.PreviewMouseMove+=(_,e)=>
        {
            if(press is not Point at||e.LeftButton!=MouseButtonState.Pressed||available.SelectedItem is not TaskItem task)return;
            var moved=e.GetPosition(available)-at;
            if(Math.Abs(moved.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(moved.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            press=null;DragDrop.DoDragDrop(available,new DataObject(dragFormat,task.Id),DragDropEffects.Copy);
        };
        drop.DragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent(dragFormat)&&plan.Today.Count<3?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
        drop.Drop+=(_,e)=>
        {
            if(e.Data.GetData(dragFormat) is string id&&App.Productivity.Tasks.FirstOrDefault(task=>task.Id==id) is TaskItem task)Add(task);
            e.Handled=true;
        };
        var clock=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(30)};
        clock.Tick+=(_,_)=>Refresh();
        content.Loaded+=(_,_)=>{App.Productivity.Changed-=Refresh;App.Productivity.Changed+=Refresh;Refresh();clock.Start();};
        content.Unloaded+=(_,_)=>{App.Productivity.Changed-=Refresh;clock.Stop();};
        dayChange.SelectionChanged+=(_,_)=>{if(dayChange.SelectedIndex<0)return;plan.ChangeHour=dayChange.SelectedIndex;Refresh();Save();};
        Refresh();Draw();return content;
    }
}
