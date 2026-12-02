using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    internal static readonly RoutedCommand WidgetOrderMoveUp=new();
    internal static readonly RoutedCommand WidgetOrderMoveDown=new();
    internal const string WidgetOrderPrefix="widget-order:";

    private FrameworkElement WidgetOrder(List<WidgetSetting> items,string scope,Action? changed=null)
    {
        var list=new StackPanel();
        string format="MayBi.Order."+scope;
        List<WidgetSetting> Live()=>scope switch
        {
            "widgets"=>Draft.Widgets,"hover"=>Draft.HoverViews,"quick-access"=>Draft.QuickAccessTiles,
            _=>throw new ArgumentException("Unknown widget order scope",nameof(scope))
        };
        var rows=new Dictionary<string,(Border Card,Button Grip)>(StringComparer.Ordinal);

        void MoveTo(string id,int index)
        {
            var currentItems=Live();
            int old=currentItems.FindIndex(item=>item.Id==id);
            if(old<0)return;
            int position=Math.Clamp(index,0,currentItems.Count-1);
            if(old==position)return;
            var item=currentItems[old];
            currentItems.RemoveAt(old);
            currentItems.Insert(position,item);

            var (card,grip)=rows[id];
            FrameworkElement row=card;
            while(row.Parent is FrameworkElement parent&&!ReferenceEquals(parent,list))row=parent;
            list.Children.Remove(row);
            list.Children.Insert(position,row);
            Save();
            changed?.Invoke();
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>grip.Focus());
        }

        foreach(var item in items)
        {
            string id=item.Id;
            var tile=scope=="quick-access"?QuickAccessCatalog.Find(id):null;
            string title=tile?.Title??Settings.Names.GetValueOrDefault(id)??id;
            string displayName=Localization.Text(title);
            string identity=WidgetOrderPrefix+scope+":"+id;
            var row=new DockPanel();
            var grip=UI.Button(Localization.Text("Drag to reorder ")+displayName,()=>{});
            grip.Content="⠿";
            grip.FontSize=17;
            grip.Width=24;
            grip.Padding=new(0);
            grip.Background=Brushes.Transparent;
            grip.BorderThickness=new(0);
            grip.Foreground=SettingsTheme.Quiet;
            grip.Cursor=Cursors.SizeNS;
            grip.Margin=new(0,0,6,0);
            DockPanel.SetDock(grip,Dock.Left);
            row.Children.Add(grip);

            string symbol=tile==null?WidgetOrderGlyph(id):FunctionIconCatalog.Resolve(Draft,id,FunctionIconCatalog.Default(tile));
            var enabled=new CheckBox
            {
                IsChecked=item.Enabled,Style=(Style)FindResource("SettingsSwitch"),
                VerticalAlignment=VerticalAlignment.Center,Margin=new(8,0,0,0),Tag=symbol
            };
            UI.Named(enabled,Localization.Text("Enable ")+displayName);
            AutomationProperties.SetAutomationId(enabled,identity);
            enabled.Click+=(_,_)=>
            {
                var live=Live().FirstOrDefault(current=>current.Id==id);
                if(live==null)return;
                live.Enabled=enabled.IsChecked==true;
                Save();
                changed?.Invoke();
            };
            DockPanel.SetDock(enabled,Dock.Right);
            row.Children.Add(enabled);

            var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            labels.Children.Add(UI.Text(displayName,12,SettingsTheme.Bone));
            string help=SettingDescription(title);
            if(help.Length>0)
            {
                var hint=UI.Caption(help,11,SettingsTheme.Quiet);
                hint.Margin=new(0,2,0,0);
                labels.Children.Add(hint);
            }
            row.Children.Add(labels);
            var card=new Border{Tag=identity,Child=row,Padding=new(0,2,3,2),Background=Brushes.Transparent,AllowDrop=true};
            list.Children.Add(card);
            rows.Add(id,(card,grip));

            Point start=default;
            grip.PreviewMouseLeftButtonDown+=(_,e)=>start=e.GetPosition(grip);
            grip.PreviewMouseMove+=(_,e)=>
            {
                if(e.LeftButton!=MouseButtonState.Pressed||(e.GetPosition(grip)-start).Length<SystemParameters.MinimumVerticalDragDistance)return;
                card.Opacity=.45;
                try{DragDrop.DoDragDrop(grip,new DataObject(format,item),DragDropEffects.Move);}
                finally{card.Opacity=1;}
            };
            card.DragOver+=(_,e)=>
            {
                if(!e.Data.GetDataPresent(format)){e.Effects=DragDropEffects.None;return;}
                e.Effects=DragDropEffects.Move;
                card.Background=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#2899B7D0");
                double edge=e.GetPosition(settingsScroll).Y;
                if(edge<40)settingsScroll.LineUp();
                else if(edge>settingsScroll.ActualHeight-40)settingsScroll.LineDown();
                e.Handled=true;
            };
            card.DragLeave+=(_,_)=>card.Background=Brushes.Transparent;
            card.Drop+=(_,e)=>
            {
                card.Background=Brushes.Transparent;
                if(e.Data.GetData(format) is not WidgetSetting dragged)return;
                var currentItems=Live();
                int index=currentItems.FindIndex(current=>current.Id==id)+(e.GetPosition(card).Y>card.ActualHeight/2?1:0);
                if(currentItems.FindIndex(current=>current.Id==dragged.Id)<index)index--;
                MoveTo(dragged.Id,index);
                e.Handled=true;
            };
            grip.CommandBindings.Add(new CommandBinding(WidgetOrderMoveUp,(_,e)=>
            {
                MoveTo(id,Live().FindIndex(current=>current.Id==id)-1);
                e.Handled=true;
            }));
            grip.CommandBindings.Add(new CommandBinding(WidgetOrderMoveDown,(_,e)=>
            {
                MoveTo(id,Live().FindIndex(current=>current.Id==id)+1);
                e.Handled=true;
            }));
            grip.PreviewKeyDown+=(_,e)=>
            {
                var key=e.Key==Key.System?e.SystemKey:e.Key;
                if(Keyboard.Modifiers!=ModifierKeys.Alt||key is not (Key.Up or Key.Down))return;
                (key==Key.Up?WidgetOrderMoveUp:WidgetOrderMoveDown).Execute(null,grip);
                e.Handled=true;
            };
            grip.ToolTip=Localization.Text("Drag to reorder · Alt+↑ / Alt+↓ with keyboard");
        }
        return list;
    }

    private static string WidgetOrderGlyph(string id)=>id switch
    {
        "media"=>"music-outline","timer"=>"timer","focus"=>"focus","stopwatch"=>"nav-focus",
        "clock"=>"clock","system"=>"nav-status","shortcuts"=>"arrow","tools"=>"nav-tools",
        "files"=>"folder","clips"=>"clipboard","tasks"=>"settings-taskCheck","awake"=>"settings-noSleep",
        "links"=>"settings-cleanLink","voice"=>"mic","power"=>"settings-powerMode","quick-access"=>"nav-launch",
        _=>id
    };
}
