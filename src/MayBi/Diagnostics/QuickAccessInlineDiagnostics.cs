using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class QuickAccessInlineDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode || !Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Inline quick access checks require an isolated profile.");
        var s=app.Settings;s.CompactLayout=true;s.CategoryStyle="Dots";s.PanelPadding=32;s.PanelScale=1;s.PanelMaxHeight=640;s.PanelAutoHeight=false;
        s.ReduceMotion=true;s.HideMaximized=s.HideFullscreen=s.AlwaysTucked=false;s.NotificationDelivery="Off";s.PanelSwipe=true;s.UiLanguage="ru";Localization.Configure(s);
        s.QuickAccessTiles=QuickAccessCatalog.Defaults();foreach(var widget in s.Widgets)widget.Enabled=widget.Id is "media" or "focus" or "quick-access";
        var finder=app.MayFinder??throw new InvalidOperationException("Missing MayFinder diagnostic host.");app.Tools.SeedDiagnosticTools();int reveals=finder.PanelRevealCount;
        QuickAccessInlineHost Host()=>island.InlineQuickAccess??throw new InvalidOperationException("Missing native inline host.");
        QuickAccessView Tiles()=>Diagnostics.Descendants(Host()).OfType<QuickAccessView>().Single();
        string[] OrderedTiles()=>Tiles().Tiles.Children.OfType<Button>().Select(button=>AutomationProperties.GetAutomationId(button)).ToArray();
        Button Find(string id)=>Diagnostics.Descendants(Host()).OfType<Button>().Single(button=>AutomationProperties.GetAutomationId(button)==id);
        void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        async Task Settle(){await Task.Delay(85);island.UpdateLayout();}
        async Task Open(string id){Click(Find("quick-access-tile:"+id));await Settle();}
        void Escape()=>island.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(island),Environment.TickCount,Key.Escape){RoutedEvent=Keyboard.PreviewKeyDownEvent});
        foreach(string style in new[]{"Glass","Dark","Light"})
        foreach(double width in new[]{300d,384d,806d})
        {
            s.MayFinderStyle=style;s.PanelWidth=width;app.ChangeSettings();island.Reveal(false);island.SelectPage(QuickAccessCatalog.PageId,false);await Settle();
            var order=OrderedTiles();
            foreach(var entry in QuickAccessCatalog.DefaultEntries)
            {
                var gridBefore=Tiles();
                await Open(entry.Id);
                var page=Diagnostics.Descendants(Host()).OfType<FrameworkElement>().Single(element=>AutomationProperties.GetAutomationId(element)=="quick-access-tool-page:"+entry.Route);
                var viewport=Diagnostics.Descendants(Host()).OfType<ScrollViewer>().First(view=>view.Tag as string=="panel-content-scroll");
                check($"{style} {width} {entry.Id}: actual shared page is inside island without a MayFinder reveal",Host().CurrentRoute==entry.Route && Window.GetWindow(page)==island && finder.PanelRevealCount==reveals);
                check($"{style} {width} {entry.Id}: bounded native viewport fits island",viewport.ActualHeight<=viewport.MaxHeight+1 && Host().ActualWidth<=island.PaintedWidth+1 && viewport.ActualWidth>0);
                void Pair(string first,string second)
                {
                    Control? FindControl(string identity)=>Diagnostics.Descendants(page).OfType<Control>().FirstOrDefault(c=>c.IsVisible && (UI.Identity(c)==identity || UI.Identity(c)==Localization.Text(identity)));
                    var a=FindControl(first);var b=FindControl(second);bool fits=false;
                    if(a!=null&&b!=null&&a.ActualWidth>0&&b.ActualWidth>0)
                    {
                        Rect Bounds(Control element)=>element.TransformToAncestor(page).TransformBounds(new Rect(0,0,element.ActualWidth,element.ActualHeight));
                        var left=Bounds(a);var right=Bounds(b);
                        fits=left.Left>=-1&&right.Right<=page.ActualWidth+1&&left.Right<=right.Left+1&&Math.Min(left.Bottom,right.Bottom)>Math.Max(left.Top,right.Top);
                    }
                    check($"{style} {width} {entry.Id}: compact horizontal row fits ({first} / {second})",fits);
                }
                switch(entry.Route)
                {
                    case "tools-record": Pair("Recording source","Refresh sources");Pair("System sound","Microphone");break;
                    case "tools-ocr": Pair("Copy text","Clear text");break;
                    case "tools-workspaces": Pair("Workspace name","Save current workspace");Pair("Restore workspace","Delete workspace");break;
                    case "tools-note": Pair("Show floating notes","Auto-hide floating notes");Pair("Show on desktop","Delete note");break;
                    case "tools-ducking": Pair("Refresh applications","Choose music app…");break;
                    case "tools-event": Pair("Time until event","Event duration unit");Pair("Pause","Cancel event");break;
                }
                Save($"{style.ToLowerInvariant()}-{width}-{entry.Id}");
                if(entry.Route is "tools-record" or "tools-ocr" or "tools-workspaces" or "tools-event")
                {
                    var section=Diagnostics.Descendants(page).OfType<Expander>().FirstOrDefault(e=>e.IsVisible&&!e.IsExpanded&&e.Content is FrameworkElement);
                    bool opened=false,closed=false;
                    if(section?.Content is FrameworkElement sectionBody)
                    {
                        section.IsExpanded=true;section.BringIntoView();await Settle();
                        opened=sectionBody.IsVisible&&sectionBody.ActualHeight>0&&Host().CurrentRoute==entry.Route;
                        Save($"{style.ToLowerInvariant()}-{width}-{entry.Id}-expanded");
                        section.IsExpanded=false;viewport.ScrollToTop();await Settle();
                        closed=!sectionBody.IsVisible&&Host().CurrentRoute==entry.Route;
                    }
                    check($"{style} {width} {entry.Id}: compact disclosure expands its real controls and collapses inside the same page",opened&&closed);
                }
                if(entry.Route is "tools-record" or "tools-phone")
                {
                    viewport.ScrollToBottom();await Settle();
                    var last=Diagnostics.Descendants(page).OfType<Button>().Last(button=>button.IsVisible);
                    var bounds=last.TransformToAncestor(viewport).TransformBounds(new Rect(0,0,last.ActualWidth,last.ActualHeight));
                    check($"{style} {width}: bottom {entry.Route} action remains fully accessible by native scrolling",bounds.Top>=-1 && bounds.Bottom<=viewport.ActualHeight+1);
                    Save($"{style.ToLowerInvariant()}-{width}-{entry.Id}-bottom");
                }
                if(entry.Route=="tools-phone")
                {
                    Button PhoneAction(string identity)=>Diagnostics.Descendants(Host()).OfType<Button>().Single(b=>UI.Identity(b)==identity);
                    check($"{style} {width}: send direction offers file selection and explicit sharing",PhoneAction("Choose file…").IsVisible&&PhoneAction("Start sharing").IsVisible);
                    Click(PhoneAction("From phone"));await Settle();
                    check($"{style} {width}: receive direction opens inside the island and offers folder selection",Host().CurrentRoute=="tools-phone"&&PhoneAction("Choose folder…").IsVisible&&PhoneAction("Start receiving").IsVisible&&finder.PanelRevealCount==reveals);
                    check($"{style} {width}: send actions are not repeated in receive direction",!Diagnostics.Descendants(Host()).OfType<Button>().Any(b=>UI.Identity(b)=="Start sharing"));
                    Save($"{style.ToLowerInvariant()}-{width}-tools-phone-receive");
                    Click(PhoneAction("To phone"));await Settle();
                    check($"{style} {width}: switching back restores file controls",PhoneAction("Choose file…").IsVisible&&PhoneAction("Start sharing").IsVisible);
                }
                Click(Find("quick-access-back"));await Settle();
                check($"{style} {width} {entry.Id}: Back restores the same ordered tiles",Host().CurrentRoute.Length==0 && OrderedTiles().SequenceEqual(order));
                if(entry.Route is "tools-event" or "tools-ocr" or "tools")
                    check($"{style} {width} {entry.Id}: returning from a read-only visit reuses the existing native grid",ReferenceEquals(gridBefore,Tiles()));
            }
        }
        s.MayFinderStyle="Dark";s.PanelWidth=384;app.ChangeSettings();island.Reveal(false);island.SelectPage(QuickAccessCatalog.PageId,false);await Settle();
        // A width/style settings change can legitimately build a fresh grid;
        // after it settles, an ordinary reset must retain the same controls.
        Host().Reset();await Settle();var resetGrid=Tiles();
        Host().Reset();Host().Reset();await Settle();
        check("Repeated reset of the tile grid retains its native controls",ReferenceEquals(resetGrid,Tiles()));
        await Open("tools");
        var sameRouteBack=Find("quick-access-back");Host().Navigation!.RefreshCurrent();await Settle();
        check("Refreshing the same tool route retains its native Back control",ReferenceEquals(sameRouteBack,Find("quick-access-back")));
        TextBox SearchTools()=>Diagnostics.Descendants(Host()).OfType<TextBox>().Single(t=>UI.Identity(t)=="Search tools");
        SearchTools().Text="видео запись";await Settle();
        check("More tools filters by reordered Russian search aliases",Find("inline-tool-link:tools-record").Visibility==Visibility.Visible && Find("inline-tool-link:tools-phone").Visibility==Visibility.Collapsed);
        Click(Find("inline-tool-link:tools-record"));await Settle();
        Click(Find("quick-access-back"));await Settle();
        check("Returning from a tool preserves the exact search and filter",Host().CurrentRoute=="tools"&&SearchTools().Text=="видео запись"&&Find("inline-tool-link:tools-record").Visibility==Visibility.Visible&&Find("inline-tool-link:tools-phone").Visibility==Visibility.Collapsed);
        SearchTools().Text="неизвестный инструмент 123";await Settle();
        check("More tools reports an empty search without opening an unrelated page",Diagnostics.Descendants(Host()).OfType<TextBlock>().Any(t=>t.Text==Localization.Text("No tools found")&&t.IsVisible)&&Host().CurrentRoute=="tools");
        SearchTools().Text="";await Settle();
        var toolsViewport=Diagnostics.Descendants(Host()).OfType<ScrollViewer>().First(v=>v.Tag as string=="panel-content-scroll");
        toolsViewport.ScrollToBottom();await Settle();double previousScroll=toolsViewport.VerticalOffset;
        Click(Find("inline-tool-link:tools-widget-builder"));await Settle();
        Click(Find("quick-access-back"));await Settle();
        check("Back restores the previous More tools scroll position",previousScroll>0&&Math.Abs(toolsViewport.VerticalOffset-previousScroll)<3);
        Click(Find("quick-access-back"));await Settle();await Open("tools");
        check("A new visit to More tools starts with a fresh filter",SearchTools().Text.Length==0);
        Click(Find("inline-tool-link:tools-warnings"));await Settle();
        check("Other tools opens its nested real warnings page inline",Host().CurrentRoute=="tools-warnings" && finder.PanelRevealCount==reveals);Save("nested-warnings");
        Click(Find("quick-access-back"));await Settle();check("Nested Back returns to Other tools",Host().CurrentRoute=="tools");
        Click(Find("inline-tool-link:tools-activities"));await Settle();check("Other tools opens capsule controls inline",Host().CurrentRoute=="tools-activities");Save("nested-activities");
        Escape();await Settle();check("Escape pops a nested tool page",Host().CurrentRoute=="tools" && island.IsExpanded);Escape();await Settle();check("Escape returns to tiles while island remains expanded",Host().CurrentRoute.Length==0 && island.IsExpanded);
        await Open("tools-ocr");var current=Host().Navigation!;var lease=current.SuspendForPicker();
        check("Picker suspension hides the island while keeping page context",!island.IsVisible && current.IsCurrent);lease.Dispose();await Settle();
        check("Picker cancellation restores the same current page",island.IsVisible && current.IsCurrent && Host().CurrentRoute=="tools-ocr");
        lease=current.SuspendForPicker();Host().Back();lease.Dispose();await Settle();
        check("Leaving during a picker invalidates callbacks and prevents reopening",!current.IsCurrent && !island.IsVisible && Host().CurrentRoute.Length==0);
        current.Navigate("tools-record");current.RefreshCurrent();check("Stale picker callbacks cannot navigate or refresh a departed page",Host().CurrentRoute.Length==0);
        island.Show();island.Reveal(false);island.SelectPage(QuickAccessCatalog.PageId,false);await Settle();await Open("tools-record");current=Host().Navigation!;
        var gate=new TaskCompletionSource();bool completionRan=false;var late=Complete();
        island.SelectPage("media",false);gate.SetResult();await late;await Settle();
        check("Dot departure invalidates an asynchronous page completion",!current.IsCurrent && !completionRan && island.ActivePage=="media");
        island.SelectPage(QuickAccessCatalog.PageId,false);await Settle();check("Returning after a dot departure starts at tiles",Host().CurrentRoute.Length==0);await Open("tools-record");
        current=Host().Navigation!;check("Horizontal swipe leaves the inline tool through existing page navigation",island.RoutePanelWheel(120,true,Host()) && island.ActivePage!=QuickAccessCatalog.PageId && !current.IsCurrent);
        island.SelectPage(QuickAccessCatalog.PageId,false);await Settle();await Open("tools-phone");current=Host().Navigation!;
        s.QuickAccessTiles.Reverse();app.ChangeSettings();await Settle();check("Settings rebuild invalidates retained page callbacks",!current.IsCurrent && Host().CurrentRoute.Length==0 && OrderedTiles().SequenceEqual(s.QuickAccessTiles.Where(tile=>tile.Enabled).Select(tile=>"quick-access-tile:"+tile.Id)));
        s.PanelMaxHeight=384;foreach(var tile in s.QuickAccessTiles)tile.Enabled=true;app.ChangeSettings();island.Reveal(false);island.SelectPage(QuickAccessCatalog.PageId,false);await Settle();
        var tileViewport=Diagnostics.Descendants(Host()).OfType<ScrollViewer>().First();tileViewport.ScrollToBottom();await Settle();
        double tileScroll=tileViewport.VerticalOffset;
        var tileBar=tileViewport.Template.FindName("PART_VerticalScrollBar",tileViewport) as System.Windows.Controls.Primitives.ScrollBar;
        check("Many enabled tiles expose the native visible scrollbar rather than an invisible wheel-only list",tileScroll>0&&tileViewport.ComputedVerticalScrollBarVisibility==Visibility.Visible&&tileBar?.Opacity>0);
        Click(Find("quick-access-tile:tools-event"));await Settle();
        var units=Diagnostics.Descendants(Host()).OfType<ComboBox>().Single(box=>UI.Identity(box)=="Event duration unit");
        units.BringIntoView();await Settle();
        check("Scrolling over an event selector does not flip the island to another widget",!island.RoutePanelWheel(-120,false,units)&&!island.RoutePanelWheel(120,true,units)&&Host().CurrentRoute=="tools-event");
        units.Focus();units.IsDropDownOpen=true;await Settle();
        Escape();await Settle();
        check("Escape with a native dropdown open leaves the current quick access route intact",island.IsExpanded&&Host().CurrentRoute=="tools-event");
        units.IsDropDownOpen=false;Click(Find("quick-access-back"));await Settle();
        check("Back to a long quick access grid restores its browsing position",Host().CurrentRoute.Length==0&&Math.Abs(tileViewport.VerticalOffset-tileScroll)<3);
        await Open("tools-downloads");
        var downloadsViewport=Diagnostics.Descendants(Host()).OfType<ScrollViewer>().First(v=>v.Tag as string=="panel-content-scroll");
        var refreshList=Diagnostics.Descendants(Host()).OfType<Button>().Single(b=>UI.Identity(b)=="Refresh list");
        refreshList.BringIntoView();await Settle();double downloadScroll=downloadsViewport.VerticalOffset;
        Click(refreshList);await Settle();
        check("Refresh list keeps the same position in a long tool page without starting a download",Host().CurrentRoute=="tools-downloads"&&downloadScroll>0&&Math.Abs(downloadsViewport.VerticalOffset-downloadScroll)<3);
        Click(Find("quick-access-back"));await Settle();
        s.PanelMaxHeight=640;s.QuickAccessTiles=QuickAccessCatalog.Defaults();
        s.CompactLayout=false;app.ChangeSettings();island.Reveal(false);await Settle();Host().BringIntoView();await Settle();await Open("tools-ocr");
        check("Classic layout opens shared tool content inside its existing section",Host().CurrentRoute=="tools-ocr" && Window.GetWindow(Host())==island && finder.PanelRevealCount==reveals);Save("classic-ocr");
        Click(Find("quick-access-back"));await Settle();check("Classic Back restores tiles",Host().CurrentRoute.Length==0);
        File.WriteAllText(Path.Combine(directory,"quick-access-inline-notes.txt"),"Real shared WPF tool pages rendered inside the native island in an isolated synthetic profile. No screen, microphone, network transfer, workspace restore or floating note is started. Picker cancellation and stale asynchronous completion use the production scoped navigation/suspension API with a synthetic completion. Exports cover 300/384/806 widths and Glass/Dark/Light; native compositor behavior remains separate from these RenderTargetBitmap exports.");
        async Task Complete(){await gate.Task;current.Guard(()=>completionRan=true)();current.Navigate("tools-phone");}
        void Save(string name)
        {
            island.UpdateLayout();var full=new RenderTargetBitmap((int)Math.Ceiling(island.ActualWidth),(int)Math.Ceiling(island.ActualHeight),96,96,PixelFormats.Pbgra32);full.Render(island);
            int width=Math.Min(full.PixelWidth,(int)Math.Ceiling(island.PaintedWidth)),height=Math.Min(full.PixelHeight,(int)Math.Ceiling(island.PaintedHeight));
            var crop=new CroppedBitmap(full,new Int32Rect(Math.Max(0,(full.PixelWidth-width)/2),0,width,height));var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(crop));using var file=File.Create(Path.Combine(directory,"quick-access-inline-"+name+".png"));png.Save(file);
        }
    }
}
