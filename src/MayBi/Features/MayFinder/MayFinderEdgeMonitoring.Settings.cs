using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal sealed partial class MayFinderEdgeMonitoring
{
    private ContextMenu? pinMenu;
    private string menuPinId="";
    private void AttachPinMenu(Pin pin)
    {
        // A placeholder enables both the mouse gesture and the keyboard menu key.
        pin.Button.ContextMenu=new ContextMenu();
        pin.Button.ContextMenuOpening+=(_,e)=>{e.Handled=true;ShowPinMenu(pin);};
    }
    private void ClosePinMenu()
    {
        var menu=pinMenu;pinMenu=null;menuPinId="";if(menu!=null)menu.IsOpen=false;
    }
    private void ShowPinMenu(Pin pin)
    {
        ClosePinMenu();CancelDrag();
        var menu=new ContextMenu{PlacementTarget=pin.Button,Background=MayFinderAppearance.Surface,Foreground=MayFinderAppearance.Ink,BorderBrush=MayFinderAppearance.Line};
        pinMenu=menu;menuPinId=pin.Id;
        MenuItem Item(string caption,Action action)
        {
            var item=new MenuItem{Header=Localization.Text(caption)};
            item.Click+=(_,_)=>{ClosePinMenu();action();};menu.Items.Add(item);return item;
        }
        void Toggle(string caption,bool selected,Action<bool> change)
        {
            var item=new MenuItem{Header=Localization.Text(caption),IsCheckable=true,IsChecked=selected};
            item.Click+=(_,_)=>{ClosePinMenu();change(item.IsChecked);app.ChangeSettings();};menu.Items.Add(item);
        }
        Item("Open details",()=>navigate("widget-"+pin.Id,pin.Button));
        var sizeMenu=new MenuItem{Header=Localization.Text("Widget size")};
        double current=MayFinderMonitoringPlacement.Scale(app.Settings,pin.Id);
        foreach(double scale in new[]{.75,1,1.25,1.5,1.8})
        {
            double selectedScale=scale;
            var choice=new MenuItem{Header=(scale*100).ToString("0",CultureInfo.CurrentCulture)+"%",IsCheckable=true,IsChecked=Math.Abs(current-scale)<.001};
            choice.Click+=(_,_)=>{ClosePinMenu();app.Settings.MayFinderMonitoringScaleOverrides[pin.Id]=selectedScale;app.ChangeSettings();};sizeMenu.Items.Add(choice);
        }
        menu.Items.Add(sizeMenu);
        var visual=MonitoringWidgetAppearance.Get(app.Settings,pin.Id);
        void Choices(string label,string[] ids,string selected,Action<MonitoringWidgetAppearance,string> change,bool caption=true)
        {var sub=new MenuItem{Header=Localization.Text(label)};foreach(var id in ids){string value=id;var choice=new MenuItem{Header=Localization.Text(caption?WidgetPresentation.ChoiceCaption(id):id),IsCheckable=true,IsChecked=selected==id};choice.Click+=(_,_)=>{ClosePinMenu();change(MonitoringWidgetAppearance.Edit(app.Settings,pin.Id),value);app.ChangeSettings();};sub.Items.Add(choice);}menu.Items.Add(sub);}
        if(pin.Id!="network")
        {
            Choices("Meter style",WidgetPresentation.Meters,visual.Meter,(appearance,id)=>appearance.Meter=id);
            Choices("Widget tint",["Default",..CustomWidgetCatalog.Tints],visual.Tint,(appearance,id)=>appearance.Tint=id,false);
            Toggle("Show metric value",visual.ShowValue,value=>MonitoringWidgetAppearance.Edit(app.Settings,pin.Id).ShowValue=value);
        }
        Choices("Widget visibility",["Always","Desktop","Hover"],visual.ShowWhen,(appearance,id)=>appearance.ShowWhen=id);
        Toggle("Allow moving this widget",MayFinderMonitoringPlacement.MoveEnabled(app.Settings,pin.Id),value=>app.Settings.MayFinderMonitoringMoveOverrides[pin.Id]=value);
        Toggle("Snap this widget to grid",MayFinderMonitoringPlacement.SnapToGrid(app.Settings,pin.Id),value=>app.Settings.MayFinderMonitoringSnapOverrides[pin.Id]=value);
        Toggle("Auto-hide this widget",MayFinderMonitoringPlacement.AutoHide(app.Settings,pin.Id),value=>app.Settings.MayFinderMonitoringAutoHideOverrides[pin.Id]=value);
        menu.Items.Add(new Separator());
        Item("Reset this widget's size",()=>{MayFinderMonitoringPlacement.ResetSize(app.Settings,pin.Id);app.ChangeSettings();}).IsEnabled=app.Settings.MayFinderMonitoringScaleOverrides.ContainsKey(pin.Id);
        Item("Return this widget to the corner",()=>{MayFinderMonitoringPlacement.ResetPosition(app.Settings,pin.Id);app.ChangeSettings();}).IsEnabled=app.Settings.MayFinderMonitoringPositions.ContainsKey(pin.Id);
        menu.Items.Add(new Separator());
        Item("Monitoring settings",()=>app.ShowSettings("MayFinder"));
        menu.Closed+=(_,_)=>{if(ReferenceEquals(pinMenu,menu)){pinMenu=null;menuPinId="";}QueueRefresh();};
        menu.IsOpen=true;visibility.Request();
    }
}
