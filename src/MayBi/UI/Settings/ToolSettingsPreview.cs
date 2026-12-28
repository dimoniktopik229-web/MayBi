using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

internal static class ToolSettingsPreview
{
    internal const string WidgetPreviewOnly="This item is temporarily on in the preview. Use its switch and choose Apply to show it in MayBi.";
    internal const string HoverPreviewOnly="Hover preview is temporarily on here. Turn on Preview on hover and choose Apply to use it in MayBi.";
    internal const string StopwatchPreviewOnly="The preview shows a sample stopwatch. The controls in Settings operate your saved stopwatch.";
    internal const string SystemHoverUnavailable="System monitor opens separately from the hover pages.";
    private static readonly DateTime sampleTime=new(2026,11,30,14,35,8);
    private static readonly Action noAction=()=>{};
    private static Brush Ink=>Accessibility.HighContrast?SystemColors.WindowTextBrush:MayFinderAppearance.Ink;
    private static Brush Quiet=>Accessibility.HighContrast?SystemColors.WindowTextBrush:MayFinderAppearance.Muted;

    internal static bool CoversOption(string category,string section,string key)=>category switch
    {
        "Content"=>Is(key,"Show context suggestions")||section is "Feature usage" or "Clipboard history" or
            "Enabled widgets & order" or "Function icons" or "Focus sessions" or "Stopwatch" or "Hover pages" or "Quick access tiles",
        "DesktopTools"=>section is "Floating notes" or "Microphone ducking" or "File to phone",
        "Clipboard" or "Weather" or "System" or "Launch" or "ModeFeatures" or "ActivityCapsules" or "CaptureTools" or
            "OrganizationTools" or "SmartWarnings" or "Wallpapers" or "AI"=>true,
        _=>false
    };

    internal static FrameworkElement? TryCreate(string category,string section,FrameworkElement source,Settings draft)
    {
        string key=UI.Identity(source);
        return category switch
        {
            "Content"=>Content(section,key,source,draft),
            "Clipboard"=>Clipboard(key,draft),
            "Weather"=>Island(draft,"weather",page:Weather(draft),replacePage:true),
            "System"=>section=="Clock"?Island(draft,"clock",page:Clock(draft)):
                Island(draft,"system",page:SystemStatus(key,draft)),
            "Launch"=>Island(draft,"shortcuts",page:Launch(source,draft),replacePage:true),
            "ModeFeatures"=>Modes(key,source,draft),
            "ActivityCapsules"=>Activities(key,draft),
            "CaptureTools"=>section=="Text from screen"?Recognition(source,draft):Recording(key,draft),
            "DesktopTools"=>section switch
            {
                "Floating notes"=>Notes(key,source,draft),
                "Microphone ducking"=>Ducking(draft),
                "File to phone"=>Phone(draft),
                _=>null
            },
            "OrganizationTools"=>Organization(section,key,draft),
            "SmartWarnings"=>Warnings(key,source,draft),
            "Wallpapers"=>Wallpaper(key,source,draft),
            "AI"=>Assistant(key,source,draft),
            _=>null
        };
    }

    internal static bool SupportsAction(string category,string section,FrameworkElement source)
    {
        string key=UI.Identity(source);
        return category switch
        {
            "Content"=>section=="Function icons"&&(Is(key,"Restore default icon")||FunctionIconCatalog.Icons.Any(icon=>Is(key,icon.Caption)))||
                section=="Stopwatch"&&Is(key,"Preview stopwatch"),
            "ModeFeatures"=>Is(key,"Apply profile","Save current settings to this profile","Restore previous settings","Resume rules","Add rule","Delete rule","Choose application…"),
            "Launch"=>Is(key,"Add installed app","Move up","Move down","Remove","Choose file","Choose folder","Add shortcut"),
            "ActivityCapsules"=>key.StartsWith("CapsuleLeft",StringComparison.Ordinal)||Is(key,"Set up an event countdown")||
                key.StartsWith("Raise priority: ",StringComparison.Ordinal)||key.StartsWith("Lower priority: ",StringComparison.Ordinal),
            "CaptureTools"=>Is(key,"Choose recording folder…"),
            "DesktopTools"=>Is(key,"Open floating notes","Choose ducking applications","Open file to phone","Preview existing notes arrangement","Confirm note arrangement"),
            "OrganizationTools"=>Is(key,"Open local activity history","Clear local activity history","Open notifications","Clear MayBi notification history","Open download arrivals","Open PC status"),
            "Wallpapers"=>Is(key,"Apply wallpaper","Open Wallpaper Engine","Pause / resume","Stop MayBi video wallpapers",
                "Add images or videos…","Remove from library","Apply wallpaper properties"),
            _=>false
        };
    }

    private static bool Is(string key,params string[] ids)=>ids.Any(id=>key==id||key==Localization.Text(id));

    private static Border Frame(Settings s,UIElement child,Thickness? padding=null)
    {
        var palette=MayFinderAppearance.For(s);
        var frame=palette.Card(child,15);
        frame.Padding=padding??new(12);
        ThemeInk.SetTone(frame,Accessibility.HighContrast?Tone.Fixed:palette.Light?Tone.Light:Tone.Dark);
        return frame;
    }

    private static StackPanel Group(params UIElement[] children)
    {
        var panel=new StackPanel();
        foreach(var child in children)panel.Children.Add(child);
        return panel;
    }

    private static TextBlock Caption(string id,double size=12)=>UI.Caption(id,size,Ink);
    private static TextBlock Detail(string text)=>new()
    {
        Text=text,Foreground=Quiet,FontSize=11,TextWrapping=TextWrapping.Wrap,Margin=new(0,5,0,0)
    };
    private static TextBlock Note(string id)=>Detail(Localization.Text(id));

    private static FrameworkElement Outcome(Settings s,string icon,string title,string detail)
    {
        var symbol=Icons.Create(icon,17,Ink);
        symbol.VerticalAlignment=VerticalAlignment.Top;
        symbol.Margin=new(0,2,9,0);
        var row=new DockPanel{Children={symbol,Group(Caption(title,13),Detail(detail))}};
        return Frame(s,row);
    }

    private static FrameworkElement? Content(string section,string key,FrameworkElement source,Settings s)=>section switch
    {
        _ when Is(key,"Show context suggestions")=>ContextTiles(s),
        "Feature usage" when Is(key,"Connect to music apps")=>Group(
            Island(s,"media",sampleActivity:s.MediaIntegrationEnabled),
            Note(s.MediaIntegrationEnabled?"Media source picker":"Off disconnects Windows media sessions and releases track artwork. It leaves playback in your music app untouched.")),
        "Feature usage" when Is(key,"Watch for completed downloads")=>Outcome(s,"downloads","Download arrivals",
            s.DownloadsEnabled?"12:30 · report.pdf":Localization.Text("Off")),
        "Feature usage"=>Island(s,null),
        "Clipboard history"=>Clipboard(key,s),
        "Enabled widgets & order" when Is(key,"Show Status tab")=>Group(Island(s,"clock",settingsDesktop:true),
            Note("Clock and battery keep their own switches. Status visibility applies to the compact open panel.")),
        "Enabled widgets & order"=>WidgetPreview(s,WidgetId(key,"widgets")),
        "Function icons"=>FunctionIcon(source,s),
        "Focus sessions"=>Island(s,"focus"),
        "Stopwatch"=>Group(Note(StopwatchPreviewOnly),WidgetPreview(s,"stopwatch")),
        "Hover pages"=>WidgetPreview(s,WidgetId(key,"hover"),hover:true),
        "Quick access tiles"=>QuickAccess(s,WidgetId(key,"quick-access")),
        _=>null
    };

    private static FrameworkElement ContextTiles(Settings s)
    {
        var tiles=new QuickAccessView(s.QuickAccessTiles,(_,_)=>{},noAction,glass:IslandCaptionInk.Glass(s),draft:s)
        {
            IsHitTestVisible=false
        };
        if(!s.ContextSuggestionsEnabled)return Frame(s,Group(tiles,Note("Context suggestions are hidden.")));
        var suggested=UI.CaptionButton("Open timers",noAction);
        suggested.IsHitTestVisible=false;
        suggested.Focusable=false;
        suggested.HorizontalAlignment=HorizontalAlignment.Left;
        return Frame(s,Group(tiles,Note("Suggested actions"),suggested,Note("A timer is active")));
    }

    private static string? WidgetId(string key,string scope)
    {
        string prefix=SettingsWindow.WidgetOrderPrefix+scope+":";
        return key.StartsWith(prefix,StringComparison.Ordinal)?key[prefix.Length..]:null;
    }

    private static List<WidgetSetting> WithEnabled(IEnumerable<WidgetSetting> items,string id)
    {
        var copy=items.Select(item=>new WidgetSetting{Id=item.Id,Enabled=item.Enabled||item.Id==id}).ToList();
        if(!copy.Any(item=>item.Id==id))copy.Add(new(){Id=id});
        return copy;
    }

    private static FrameworkElement WidgetPreview(Settings draft,string? id,bool hover=false)
    {
        if(id==null)return Island(draft,null,hover,settingsDesktop:true);
        if(!hover&&id=="system"&&!draft.Widgets.Any(item=>item.Id==id&&item.Enabled))
            return Group(Note("Off"),Island(draft,null,settingsDesktop:true));
        Settings sample=draft;
        bool temporary=hover?!HoverPagePolicy.Pages(draft).Contains(id):!draft.Widgets.Any(item=>item.Id==id&&item.Enabled);
        if(hover&&id=="system")
            return Group(PreviewDependencies.Notice(SystemHoverUnavailable),SystemStatus("",draft));
        if(temporary||hover&&!draft.HoverPeek)
        {
            sample=draft.CopyForPreview();
            if(temporary)
            {
                if(!hover||draft.HoverFollowsWidgets||!HoverPagePolicy.Available(draft,id))sample.Widgets=WithEnabled(draft.Widgets,id);
                if(hover&&!draft.HoverFollowsWidgets)sample.HoverViews=WithEnabled(draft.HoverViews,id);
            }
            if(hover)sample.HoverPeek=true;
        }

        var scene=Group();
        if(temporary)scene.Children.Add(PreviewDependencies.Notice(WidgetPreviewOnly));
        if(hover&&!draft.HoverPeek)scene.Children.Add(PreviewDependencies.Notice(HoverPreviewOnly));
        scene.Children.Add(id=="system"?Island(sample,id,page:SystemStatus("",sample),settingsDesktop:true):Island(sample,id,hover,settingsDesktop:true));
        return scene;
    }

    private static FrameworkElement QuickAccess(Settings draft,string? id)
    {
        bool temporary=id!=null&&draft.QuickAccessTiles.Any(item=>item.Id==id&&!item.Enabled);
        var tiles=temporary?WithEnabled(draft.QuickAccessTiles,id!):draft.QuickAccessTiles;
        var view=new QuickAccessView(tiles,(_,_)=>{},noAction,glass:IslandCaptionInk.Glass(draft),draft:draft){IsHitTestVisible=false};
        if(id!=null)
        {
            var selected=view.Tiles.Children.OfType<Button>().FirstOrDefault(tile=>UI.Identity(tile)=="quick-access-tile:"+id);
            if(selected!=null)
            {
                selected.BorderBrush=Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.NeutralAccent;
                selected.BorderThickness=new(1);
            }
        }
        var frame=Frame(draft,view);
        return temporary?Group(PreviewDependencies.Notice(WidgetPreviewOnly),frame):frame;
    }

    private static ActivityVisual Wave(double width,double height,bool slender)
    {
        var wave=new ActivityVisual{Width=width,Height=height,WaveOnly=true,Slender=slender};
        wave.Sample(.45,.1,0,false,false,true,.3);
        return wave;
    }

    private static FrameworkElement Island(Settings s,string? widget,bool hover=false,FrameworkElement? page=null,bool replacePage=false,bool sampleActivity=true,bool settingsDesktop=false)
    {
        var profile=new IslandProfilePreview(s,sampleActivity);
        var surface=new IslandSurface{IsHitTestVisible=false};
        var layers=new Grid{ClipToBounds=true,Children={surface}};
        bool notch=s.Preset=="Mac"&&s.DockEdge=="Top";
        IslandProfilePreview.ApplySurface(surface,s,false,s.DockEdge);
        FrameworkElement part;
        if(hover)
        {
            layers.Width=s.HoverWidth;
            layers.Height=s.HoverHeight;
            string? selected=profile.HoverPages.Contains(widget)?widget:profile.HoverPages.FirstOrDefault();
            part=profile.Hover(s.HoverWidth,s.HoverHeight,notch,true,selected,null,Wave);
        }
        else
        {
            string? requested=widget==null?null:IslandPanelPresentation.PageFor(widget);
            bool hasPage=profile.PanelPages.Contains(requested);
            string? selected=hasPage?requested:profile.PanelPages.FirstOrDefault();
            double width=profile.PanelWidth(selected,960,s.PanelAutoHeight);
            layers.Width=width;
            layers.MaxHeight=s.PanelAutoHeight?640:s.PanelMaxHeight;
            if(!s.PanelAutoHeight)layers.Height=s.PanelMaxHeight;
            var body=profile.Panel(width,selected,null,Wave,widget);
            if(page!=null)
            {
                if(s.CompactLayout)
                {
                    if(hasPage&&replacePage)body.Children.RemoveAt(body.Children.Count-1);
                    if(!hasPage&&widget!="system")body.Children.Clear();
                }
                else if(!hasPage&&widget!="system")body.Children.Clear();
                if(!hasPage||widget=="system"||replacePage)
                {
                    page.IsHitTestVisible=false;
                    body.Children.Add(page);
                }
            }
            body.LayoutTransform=new ScaleTransform(s.PanelScale,s.PanelScale);
            var parent=new Border{Padding=new(s.PanelPadding,IslandPanelPresentation.Top(s.CompactLayout),s.PanelPadding,12)};
            var scroll=new ScrollViewer
            {
                Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled
            };
            parent.Child=scroll;
            if(profile.SelectedClassicCard is {} card)
                card.Loaded+=(_,_)=>scroll.ScrollToVerticalOffset(card.TranslatePoint(new Point(),body).Y*s.PanelScale);
            part=parent;
        }
        layers.Children.Add(part);
        layers.SizeChanged+=(_,_)=>
        {
            surface.SurfaceWidth=layers.ActualWidth;
            surface.SurfaceHeight=layers.ActualHeight;
            layers.Clip=surface.Contour;
        };
        var fit=Scale(layers,settingsDesktop?204:400);
        if(settingsDesktop)fit.VerticalAlignment=s.DockEdge=="Bottom"?VerticalAlignment.Bottom:VerticalAlignment.Top;
        FrameworkElement framed=settingsDesktop?IslandSettingsPreviewDesktop.Create(fit):fit;
        var viewport=new ScrollViewer{Content=framed,MaxHeight=420,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        bool enlarged=false;
        Button? zoom=null;
        zoom=UI.CaptionButton("Enlarge preview",()=>
        {
            enlarged=!enlarged;
            viewport.Content=null;
            if(enlarged){fit.Child=null;viewport.Content=layers;}
            else{fit.Child=layers;viewport.Content=framed;}
            viewport.HorizontalScrollBarVisibility=enlarged?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;
            zoom!.Content=UI.Caption(enlarged?"Fit preview":"Enlarge preview",11);
        });
        System.Windows.Automation.AutomationProperties.SetAutomationId(zoom,"tool-preview-zoom");
        return Group(viewport,zoom);
    }

    private static Viewbox Scale(FrameworkElement body,double maxHeight=360)=>new()
    {
        Child=body,MaxHeight=maxHeight,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Center
    };

    private static FrameworkElement? FunctionIcon(FrameworkElement source,Settings s)
    {
        int selected=Related<ComboBox>(source,"Choose function")?.SelectedIndex??-1;
        var entries=QuickAccessCatalog.Entries.ToArray();
        if(selected<0||selected>=entries.Length)return null;
        var entry=entries[selected];
        var tile=new QuickAccessView([new WidgetSetting{Id=entry.Id,Enabled=true}],(_,_)=>{},noAction,
            heading:false,glass:IslandCaptionInk.Glass(s),draft:s){IsHitTestVisible=false};
        return Frame(s,tile);
    }

    private static FrameworkElement Clipboard(string key,Settings s)
    {
        if(Is(key,"Temporary clipboard duration","End temporary clipboard on Windows lock"))
        {
            int time=ProductivityService.TemporaryMinutes(s.ClipboardTemporaryMinutes);
            var panel=Group(Caption("Temporary clipboard",14),UI.Text($"{time:0}:00",29,Ink),
                Detail(Localization.Format("{0}:00 of temporary copies → removed from MayBi",time)));
            if(s.ClipboardTemporaryClearOnLock)panel.Children.Add(Note("Locking Windows ends the countdown immediately."));
            return Frame(s,panel);
        }
        var gallery=Group(Caption("Clipboard",15));
        if(s.ClipboardHistory)
        {
            var tiles=new UniformGrid{Columns=2,Margin=new(0,6,0,0)};
            tiles.Children.Add(Frame(s,Group(UI.Text("MayBi",13,Ink),Note("Text"))));
            tiles.Children.Add(new Border
            {
                Margin=new(6,0,0,0),CornerRadius=new(8),Background=UI.Brush("#62858B"),MinHeight=54,
                Child=new TextBlock{Text="#62858B",Foreground=UI.ContrastText("#62858B"),VerticalAlignment=VerticalAlignment.Center,
                    HorizontalAlignment=HorizontalAlignment.Center}
            });
            gallery.Children.Add(tiles);
        }
        gallery.Children.Add(Note(s.ClipboardHistory?"Capture starts when enabled.":"Turning it off clears saved history and images."));
        return Frame(s,gallery);
    }

    private static FrameworkElement Weather(Settings s)
    {
        var sample=WeatherPresentation.Sample(s,DateTimeOffset.Now);
        var summary=new WeatherSummary(s,compact:true);
        summary.Update(sample,s.WeatherCity.Length>0?s.WeatherCity:Localization.Text("Your daily outlook"));
        return Frame(s,Group(Caption("Weather",15),summary,Note("Sample forecast. Apply to save weather settings.")));
    }

    private static string Temperature(Settings s,double celsius)=>
        WeatherPresentation.Temperature(WeatherPresentation.FromCelsius(celsius,s.WeatherUnits),s.WeatherUnits);

    private static FrameworkElement Clock(Settings s)
    {
        string format=s.Clock24Hour?(s.ClockSeconds?"HH:mm:ss":"HH:mm"):(s.ClockSeconds?"h:mm:ss tt":"h:mm tt");
        var body=Group(Caption("Clock & date",14),UI.Text(sampleTime.ToString(format,Localization.DisplayCulture),28,Ink));
        if(s.ShowDate)body.Children.Add(Detail(sampleTime.ToString("dddd, dd MMMM",Localization.DisplayCulture)));
        return Frame(s,body);
    }

    private static FrameworkElement SystemStatus(string key,Settings s)
    {
        var tabs=new WrapPanel{Margin=new(0,6,0,6)};
        var available=new[]{("Overview",true),("Network",s.MonitorNetwork),("Storage",s.MonitorStorage),("Processes",s.MonitorProcesses)};
        string selected=key switch{"Network transfer rates" when s.MonitorNetwork=>"Network",
            "Storage capacity" when s.MonitorStorage=>"Storage","Processes by memory" when s.MonitorProcesses=>"Processes",_=>"Overview"};
        foreach(var (name,visible) in available)
        {
            if(!visible)continue;
            var button=UI.CaptionButton(name,noAction,name==selected);
            button.IsHitTestVisible=false;
            button.Focusable=false;
            tabs.Children.Add(button);
        }
        string data=selected switch{"Network"=>"↓  24.8 MB/s  ·  ↑  6.2 MB/s",
            "Storage"=>"C:  384 GB / 1 TB","Processes"=>"MayBi Sample  ·  640 MB",_=>"CPU  23%  ·  RAM  31%  ·  02:16:09"};
        return Frame(s,Group(Caption("Status",14),tabs,UI.Text(data,13,Ink)));
    }

    private static FrameworkElement Launch(FrameworkElement source,Settings s)
    {
        var shortcuts=new WrapPanel{IsHitTestVisible=false};
        foreach(var shortcut in s.Shortcuts)
            shortcuts.Children.Add(LauncherPresentation.Shortcut(s,shortcut,noAction,showTarget:false));
        TextBox? name=Related<TextBox>(source,"Shortcut name");
        if(name!=null&&!string.IsNullOrWhiteSpace(name.Text))
            shortcuts.Children.Add(LauncherPresentation.Shortcut(s,new(){Name=name.Text,Target=""},noAction,showTarget:false));
        if(shortcuts.Children.Count==0)shortcuts.Children.Add(Note("Add shortcuts in Settings."));
        return Frame(s,Group(Caption("Launch",14),shortcuts));
    }

    private static IEnumerable<FrameworkElement> Parents(FrameworkElement source)
    {
        for(FrameworkElement? node=source;node!=null;node=node.Parent as FrameworkElement??LogicalTreeHelper.GetParent(node) as FrameworkElement)
            yield return node;
    }

    private static IEnumerable<FrameworkElement> Descendants(DependencyObject node)
    {
        if(node is FrameworkElement element)yield return element;
        foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
            foreach(var descendant in Descendants(child))yield return descendant;
    }

    private static T? Related<T>(FrameworkElement source,string key) where T:FrameworkElement
    {
        foreach(var parent in Parents(source))
        {
            var found=Descendants(parent).OfType<T>().FirstOrDefault(item=>Is(UI.Identity(item),key));
            if(found!=null)return found;
            if(UI.Identity(parent).StartsWith("settings-tool-page:",StringComparison.Ordinal)||parent is Window)break;
        }
        return null;
    }

    private static string Pick(string[] values,ComboBox? box,string fallback)=>
        box!=null&&box.SelectedIndex>=0&&box.SelectedIndex<values.Length?values[box.SelectedIndex]:fallback;

    private static FrameworkElement Modes(string key,FrameworkElement source,Settings s)
    {
        string route=Parents(source).Select(UI.Identity).FirstOrDefault(id=>id.StartsWith("settings-tool-page:",StringComparison.Ordinal))??"";
        if(route.EndsWith("tools-rules",StringComparison.Ordinal)||
            Is(key,"Enable local rules","Rule enabled","Rule name","Application path","From time","Until time","Rule action","Cooldown seconds")||
            key=="Choose a feature"&&source is ComboBox {SelectedIndex:1})
            return Rules(key,source,s);
        string profileId=Pick(ModeProfile.Ids,Related<ComboBox>(source,"Choose a profile to edit"),
            ModeProfile.Ids.Contains(s.ActiveModeProfile)?s.ActiveModeProfile:"Work");
        var values=s.ModeProfiles.FirstOrDefault(profile=>profile.Id==profileId)?.Values??ModeSnapshot.Capture(s);
        if(Is(key,"Restore previous settings")&&s.PreviousModeSnapshot!=null)values=s.PreviousModeSnapshot;
        if(Is(key,"Save current settings to this profile"))values=ModeSnapshot.Capture(s);
        var profileName=Caption(profileId,14);
        var sample=Group(profileName);
        sample.Children.Add(Detail(Localization.Text(values.Quiet?"Quiet notifications":"Notifications")+" · "+
            Localization.Text(values.HideFullscreen?"Hide in fullscreen":"Show in fullscreen")));
        sample.Children.Add(UI.Text(sampleTime.ToString(s.Clock24Hour?(values.ClockSeconds?"HH:mm:ss":"HH:mm"):(values.ClockSeconds?"h:mm:ss tt":"h:mm tt"),Localization.DisplayCulture),25,Ink));
        string motion=values.ReduceMotion?"Reduce motion":values.AmbientMotion switch{"Still"=>"No light movement","Breathe"=>"Breathing light",_=>"Drifting light"};
        string performance=values.Performance switch{"Hemat"=>"Power saving","Maksimal"=>"Maximum",_=>"Auto"};
        sample.Children.Add(Detail(Localization.Text(motion)+" · "+Localization.Text(performance)));
        return Frame(s,sample);
    }

    private static FrameworkElement Rules(string key,FrameworkElement source,Settings s)
    {
        var row=Parents(source).FirstOrDefault(parent=>Descendants(parent).OfType<TextBox>().Any(box=>UI.Identity(box)=="Rule name"));
        T? Field<T>(string id) where T:FrameworkElement=>row==null?null:
            Descendants(row).OfType<T>().FirstOrDefault(item=>Is(UI.Identity(item),id));
        var enabled=Field<CheckBox>("Rule enabled");
        var action=Field<ComboBox>("Rule action");
        var start=Field<TextBox>("From time")?.Text??"00:00";
        var end=Field<TextBox>("Until time")?.Text??"00:00";
        var path=Field<TextBox>("Application path")?.Text??"";
        var sample=new LocalModeRule
        {
            Enabled=enabled?.IsChecked??false,ForegroundPath=path.Trim(),StartTime=start,EndTime=end,
            Power=Pick(["Any","AC","Battery"],Field<ComboBox>("Power condition"),"Any"),
            Action=Pick(["Profile","Audio","VideoOn","VideoOff"],action,"Profile"),
            CooldownSeconds=(int)(Field<Slider>("Cooldown seconds")?.Value??300)
        };
        bool valid=LocalRulePolicy.Valid(sample);
        string condition=start==end?Localization.Text("All day"):start+" → "+end;
        string power=Localization.Text(sample.Power switch{"AC"=>"Connected to power","Battery"=>"On battery",_=>"Any power source"});
        var title=Field<TextBox>("Rule name")?.Text;
        var rule=Group(UI.Text(string.IsNullOrWhiteSpace(title)?Localization.Text("Local rules"):title,14,Ink),
            Detail(condition+" · "+power),Note(path.Length>0?"Exact foreground application":"Any application"));
        if(action?.SelectedItem is string consequence)
        {
            var target=(Field<ComboBox>("Profile")??Field<ComboBox>("Audio profile"))?.SelectedItem as string;
            rule.Children.Add(Detail("→ "+consequence+(string.IsNullOrWhiteSpace(target)?"":" · "+target)));
            rule.Children.Add(Detail(Localization.Format("Cooldown seconds · {0}",sample.CooldownSeconds)));
        }
        rule.Children.Add(Note(!s.LocalRulesEnabled?"Local rules are off.":!valid?"Invalid application path or time. This rule is disabled.":
            enabled?.IsChecked==false?"Rule disabled.":"Rules run on a matching condition's rising edge."));
        return Frame(s,rule);
    }

    private static FrameworkElement Activities(string key,Settings s)
    {
        if(key.StartsWith("CapsuleLeft",StringComparison.Ordinal)||key.StartsWith("CapsuleAction:",StringComparison.Ordinal))
            return LeftCapsule(key,s);
        var registry=new MayBiActivityRegistry();
        foreach(var (id,kind,glyph,value) in new (string,string,string,string)[]
        {
            ("record","record","screen","01:15"),("event-countdown","event","calendar","24:51"),("power","power","timer","03:40"),
            ("download","download","downloads","68%"),("phone-transfer","transfer","phone","42%")
        })
            registry.Publish(id,MayBiTools.ActivityKindCaption(kind),glyph,value,"",noAction,null,null);
        var activities=registry.Ordered(s);
        var reel=Group();
        foreach(var activity in activities.Take(3))
        {
            string icon=FunctionIconCatalog.Activity(s,activity.Id,activity.Icon);
            var visual=Outcome(s,icon,activity.Value,activity.Title);
            visual.Margin=new(0,0,0,6);
            reel.Children.Add(visual);
        }
        if(activities.Length==0)reel.Children.Add(Note("No active items"));
        if(Is(key,"Activity capsule double click"))
            reel.Children.Add(Note(s.ActivityDoubleClick switch{"Next"=>"Next activity","Open"=>"Open activity",_=>"None"}));
        return Group(Caption("Activity capsule on the right",14),reel);
    }

    private static FrameworkElement LeftCapsule(string key,Settings s)
    {
        string current=MayFinderSlotSettings.ActiveSource(s);
        string value=current switch
        {
            "Volume"=>"56%","Battery"=>"72%","Focus"=>Countdown.FormatSeconds(s.FocusMinutes*60),
            "Timer"=>"04:30","Media"=>"MayBi Sample","Reminder"=>Localization.Text("No upcoming reminders"),
            "Downloads"=>"0","Clipboard"=>s.ClipboardHistory?"2":Localization.Text("Off"),
            "Quiet"=>Localization.Text(s.ModeQuietNotifications?"On":"Off"),"Weather"=>Temperature(s,21),
            "QuickActions"=>Localization.Text("Quick actions"),"Hidden"=>"",_=>"↓ 4.2 MB/s"
        };
        var panel=Group(Caption("Left capsule",14));
        if(current!="Hidden")
        {
            var palette=MayFinderAppearance.For(s);
            var size=MayFinderCapsuleSizing.Content(MayFinderCapsuleSizing.Left(s,current),new Rect(0,0,1920,1080));
            var (body,rates)=MayFinderCapsuleVisual.Left(size,palette.Ink);
            rates.Text=current=="Network"?"↓ 4.2 MB/s\n↑ 820 KB/s":Localization.Text(MayFinderSlotSettings.Caption(current))+"\n"+value;
            panel.Children.Add(Scale(palette.Card(body,18,capsule:true)));
        }
        else panel.Children.Add(Note("Hidden"));
        if(s.CapsuleLeftOrder.Count>0)
            panel.Children.Add(Detail(string.Join("  →  ",s.CapsuleLeftOrder.Select(item=>Localization.Text(MayFinderSlotSettings.Caption(item))))));
        string action=key switch
        {
            "CapsuleAction:Left capsule click"=>s.CapsuleLeftClick,
            "CapsuleAction:Left capsule double click"=>s.CapsuleLeftDoubleClick,
            "CapsuleAction:Left capsule wheel"=>s.CapsuleLeftWheel,_=>""
        };
        if(action.Length>0)panel.Children.Add(Note(action switch{"Open"=>"Open content","Next"=>"Next item",_=>action}));
        return panel;
    }

    private static FrameworkElement Recording(string key,Settings s)
    {
        var preview=Group(Caption("Screen recording",15),UI.Text("00:38",30,Ink),
            Detail("MP4 · H.264 · "+Localization.Text(s.CaptureRecording720p?"720p · smaller file":"Source resolution")+" · "+s.CaptureRecordingFps+" fps"));
        if(Is(key,"Recording countdown"))
            preview.Children.Add(Note(s.CaptureRecordingCountdown==0?"No countdown":"3 second countdown"));
        if(Is(key,"Record system sound","Record microphone"))
        {
            preview.Children.Add(Detail(Localization.Text("Record system sound")+" · "+Localization.Text(s.CaptureRecordingSystemAudio?"On":"Off")));
            preview.Children.Add(Detail(Localization.Text("Record microphone")+" · "+Localization.Text(s.CaptureRecordingMicrophone?"On":"Off")));
        }
        if(Is(key,"Save recordings automatically","Choose recording folder…"))
            preview.Children.Add(Note(s.CaptureRecordingAutoSave?
                s.CaptureRecordingFolder.Length>0?"Save to the selected recording folder.":"Save to Videos → MayBi.":
                "Choose a filename before each recording."));
        if(Is(key,"Recording space reserve","Warn before reaching recording reserve"))
        {
            const long unit=RecordingSpaceTracker.Mebibyte;
            var tracker=new RecordingSpaceTracker();
            tracker.Observe(new(0,1280*unit,0),false,s.CaptureRecordingReserveMiB,s.CaptureRecordingWarningMinutes);
            tracker.Observe(new(1,1280*unit,unit),false,s.CaptureRecordingReserveMiB,s.CaptureRecordingWarningMinutes);
            var state=tracker.Observe(new(2,1280*unit,2*unit),false,s.CaptureRecordingReserveMiB,s.CaptureRecordingWarningMinutes);
            preview.Children.Add(Detail(state.Caption));
            if(state.SecondsBeforeReserve is double seconds)
                preview.Children.Add(Detail(Localization.Format("About {0} before reserve",Countdown.FormatSeconds(seconds))));
            preview.Children.Add(Note(state.Warn?"Low recording space warning":"Recording space is above the warning threshold."));
        }
        return Frame(s,preview);
    }

    private static FrameworkElement Recognition(FrameworkElement source,Settings s)
    {
        var lang=source is ComboBox {SelectedItem:CaptureOcrLanguage option}?option.Title:
            s.CaptureOcrLanguage=="auto"?Localization.Text("Automatic · Windows languages"):s.CaptureOcrLanguage;
        string phrase=(source is ComboBox {SelectedItem:CaptureOcrLanguage chosen}?chosen.Tag:s.CaptureOcrLanguage)
            .StartsWith("ru",StringComparison.OrdinalIgnoreCase)?"Запись экрана":"Screen recording";
        var excerpt=Frame(s,UI.Text(phrase,15,Ink),new Thickness(8));
        excerpt.Margin=new(0,6,0,0);
        return Frame(s,Group(Caption("Text from screen",14),Detail(lang),excerpt,Caption("Copy text",11)));
    }

    private static FrameworkElement Notes(string key,FrameworkElement source,Settings s)
    {
        var zone=FloatingNoteZonePlacement.Normalize(s.FloatingNoteZone);
        var display=new DesktopScreen(zone.Monitor,"Preview",new(0,0,1440,800),new(0,0,1440,810),1,true);
        var desktop=new Canvas
        {
            Width=320,Height=178,ClipToBounds=true,
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill}
        };
        double k=desktop.Width/display.Work.Width;
        Rect bounds=zone.Enabled?FloatingNoteZonePlacement.Bounds(display,zone):display.Work;
        if(zone.Enabled&&!bounds.IsEmpty)
        {
            var marker=new Border{Width=bounds.Width*k,Height=bounds.Height*k,BorderThickness=new(1),BorderBrush=Ink,Background=UI.Brush("#442B4247")};
            Canvas.SetLeft(marker,bounds.Left*k);
            Canvas.SetTop(marker,bounds.Top*k);
            desktop.Children.Add(marker);
        }
        var occupied=new List<Rect>();
        if(s.FloatingNoteEnabled)
        {
            for(int i=0;i<2;i++)
            {
                Rect slot=FloatingNoteZonePlacement.FindSlot(bounds,display.Scale,zone.Gap,occupied);
                if(slot.IsEmpty)break;
                occupied.Add(slot);
                var note=Frame(s,Caption(i==0?"Notes":"Note",9),new Thickness(3));
                note.Width=slot.Width*k;
                note.Height=slot.Height*k;
                if(s.FloatingNoteAutoHide&&Is(key,"Auto-hide floating notes")&&i==1)note.Opacity=.25;
                Canvas.SetLeft(note,slot.Left*k);
                Canvas.SetTop(note,slot.Top*k);
                desktop.Children.Add(note);
            }
        }
        var panel=Group(Scale(desktop));
        if(Is(key,"Align notes to widget grid"))
            panel.Children.Add(Detail(s.FloatingNoteSnapToGrid?
                Localization.Text("Monitoring grid size")+" · "+s.MayFinderMonitoringGridSize+" px":Localization.Text("Off")));
        if(Is(key,"Note zone display"))panel.Children.Add(Detail(SettingEffectPreview.SelectedValue(source)));
        if(!s.FloatingNoteEnabled)panel.Children.Add(Note("Floating notes are hidden."));
        else if(zone.Enabled&&occupied.Count==0)panel.Children.Add(Detail(FloatingNoteZoneEditor.Status(FloatingNoteZoneStatus.Full)));
        return panel;
    }

    private static FrameworkElement Ducking(Settings s)
    {
        int during=s.MusicDuckingEnabled&&s.MusicDuckingApps.Count>0?s.MusicDuckingPercent:100;
        var panel=Group(Caption("Microphone ducking",14));
        foreach(var (label,value) in new[]{("Before speech",100),("Music volume during speech",during),("After speech",100)})
        {
            var level=new ProgressBar{Minimum=0,Maximum=100,Value=value,Height=4,Margin=new(0,3,0,6)};
            panel.Children.Add(Detail(Localization.Text(label)+" · "+value+"%"));
            panel.Children.Add(level);
        }
        if(s.MusicDuckingEnabled&&s.MusicDuckingApps.Count==0)panel.Children.Add(Note("Choose ducking applications"));
        if(s.MusicDuckingEnabled&&s.MusicDuckingApps.Count>0)
            panel.Children.Add(Detail(Localization.Text("Smooth transition")+" · "+s.MusicDuckingTransitionMs+" ms"));
        return Frame(s,panel);
    }

    private static FrameworkElement Phone(Settings s)
    {
        var expiry=sampleTime.AddMinutes(s.PhoneTransferExpiryMinutes).ToString("HH:mm",Localization.DisplayCulture);
        return Outcome(s,"phone","File to phone",Localization.Format("Receiver link lifetime · {0} min",s.PhoneTransferExpiryMinutes)+
            "  ·  "+sampleTime.ToString("HH:mm",Localization.DisplayCulture)+" → "+expiry);
    }

    private static FrameworkElement Organization(string section,string key,Settings s)
    {
        if(section=="Downloads and PC status")
            return Is(key,"Open PC status")?SystemStatus("",s):
                Outcome(s,"downloads","Download arrivals","12:30  ·  "+Localization.Text("Sample only")+"  ·  report.pdf");
        bool notices=section=="Saved notification history";
        bool enabled=notices?s.PersistNotificationHistory:s.LocalActivityHistory;
        int days=notices?s.NotificationHistoryRetentionDays:s.LocalActivityRetentionDays;
        if(Is(key,"Keep local activity history","Save notification history on this PC"))
        {
            var cells=new UniformGrid{Columns=1,Margin=new(-3,0,-3,0)};
            cells.SizeChanged+=(_,args)=>
            {
                int columns=Math.Clamp((int)(args.NewSize.Width/(98*Accessibility.TextScale)),1,3);
                if(cells.Columns!=columns)cells.Columns=columns;
            };
            var action=Cell("Action","Sample");
            var outcome=Cell("Retention period",enabled?Localization.Format("{0} days",days):Localization.Text("Waiting for an event"),true);
            cells.Children.Add(action.Cell);
            cells.Children.Add(Cell(notices?"Notification history":"MayBi journal",enabled?"On":"Off").Cell);
            cells.Children.Add(outcome.Cell);
            var show=UI.CaptionButton("Show sample",()=>
            {
                action.Text.Text=Localization.Text(notices?"MayBi reminder":"Screen recording");
                outcome.Text.Text=enabled?Localization.Format("{0} days",days):Localization.Text("Local storage is off.");
            });
            show.HorizontalAlignment=HorizontalAlignment.Left;
            show.Margin=new(0,6,0,0);
            return Frame(s,Group(cells,show),new Thickness(10));

            (Border Cell, TextBlock Text) Cell(string title,string value,bool localized=false)
            {
                var ink=localized?UI.Text(value,11,Ink):Caption(value,11);
                ink.FontWeight=FontWeights.SemiBold;
                var label=UI.Caption(title,10,Quiet);
                var card=Frame(s,Group(label,ink),new Thickness(7));
                card.Margin=new Thickness(3,0,3,4);
                card.CornerRadius=new CornerRadius(7);
                return (card,ink);
            }
        }
        var panel=Group(Caption(notices?"Saved notification history":"Local activity history",14));
        if(Is(key,"Clear local activity history","Clear MayBi notification history"))
        {
            panel.Children.Add(Note("History is empty"));
            return Frame(s,panel);
        }
        if(Is(key,"Keep local app usage totals"))
        {
            panel.Children.Add(s.LocalAppUsageHistory?Detail("MayBi Sample · 25 min"):Note("App usage totals are off."));
            return Frame(s,panel);
        }
        if(enabled)
        {
            panel.Children.Add(Detail("12:30  ·  "+Localization.Text(notices?"MayBi reminder":"Screen recording")+"  ·  "+Localization.Text("Sample only")));
            panel.Children.Add(Detail(Localization.Format("Keep for {0} days",days)));
        }
        else panel.Children.Add(Note("Local storage is off."));
        return Frame(s,panel);
    }

    private static FrameworkElement Warnings(string key,FrameworkElement source,Settings s)
    {
        var rule=SmartWarningOptions.Read(s);
        var panel=Group(Caption("Smart warnings",14));
        if(Is(key,"Low disk space","Free space below, GB"))
        {
            bool threshold=Is(key,"Free space below, GB");
            if(threshold&&!rule.Disks)panel.Children.Add(PreviewDependencies.Notice(PreviewDependencies.EnabledOnly("Low disk space")));
            double limit=PendingNumber(source,rule.DiskThreshold,1,1000);
            Warning(panel,(rule.Disks||threshold)&&7<limit,"Low disk space",
                Localization.Format("Free: {0} GB. Threshold: {1} GB.",7,limit));
        }
        else if(Is(key,"Memory almost full","Memory usage above, %"))
        {
            bool threshold=Is(key,"Memory usage above, %");
            if(threshold&&!rule.Ram)panel.Children.Add(PreviewDependencies.Notice(PreviewDependencies.EnabledOnly("Memory almost full")));
            double limit=PendingNumber(source,rule.RamThreshold,30,99);
            Warning(panel,(rule.Ram||threshold)&&91>=limit,"Memory almost full",
                Localization.Format("Memory usage: {0}%. Threshold: {1}%.",91,limit));
        }
        else if(Is(key,"App not responding","Not responding, seconds"))
        {
            bool threshold=Is(key,"Not responding, seconds");
            if(threshold&&!rule.Hungs)panel.Children.Add(PreviewDependencies.Notice(PreviewDependencies.EnabledOnly("App not responding")));
            double limit=PendingNumber(source,rule.HungSeconds,5,300);
            Warning(panel,(rule.Hungs||threshold)&&20>=limit,"App not responding",
                Localization.Format("Sample window: no response for {0} s. Threshold: {1} s.",20,limit));
        }
        else
        {
            var next=sampleTime.AddMinutes(PendingNumber(source,rule.CooldownMinutes,1,1440));
            panel.Children.Add(Detail(sampleTime.ToString("HH:mm",Localization.DisplayCulture)+" → "+next.ToString("HH:mm",Localization.DisplayCulture)));
            panel.Children.Add(Note("Repeated reasons stay quiet until the cooldown ends."));
        }
        return Frame(s,panel);
    }

    private static double PendingNumber(FrameworkElement source,double saved,double min,double max)=>
        source is TextBox box&&double.TryParse(box.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out double parsed)&&double.IsFinite(parsed)?
            Math.Clamp(parsed,min,max):saved;

    private static void Warning(StackPanel panel,bool visible,string title,string detail)
    {
        if(visible)panel.Children.Add(Caption(title));
        panel.Children.Add(Detail(detail));
        if(!visible)panel.Children.Add(Note("No warning in this example."));
    }

    internal static FrameworkElement WallpaperOverview(Settings draft)=>Wallpaper("",null,draft);

    private static FrameworkElement Wallpaper(string key,FrameworkElement? source,Settings s)
    {
        T? Read<T>(string id) where T:FrameworkElement=>source==null?null:Related<T>(source,id);
        WallpaperEntry? selected=Read<ListBox>("Wallpaper library")?.SelectedItem as WallpaperEntry;
        string placement=Read<ComboBox>("Image placement")?.SelectedItem as string??"Fill";
        var displayOption=Read<ComboBox>("Wallpaper display")?.SelectedItem as ComboBoxItem;
        string display=displayOption?.Tag is WallpaperMonitor monitor?monitor.Name:
            displayOption?.Content as string??Localization.Text("Primary display");
        int volume=(int)(Read<Slider>("Wallpaper volume")?.Value??0);
        var screen=new Grid{Width=280,Height=140,ClipToBounds=true,Background=Accessibility.HighContrast?SystemColors.WindowBrush:Brushes.Black};
        if(displayOption?.Tag is WallpaperMonitor selectedMonitor&&selectedMonitor.Bounds.Width>0)
            screen.Height=Math.Clamp(280d*selectedMonitor.Bounds.Height/selectedMonitor.Bounds.Width,85,240);
        // The library owns the authorized selection and asynchronous thumbnail decode.
        // Reuse an already materialized bitmap from that visual. Do not open a path here.
        var wallpaperPreview=source==null?null:Parents(source).Select(parent=>Descendants(parent).OfType<Image>()
            .FirstOrDefault(candidate=>candidate.Height==140&&candidate.Source?.IsFrozen==true&&candidate.Visibility==Visibility.Visible))
            .FirstOrDefault(candidate=>candidate!=null);
        ImageSource artwork=wallpaperPreview?.Source??PreviewArtwork.Coast;
        var image=new Image{Source=artwork,Stretch=placement switch
        {
            "Fit"=>Stretch.Uniform,"Stretch"=>Stretch.Fill,"Center"=>Stretch.None,_=>Stretch.UniformToFill
        }};
        if(!Accessibility.HighContrast)
        {
            if(placement=="Tile")
                screen.Background=new ImageBrush(artwork){Viewport=new Rect(0,0,.36,.36),TileMode=TileMode.Tile,Stretch=Stretch.UniformToFill};
            else screen.Children.Add(image);
        }
        var body=Group(Caption("Wallpapers",14),Scale(screen));
        if(Is(key,"Pause during fullscreen apps and games","Pause when a window is maximized","Pause on battery power","Pause only the covered display"))
        {
            bool paused=Is(key,"Pause on battery power")?s.WallpaperPauseBattery:
                Is(key,"Pause when a window is maximized")?s.WallpaperPauseMaximized:s.WallpaperPauseFullscreen;
            body.Children.Add(Note(paused?"Video paused":"Video is playing on the desktop."));
            if(paused)body.Children.Add(Note(s.WallpaperPausePerMonitor?"Pause only the covered display":"Pause all displays"));
        }
        else if(selected!=null)
        {
            body.Children.Add(UI.Text(selected.Name,12,Ink));
            body.Children.Add(Detail(display+" · "+Localization.Text(placement)+(selected.Kind=="Video"?" · "+volume+"%":"")));
            if(selected.Kind=="Engine")body.Children.Add(Note("Scene .pkg and web projects need Wallpaper Engine."));
            if(wallpaperPreview==null)body.Children.Add(Note("Sample only"));
        }
        else body.Children.Add(Note("Sample only"));
        return Frame(s,body);
    }

    private static FrameworkElement Assistant(string key,FrameworkElement source,Settings s)
    {
        var orb=new AssistantOrb{PreviewSettings=s,Character=s.PetCharacter,PreviewMode=true,Width=33,Height=33,ReduceMotion=true,VerticalAlignment=VerticalAlignment.Top};
        orb.Margin=new(0,0,10,0);
        var body=Group(Caption("AI companion",14));
        string message=key switch
        {
            "API base URL" or "API key" or "Chat provider" or "Saved AI providers" or "Provider name" or "Chat model"
                =>"Chat uses the selected provider and model after the connection is saved.",
            "Image input"=>source is ToggleButton {IsChecked:true}?"The model can receive an example image.":"Only text is sent to the model.",
            "Image replies"=>source is ToggleButton {IsChecked:true}?"Compatible models can return an image.":"Image generation is off.",
            "Assistant instructions"=>"The instructions are included with the next chat request.",
            "Chat API protocol"=>"Chat uses the selected protocol for provider requests.",
            "Wake phrase" or "Wake recognition language" or "Wake word activation confidence" or "Enable wake word on this PC"
                =>"A matching phrase above the confidence threshold can open voice.",
            "Voice processing location" or "Local ASR URL" or "Local ASR model" or "Select a listening model"
                =>"Listening models convert speech to text.",
            "Local TTS model" or "Local TTS voice" or "Select a speaking model" or "Speaker ID" or "Local TTS URL"
                =>"The speaking model reads the assistant reply.",
            "Realtime WebSocket URL" or "Realtime model" or "Voice name" or "Voice protocol"
                =>"Live voice uses its own provider connection.",
            _=>"Mic and screen start only when you choose."
        };
        body.Children.Add(Note(message));
        if(key=="Wake word activation confidence"&&source is Slider threshold)
            body.Children.Add(Detail(Math.Round(threshold.Value*100)+"%"));
        if(Is(key,"Chat API protocol","Voice protocol","Voice processing location","Wake recognition language")&&source is ComboBox choice)
            body.Children.Add(Detail(SettingEffectPreview.SelectedValue(choice)));
        if(key=="Chat provider"&&source is ComboBox {SelectedItem:AssistantProvider provider})
            body.Children.Add(Detail(provider.Name));
        return Frame(s,new DockPanel{Children={orb,body}});
    }
}
