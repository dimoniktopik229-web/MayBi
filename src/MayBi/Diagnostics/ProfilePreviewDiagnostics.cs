using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class ProfilePreviewDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Profile comparisons require isolated diagnostics.");
        app.Settings.UiLanguage="ru";
        app.Settings.ReduceMotion=true;
        app.Settings.SettingsShowAll=true;
        app.Settings.HideFullscreen=app.Settings.HideMaximized=false;
        Localization.Configure(app.Settings);
        var profileField=typeof(SettingsWindow).GetField("settingsDraft",BindingFlags.Instance|BindingFlags.NonPublic)!;
        for(int index=0;index<2;index++)
        {
            var s=app.Settings;
            s.Preset=index==0?"Mac":"iPhone";
            s.DockEdge=index==0?"Top":"Floating";
            s.Top=index==0?0:80;
            s.Width=index==0?320:500;
            s.Height=index==0?34:60;
            s.Radius=index==0?10:28;
            s.CompactLayout=true;
            s.HoverPeek=true;
            s.TwoStageHover=false;
            s.HoverFollowsWidgets=true;
            s.PanelAutoHeight=false;
            s.PanelWidth=index==0?480:720;
            s.PanelMaxHeight=index==0?360:540;
            s.PanelPadding=index==0?18:32;
            s.SectionGap=index==0?10:24;
            string[] order=index==0?["clock","media","battery"]:["timer","clock","media"];
            foreach(var widget in s.Widgets)widget.Enabled=order.Contains(widget.Id);
            s.Widgets=s.Widgets.OrderBy(widget=>Array.IndexOf(order,widget.Id) is int place&&place>=0?place:int.MaxValue).ToList();
            app.ChangeSettings();
            string prefix=Path.Combine(directory,"profile-"+(index==0?"A":"B"));
            island.Reveal(false);
            island.SelectPage(index==0?"status":"focus",false);
            await Task.Delay(450);
            StartVisualDiagnostics.Save(island,prefix+"-runtime-panel.png");
            var window=new SettingsWindow(app){Width=1340,Height=900};
            try
            {
                window.Show();
                window.OpenCategory("Layout");
                await Task.Delay(150);
                var group=Diagnostics.Descendants(window).OfType<Expander>().Single(item=>UI.Identity(item)=="section:Open panel");
                group.IsExpanded=true;
                window.UpdateLayout();
                var row=Diagnostics.Descendants(window).OfType<Button>().Single(item=>UI.Identity(item)=="layout-row:panelWidth");
                row.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(180);
                StartVisualDiagnostics.Save(window,prefix+"-settings-panel.png");
                SavePair(prefix+"-runtime-panel.png",prefix+"-settings-panel.png",prefix+"-panel-pair.png");
                var scene=Diagnostics.Descendants(window).OfType<GeometrySettingsPreview>().Single();
                string expectedPage=index==0?"status":"focus";
                check("Profile "+index+" opens the first configured widget page",scene.IslandPage==expectedPage);
                string[] expectedPages=index==0?["status","media"]:["focus","status","media"];
                var actualPages=Diagnostics.Descendants(scene).OfType<Button>()
                    .Select(UI.Identity).Where(id=>id.StartsWith("IslandProfilePanel:",StringComparison.Ordinal))
                    .Select(id=>id["IslandProfilePanel:".Length..]).ToArray();
                check("Profile "+index+" navigation follows configured widget order",actualPages.SequenceEqual(expectedPages));
                check("Profile "+index+" preview contour equals actual panel dimensions",
                    Math.Abs(scene.IslandBounds.Width-island.PaintedWidth)<2&&Math.Abs(scene.IslandBounds.Height-island.PaintedHeight)<2);
                var draft=(SettingsDraft)profileField.GetValue(window)!;
                check("Profile "+index+" preview uses the existing draft dimensions",draft.Working.PanelWidth==s.PanelWidth&&draft.Working.Width==s.Width);
                var slider=Diagnostics.Descendants(window).OfType<Slider>().Single(item=>UI.Identity(item)=="layout-control:panelWidth");
                double saved=s.PanelWidth;
                slider.Value=saved-70;
                await Task.Delay(150);
                check("Profile "+index+" preview edit stays in the draft",s.PanelWidth==saved&&draft.Working.PanelWidth==saved-70);
                StartVisualDiagnostics.Save(window,prefix+"-settings-draft.png");
                var discard=Diagnostics.Descendants(window).OfType<Button>().Single(item=>UI.Identity(item)=="Discard changes");
                discard.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(100);
                check("Profile "+index+" discard restores its own baseline",draft.Working.PanelWidth==saved);
                island.Collapse();
                await Task.Delay(150);
                StartVisualDiagnostics.Save(island,prefix+"-runtime-closed.png");
                window.OpenCategory("Layout");
                await Task.Delay(100);
                var closed=Diagnostics.Descendants(window).OfType<Expander>().Single(item=>UI.Identity(item)=="section:Closed island");
                closed.IsExpanded=true;
                window.UpdateLayout();
                var widthRow=Diagnostics.Descendants(window).OfType<Button>().Single(item=>UI.Identity(item)=="layout-row:width");
                widthRow.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(150);
                StartVisualDiagnostics.Save(window,prefix+"-settings-closed.png");
                SavePair(prefix+"-runtime-closed.png",prefix+"-settings-closed.png",prefix+"-closed-pair.png");
            }
            finally{window.Close();}
        }
        await FinderProfilePreviewChecks.Run(app,directory,check);
        island.Hide();
        await DockProfilePreviewChecks.Run(app,directory,check);
    }

    internal static void SavePair(string runtimePath,string settingsPath,string destination)
    {
        var runtime=new BitmapImage(new Uri(Path.GetFullPath(runtimePath)));
        var settings=new BitmapImage(new Uri(Path.GetFullPath(settingsPath)));
        double leftWidth=600,rightWidth=940;
        double runtimeScale=Math.Min(leftWidth/runtime.PixelWidth,820d/runtime.PixelHeight);
        double leftHeight=runtime.PixelHeight*runtimeScale;
        double rightHeight=settings.PixelHeight*rightWidth/settings.PixelWidth;
        int height=(int)Math.Ceiling(Math.Max(leftHeight,rightHeight)+64);
        var visual=new DrawingVisual();
        using(var drawing=visual.RenderOpen())
        {
            drawing.DrawRectangle(UI.Brush("#202424"),null,new Rect(0,0,leftWidth+rightWidth+48,height));
            double paintedWidth=runtime.PixelWidth*runtimeScale;
            drawing.DrawImage(runtime,new Rect(16+(leftWidth-paintedWidth)/2,32,paintedWidth,leftHeight));
            drawing.DrawImage(settings,new Rect(leftWidth+32,32,rightWidth,rightHeight));
        }
        var bitmap=new RenderTargetBitmap((int)(leftWidth+rightWidth+48),height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output=File.Create(destination);
        encoder.Save(output);
    }
}
