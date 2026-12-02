using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class FinderProfilePreviewChecks
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("MayFinder profile comparisons require isolated diagnostics.");
        var finder=app.MayFinder??throw new InvalidOperationException("MayFinder diagnostic window is unavailable.");
        var rail=finder.EdgeMonitoring??throw new InvalidOperationException("MayFinder diagnostic monitoring is unavailable.");
        var displays=DockDisplaySnapshot.Read();
        var primary=displays.FirstOrDefault(display=>display.Primary)??displays.First();
        var settings=app.Settings;
        settings.DisplayMode="Selected";settings.Monitor=settings.StartMenuMonitor=primary.Id;
        settings.StartMenuEnabled=true;settings.MayFinderControlsAutoHide=settings.MayFinderLeftCapsuleAutoHide=settings.MayFinderMonitoringAutoHide=false;
        settings.MayFinderMonitoringAutoHideOverrides.Clear();settings.MayFinderMonitoringScaleOverrides.Clear();
        settings.MayFinderMonitoringMoveOverrides.Clear();settings.MayFinderMonitoringSnapOverrides.Clear();
        finder.Widgets.SetDiskFixture([new("D:",600L*1024*1024*1024,1024L*1024*1024*1024)],
            [new("D:",27,3*1024*1024,256*1024)]);
        for(int index=0;index<2;index++)
        {
            bool compact=index==0;
            string profile=compact?"A":"B";
            settings.MayFinderStyle=compact?"Dark":"Light";
            settings.StartMenuCorner=compact?"TopLeft":"BottomRight";
            settings.DockEdge=compact?"Top":"Floating";settings.Preset=compact?"Mac":"iPhone";
            settings.Horizontal=compact?24:72;settings.Top=compact?0:108;
            settings.Width=compact?220:520;settings.Height=compact?34:62;settings.Radius=compact?9:31;
            MayFinderSlotSettings.Select(settings,compact?"Network":"Timer");
            settings.MayFinderLeftCapsuleWidth=compact?120:318;settings.MayFinderLeftCapsuleHeight=compact?34:66;
            settings.MayFinderRightCapsuleWidth=compact?152:366;settings.MayFinderRightCapsuleHeight=compact?36:62;
            settings.MayFinderEdgeCpuEnabled=settings.MayFinderEdgeGpuEnabled=compact;
            settings.MayFinderEdgeRamEnabled=settings.MayFinderEdgeDiskEnabled=false;
            settings.MayFinderEdgeNetworkEnabled=settings.MayFinderEdgeDiskActivityEnabled=!compact;
            settings.MayFinderEdgeDriveIds=compact?[]:["D:"];
            settings.MayFinderMonitoringPositions.Clear();
            if(!compact)settings.MayFinderMonitoringPositions["network"]=new(){Monitor=primary.Id,X=.52,Y=.32};
            app.ChangeSettings();
            await Task.Delay(160);
            finder.DiagnosticPositionCapsules();
            rail.DiagnosticShow(primary.WorkArea,primary.Scale,settings.StartMenuCorner,MayFinderDrivePins.Selected(settings),
                MayFinderEdgePolicy.Configured(settings),true);
            await Task.Delay(130);
            finder.TrafficWindow.UpdateLayout();finder.ToolsWindow.UpdateLayout();rail.UpdateLayout();
            string prefix=Path.Combine(directory,"profile-"+profile+"-finder");
            string runtimePath=prefix+"-runtime.png",settingsPath=prefix+"-settings.png";
            var runtimeLeft=(SurfaceBorder)finder.TrafficWindow.Content;
            var runtimeRight=(SurfaceBorder)finder.ToolsWindow.Content;
            StartVisualDiagnostics.Save(runtimeLeft,runtimePath,2);
            StartVisualDiagnostics.Save(runtimeRight,prefix+"-runtime-right.png",2);
            StartVisualDiagnostics.Save(rail,prefix+"-runtime-pins.png",2);

            var window=new SettingsWindow(app){Width=1330,Height=900};
            try
            {
                window.Show();window.OpenCategory("MayFinder");
                var left=await Select(window,"Left capsule","MayFinderLeftSlot","MayFinderSampleLeftCapsule");
                check("Finder profile "+profile+" settings opens the real left-cap capsule preview",left?.Child is SurfaceBorder);
                if(left?.Child is SurfaceBorder sampleLeft)
                {
                    var sampleText=Diagnostics.Descendants(sampleLeft).OfType<TextBlock>().Single().Text;
                    var liveText=Diagnostics.Descendants(runtimeLeft).OfType<TextBlock>().Single().Text;
                    string firstLine=Localization.Text("Timer");
                    check("Finder profile "+profile+" slot content matches its source in runtime and is synthetic in Settings",
                        compact?sampleText.StartsWith("↑ ",StringComparison.Ordinal)&&liveText.StartsWith("↑ ",StringComparison.Ordinal):
                        sampleText.StartsWith(firstLine+"\n",StringComparison.Ordinal)&&liveText.StartsWith(firstLine+"\n",StringComparison.Ordinal));
                    var liveLabel=Diagnostics.Descendants(runtimeLeft).OfType<TextBlock>().Single();
                    liveLabel.Text=sampleText;
                    runtimeLeft.UpdateLayout();
                    StartVisualDiagnostics.Save(runtimeLeft,runtimePath,2);
                    check("Finder profile "+profile+" paired native views receive identical synthetic text",liveLabel.Text==sampleText);
                    CheckSize(sampleLeft,runtimeLeft,"left");
                    StartVisualDiagnostics.Save(window,settingsPath);
                    ProfilePreviewDiagnostics.SavePair(runtimePath,settingsPath,prefix+"-comparison.png");
                }

                var right=await Select(window,"Capsule sizes","MayFinderRightCapsuleWidth","MayFinderSampleRightCapsule");
                check("Finder profile "+profile+" settings opens the operational right-cap visual",right?.Child is SurfaceBorder);
                if(right?.Child is SurfaceBorder sampleRight)
                {
                    CheckSize(sampleRight,runtimeRight,"right");
                    string[] ButtonKeys(DependencyObject visual)=>Diagnostics.Descendants(visual).OfType<Button>().Select(UI.Identity).ToArray();
                    check("Finder profile "+profile+" preview preserves the four controls in runtime order",ButtonKeys(sampleRight).SequenceEqual(ButtonKeys(runtimeRight))&&ButtonKeys(runtimeRight).Length==4);
                    StartVisualDiagnostics.Save(sampleRight,prefix+"-preview-right.png",2);
                    ProfilePreviewDiagnostics.SavePair(prefix+"-runtime-right.png",prefix+"-preview-right.png",prefix+"-right-pair.png");
                }
                await Select(window,"Edge monitoring",compact?"MayFinderEdgeCpuEnabled":"MayFinderEdgeNetworkEnabled",null);
                var previewIds=Diagnostics.Descendants(window).OfType<Button>().Select(AutomationProperties.GetAutomationId)
                    .Where(id=>id.StartsWith("MayFinderSampleEdgePin:",StringComparison.Ordinal)).Select(id=>id["MayFinderSampleEdgePin:".Length..]).ToArray();
                var runtimeIds=Diagnostics.Descendants(rail).Concat(rail.FloatingWindows.SelectMany(Diagnostics.Descendants))
                    .OfType<Button>().Select(AutomationProperties.GetAutomationId)
                    .Where(id=>id.StartsWith("EdgePin:",StringComparison.Ordinal)).Select(id=>id["EdgePin:".Length..]).ToArray();
                string[] expected=PanelSettingPreviewScene.FinderPreviewPins(settings,primary,displays).Select(pin=>pin.Id).ToArray();
                check("Finder profile "+profile+" profile-specific pin set and rail order match",
                    previewIds.SequenceEqual(expected)&&runtimeIds.OrderBy(id=>id).SequenceEqual(expected.OrderBy(id=>id))
                    &&runtimeIds.Where(id=>!settings.MayFinderMonitoringPositions.ContainsKey(id))
                        .SequenceEqual(expected.Where(id=>!settings.MayFinderMonitoringPositions.ContainsKey(id))));
                if(!compact)
                {
                    var floating=rail.FloatingWindows.SingleOrDefault();
                    var bounds=PanelSettingPreviewScene.FinderPreviewPins(settings,primary,displays).Single(pin=>pin.Id=="network").Bounds;
                    if(floating!=null)
                    {
                        var actual=MayFinderWindow.ScreenBounds(floating);
                        check("Finder profile B floating network pin matches its saved work-area anchor",
                            Math.Abs((actual.X-primary.Bounds.X)/primary.Scale-bounds.X)<=2&&Math.Abs((actual.Y-primary.Bounds.Y)/primary.Scale-bounds.Y)<=2);
                        StartVisualDiagnostics.Save(floating,prefix+"-runtime-floating.png",2);
                    }
                    else check("Finder profile B shows its floating network pin",false);
                }
                StartVisualDiagnostics.Save(window,prefix+"-settings-pins.png");
            }
            finally{window.Close();rail.Hide();}
            void CheckSize(FrameworkElement sample,FrameworkElement live,string side)
                =>check("Finder profile "+profile+" "+side+" preview preserves runtime width and height",
                    Math.Abs(sample.ActualWidth-live.ActualWidth)<2&&Math.Abs(sample.ActualHeight-live.ActualHeight)<2);
        }
    }

    private static async Task<PreviewSampleHost?> Select(SettingsWindow window,string section,string key,string? sampleId)
    {
        var group=Diagnostics.Descendants(window).OfType<Expander>().FirstOrDefault(item=>UI.Identity(item)=="section:"+section);
        if(group!=null){group.IsExpanded=true;window.UpdateLayout();}
        var button=Diagnostics.Descendants(window).OfType<Button>().FirstOrDefault(item=>AutomationProperties.GetAutomationId(item)=="preview:"+key);
        if(button==null)return null;
        button.BringIntoView();button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(130);window.UpdateLayout();
        return sampleId==null?null:Diagnostics.Descendants(window).OfType<PreviewSampleHost>()
            .FirstOrDefault(item=>AutomationProperties.GetAutomationId(item)==sampleId);
    }
}
