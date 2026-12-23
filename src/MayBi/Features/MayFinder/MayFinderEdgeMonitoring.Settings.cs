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
    internal ContextMenu DiagnosticOpenPinMenu(string id)
    {
        if(!app.DiagnosticMode)throw new InvalidOperationException("An isolated diagnostic profile is required.");
        var pin=pins.Find(item=>item.Id==id)??throw new ArgumentException("Unknown monitoring widget.",nameof(id));
        ShowPinMenu(pin);
        return pinMenu!;
    }
    private void ShowPinMenu(Pin pin)
    {
        ClosePinMenu();CancelDrag();
        var menu=new ContextMenu{PlacementTarget=pin.Button,Background=MayFinderAppearance.Surface,Foreground=MayFinderAppearance.Ink,BorderBrush=MayFinderAppearance.Line};
        pinMenu=menu;menuPinId=pin.Id;
        MenuItem Item(string caption,string glyph,Action action,FrameworkElement? sample=null)
        {
            var item=PinMenuEntry(caption,glyph,sample);
            item.Click+=(_,_)=>{ClosePinMenu();action();};menu.Items.Add(item);return item;
        }
        void Toggle(string caption,string glyph,bool selected,Action<bool> change)
        {
            var item=PinMenuEntry(caption,glyph);item.IsCheckable=true;item.IsChecked=selected;
            item.Click+=(_,_)=>{ClosePinMenu();change(item.IsChecked);app.ChangeSettings();};menu.Items.Add(item);
        }
        Item("Open details","nav-status",()=>navigate("widget-"+pin.Id,pin.Button));
        var sizeMenu=PinMenuEntry("Widget size","screen");
        double current=MayFinderMonitoringPlacement.Scale(app.Settings,pin.Id);
        foreach(double scale in new[]{.75,1,1.25,1.5,1.8})
        {
            double selectedScale=scale;
            var choice=PinMenuEntry((scale*100).ToString("0",CultureInfo.CurrentCulture)+"%","screen",PinMenuSizeSample(scale));
            choice.IsCheckable=true;choice.IsChecked=Math.Abs(current-scale)<.001;
            choice.Click+=(_,_)=>{ClosePinMenu();app.Settings.MayFinderMonitoringScaleOverrides[pin.Id]=selectedScale;app.ChangeSettings();};sizeMenu.Items.Add(choice);
        }
        menu.Items.Add(sizeMenu);
        var visual=MonitoringWidgetAppearance.Get(app.Settings,pin.Id);string style=MiniWidgets.Style(app.Settings,pin.Id);
        void Choices(string label,string glyph,string[] ids,string selected,Action<MonitoringWidgetAppearance,string> change,bool caption=true)
        {
            var sub=PinMenuEntry(label,glyph);
            foreach(var id in ids)
            {
                string value=id;
                string optionGlyph=label=="Widget visibility"?id switch{"Desktop"=>"screen","Hover"=>"mouse",_=>"eye"}:glyph;
                FrameworkElement? sample=label switch
                {
                    "Widget tint"=>PinMenuSwatch(PinMenuTint(id)),
                    "Meter style"=>PinMenuTileSample(app.Settings,pin.Id,style,id),
                    _=>null
                };
                var choice=PinMenuEntry(caption?WidgetPresentation.ChoiceCaption(id):id,optionGlyph,sample);
                choice.IsCheckable=true;choice.IsChecked=selected==id;
                choice.Click+=(_,_)=>{ClosePinMenu();change(MonitoringWidgetAppearance.Edit(app.Settings,pin.Id),value);app.ChangeSettings();};sub.Items.Add(choice);
            }
            menu.Items.Add(sub);
        }
        {
            var styles=PinMenuEntry("Monitoring tile style","layers");
            foreach(var (id,caption) in new[]{("Standard","Original"),("GlassFill","Glass with level"),("GlassIcon","Glass with icon"),("Tile","Dark square with color")})
            {
                // Two glass looks draw one level, which the network tile has only as a dark square.
                if(pin.Id=="network"&&id is "GlassFill" or "GlassIcon")continue;
                var choice=PinMenuEntry(caption,id=="GlassIcon"?"settings-cpu":"widget-meter",PinMenuTileSample(app.Settings,pin.Id,id,visual.Meter));
                choice.IsCheckable=true;choice.IsChecked=style==id;
                choice.Click+=(_,_)=>{ClosePinMenu();MonitoringWidgetAppearance.Edit(app.Settings,pin.Id).Style=id;app.ChangeSettings();};
                styles.Items.Add(choice);
            }
            menu.Items.Add(styles);
            if(style=="Standard"&&pin.Id!="network")Choices("Meter style","widget-meter",WidgetPresentation.Meters,visual.Meter,(appearance,id)=>appearance.Meter=id);
            if(style is "GlassFill" or "Tile"||style=="Standard"&&visual.Meter=="Fill"&&pin.Id!="network")
            {
                Choices("Widget tint","widget-tint",["Default",..CustomWidgetCatalog.Tints],visual.Tint,(appearance,id)=>{appearance.Tint=id;appearance.FillColor="";},false);
                Item("Custom widget fill color","widget-tint",()=>ShowPinFillColor(pin.Id,visual.FillColor),
                    PinMenuSwatch(Settings.ValidColor(visual.FillColor)?UI.Brush(visual.FillColor):PinMenuTint(visual.Tint)));
            }
            if(style is not ("GlassIcon" or "Tile")&&pin.Id!="network"&&!app.Settings.MiniWidgetValuesBelow)Toggle("Show metric value","notes",visual.ShowValue,value=>MonitoringWidgetAppearance.Edit(app.Settings,pin.Id).ShowValue=value);
        }
        Choices("Widget visibility","eye",["Always","Desktop","Hover"],visual.ShowWhen,(appearance,id)=>appearance.ShowWhen=id);
        Toggle("Allow moving this widget","widget-grip",MayFinderMonitoringPlacement.MoveEnabled(app.Settings,pin.Id),value=>app.Settings.MayFinderMonitoringMoveOverrides[pin.Id]=value);
        Toggle("Snap this widget to grid","nav-launch",MayFinderMonitoringPlacement.SnapToGrid(app.Settings,pin.Id),value=>app.Settings.MayFinderMonitoringSnapOverrides[pin.Id]=value);
        Toggle("Auto-hide this widget","widget-eye-off",MayFinderMonitoringPlacement.AutoHide(app.Settings,pin.Id),value=>app.Settings.MayFinderMonitoringAutoHideOverrides[pin.Id]=value);
        menu.Items.Add(new Separator());
        Item("Reset this widget's size","reset",()=>{MayFinderMonitoringPlacement.ResetSize(app.Settings,pin.Id);app.ChangeSettings();}).IsEnabled=app.Settings.MayFinderMonitoringScaleOverrides.ContainsKey(pin.Id);
        Item("Return this widget to the corner","settings-edge",()=>{MayFinderMonitoringPlacement.ResetPosition(app.Settings,pin.Id);app.ChangeSettings();}).IsEnabled=app.Settings.MayFinderMonitoringPositions.ContainsKey(pin.Id);
        menu.Items.Add(new Separator());
        Item("Monitoring settings","settings",()=>app.ShowSettings("MayFinder"));
        menu.Closed+=(_,_)=>{if(ReferenceEquals(pinMenu,menu)){pinMenu=null;menuPinId="";}QueueRefresh();};
        WidgetMenuDismissal.Attach(app,pin.Button,menu);
        menu.IsOpen=true;visibility.Request();
    }

    private void ShowPinFillColor(string pinId,string fillColor)
    {
        const string caption="Custom widget fill color";
        var palette=MayFinderAppearance.Live;
        var window=new Window
        {
            Title=Localization.Text(caption),Width=350,SizeToContent=SizeToContent.Height,
            ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen,
            Background=palette.Surface,Foreground=palette.Ink,ShowInTaskbar=false
        };
        var body=new StackPanel{Margin=new(20)};
        var preview=new ContentControl{HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,0,0,12),IsHitTestVisible=false,Focusable=false};
        var saved=MonitoringWidgetAppearance.Get(app.Settings,pinId);
        var previewSettings=new Settings{MayFinderStyle=app.Settings.MayFinderStyle,GlassOpacity=app.Settings.GlassOpacity,
            GlassPalette=app.Settings.GlassPalette,GlassTintColor=app.Settings.GlassTintColor,GlassTintStrength=app.Settings.GlassTintStrength};
        var appearance=MonitoringWidgetAppearance.Edit(previewSettings,pinId);
        appearance.Style=MiniWidgets.Style(app.Settings,pinId);
        appearance.Meter=saved.Meter;
        appearance.ShowValue=saved.ShowValue;
        var label=MayFinderMonitoringPlacement.IsCapacity(pinId)?MayFinderDrivePins.Caption(pinId=="disk"?"C:":pinId[5..])
            :Localization.Text(Array.Find(Options,option=>option.Id==pinId).Label);
        void ShowPreview(string color)
        {
            appearance.FillColor=color;
            preview.Content=PinPreview(previewSettings,pinId,label,62,0,0);
        }
        var picker=new ColorPicker(caption,Settings.ValidColor(fillColor)?fillColor:"#78AEB5",
            ["#78AEB5","#86B5EA","#B197D2","#DE9A64","#8CB895"],app.Settings.RecentColors,ShowPreview,_=>{});
        ShowPreview(picker.Value);
        body.Children.Add(preview);
        body.Children.Add(picker);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,12,0,0)};
        var cancel=UI.CaptionButton("Cancel",()=>window.Close());
        cancel.IsCancel=true;
        buttons.Children.Add(cancel);
        var apply=UI.CaptionButton("Apply",()=>
        {
            MonitoringWidgetAppearance.Edit(app.Settings,pinId).FillColor=picker.Value;
            app.ChangeSettings();
            window.Close();
        });
        apply.IsDefault=true;
        buttons.Children.Add(apply);
        body.Children.Add(buttons);
        window.Content=body;
        window.ShowDialog();
    }
}
