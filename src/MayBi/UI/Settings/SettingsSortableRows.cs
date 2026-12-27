using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// Rows of a card that the person puts in their own order: by the grip with the mouse, or with Alt and the arrows.
public sealed partial class SettingsWindow
{
    private sealed record SortableRow(string Id,Border Row,Button Grip);

    private Button RowGrip(string name)
    {
        var grip=UI.Button(Localization.Text("Drag to reorder ")+Localization.Text(name),()=>{});
        grip.Content="⠿";grip.FontSize=17;grip.Width=24;grip.Padding=new(0);grip.Margin=new(0,0,12,0);
        grip.Background=Brushes.Transparent;grip.BorderThickness=new(0);grip.Foreground=SettingsTheme.Quiet;grip.Cursor=Cursors.SizeNS;
        grip.ToolTip=Localization.Text("Drag to reorder · Alt+↑ / Alt+↓ with keyboard");
        return grip;
    }

    private static StackPanel WithGrip(Button grip,FrameworkElement control)
    {
        grip.VerticalAlignment=control.VerticalAlignment=VerticalAlignment.Center;
        return new StackPanel{Orientation=Orientation.Horizontal,Children={grip,control}};
    }

    private StackPanel SortableRows(string scope,IEnumerable<SortableRow> source,Action<string[]> store)
    {
        var rows=source.ToList();
        var list=new StackPanel();
        string format="MayBi.Rows."+scope;
        void Lines()
        {
            for(int i=0;i<rows.Count;i++)
                if(rows[i].Row.Child is Grid body)foreach(var line in body.Children.OfType<Border>().Where(part=>ReferenceEquals(part.Tag,RowLine)))
                    line.Visibility=i==rows.Count-1?Visibility.Collapsed:Visibility.Visible;
        }
        void Move(SortableRow row,int position)
        {
            int old=rows.IndexOf(row);position=Math.Clamp(position,0,rows.Count-1);
            if(old<0||old==position)return;
            rows.RemoveAt(old);rows.Insert(position,row);
            list.Children.Remove(row.Row);list.Children.Insert(position,row.Row);
            Lines();store(rows.Select(item=>item.Id).ToArray());Save();
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>row.Grip.Focus());
        }
        foreach(var item in rows.ToArray())
        {
            var row=item;var card=row.Row;var grip=row.Grip;
            card.AllowDrop=true;list.Children.Add(card);
            Point start=default;
            grip.PreviewMouseLeftButtonDown+=(_,e)=>start=e.GetPosition(grip);
            grip.PreviewMouseMove+=(_,e)=>
            {
                if(e.LeftButton!=MouseButtonState.Pressed||(e.GetPosition(grip)-start).Length<SystemParameters.MinimumVerticalDragDistance)return;
                card.Opacity=.45;
                try{DragDrop.DoDragDrop(grip,new DataObject(format,row.Id),DragDropEffects.Move);}
                finally{card.Opacity=1;}
            };
            card.DragOver+=(_,e)=>
            {
                bool ours=e.Data.GetDataPresent(format);
                e.Effects=ours?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;
                if(ours)card.Background=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#1CF2A07C");
            };
            card.DragLeave+=(_,_)=>card.Background=Brushes.Transparent;
            card.Drop+=(_,e)=>
            {
                card.Background=Brushes.Transparent;
                if(e.Data.GetData(format) is not string id||rows.Find(other=>other.Id==id) is not {} dragged)return;
                int index=rows.IndexOf(row)+(e.GetPosition(card).Y>card.ActualHeight/2?1:0);
                if(rows.IndexOf(dragged)<index)index--;
                Move(dragged,index);e.Handled=true;
            };
            grip.PreviewKeyDown+=(_,e)=>
            {
                var key=e.Key==Key.System?e.SystemKey:e.Key;
                if(Keyboard.Modifiers!=ModifierKeys.Alt||key is not (Key.Up or Key.Down))return;
                Move(row,rows.IndexOf(row)+(key==Key.Up?-1:1));e.Handled=true;
            };
        }
        Lines();
        return list;
    }
}
