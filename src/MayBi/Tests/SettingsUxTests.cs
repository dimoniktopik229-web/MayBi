using System;
using System.Linq;
using System.Windows.Media;

namespace MayBi;

internal static class SettingsUxTests
{
    internal static void Run(Action<string,Action> test)
    {
        void Assert(bool value){if(!value)throw new Exception("Settings UX invariant failed");}
        test("Every setting row icon is its own valid glyph",()=>
        {
            var paths=SettingsRowIcons.All;
            Assert(paths.Count>=150 && paths.Values.Distinct(StringComparer.Ordinal).Count()==paths.Count);
            foreach(var path in paths.Values)Assert(!Geometry.Parse(path).Bounds.IsEmpty);
        });
        test("One turn of the wheel always moves a slider that snaps to ticks",()=>
        {
            double? Turn(double value,double small,double tick,int direction,bool big=false,double large=1,double minimum=0,double maximum=100)=>
                SettingsSliderWheel.Next(value,minimum,maximum,small,large,tick,direction,big);
            Assert(Turn(50,.1,1,1)==51 && Turn(50,.1,1,-1)==49 && Turn(50,.1,5,1)==55 && Turn(50,.5,1,1)==51 && Turn(51,.5,1,-1)==50);
            Assert(Math.Abs(Turn(.5,.1,.05,1,maximum:1)!.Value-.6)<1e-9 && Math.Abs(Turn(.5,.01,.05,1,maximum:1)!.Value-.55)<1e-9 && Math.Abs(Turn(.5,.01,.05,-1,maximum:1)!.Value-.45)<1e-9);
            Assert(Turn(50,2,0,1)==52 && Turn(50,.1,0,1)==50.1 && Turn(50,0,0,1)==51);
            Assert(Turn(50,1,1,1,big:true,large:10)==60 && Turn(50,1,1,1,big:true)==55 && Turn(50,.1,5,-1,big:true)==45);
            Assert(Turn(100,.1,1,1)==100 && Turn(0,.1,1,-1)==0 && Turn(99.5,.1,1,1)==100 && Turn(3,.1,1,-1,minimum:3,maximum:9)==3);
            Assert(Turn(5,0,0,1,minimum:5,maximum:5)==null);
        });
        test("The file manager comparison names what really opens folders",()=>
        {
            string Opens(string provider,bool replaced,params string[] installed)=>ExplorerLaunch.OpensFolders(new Settings{FileManagerProvider=provider,ExplorerReplacementEnabled=replaced},
                name=>name=="Explorer"||installed.Contains(name));
            foreach(string provider in new[]{"MayFiles","Files","Explorer"})
                Assert(Opens(provider,true,"MayFiles","Files")==provider && Opens(provider,false,"MayFiles","Files")=="Explorer" && Opens(provider,true)=="Explorer");
            Assert(Opens("Files",true,"MayFiles")=="Explorer" && Opens("unknown",true,"MayFiles")=="MayFiles" && Opens("unknown",true)=="Explorer");
            // The same choice as the opening itself.
            foreach(string provider in new[]{"MayFiles","Files","Explorer"})
            {
                bool available=ExplorerLaunch.IsProviderAvailable(provider);System.Diagnostics.ProcessStartInfo? started=null;
                ExplorerShellCommand.DispatchProvider(provider,available&&provider!="Explorer"?"synthetic.exe":null,null,false,command=>{started=command;return true;});
                Assert(started!.FileName.EndsWith("explorer.exe",StringComparison.OrdinalIgnoreCase)==(ExplorerLaunch.Opens(provider,ExplorerLaunch.IsProviderAvailable)=="Explorer"));
            }
        });
        test("The settings shortcut gives way to the person's own shortcut",()=>
        {
            var settings=new Settings();
            Assert(!SettingsHotkey.GivesWay(settings));
            settings.HotkeyModifiers=SettingsHotkey.Modifiers;settings.HotkeyKey=SettingsHotkey.Key;settings.Normalize();
            Assert(SettingsHotkey.GivesWay(settings));
            settings.HotkeyEnabled=false;
            Assert(!SettingsHotkey.GivesWay(settings));
        });
        test("Settings save feedback names changed preferences without exposing personal content",()=>
        {
            var settings=new Settings();var before=System.Text.Json.JsonSerializer.SerializeToElement(settings);
            settings.CoverAmbient=!settings.CoverAmbient;settings.Width=444;settings.CountdownSoundFile="C:/private/example";
            string message=SettingsChangeFeedback.Describe(before,settings);
            Assert(message.StartsWith("Saved · ") && message.Contains("Ambient light: ") && message.Contains("Closed dock width: 444") && !message.Contains("private"));
        });
        test("Settings feedback and Undo share one immutable committed snapshot",()=>
        {
            var settings=new Settings();double oldWidth=settings.Width;bool oldAmbient=settings.CoverAmbient;
            var before=System.Text.Json.JsonSerializer.SerializeToElement(settings);
            settings.Width=444;settings.CoverAmbient=!oldAmbient;settings.CountdownSoundFile="C:/private/example";
            var after=System.Text.Json.JsonSerializer.SerializeToElement(settings);
            string message=SettingsChangeFeedback.Describe(before,after);
            Assert(message==SettingsChangeFeedback.Describe(before,settings));
            settings.Width=555;settings.CoverAmbient=oldAmbient;
            Assert(SettingsChangeFeedback.Describe(before,after)==message && message.Contains("Closed dock width: 444") && !message.Contains("private"));
            var undo=SettingsWindow.ChangedUndoValues(before,after);
            Assert(undo.Count==2 && undo["Width"].GetDouble()==oldWidth && undo["CoverAmbient"].GetBoolean()==oldAmbient);
            Assert(SettingsWindow.ChangedUndoValues(after,after).Count==0);
        });
        test("Voice end action retains a filled stop icon in wrapped and inline layouts",()=>
        {
            foreach(bool wrap in new[]{false,true})
            {
                var button=AssistantControls.Action("Start conversation","mic",()=>{},true);
                if(wrap && button.Content is System.Windows.Controls.StackPanel row)
                {var children=row.Children.Cast<System.Windows.UIElement>().ToArray();row.Children.Clear();var grid=new System.Windows.Controls.Grid();foreach(var child in children)grid.Children.Add(child);button.Content=grid;}
                AssistantControls.SetActionText(button,"End conversation");
                var content=(System.Windows.Controls.Panel)button.Content;
                Assert(content.Children[0] is System.Windows.Shapes.Path path && path.Fill!=null && path.Data.Bounds.Width>0 && path.Width==14);
                AssistantControls.SetActionText(button,"Start conversation");
                Assert(content.Children[0] is System.Windows.Controls.Viewbox);
            }
        });
        test("Settings backdrop gates and native errors are explicit and fail closed",()=>
        {
            var ready=new SettingsBackdrop.Conditions(true,false,true,false,false);int calls=0;
            int Apply(int type){calls++;return 0;}
            foreach(var blocked in new[]{ready with{Supported=false},ready with{HighContrast=true},ready with{Transparency=false},ready with{EnergySaver=true},ready with{Remote=true}})
            {var result=SettingsBackdrop.Resolve("Native Acrylic",blocked,Apply);Assert(!result.Native && result.Actual=="Solid" && result.Reason.Length>0);}
            Assert(calls==0);
            foreach(string name in new[]{"Native Mica","Native Acrylic"})
            {
                int seen=0;var ok=SettingsBackdrop.Resolve(name,ready,type=>{seen=type;return 0;});Assert(ok.Native && seen==(name=="Native Mica"?2:3));
                var failure=SettingsBackdrop.Resolve(name,ready,_=>unchecked((int)0x80070057));Assert(!failure.Native && failure.Actual=="Solid" && failure.Status.Contains("80070057"));
            }
            Assert(SettingsBackdrop.Resolve("Solid",ready,Apply).Actual=="Solid" && calls==0);
            Assert(SettingsBackdrop.Resolve("Simulated glass",ready,Apply).Actual=="Simulated glass" && calls==0);
            Assert(SettingsBackdrop.Requested(new Settings())=="Solid" && SettingsBackdrop.Requested(new Settings{GlassStyle=false})=="Solid");
            Assert(SettingsBackdrop.Resolve("unknown",ready,Apply).Actual=="Solid" && calls==0);
            Assert(CustomizationProfile.CustomizationKeys.Contains("SettingsMaterial") && PreferenceReset.Categories["SettingsWindowAppearance"].Contains("SettingsMaterial"));
        });
        test("Settings material persists independently and old layouts preserve the selection",()=>
        {
            var settings=new Settings{SettingsMaterial="Native Acrylic",GlassStyle=false};
            var restored=System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(settings))!;
            restored.Normalize();Assert(restored.SettingsMaterial=="Native Acrylic" && !restored.GlassStyle);
            var imported=new Settings();CustomizationProfile.Import(CustomizationProfile.Export(settings),imported);
            Assert(imported.SettingsMaterial=="Native Acrylic" && !imported.GlassStyle);
            CustomizationProfile.Import("{\"format\":\"luma.layout.v1\",\"values\":{\"GlassStyle\":true}}",imported);
            Assert(imported.SettingsMaterial=="Native Acrylic" && imported.GlassStyle);
            imported.SettingsMaterial="invalid";imported.Normalize();Assert(SettingsBackdrop.Requested(imported)=="Solid");
        });
        test("Every registered Settings example is unique and renders without a running app",()=>
        {
            Assert(SettingsScene.Sections.Contains("Updates") && SettingsScene.Sections.Contains("Reset preferences") && SettingsScene.Sections.Distinct().Count()==SettingsScene.Sections.Length);
            foreach(string kind in SettingsScene.Sections)
            {
                var scene=new SettingsScene(kind,new Settings());scene.Measure(new System.Windows.Size(420,200));scene.Arrange(new System.Windows.Rect(0,0,420,200));scene.UpdateLayout();
                var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(420,200,96,96,PixelFormats.Pbgra32);bitmap.Render(scene);
            }
        });
        test("Settings bounds fit small, detached and scaled work areas",()=>
        {
            foreach(double scale in new[]{1d,1.5,2})
            foreach(var area in new[]{new System.Windows.Rect(0,0,480*scale,300*scale),new System.Windows.Rect(-1920,80,1280,720)})
            {
                var result=SettingsWindow.FitWorkingArea(new System.Windows.Rect(2800,-800,1700,1200),area,scale);
                Assert(area.Contains(result) && result.Width>=Math.Min(480*scale,area.Width) && result.Height>=Math.Min(300*scale,area.Height));
            }
        });
        test("Interactive Settings movement crosses adjacent displays before containment",()=>
        {
            var left=new System.Windows.Rect(0,0,1920,1080);var right=new System.Windows.Rect(1920,0,1920,1080);
            foreach(int x in new[]{1000,1300,1500,1700,1900,2100})
            {
                var moving=new System.Windows.Rect(x,100,900,700);
                var area=x+moving.Width/2<1920?left:right;
                var result=SettingsWindow.ShouldFitSettingsBounds(true,false)?SettingsWindow.FitWorkingArea(moving,area,1):moving;
                Assert(result==moving);
            }
            var destination=new System.Windows.Rect(2100,100,900,700);
            Assert(SettingsWindow.ShouldFitSettingsBounds(false,false) && SettingsWindow.FitWorkingArea(destination,right,1)==destination);
            var detached=new System.Windows.Rect(2600,-100,900,700);
            Assert(SettingsWindow.ShouldFitSettingsBounds(true,true) && left.Contains(SettingsWindow.FitWorkingArea(detached,left,1)));
            var scaled=new System.Windows.Rect(1700,900,1100,780);
            Assert(right.Contains(SettingsWindow.FitWorkingArea(scaled,right,1.5)));
        });
        test("Widget labels and caption have separate measured tile space",()=>
        {
            var settings=new Settings();foreach(var widget in settings.Widgets)widget.Enabled=true;
            foreach(double dpi in new[]{1d,1.5,2})
            {
                var tiles=SettingsScene.WidgetTiles(settings,dpi);Assert(tiles.Length==settings.Widgets.Count);
                foreach(var tile in tiles)Assert(tile.Label.Width<=tile.Bounds.Width-12+.01 && tile.Label.Height<=tile.Bounds.Height-12+.01);
                Assert(tiles.Any(tile=>tile.Bounds.Height>28));
                var scene=new SettingsScene("Enabled widgets & order",settings);scene.Measure(new System.Windows.Size(420,double.PositiveInfinity));Assert(scene.DesiredSize.Height>=tiles.Last().Bounds.Bottom+42);
            }
        });
        test("Tool preferences migrate without deleting old data or enabling new hover pages",()=>
        {
            var s=new Settings{Widgets=new(){new(){Id="tools"}},Tools=new(){new(){Id="files",Enabled=false},new(){Id="files"},new(){Id="bad"}}};s.Normalize();
            Assert(s.Tools.Count==Settings.ToolNames.Count && !s.ToolEnabled("files") && s.ToolEnabled("notes") && s.HoverViews.Count==HoverPagePolicy.Ids.Length && !s.HoverViews.Single(v=>v.Id=="clips").Enabled && !s.HoverViews.Single(v=>v.Id=="tasks").Enabled);
            var target=new Settings();CustomizationProfile.Import(CustomizationProfile.Export(s),target);Assert(!target.ToolEnabled("files") && target.ToolEnabled("tasks"));
        });
        test("Leaving a scrolling media title restores its bounded ellipsis layout",()=>
        {
            var text=new System.Windows.Controls.TextBlock{Text=new string('W',180)};var label=new MarqueeLabel(text);
            label.Measure(new System.Windows.Size(90,24));label.Arrange(new System.Windows.Rect(0,0,90,24));
            text.Width=2000;text.TextTrimming=System.Windows.TextTrimming.None;
            label.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=System.Windows.Input.Mouse.MouseLeaveEvent});
            Assert(double.IsNaN(text.Width) && text.TextTrimming==System.Windows.TextTrimming.CharacterEllipsis && label.ClipToBounds);
        });
        test("Selected media meters match Spotify desktop and packaged identities without including Discord",()=>
        {
            Assert(AudioService.MediaProcessMatches("Spotify.exe","Spotify") && AudioService.MediaProcessMatches("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify","Spotify") && !AudioService.MediaProcessMatches("Spotify.exe","Discord") && !AudioService.MediaProcessMatches("Discord.exe","Spotify"));
        });
        test("Layout and visibility settings have concrete explanations",()=>
        {
            foreach(string name in new[]{"Content size","Content inset","Two-stage reveal","Tuck above maximized apps","Reduce motion","Glass intensity"})Assert(SettingsWindow.SettingDescription(name).Length>30);
        });
        test("Color picker constructs and applies its hue template under the application theme",()=>
        {
            var application=System.Windows.Application.Current ?? new System.Windows.Application();
            application.Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary{Source=new Uri("/MayBi;component/Theme.xaml",UriKind.Relative)});
            var picker=new ColorPicker("Test color","#182028",new[]{"#FFFFFF"},Array.Empty<string>(),_=>{},_=>{});
            var hue=(System.Windows.Controls.Slider)typeof(ColorPicker).GetField("hue",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(picker)!;
            var editor=(System.Windows.Controls.StackPanel)picker.Children[1];Assert(editor.Visibility==System.Windows.Visibility.Collapsed);
            ((System.Windows.Controls.Button)picker.Children[0]).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));Assert(editor.Visibility==System.Windows.Visibility.Visible);
            hue.ApplyTemplate();
            Assert(hue.Template.FindName("PART_Track",hue) is System.Windows.Controls.Primitives.Track && picker.Value=="#182028");
        });
        test("Monitor rows reattach after repeated scroll-owner and legacy-panel rebuilds",()=>
        {
            var rows=new System.Windows.Controls.StackPanel();
            var original=UI.Scroll(rows);
            OverlayWindow.DetachMonitorRows(rows);
            var rebuilt=UI.Scroll(rows);
            Assert(original.Content==null && ReferenceEquals(rows.Parent,rebuilt));
            OverlayWindow.DetachMonitorRows(rows);
            var classic=new System.Windows.Controls.StackPanel();classic.Children.Add(rows);
            OverlayWindow.DetachMonitorRows(rows);
            var compact=UI.Scroll(rows);
            Assert(rebuilt.Content==null && classic.Children.Count==0 && ReferenceEquals(rows.Parent,compact));
        });
        test("Color picker HSV preserves RGB colors and bounded channels",()=>
        {
            foreach(var c in new[]{Colors.Black,Colors.White,Colors.Red,Colors.Lime,Colors.Blue,Color.FromRgb(24,32,40),Color.FromRgb(211,41,187)})
            {var hsv=ColorPicker.ToHsv(c);Assert(ColorPicker.FromHsv(hsv.hue,hsv.saturation,hsv.value)==c);Assert(ColorPicker.Format(c).Length==7);}
            Assert(ColorPicker.FromHsv(360,2,-1)==Colors.Black && ColorPicker.FromHsv(-60,1,1)==Colors.Magenta);
        });
        test("Presentation settings normalize safely and retain independent choices",()=>
        {
            var s=new Settings{ClosedMediaContent="invalid",ClosedMediaIcon="invalid",CategoryStyle="invalid",LaunchStyle="Icons",VisibilityHotkeyKey="?",VisibilityHotkeyModifiers="bad",RecentColors=new(){"bad","#182028","#182028"},BoldMediaTitle=false,BoldHeadings=true};s.Normalize();
            Assert(s.ClosedMediaContent=="Title" && s.ClosedMediaIcon=="Waveform" && s.CategoryStyle=="Dots" && s.LaunchStyle=="Icons" && s.VisibilityHotkeyKey=="H" && s.VisibilityHotkeyModifiers=="Ctrl+Alt" && s.RecentColors.Count==1 && !s.BoldMediaTitle && s.BoldHeadings && !s.HideMaximized);
        });
        test("Control colors validate and profile preferences preserve navigation",()=>
        {
            var s=new Settings{ControlFill="bad",ControlBorder="bad",SelectionFill="bad"};s.Normalize();Assert(s.ControlFill=="#16171B" && s.ControlBorder=="#303238" && s.SelectionFill=="#34373E");
            s.ControlFill="#151922";s.ControlBorder="#414958";s.SelectionFill="#283B54";s.PanelSwipe=false;var target=new Settings();CustomizationProfile.Import(CustomizationProfile.Export(s),target);Assert(target.ControlFill==s.ControlFill && target.ControlBorder==s.ControlBorder && target.SelectionFill==s.SelectionFill && !target.PanelSwipe);
        });
        test("Control contrast follows light and dark custom surfaces",()=>
        {Assert(((SolidColorBrush)UI.ContrastText("#FFFFFF")).Color==Color.FromRgb(17,19,23) && ((SolidColorBrush)UI.ContrastText("#101114")).Color==Colors.White);});
        test("Presentation profiles exclude personal application identities and machine hotkeys",()=>
        {
            var s=new Settings{ClosedMediaContent="Waveform",ClosedMediaIcon="Artwork",CategoryStyle="Icons",LaunchStyle="Text",VisibilityHotkeyKey="Q",HotkeyKey="Z",Shortcuts=new(){new(){Name="Private",Target="explorer.exe",AppId="PrivateAppId"}}};var encoded=CustomizationProfile.Export(s);
            Assert(!encoded.Contains("Private") && !encoded.Contains("Hotkey"));var target=new Settings();CustomizationProfile.Import(encoded,target);Assert(target.ClosedMediaContent=="Waveform" && target.ClosedMediaIcon=="Artwork" && target.CategoryStyle=="Dots" && target.LaunchStyle=="Text" && target.VisibilityHotkeyKey=="H" && target.HotkeyKey=="I");
        });
    }
}
