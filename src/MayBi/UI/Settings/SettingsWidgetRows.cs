using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private const string WidgetRowData="MayBi.WidgetRow";
    // The blocks the plus chips offer; the rest are added in the first step of the builder.
    private static readonly string[] WidgetRowChips=["cpu","ram","gpu","network","upload","disk","battery","weather","uptime"];

    private static string WidgetRowName(string id)=>Localization.Text(id switch
    {
        "cpu"=>"Processor¦rows","ram"=>"Memory¦rows","gpu"=>"Graphics card¦rows","network"=>"Download¦rows","upload"=>"Upload¦rows",
        "disk"=>"Disk¦rows","battery"=>"Battery¦rows","weather"=>"Weather¦rows","uptime"=>"Uptime¦rows",
        _=>CustomWidgetCatalog.Blocks.First(block=>block.Id==id).Caption
    });

    // Mockup mk34-19-rows: the rows of one large widget, dragged into order, removed by the cross and added by the plus.
    private Border WidgetRows(Settings settings,CustomWidgetDefinition widget,Action<string> changed)
    {
        void Move(string id,int target)
        {
            int from=widget.Blocks.IndexOf(id);
            if(from<0||target<0||target>=widget.Blocks.Count||from==target)return;
            widget.Blocks.RemoveAt(from);widget.Blocks.Insert(target,id);changed("widget-row:"+id);
        }
        var list=new StackPanel();
        foreach(string id in widget.Blocks.ToArray())
        {
            int index=widget.Blocks.IndexOf(id);
            string name=WidgetRowName(id);
            var line=new DockPanel();
            // The handle and the cross are bare marks, without a button plate.
            static void Bare(Button button){button.Background=Brushes.Transparent;button.BorderThickness=new(0);MayFinderAppearance.Preserve(button);}
            var remove=BuilderIconButton("x","Remove",()=>{if(widget.Blocks.Count>1){widget.Blocks.Remove(id);changed("");}});
            Bare(remove);remove.IsEnabled=widget.Blocks.Count>1;remove.Margin=new(10,0,0,0);
            AutomationProperties.SetAutomationId(remove,"widget-row-remove:"+id);
            AutomationProperties.SetName(remove,Localization.Format("Remove {0}¦rows",name));
            DockPanel.SetDock(remove,Dock.Right);line.Children.Add(remove);
            // Lists and long sample text stay in the picture; a row shows one short reading.
            string reading=CustomWidgetBuilderPreview.SampleText(settings,id);
            if(!CustomWidgetCatalog.IsHero(id)&&!reading.Contains('\n'))
            {
                var value=UI.Text(reading,13,SettingsTheme.Quiet);value.VerticalAlignment=VerticalAlignment.Center;
                DockPanel.SetDock(value,Dock.Right);line.Children.Add(value);
            }
            // The handle also takes the keyboard: the up and down arrows move the row.
            var grip=BuilderIconButton("widget-grip","Drag to reorder blocks.",()=>{});
            Bare(grip);grip.Cursor=Cursors.SizeNS;grip.Content=Icons.Create("widget-grip",19,SettingsTheme.Bone);grip.Margin=new(0,0,10,0);
            AutomationProperties.SetAutomationId(grip,"widget-row:"+id);
            AutomationProperties.SetName(grip,Localization.Format("Move {0}¦rows",name));
            grip.PreviewKeyDown+=(_,e)=>
            {
                if(e.Key is not (Key.Up or Key.Down))return;
                e.Handled=true;Move(id,index+(e.Key==Key.Up?-1:1));
            };
            Point? start=null;
            grip.PreviewMouseLeftButtonDown+=(_,e)=>start=e.GetPosition(grip);
            grip.PreviewMouseMove+=(_,e)=>
            {
                if(start is not Point point||e.LeftButton!=MouseButtonState.Pressed||(point-e.GetPosition(grip)).Length<SystemParameters.MinimumVerticalDragDistance)return;
                start=null;DragDrop.DoDragDrop(grip,new DataObject(WidgetRowData,id),DragDropEffects.Move);
            };
            DockPanel.SetDock(grip,Dock.Left);line.Children.Add(grip);
            var title=UI.Text(name,13.5,SettingsTheme.Bone);title.FontWeight=FontWeights.SemiBold;title.VerticalAlignment=VerticalAlignment.Center;
            line.Children.Add(title);
            var box=new Border{Child=line,Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),CornerRadius=new(12),
                Padding=new(10,6,10,6),Margin=new(0,0,0,8),AllowDrop=true};
            box.DragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent(WidgetRowData)?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;};
            box.Drop+=(_,e)=>{if(e.Data.GetData(WidgetRowData) is string from)Move(from,index);e.Handled=true;};
            list.Children.Add(box);
        }
        var chips=new WrapPanel();
        foreach(string id in WidgetRowChips.Where(id=>!widget.Blocks.Contains(id)))
        {
            var add=PagePill(Localization.Format("+ {0}¦rows",WidgetRowName(id)),()=>{if(widget.Blocks.Count<4){widget.Blocks.Add(id);changed("widget-row:"+id);}});
            add.IsEnabled=widget.Blocks.Count<4;add.Margin=new(0,0,6,6);add.FontSize=12;add.Padding=new(9,4,9,4);add.MinHeight=0;add.MinWidth=0;
            AutomationProperties.SetAutomationId(add,"widget-row-add:"+id);
            chips.Children.Add(add);
        }
        list.Children.Add(chips);
        if(widget.Blocks.Count>=4)list.Children.Add(UI.Caption("A widget holds up to four rows.¦rows",12,SettingsTheme.Quiet));

        var sides=new Grid();
        sides.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});sides.ColumnDefinitions.Add(new(){Width=new GridLength(16)});
        sides.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});
        var picture=WidgetPicture(settings,widget,232);picture.VerticalAlignment=VerticalAlignment.Top;
        Grid.SetColumn(list,2);sides.Children.Add(picture);sides.Children.Add(list);
        sides.Margin=new(RowTextInset,12,0,2);
        var head=RowHeading(RowBadge("Widget rows¦builder"),RowTitle(Localization.Format("Rows of the “{0}” widget",BuilderWidgetName(widget))),
            "Drag to change the order. The cross removes, the plus adds.¦rows");
        return CardRow(new StackPanel{Children={head,sides}});
    }
}
