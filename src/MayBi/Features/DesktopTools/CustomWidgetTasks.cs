using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// To-do block: the open tasks from MayBi, ticked off right on the desktop.
internal sealed partial class CustomWidgetCard
{
    internal const int ShownTasks=5;

    // One "id<TAB>text" line per open task, so the card only redraws on a real change.
    internal static string TaskLines(IEnumerable<TaskItem> tasks)=>string.Join("\n",tasks.Where(t=>!t.Done).Take(ShownTasks)
        .Select(t=>t.Id+"\t"+t.Text.Replace('\t',' ').Replace('\r',' ').Replace('\n',' ')));

    private void AddTasks()
    {
        var list=new StackPanel();
        var more=Button("Open tasks",command==null?null:()=>command("tasks-open"));
        more.Content=Localization.Text("Open tasks");more.FontSize=11;more.Background=Brushes.Transparent;more.BorderBrush=Brushes.Transparent;
        more.Foreground=palette.Muted;more.HorizontalAlignment=HorizontalAlignment.Left;more.Margin=new(-4,2,0,0);MayFinderAppearance.Preserve(more);
        Details.Children.Add(new StackPanel{Margin=new(4,2,4,6),Children={list,more}});
        string? drawn=null;
        heroes.Add(text=>
        {
            string next=text("tasks");
            if(next==drawn)return;
            drawn=next;list.Children.Clear();
            foreach(var line in next.Split('\n',StringSplitOptions.RemoveEmptyEntries))
            {
                int cut=line.IndexOf('\t');
                if(cut<0)continue;
                string id=line[..cut],title=line[(cut+1)..];
                var ring=new Border{Width=14,Height=14,CornerRadius=new(7),BorderBrush=WidgetPresentation.Tint(definition.Tint,palette.Light),BorderThickness=new(1.4),VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,9,0)};
                var label=UI.Text(title,12,palette.Ink);label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;label.VerticalAlignment=VerticalAlignment.Center;
                var row=new DockPanel();DockPanel.SetDock(ring,Dock.Left);row.Children.Add(ring);row.Children.Add(label);
                var button=Button("Complete task",command==null?null:()=>command("task:"+id));
                button.Content=row;button.ToolTip=title;button.Background=Brushes.Transparent;button.BorderBrush=Brushes.Transparent;
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.HorizontalAlignment=HorizontalAlignment.Stretch;
                button.MinHeight=26;button.Padding=new(2,2,2,2);button.Margin=new(0);MayFinderAppearance.Preserve(button);
                System.Windows.Automation.AutomationProperties.SetName(button,Localization.Text("Complete task")+": "+title);
                list.Children.Add(button);
            }
            if(list.Children.Count==0){var empty=UI.Caption("All done.",11.5,palette.Muted);empty.Margin=new(2,2,0,4);list.Children.Add(empty);}
        });
    }
}
