using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

internal sealed partial class MayDockLibraryWindow
{
    internal async Task DiagnosticNewWidgets(string directory,Action<string,bool> check)
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();DiagnosticMode(false);DiagnosticEditing(true);DiagnosticCreatePage();
        foreach(string kind in new[]{"Storage","Battery","Network"})DiagnosticAddWidget(kind);
        var page=CurrentPageSettings!;var storage=page.Widgets.FirstOrDefault(w=>w.Kind=="Storage");var battery=page.Widgets.FirstOrDefault(w=>w.Kind=="Battery");var network=page.Widgets.FirstOrDefault(w=>w.Kind=="Network");
        if(storage==null||battery==null||network==null){check("Additional library widgets are all placed on the new page",false);return;}
        storage.Presentation="Ring";storage.Tint="Amber";storage.ShowWhen="Editing";battery.Presentation="Fill";network.ShowWhen="Hover";Render();await Task.Delay(90);
        check("Library widgets draw real vector rings and the shared storage and network blocks",pageWidgets.Count==3&&pageWidgets.Any(w=>w.Widget==storage&&Diagnostics.Descendants(w.Body).OfType<WidgetVectorMeter>().Count()==2)&&app.FinderWidgets?.DiagnosticLibraryWidgetDemand==(MayFinderEdgeDemand.Network|MayFinderEdgeDemand.Disk|MayFinderEdgeDemand.DiskActivity));
        StartVisualDiagnostics.Save(this,Path.Combine(directory,"maydock-library-expanded-widget-styles.png"));
        var tile=pageWidgets.Single(visual=>visual.Widget==storage);
        var header=Diagnostics.Descendants(tile.Shell).OfType<Button>().First(button=>button.ContextMenu!=null);
        ShowPageWidgetMenu(header,storage);
        var widgetMenu=menu!;
        try
        {
            await Task.Delay(100);widgetMenu.UpdateLayout();
            var actions=widgetMenu.Items.OfType<MenuItem>().ToArray();
            check("Library widget menu keeps the option previews and gives every category a semantic icon",
                widgetMenu.IsOpen&&actions.Length>=5&&actions.All(item=>item.Icon is FrameworkElement)&&
                actions.SelectMany(item=>item.Items.OfType<MenuItem>()).All(option=>option.Icon is FrameworkElement&&option.Header is FrameworkElement));
            StartVisualDiagnostics.Save(widgetMenu,Path.Combine(directory,"maydock-library-widget-context-menu.png"));
        }
        finally{widgetMenu.IsOpen=false;}
        DiagnosticEditing(false);await Task.Delay(90);
        check("Edit-only and hover-only library widgets release the cached monitoring demand when not visible",pageWidgets.Single(w=>w.Widget==storage).Shell.Visibility==Visibility.Collapsed&&!(app.FinderWidgets?.DiagnosticLibraryWidgetDemand.HasFlag(MayFinderEdgeDemand.Disk)??true));
        await DiagnosticWidgetPickerCoverage(directory,check);
    }

    private async Task DiagnosticWidgetPickerCoverage(string directory,Action<string,bool> check)
    {
        DiagnosticEditing(true);DiagnosticCreatePage();
        var page=CurrentPageSettings!;
        var settings=app.Settings;
        int pages=settings.MayDockLibraryPages.Count;
        var appOrder=settings.MayDockLibraryApps.Select(MayDockLibraryPolicy.Id).ToArray();
        string[] visibleActionPreviews=
        [
            "Addpagewidget","Addfolderorlaunchset","Addsection","Addlabel","Addseparator","Addspacer",
            "Managelibraryribbonpins","Smartcollections","Applicationgroups","Newapplicationpage","Removeemptypage","Pageiconandcover"
        ];
        var editorControls=Diagnostics.Descendants(editor).OfType<FrameworkElement>().ToArray();
        check("Library editor has individually attached previews for widgets, page decorations, ribbon and page actions",
            visibleActionPreviews.All(id=>editorControls.Any(e=>AutomationProperties.GetAutomationId(e)=="LibraryActionPreview"+id)));
        DiagnosticOpenWidgetPicker();UpdateLayout();
        await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
        StartVisualDiagnostics.Save(this,Path.Combine(directory,"maydock-library-widget-catalog.png"));
        CloseWidgetPicker(false);
        // A controlled synthetic obstacle forces the new-page branch without
        // changing the position of any app on any page.
        for(int y=0;y<6;y++)
        for(int x=0;x<6;x++)
            page.Decorations.Add(new(){Kind="Spacer",Width=(int)Math.Ceiling(tiles.Width/6)+16,Height=(int)Math.Ceiling(tiles.Height/6)+16,X=x/5d,Y=y/5d});
        Render();
        var demand=app.FinderWidgets?.DiagnosticLibraryWidgetDemand;
        DiagnosticOpenWidgetPicker();
        UpdateLayout();
        await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
        var controls=Diagnostics.Descendants(this).OfType<FrameworkElement>().ToArray();
        T? Find<T>(string id) where T:FrameworkElement =>controls.OfType<T>().FirstOrDefault(e=>AutomationProperties.GetAutomationId(e)==id);
        bool all=MayDockLibraryExtras.WidgetKinds.All(kind=>Find<RadioButton>("LibraryWidgetKind"+kind) is {IsVisible:true});
        var (standardWidth,standardHeight)=WidgetPresentation.PageSize("Standard");
        check("All library catalog tiles display a complete Standard widget frame using native measure constraints",
            MayDockLibraryExtras.WidgetKinds.All(kind=>
                Find<Viewbox>("LibraryWidgetCard"+kind) is {Child:Border specimen}
                &&specimen.Width==standardWidth&&specimen.Height==standardHeight
                &&specimen.Child is Grid {Children.Count:2}));
        var uptime=Find<Viewbox>("LibraryWidgetCardUptime");
        check("Narrow metric widgets give long uptime and event values their own row",
            uptime!=null&&Diagnostics.Descendants(uptime).OfType<TextBlock>().Any(value=>
                value.Text==CustomWidgetWindow.FormatUptime(TimeSpan.FromMinutes(134))&&Grid.GetRow(value)==1)
            &&Find<Viewbox>("LibraryWidgetCardUpcoming") is {} upcoming&&Diagnostics.Descendants(upcoming).OfType<TextBlock>().Any(value=>
                value.Text.Contains(Localization.Text("Project review"),StringComparison.Ordinal)&&Grid.GetRow(value)==1));
        var searchBox=Find<TextBox>("LibraryWidgetSearch");
        var addButton=Find<Button>("LibraryWidgetAdd");
        var status=Find<TextBlock>("LibraryWidgetStatus");
        var view=Find<Border>("LibraryWidgetPreview");
        if(searchBox==null||addButton==null||status==null||view==null){check("Library picker exposes native cards, search, size and placement status",false);CloseWidgetPicker(false);return;}
        check("Library picker exposes native cards, search, size and placement status",all);
        searchBox.Text=Localization.Text("Monitoring widget");
        bool filtered=Find<RadioButton>("LibraryWidgetKindMonitoring") is {IsChecked:true,IsVisible:true}&&Find<RadioButton>("LibraryWidgetKindClock") is {IsVisible:false};
        if(Find<RadioButton>("LibraryWidgetSizeWide") is {} wide)wide.IsChecked=true;
        if(Find<RadioButton>("LibraryWidgetMeterRing") is {} ring)ring.IsChecked=true;
        UpdateLayout();
        check("Search, Wide selection and synthetic sample use shared vector meters without runtime monitoring",filtered
            &&Find<TextBlock>("LibraryWidgetDimensions")?.Text.StartsWith(Localization.Format("{0} × {1} DIP",420,160),StringComparison.Ordinal)==true
            &&Diagnostics.Descendants(view).OfType<WidgetVectorMeter>().Count()==2
            &&app.FinderWidgets?.DiagnosticLibraryWidgetDemand==demand&&status.Text.Contains(Localization.Text("No room here. A new page will be created."),StringComparison.Ordinal));
        StartVisualDiagnostics.Save(this,Path.Combine(directory,"maydock-library-widget-picker.png"));
        addButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var inserted=CurrentPageSettings?.Widgets.SingleOrDefault();
        bool newPage=inserted is {Kind:"Monitoring",Width:420,Height:160,Presentation:"Ring"}&&settings.MayDockLibraryPages.Count==pages+1&&CurrentPageSettings?.Id!=page.Id;
        bool close=widgetPicker==null;
        UndoLibraryLayout();
        check("Library picker adds actual options to a blank page; Undo restores the old page, apps and decorations together",newPage&&close&&settings.MayDockLibraryPages.Count==pages&&CurrentPageSettings?.Id==page.Id
            &&CurrentPageSettings?.Decorations.Count==36&&settings.MayDockLibraryApps.Select(MayDockLibraryPolicy.Id).SequenceEqual(appOrder));
        DiagnosticEditing(false);
    }
    internal async Task DiagnosticAdvanced(string directory,Action<string,bool> check)
    {
        if(!coordinator.Fixture||!app.DiagnosticMode)throw new InvalidOperationException();
        DiagnosticSearch("");DiagnosticMode(false);DiagnosticPage(0);DiagnosticEditing(true);
        var s=app.Settings;var page=CurrentPageSettings!;int mine=s.MayDockLibraryApps.Count;
        string id=MayDockLibraryPolicy.Id(s.MayDockLibraryApps[0]);
        page.ShowNames=true;page.LabelSize=18;page.LabelMode="Hover";page.IconShape="Circle";page.Shadow=50;page.Material="Cool";page.MaterialOpacity=61;page.Blur=36;
        Render();await Task.Delay(90);
        var actual=visibleButtons.FirstOrDefault(b=>b.Tag is string key&&key==id);
        check("Library page artwork renders actual circle clips large hover labels and a custom material",actual?.Content is StackPanel content&&content.Children.OfType<Border>().FirstOrDefault()?.Clip is EllipseGeometry&&content.Children.OfType<TextBlock>().FirstOrDefault()?.FontSize==18&&root.Background is SolidColorBrush&&Math.Abs(DiagnosticLibraryMaterial.Radius-22*.36)<.001&&DiagnosticLibraryMaterial.WallpaperOnly&&!MayFinderGlass.BackdropActive(this));
        StartVisualDiagnostics.Save(this,Path.Combine(directory,"maydock-library-page-appearance.png"));
        page.LabelMode="Always";Render();
        var collection=new MayDockSmartCollection{Name="Fixture exact target",TargetContains=s.MayDockLibraryApps[0].Target};s.MayDockSmartCollections.Add(collection);
        OpenSmartCollection(collection.Id);await Task.Delay(70);
        check("Smart collection renders query results while Mine membership remains independent",VisibleAppCount==1&&s.MayDockLibraryApps.Count==mine&&SmartCollection?.Id==collection.Id);
        StartVisualDiagnostics.Save(this,Path.Combine(directory,"maydock-library-smart-collection.png"));
        string fixedId=MayDockLibraryPolicy.Id(s.MayDockLibraryCatalog[5]);s.MayDockLibraryRibbonPins=[fixedId];ribbonKind="Games";ribbonRankKey=null;RenderSmartRibbon();
        check("Library ribbon retains the user pinned application first even in another recommendation mode",DiagnosticRibbonIds.FirstOrDefault()==fixedId);
        s.MayDockLibraryRibbonPins.Clear();ribbonKind="Recommended";ribbonRankKey=null;s.MayDockSmartCollections.Remove(collection);DiagnosticMode(false);DiagnosticEditing(true);
        DiagnosticCreatePage();var preset=CurrentPageSettings!;
        check("Library explicit preset changes actual empty page geometry and remains undoable",ApplyDiagnosticPreset(preset));
        bool overview=false;var closeOverview=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(160)};
        closeOverview.Tick+=(_,_)=>
        {
            var window=OwnedWindows.Cast<Window>().FirstOrDefault(w=>w.Title==Localization.Text("Show all application pages"));if(window==null)return;
            closeOverview.Stop();overview=Diagnostics.Descendants(window).OfType<Button>().Count()>=s.MayDockLibraryPages.Count;
            StartVisualDiagnostics.Save(window,Path.Combine(directory,"maydock-library-page-overview.png"));window.Close();
        };
        closeOverview.Start();try{ShowPageOverview();}finally{closeOverview.Stop();}
        check("Library page overview renders a selectable thumbnail for every personal page",overview);
        bool ApplyDiagnosticPreset(MayDockLibraryPageSettings target)
        {
            RememberLayout();bool applied=MayDockLibraryAdvanced.ApplyPreset(s,target,"Compact");Render();bool actual=columns==8&&rows==4;
            UndoLibraryLayout();return applied&&actual&&CurrentPageSettings?.Columns==null;
        }
    }
}
