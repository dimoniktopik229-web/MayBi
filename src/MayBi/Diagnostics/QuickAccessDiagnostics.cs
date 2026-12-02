using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Runs only in the isolated diagnostic profile. Clicks use a synthetic router;
// neither capture/recording, phone transfer nor audio mutation is invoked.
internal static class QuickAccessDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        var s=app.Settings;s.CompactLayout=true;s.CategoryStyle="Dots";s.PanelWidth=384;s.PanelPadding=32;s.PanelScale=1;s.PanelMaxHeight=640;s.PanelAutoHeight=true;
        s.ReduceMotion=true;s.HideMaximized=s.HideFullscreen=s.AlwaysTucked=false;s.NotificationDelivery="Off";s.PanelSwipe=true;s.UiLanguage="ru";Localization.Configure(s);
        s.QuickAccessTiles=QuickAccessCatalog.Defaults();
        foreach(var widget in s.Widgets)widget.Enabled=widget.Id is "media" or "focus" or "quick-access";
        var routed=new List<(string Route,FrameworkElement Source)>();island.DiagnosticQuickAccessOpen=(route,source)=>routed.Add((route,source));
        QuickAccessView View()=>Diagnostics.Descendants(island).OfType<QuickAccessView>().Single(v=>v.IsVisible);
        Button[] Buttons()=>View().Tiles.Children.OfType<Button>().ToArray();
        string[] Ids()=>Buttons().Select(b=>AutomationProperties.GetAutomationId(b)["quick-access-tile:".Length..]).ToArray();
        async Task Settle(){await Task.Delay(80);island.UpdateLayout();}
        void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Button? Configure() => Diagnostics.Descendants(View()).OfType<Button>()
            .FirstOrDefault(button=>AutomationProperties.GetAutomationId(button)=="quick-access-configure");
        bool IconsAlign(Button[] buttons,QuickAccessTilePanel panel) => buttons.Select(button=>
            ((StackPanel)button.Content).Children.OfType<Border>().Single().TranslatePoint(new Point(),panel))
            .Chunk(panel.Columns).All(row=>row.All(point=>Math.Abs(point.Y-row[0].Y)<.5));
        try
        {
            app.ChangeSettings();island.Reveal(false);island.SelectPage(QuickAccessCatalog.PageId,false);await Settle();
            if(Environment.GetCommandLineArgs().Contains("--quick-access-uia"))
            {
                await WaitForAutomation();
                return;
            }
            check("Quick access is its own selected native island page",island.ActivePage==QuickAccessCatalog.PageId && View().IsVisible);
            check("Quick access renders all eight approved default routes in order",Ids().SequenceEqual(QuickAccessCatalog.DefaultEntries.Select(e=>e.Id)));
            foreach(var button in Buttons())Click(button);
            check("Every tile routes once to its configured setup page and passes its own anchor",routed.Select(r=>r.Route).SequenceEqual(QuickAccessCatalog.DefaultEntries.Select(e=>e.Route)) && routed.Select(r=>r.Source).SequenceEqual(Buttons()));
            check("Quick access buttons expose accessible captions and native keyboard focus",Buttons().All(b=>b.Focusable && AutomationProperties.GetName(b).Length>0 && b.FocusVisualStyle!=null));
            island.Activate();Buttons()[0].Focus();check("First tile receives keyboard focus",Buttons()[0].IsKeyboardFocused);
            foreach(string style in AppearanceTheme.Choices)
            foreach(double width in new[]{300d,384d,600d,806d})
            {
                s.MayFinderStyle=style;s.PanelWidth=width;s.PanelScale=width==806?1.04:1;app.ChangeSettings();island.Reveal(false);island.SelectPage(QuickAccessCatalog.PageId,false);await Settle();
                var view=View();var buttons=Buttons();var panel=view.Tiles;int expected=QuickAccessTilePanel.ColumnsFor(panel.ActualWidth);
                check(style+" "+width+": grid follows actual padded/scaled content width",panel.Columns==expected && (width!=384 || panel.Columns==4) && panel.ActualWidth<=400.5);
                check(style+" "+width+": all compact tile hit targets fit their native page",buttons.All(b=>{var bounds=b.TransformToAncestor(view).TransformBounds(new Rect(0,0,b.ActualWidth,b.ActualHeight));return b.ActualWidth>=55 && b.ActualHeight>=76 && bounds.Left>=-.5 && bounds.Right<=view.ActualWidth+.5 && bounds.Bottom<=view.ActualHeight+.5;}));
                check(style+" "+width+": compact four-column grid consumes less vertical space without shrinking text",panel.Columns!=4 || panel.ActualHeight<192*Accessibility.TextScale);
                check(style+" "+width+": Russian captions wrap inside allocated tile content at a readable size",buttons.All(CaptionsFit));
                check(style+" "+width+": heading and tile captions have no backing rectangles",Diagnostics.Descendants(view).OfType<TextBlock>().All(label=>Clear(label.Background)));
                check(style+" "+width+": tile hit areas use the transparent native launcher style",buttons.All(button=>Clear(button.Background) && (Accessibility.HighContrast || button.BorderThickness==new Thickness(0))));
                check(style+" "+width+": icon wells line up despite one- and two-line captions",IconsAlign(buttons,panel));
                var heading=Diagnostics.Descendants(view).OfType<TextBlock>().Single(UI.IsHeading);
                check(style+" "+width+": heading aligns with the compact grid",Math.Abs(heading.TranslatePoint(new Point(),view).X-panel.TranslatePoint(new Point(),view).X)<1);
                Capture(style.ToLowerInvariant()+"-"+width);
            }
            s.PanelWidth=384;s.PanelScale=1;s.MayFinderStyle="Dark";
            s.QuickAccessTiles.Reverse();s.QuickAccessTiles.First(p=>p.Id=="tools-ocr").Enabled=false;app.ChangeSettings();island.SelectPage(QuickAccessCatalog.PageId,false);await Settle();
            check("Live tile reorder and disabled state rebuild the island page",Ids().SequenceEqual(s.QuickAccessTiles.Where(p=>p.Enabled).Select(p=>p.Id)) && Buttons().Length==7);Capture("reordered-disabled");
            check("The partial row keeps the same icon alignment",IconsAlign(Buttons(),View().Tiles));
            var configure=Configure();
            check("Quick access exposes its own accessible settings button and context menu",configure is {Focusable:true} && View().ContextMenu is {});
            if(configure!=null && View().ContextMenu is {} menu)
            {
                Click(configure);await Settle();
                var tiles=menu.Items.OfType<MenuItem>().Single(item=>UI.Identity(item)=="quick-access-menu-tiles");
                var suggestions=menu.Items.OfType<MenuItem>().Single(item=>UI.Identity(item)=="quick-access-menu-suggestions");
                check("The island menu mirrors the real suggestion setting",menu.IsOpen && suggestions.IsCheckable && suggestions.IsChecked==s.ContextSuggestionsEnabled);
                tiles.IsSubmenuOpen=true;await Settle();
                check("Nearby tile chooser preserves the user's current order and checked states",tiles.IsSubmenuOpen && tiles.Items.OfType<MenuItem>().Select(item=>
                    (UI.Identity(item),item.IsChecked)).SequenceEqual(s.QuickAccessTiles.Select(tile=>("quick-access-menu-tile:"+tile.Id,tile.Enabled))));
                var root=ContextMenuMaterial.Handle(menu);var child=ContextMenuMaterial.Handle(tiles);
                check("The widget settings submenu occupies a separate non-overlapping popup",root!=IntPtr.Zero&&child!=IntPtr.Zero&&Native.GetWindowRect(root,out var a)&&Native.GetWindowRect(child,out var b)&&
                    (a.Right<=b.Left||b.Right<=a.Left||a.Bottom<=b.Top||b.Bottom<=a.Top));
                menu.IsOpen=false;await Settle();
                check("Closing the settings menu closes its nested tile chooser",!tiles.IsSubmenuOpen);
                Click(configure);await Settle();
                check("Reopening the settings menu starts with its tile chooser collapsed",menu.IsOpen&&!tiles.IsSubmenuOpen);
                menu.IsOpen=false;
            }
            foreach(var tile in s.QuickAccessTiles)tile.Enabled=false;app.ChangeSettings();island.SelectPage(QuickAccessCatalog.PageId,false);await Settle();
            check("All-disabled state offers the settings action",View().Tiles.Children.Count==0 && Diagnostics.Descendants(View()).OfType<Button>().Any(b=>UI.Identity(b)=="Edit quick access"));Capture("empty");
            s.QuickAccessTiles=QuickAccessCatalog.Defaults();s.CompactLayout=false;app.ChangeSettings();island.Reveal(false);await Settle();
            View().BringIntoView();await Settle();
            check("Classic island uses the same quick access tiles",Buttons().Length==8);
            check("Classic screenshot places the quick access section inside the painted viewport",View().TranslatePoint(new Point(),island).Y>=0 && View().TranslatePoint(new Point(0,View().ActualHeight),island).Y<=island.PaintedHeight+1);Capture("classic");
            s.CompactLayout=true;s.Widgets.First(w=>w.Id==QuickAccessCatalog.PageId).Enabled=false;app.ChangeSettings();island.SelectPage("media",false);await Settle();
            check("Disabled quick access page is absent from navigation",!Diagnostics.Descendants(island).OfType<Button>().Any(b=>b.IsVisible && b.ToolTip as string==Localization.Text("Quick access")));
            s.Widgets.First(w=>w.Id==QuickAccessCatalog.PageId).Enabled=true;
            var quick=s.Widgets.First(w=>w.Id==QuickAccessCatalog.PageId);s.Widgets.Remove(quick);s.Widgets.Insert(0,quick);app.ChangeSettings();island.SelectPage(QuickAccessCatalog.PageId,false);await Settle();
            var dots=Diagnostics.Descendants(island).OfType<Button>().Where(b=>b.IsVisible && b.ToolTip as string is string tooltip && new[]{"Quick access","Media","Focus"}.Select(Localization.Text).Contains(tooltip)).ToArray();
            check("Page dots preserve Settings.Widgets order",dots.FirstOrDefault()?.ToolTip as string==Localization.Text("Quick access"));
            check("Wheel navigation uses the existing neighboring page order",island.RoutePanelWheel(-120,false,View()) && island.ActivePage=="media");
            island.SelectPage(QuickAccessCatalog.PageId,false);await Settle();island.Collapse();await Settle();double closedWidth=island.PaintedWidth,closedHeight=island.PaintedHeight;
            s.Widgets.First(w=>w.Id==QuickAccessCatalog.PageId).Enabled=false;app.ChangeSettings();await Settle();
            check("Adding quick access never changes closed island geometry",Math.Abs(island.PaintedWidth-closedWidth)<.5 && Math.Abs(island.PaintedHeight-closedHeight)<.5);Capture("closed");
            // Also exercise the two-column layout under unusually large padding.
            var tiny=new QuickAccessView(QuickAccessCatalog.Defaults(),(_,_)=>{},()=>{}){Width=180};tiny.Measure(new Size(180,double.PositiveInfinity));tiny.Arrange(new Rect(tiny.DesiredSize));check("Very narrow content uses two columns",tiny.Tiles.Columns==2);
            File.WriteAllText(Path.Combine(directory,"quick-access-capture-notes.txt"),"Native WPF island exports from an isolated synthetic profile. All eight clicks use a synthetic route observer and never start recording, OCR capture, phone transfer or audio control. Styles Glass/Dark/Light/System use the actual theme; System follows this Windows session. Width 806 uses scale 1.04 and padding 32. These exports are not a physical monitor or live glass compositor test.");
            await QuickAccessSettingsDiagnostics.Capture(app,directory,check);
        }
        finally{island.DiagnosticQuickAccessOpen=null;}

        async Task WaitForAutomation()
        {
            var button=Configure();
            var menu=View().ContextMenu;
            long handle=new WindowInteropHelper(island).Handle.ToInt64();
            check("Isolated island exposes its native Quick access menu",handle!=0&&button!=null&&menu!=null);
            if(button==null||menu==null)return;
            var branch=menu.Items.OfType<MenuItem>().Single(item=>UI.Identity(item)=="quick-access-menu-tiles");
            menu.Opened+=(_,_)=>Publish(menu,"uia-parent-popup.txt");
            branch.SubmenuOpened+=(_,_)=>branch.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,
                ()=>Publish(branch.Template.FindName("PART_Popup",branch) is Popup popup?popup.Child:null,"uia-child-popup.txt"));
            island.Activate();
            button.Focus();
            File.WriteAllText(Path.Combine(directory,"uia-windows.json"),System.Text.Json.JsonSerializer.Serialize(new{ProcessId=Environment.ProcessId,Island=handle}));
            await NativeSettingsAutomationFixture.WaitForDriver(directory,check);
            check("UI Automation can change a real isolated tile visibility setting",!s.QuickAccessTiles.Single(tile=>tile.Id=="tools-record").Enabled);

            void Publish(Visual? visual,string file)
            {
                if(visual!=null&&PresentationSource.FromVisual(visual) is HwndSource source)
                    File.WriteAllText(Path.Combine(directory,file),source.Handle.ToInt64().ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        void Capture(string name)
        {
            island.UpdateLayout();var bitmap=new RenderTargetBitmap((int)Math.Ceiling(island.ActualWidth),(int)Math.Ceiling(island.ActualHeight),96,96,PixelFormats.Pbgra32);bitmap.Render(island);
            int width=Math.Min(bitmap.PixelWidth,(int)Math.Ceiling(island.PaintedWidth)),height=Math.Min(bitmap.PixelHeight,(int)Math.Ceiling(island.PaintedHeight));
            var crop=new CroppedBitmap(bitmap,new Int32Rect(Math.Max(0,(bitmap.PixelWidth-width)/2),0,width,height));var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(crop));using var file=File.Create(Path.Combine(directory,"quick-access-"+name+".png"));png.Save(file);
        }
    }
    private static bool Clear(Brush? brush)=>brush==null || brush is SolidColorBrush solid && solid.Color.A==0;
    private static bool CaptionsFit(Button tile)
    {
        double left=tile.BorderThickness.Left+tile.Padding.Left,right=tile.ActualWidth-tile.BorderThickness.Right-tile.Padding.Right;
        double allocatedWidth=Math.Max(0,right-left);
        return Diagnostics.Descendants(tile).OfType<TextBlock>().All(label=>
        {
            var bounds=label.TransformToAncestor(tile).TransformBounds(new Rect(0,0,label.ActualWidth,label.ActualHeight));
            // Wrap permits a very long word to break instead of clipping the
            // tile or shrinking its lettering into an unreadable caption.
            return label.TextWrapping==TextWrapping.Wrap && bounds.Left>=left-1 && bounds.Right<=right+1 &&
                label.DesiredSize.Height<=label.ActualHeight+1 && label.ActualWidth<=allocatedWidth+1 && label.FontSize>=11.5*Accessibility.TextScale-.01;
        });
    }
}
