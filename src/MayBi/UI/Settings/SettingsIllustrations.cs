using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

internal static class SettingsIllustrations
{
    private sealed record Artwork(string Icon, Figure Figure, string Hint);
    // A section's thumbnail identifies its subject, while the row illustrations describe what the setting changes.
    private static readonly Dictionary<string,Artwork> Sections=Register("""
        AI companion|chat|Chat|Connect chat, voice and the optional companion.
        About MayBi|nav-settings|Information|See the version, source and license.
        Activity capsules|activity|Capsules|Choose left capsule content and the order of activities on the right.
        Music on the island|music|Media|Choose the playback app, compact player and lyrics.
        Playback visualization|activity|Spectrum|Choose how MayBi draws the playback signal.
        Window arranging|stage-stack|Placement|Move windows opened from MayStage out from under the Stage.
        Windows sound|mixer|Mixer|Manage the mixer, output and audio feedback.
        Advanced rendering|chip|Gpu|Choose the renderer used for compatibility.
        Ambient light|sun|Glow|Choose which surfaces glow, and where the light falls.
        Animation performance|nav-status|Gauge|Balance frame frequency, smoothness and power.
        Appearance packs|copy|Layers|Save, apply and restore sets of appearance preferences.
        Application library|nav-launch|Grid|Set up the library grid, thumbnails and app names.
        Audio behavior|mixer|Mixer|Choose when MayBi responds to music and other sounds.
        Automatic activity|activity|Meter|Choose when activities appear automatically.
        Automatic tucking|minus|Tuck|Set when the island tucks away and how much of its edge remains.
        Behavior|power|Startup|Choose whether MayBi starts when you sign in to Windows.
        Capsule sizes|arrow|Capsules|Set the width and height of each capsule independently.
        Cinema mode|settings-film|Occlusion|Choose what MayBi hides during cinema mode.
        Clipboard history|clipboard|Clipboard|Choose whether copied content is saved and for how long.
        Clock|clock|Clock|Choose the time format, date and seconds.
        Closed cover gestures|image|Cover|Adjust what clicking or scrolling on the cover does.
        Closed island|minus|Island|Set the width, height and corners of the closed island.
        Closed media display|nav-media|Media|Choose what the compact island shows during playback.
        Color & material|sun|Swatches|Set the island color, accent and transparency.
        Completion sound|bell|Chime|Pick the sound and volume used by timers and focus sessions.
        Controls & outlines|nav-settings|Controls|Set the fills and borders of buttons and input fields.
        Detachable previews|copy|Detached|Choose whether previews can open in a separate window.
        Display|screen|Displays|Choose which screen the island uses and how it follows you.
        Dock placement|arrow|Placement|Choose the island's edge, offset and alignment.
        Downloads|downloads|Downloads|Choose which folder MayBi watches for completed downloads.
        Downloads and PC status|downloads|Memory|Open the download manager or review system status.
        Drag to Island|send|Drop|Choose whether dragging a file reveals the island.
        Edge monitoring|nav-status|EdgeMeters|Pin live resource readings beside the screen edge.
        Enabled widgets & order|sort-category|Order|Choose the widgets and arrange them in the order you want.
        Feature usage|chip|Gauge|Choose which features may run in the background.
        File to phone|phone|Phone|Choose how long a local transfer link stays available.
        Floating notes|notes|Note|Set how notes hide, snap to the grid and use a placement zone.
        Floating widget visibility|eye|Tuck|Set when MayFinder controls, monitoring pins and Start hide.
        Focus sessions|focus|Focus|Choose the length of a focus session and break.
        Function icons|nav-tools|Tools|Choose symbols for individual MayBi tools.
        Global hotkey|settings-keyboard|Hotkey|Choose the keyboard shortcut that opens the island.
        Hide or show the island|eye|Occlusion|Choose a keyboard shortcut to show or hide the whole island.
        Hover & swipe|mouse|Hover|Set the hover delay, detail delay and swipe distance.
        Hover pages|sort-category|Carousel|Choose the order and availability of pages in the hover preview.
        Hover preview|eye|Hover|Set the width and height of the hover preview.
        Independent displays|copy|Displays|Choose whether every screen has its own dock and MayStage profile.
        Interface effects|sun|Effects|Set how MayBi balances the visual effects and energy use.
        Island hide shortcuts|settings-keyboard|Hotkey|Separate shortcuts for the tucked edge and full hiding.
        Language & accessibility|lyrics|Typography|Choose language, text size, contrast and reduced motion.
        Launch display|nav-launch|Launcher|Choose how app shortcuts display icons and names.
        Layout profile|clipboard|Profile|Import or export compatible island layout preferences.
        Left capsule|minus|LeftCapsule|Choose what the capsule to the left of the island shows.
        Library|folder|Library|See the images, videos and scenes in your wallpaper library.
        Live feedback|volume|Meter|Choose the volume indicator above windows and brightness feedback in the island.
        Live signal|activity|Waveform|Adjust the playback activity drawn by the island.
        Local activity history|clock|History|Review or clear MayBi's local activity records.
        Local storage|folder|Storage|Find the local data folder, exit or uninstall.
        Lyrics|lyrics|Lyrics|Choose synced lyrics, timing, writing system and animation.
        Manual tuck shortcut|minus|TuckHotkey|Set a keyboard shortcut to tuck and reveal the island.
        MayBi Start|windows-settings|Start|Choose the launcher corner, display and hover behavior.
        MayDock|dock-rail|Dock|Set the dock layout, pinned apps and running-app behavior.
        Utility icons|nav-tools|Tools|Choose the built-in shortcuts shown on MayDock.
        Pinned items|settings-pin|Order|Add and arrange the apps and folders pinned to MayDock.
        MayFinder appearance|sun|Glass|Choose the material and colors of MayFinder surfaces.
        MayStage app rules|sort-category|Privacy|Set thumbnail and grouping rules for individual apps.
        Media sources|music|MediaInput|Choose which apps and browser sessions control the music display.
        Microphone ducking|mic|Ducking|Choose which apps get quieter while the microphone is active.
        Monitor details|nav-status|Memory|Choose which system metrics appear in the system widget.
        Monitoring placement|screen|ScreenGrid|Move monitoring pins and configure the snap grid.
        Motion|nav-focus|Transition|Set transition duration, response and reduced motion.
        Move & resize|arrow|Resize|Drag the island marker or enter exact coordinates.
        Notch gestures|settings-wheel|Mouse|Choose what the wheel and middle mouse button do.
        Notification presentation|bell|Toast|Set how notifications appear and when they stay quiet.
        Notifications|bell|Notices|Choose the events that notify you and where the alerts go.
        Open panel|nav-launch|Panel|Set the size, content scale and spacing of the expanded island.
        Original Windows taskbars|windows-settings|Taskbar|Control MayBi's optional shortcut for hiding Windows taskbars.
        Other apps|bell|ExternalNotice|Choose which Windows app notifications MayBi can show.
        Panel navigation|nav-launch|PageDots|Choose how to move among panels inside the island.
        Performance and pause|pause|VideoPause|Set when MayBi pauses wallpaper playback.
        Pet appearance|eye|Pet|Choose the pet character, reactions and countdown appearance.
        Private diagnostics|file-text|Diagnostic|Review which diagnostic details can be included in an export.
        Profiles and local rules|sort-category|Rules|Edit appearance profiles and the conditions that activate them.
        Quick access tiles|nav-launch|Tiles|Choose the tools and actions you want within easy reach.
        Refresh frequency|timer|Refresh|Choose how often readings for each resource are updated.
        Reset preferences|reset|Reset|Restore defaults for a section or use the last preference backup.
        Saved notification history|clipboard|NoticeHistory|Choose how long MayBi keeps notifications and clear the history.
        Screen recording|stop|Record|Set the recording format, audio sources and output folder.
        Search phrases|search|Search|Choose alternate phrases that find commands in MayBi Start.
        Selected wallpaper|wallpaper|Wallpaper|Choose the screen, fit and volume before applying a wallpaper.
        Settings material|screen|SettingsSurface|Choose the material used by the Settings window.
        Shape|minus|Shape|Choose a notch or a floating pill for the island.
        Shortcuts|link|Shortcut|Choose the apps, folders and websites you want to open quickly.
        Smart warnings|warning-triangle|Warning|Set thresholds for low disk space, memory pressure and stalled apps.
        Stage groups|stage-stack|StageGroups|Choose separate thumbnails or compact stacks for window groups.
        Always on top|settings-pin|StageLive|Choose the border of windows pinned above others.
        Stage look|image|Shape|Choose card shapes, the highlight and the order of Stage previews.
        Stage placement and visibility|stage-stack|StageRail|Choose the side and when the Stage rail stays visible.
        Stage thumbnails|image|StageLive|Set thumbnail size, titles, minimized windows and live previews.
        Start monitoring|activity|StartMeters|Choose the system readings available inside MayBi Start.
        Stopwatch|timer|Stopwatch|Choose whether the stopwatch appears in your widgets.
        Surface|sun|Glass|Set the intensity of the island's glass material.
        Text and navigation|nav-launch|PageDots|See how the dots identify and switch between panels.
        Text from screen|file-text|Ocr|Choose the language used to recognize text on screen.
        Theme|image|Theme|Switch the appearance of MayBi and the tint of its glass.
        Traffic counting by app|settings-network|Gauge|Install or remove the MayBi service that counts each app's traffic.
        Typography|lyrics|Typography|Choose separate weights for music titles and panel headings.
        Updates|downloads|Update|See the update behavior of this MayBi build.
        Visualizer|activity|Spectrum|Choose the visualizer input and sensitivity.
        Volume mixer|mixer|Mixer|Choose how to access the system volume and app outputs.
        Wallpaper Engine and Workshop|search|Workshop|Connect a local Wallpaper Engine installation and find downloaded scenes.
        Wallpapers|wallpaper|Wallpaper|Manage wallpaper playback, displays and the local library.
        Weather|weather|Weather|Choose the city and temperature units for your forecast.
        Widget builder|widget-builder|Widget|Choose which blocks and meters appear in your custom widget.
        Your setup|nav-launch|Rules|Review the main features and open quick setup.
        """);

    private static Dictionary<string,Artwork> Register(string entries)
    {
        var result=new Dictionary<string,Artwork>(StringComparer.Ordinal);
        foreach(string line in entries.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
        {
            string[] fields=line.Split('|',4);
            result.Add(fields[0],new(fields[1],Enum.Parse<Figure>(fields[2]),fields[3]));
        }
        return result;
    }

    internal static string SectionIcon(string section)=>Sections.TryGetValue(section,out var art)?art.Icon:"nav-settings";
    internal static string? SectionDescription(string section)=>Sections.GetValueOrDefault(section)?.Hint;

    internal static FrameworkElement Section(string section)
    {
        if(!Accessibility.HighContrast&&SettingsWindow.SectionArtworkSource(section) is {} source)
        {
            var image=new Image{Source=source,Stretch=Stretch.Uniform,IsHitTestVisible=false};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            return image;
        }
        return Sections.TryGetValue(section,out var art)?new Miniature(art.Figure):Icon("nav-settings");
    }

    private static string? UtilityArtworkId(string control)=>control switch
    {
        "MayBi Start"=>"utility:start",
        "Application library"=>"utility:library",
        "Add item to MayDock"=>"utility:add",
        "Recycle bin"=>"utility:recycle",
        "MayDock settings"=>"utility:settings",
        _=>null
    };

    internal static FrameworkElement Row(string identity,string section,FrameworkElement? source=null)
    {
        if(section=="Utility icons"&&UtilityArtworkId(identity) is {} utility)
            return new Border{Width=55,Height=34,Background=SettingsTheme.IconSurface,
                Child=DockUtilityArtwork.Create(utility,27),IsHitTestVisible=false};
        Figure? figure=identity switch
        {
            "Enable application library" or "Open application library" => Figure.LibraryLauncher,
            "Automatically update All catalog" => Figure.LibraryRefresh,
            "Library columns" => Figure.LibraryColumns,
            "Library rows" => Figure.LibraryRows,
            "Library icon size" or "All icon size" => Figure.LibraryIconSize,
            "Horizontal icon spacing" or "All horizontal icon spacing" => Figure.LibraryHorizontalGap,
            "Vertical icon spacing" or "All vertical icon spacing" => Figure.LibraryVerticalGap,
            "Snap library icons to grid" => Figure.LibrarySnap,
            "Library background blur" => Figure.LibraryBlur,
            "Library wallpaper dimming" => Figure.LibraryDimming,
            "Show application names in library" => Figure.LibraryNames,
            "Animation duration" or "Hover animation duration" or "Dock hide animation duration" or "Monitor slide duration"=>Figure.Transition,
            "Interaction feedback"=>Figure.Pointer,
            "Reduce motion" or "Reduce pet motion"=>Figure.Still,
            "Live activity · audio, progress & focus breathing"=>Figure.Meter,
            "Volume indicator above windows" or "Volume indicator style" or "Use MayBi for standard volume keys"=>Figure.Meter,
            "Performance profile" or "Rare scene chance"=>Figure.Gauge,
            "Enable MayStage" or "MayStage side"=>Figure.StageRail,
            "MayStage visibility"=>Figure.Occlusion,
            "Enable live stage previews"=>Figure.StageLive,
            "Show minimized windows"=>Figure.Minimized,
            "Hide active window preview"=>Figure.Privacy,
            "Show window titles in stage"=>Figure.StageTitles,
            "Automatically size Stage previews" or "Preview size"=>Figure.StageSize,
            "Windows per page"=>Figure.StagePages,
            "Group windows of the same app"=>Figure.StageGroups,
            "Compact Stage stacks"=>Figure.Layers,
            "Stage card style"=>Figure.Shape,
            "Highlight the window in front"=>Figure.StageLive,
            "Show titles on hover"=>Figure.StageTitles,
            "Stage order"=>Figure.Recent,
            "Arrange opened windows"=>Figure.Placement,
            "Space around windows"=>Figure.Spacing,
            "Middle click on a preview"=>Figure.Pointer,
            "MayStage screen" or "MayDock screen" or "MayBi Start display" or "Display to configure" or "Independent panels on every display"=>Figure.Displays,
            "Dock screen edge" or "Dock side" or "MayBi Start corner"=>Figure.Placement,
            "Keep clear of Windows taskbar" or "Restore Windows taskbars"=>Figure.Taskbar,
            "Show live window previews on hover" or "Preview folders on hover"=>Figure.Hover,
            "App groups" or "New application folder" or "Open folder stacks"=>Figure.Folder,
            "Show running applications"=>Figure.Running,
            "Separate running applications" or "Segmented dock"=>Figure.Segments,
            "Click active app to minimize"=>Figure.Minimized,
            "Show dock rail while idle"=>Figure.Dock,
            "Dock icon spacing" or "Separator and gap size"=>Figure.Spacing,
            "Dock icon labels"=>Figure.IconLabels,
            "Dock background material"=>Figure.Dock,
            "Dock icon size" or "Pinned section icon size" or "Running section icon size" or "Utility section icon size"=>Figure.IconSize,
            "Dock corner radius" or "Corner radius"=>Figure.Shape,
            "Running indicator shape" or "Running indicator length" or "Running indicator thickness" or "Running indicator opacity"=>Figure.Running,
            "Snap monitoring pins to a grid"=>Figure.Grid,
            "Left capsule content" or "Left capsule width" or "Left capsule height"=>Figure.LeftCapsule,
            "Right capsule width" or "Right capsule height"=>Figure.Capsules,
            "Weather temperature units" or "Weather city search"=>Figure.Weather,
            "Closed media content" or "Closed media icon" or "Playback controls in closed dock"=>Figure.Media,
            "Media source policy" or "Connect to music apps" or "Automatic browser media previews"=>Figure.MediaInput,
            "Switch to the app that starts playing"=>Figure.FollowMedia,
            "Exclude browser media sessions" or "Exclude browser media"=>Figure.BrowserMedia,
            "Visualizer input" or "Visualizer sensitivity"=>Figure.Spectrum,
            "Lyrics animation preset" or "Lyrics timing offset" or "Lyrics writing system" or "Show synced lyrics in the media panel"=>Figure.Lyrics,
            "Notification delivery"=>Figure.Toast,
            "Timer finished" or "Focus finished"=>Figure.Focus,
            "Downloads ready" or "Recording folder" or "Download manager"=>Figure.Downloads,
            "Keep local activity history" or "Keep local app usage totals" or "Activity history retention"=>Figure.History,
            "Save notification history on this PC" or "Notification history retention"=>Figure.NoticeHistory,
            "Open PC status"=>Figure.Memory,
            "Wheel action" or "Middle-click action"=>Figure.Mouse,
            "Preview on hover" or "Two-stage reveal" or "Hover delay" or "Detail delay"=>Figure.Hover,
            "Swipe distance" or "Swipe between open panels"=>Figure.PageDots,
            "Reveal shelf when dragging files"=>Figure.Drop,
            "Allow detachable previews"=>Figure.Detached,
            "Control playback from album cover"=>Figure.Cover,
            "Always tucked" or "Tucked edge height"=>Figure.Tuck,
            "Tuck above maximized apps" or "Tuck above fullscreen apps" or "Hide MayBi surfaces during cinema mode"=>Figure.Occlusion,
            "Wallpaper display"=>Figure.Displays,
            "Image placement" or "Wallpaper volume"=>Figure.Wallpaper,
            "Pause during fullscreen apps and games" or "Pause when a window is maximized" or
                "Pause on battery power" or "Pause only the covered display"=>Figure.VideoPause,
            "Important app failures" or "Recording space reserve" or "Warn before reaching recording reserve"=>Figure.Warning,
            "Screen recording frame rate" or "Start recording"=>Figure.Record,
            "Show ambience on closed dock" or "Ambient intensity" or "Ambient color source" or "Ambient palette"=>Figure.Glow,
            "Ambient movement" or "Ambient audio response"=>Figure.Waveform,
            "Ambient spread" or "Light reach" or "Light direction" or "Ambient softness" or "Color balance"=>Figure.LightPlacement,
            "Start automatically when signing in to Windows"=>Figure.Startup,
            "Bold media titles" or "Bold panel and tool headings" or "Text size"=>Figure.Typography,
            "Opacity" or "Dock opacity" or "Glass intensity" or "Glass opacity" or "Glass lens effect" or "Lens effect on MayDock" or "Lens effect on the island" or
                "Lens effect on capsules" or "Lens effect on panels and widgets" or "Lens strength" or "Tint over the lens"=>Figure.Glass,
            "Closed width" or "Closed height"=>Figure.Island,
            "Panel width" or "Maximum panel height" or "Content inset" or "Content size" or "Section spacing"=>Figure.Panel,
            "Preview width" or "Preview height" or "Preview delay" or "Preview detail delay"=>Figure.Hover,
            "Appearance theme" or "MayFinder appearance" or "Settings material"=>Figure.Theme,
            "Pet character" or "Pet mood" or "Small hat" or "Live pet reactions" or "Rare pet scenes"=>Figure.Pet,
            "Save text & image history locally"=>Figure.Clipboard,
            _=>null
        };
        if(figure!=null)return new Miniature(figure.Value,source,identity);

        if(SensorGlyph(identity) is string glyph)return Icon(glyph);

        // For options whose direct output is a value, show the value in its own type,
        // without recycling a picture of the parent section.
        return source switch
        {
            ColorPicker picker=>new Miniature(Figure.Swatches,picker,identity),
            ToggleButton toggle=>new Miniature(Figure.Switch,toggle,identity),
            Slider slider=>new Miniature(Figure.Range,slider,identity),
            ComboBox or TextBox=>new Miniature(Figure.Selection,source,identity),
            _=>Icon(SectionIcon(section))
        };
    }

    private static string? SensorGlyph(string identity)
    {
        if(identity.Contains("CPU",StringComparison.OrdinalIgnoreCase))return "settings-cpu";
        if(identity.Contains("RAM",StringComparison.OrdinalIgnoreCase))return "settings-ram";
        if(identity.Contains("GPU",StringComparison.OrdinalIgnoreCase))return "settings-gpu";
        if(identity.Contains("network",StringComparison.OrdinalIgnoreCase))return "settings-network";
        if(identity.Contains("disk",StringComparison.OrdinalIgnoreCase))
            return identity.Contains("activity",StringComparison.OrdinalIgnoreCase)?"settings-diskPulse":"settings-diskSpace";
        if(identity.Contains("battery",StringComparison.OrdinalIgnoreCase))return "battery";
        return null;
    }
    internal static Border Rounded(FrameworkElement content,double radius)
    {
        var frame=new Border{Child=content,CornerRadius=new(radius),ClipToBounds=true};
        frame.SizeChanged+=(_,args)=>
        {
            double corner=Math.Min(radius,Math.Min(args.NewSize.Width,args.NewSize.Height)/2);
            frame.Clip=new RectangleGeometry(new Rect(args.NewSize),corner,corner);
        };
        return frame;
    }

    private static FrameworkElement Icon(string icon)
    {
        var grid=new Grid{Width=66,Height=40,Background=SettingsTheme.Card,IsHitTestVisible=false};
        var glyph=Icons.Create(icon,17,SettingsTheme.Bone);
        glyph.HorizontalAlignment=HorizontalAlignment.Center;glyph.VerticalAlignment=VerticalAlignment.Center;
        grid.Children.Add(glyph);return grid;
    }

    private enum Figure
    {
        Chat,Information,Capsules,Gpu,Glow,Gauge,Layers,Grid,Mixer,Meter,Tuck,Startup,Clipboard,Clock,Cover,Island,Media,
        Swatches,Chime,Controls,Detached,Displays,Placement,Downloads,Memory,Drop,EdgeMeters,Order,Phone,Note,Focus,Tools,
        Hotkey,Occlusion,Hover,Carousel,Effects,Typography,Launcher,Profile,LeftCapsule,Library,Waveform,History,Storage,
        Lyrics,TuckHotkey,Start,Dock,Glass,Privacy,MediaInput,Ducking,ScreenGrid,Transition,Resize,Mouse,Toast,Notices,
        Panel,Taskbar,ExternalNotice,PageDots,VideoPause,Pet,Diagnostic,Rules,Tiles,Refresh,Reset,NoticeHistory,Record,
        Search,Wallpaper,SettingsSurface,Shape,Shortcut,Warning,StageGroups,StageRail,StageLive,StartMeters,Stopwatch,
        Ocr,Theme,Update,Spectrum,Workshop,Weather,Widget,Pointer,Still,Minimized,StageTitles,StageSize,StagePages,
        Folder,Running,Segments,Recent,Spacing,IconLabels,IconSize,LightPlacement,Switch,Range,Selection,FollowMedia,BrowserMedia,
        LibraryLauncher,LibraryRefresh,LibraryColumns,LibraryRows,LibraryIconSize,LibraryHorizontalGap,
        LibraryVerticalGap,LibrarySnap,LibraryBlur,LibraryDimming,LibraryNames
    }

    private sealed class Miniature : FrameworkElement
    {
        private readonly Figure figure;
        private readonly FrameworkElement? source;
        private readonly string identity;
        private static readonly Brush DarkBackground=Paint("#29282C"),DarkInset=Paint("#222125"),DarkPanel=Paint("#3E3D42"),
            DarkInk=Paint("#EEECE8"),DarkOutline=Paint("#9A979A"),DarkDetail=Paint("#B3B3BD"),
            LightBackground=Paint("#EEEBE7"),LightInset=Paint("#F9F7F4"),LightPanel=Paint("#DDDBDA"),
            LightInk=Paint("#302F32"),LightOutline=Paint("#716D70"),LightDetail=Paint("#605F6C");
        private static readonly Geometry libraryRefreshArrow=Geometry.Parse("M 54,17 A 9,9 0 1 0 53,27 M 49,17 L 54,17 L 54,12");
        private static SolidColorBrush Paint(string color)
        {
            var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            brush.Freeze();return brush;
        }
        internal Miniature(Figure figure,FrameworkElement? source=null,string identity="")
        {
            this.figure=figure;this.source=source;this.identity=identity;IsHitTestVisible=false;Width=66;Height=40;
            switch(source)
            {
                case Slider slider:slider.ValueChanged+=(_,_)=>InvalidateVisual();break;
                case ComboBox combo:combo.SelectionChanged+=(_,_)=>InvalidateVisual();break;
                case ToggleButton toggle:toggle.Checked+=(_,_)=>InvalidateVisual();toggle.Unchecked+=(_,_)=>InvalidateVisual();break;
                case ColorPicker picker:picker.PreviewValueChanged+=InvalidateVisual;break;
                case TextBox input:input.TextChanged+=(_,_)=>InvalidateVisual();break;
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if(ActualWidth<=0||ActualHeight<=0)return;
            dc.PushTransform(new ScaleTransform(ActualWidth/66,ActualHeight/40));
            bool light=MayFinderAppearance.Light;
            Brush ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:light?LightInk:DarkInk;
            Brush signal=SettingsTheme.NeutralAccent;
            Brush shade=Accessibility.HighContrast?SystemColors.GrayTextBrush:light?LightOutline:DarkOutline;
            Brush fill=Accessibility.HighContrast?SystemColors.WindowBrush:light?LightInset:DarkInset;
            Brush panel=Accessibility.HighContrast?SystemColors.WindowBrush:light?LightPanel:DarkPanel;
            Brush detail=Accessibility.HighContrast?SystemColors.WindowTextBrush:light?LightDetail:DarkDetail;
            bool enabled=source is not ToggleButton toggle||toggle.IsChecked==true;
            double fraction=source is Slider range&&range.Maximum>range.Minimum?Math.Clamp((range.Value-range.Minimum)/(range.Maximum-range.Minimum),0,1):.6;
            int choice=source is ComboBox combo?Math.Max(0,combo.SelectedIndex):0;

            void Box(double x,double y,double w,double h,double radius,Brush? surface,Brush? line=null)
                =>dc.DrawRoundedRectangle(surface,line==null?null:new Pen(line,.8),new Rect(x,y,w,h),radius,radius);
            void Line(double x,double y,double toX,double toY,Brush color,double thickness=1)
                =>dc.DrawLine(new Pen(color,thickness),new Point(x,y),new Point(toX,toY));
            void Dot(double x,double y,double radius,Brush color)=>dc.DrawEllipse(color,null,new Point(x,y),radius,radius);
            void Text(string value,double x,double y,double size,Brush color)
            {
                var text=new FormattedText(value,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"),size,color,VisualTreeHelper.GetDpi(this).PixelsPerDip){MaxTextWidth=57,Trimming=TextTrimming.CharacterEllipsis,MaxLineCount=1};
                dc.DrawText(text,new Point(x,y));
            }
            void Island(double x,double y,double w,double h,Brush? surface=null)=>Box(x,y,w,h,4,surface??fill,shade);
            void Window(double x,double y,double w,double h,Brush? surface=null)
            {
                Box(x,y,w,h,3,surface??panel,shade);
                Dot(x+4,y+4,1,signal);Line(x+7,y+4,x+w-3,y+4,shade,.6);
            }
            void Desktop()=>Box(7,5,52,30,4,fill,shade);
            void Arrow(double x,double y,double toX,double toY)
            {
                var direction=new Vector(toX-x,toY-y);
                if(direction.LengthSquared<1)return;
                direction.Normalize();
                var wing=new Vector(-direction.Y,direction.X);
                Line(x,y,toX,toY,signal);
                var point=new Point(toX,toY);var basePoint=point-direction*4;
                var left=basePoint+wing*3;var right=basePoint-wing*3;
                Line(point.X,point.Y,left.X,left.Y,signal);Line(point.X,point.Y,right.X,right.Y,signal);
            }
            void Dock(double y=23,bool separated=false)
            {
                Island(8,y,50,11);
                for(int i=0;i<6;i++)
                {
                    double x=12+i*7+(separated&&i>=3?5:0);
                    Box(x,y+2,4.6,5,1.2,i>=3?detail:shade);
                    if(i==1||i==4)Dot(x+2,y+9,.8,signal);
                }
            }
            void Stage(double x,bool scene=true)
            {
                for(int i=0;i<3;i++)
                {
                    double y=8+i*8;
                    Box(x,y,11,6,1.4,scene?(i%2==0?detail:panel):fill,shade);
                    if(scene)Line(x+2,y+4,x+8,y+2,fill,.9);
                }
            }
            void Graph(double y,bool emphasized)
            {
                double[] values=[4,7,5,11,16,10,8,14,6,8,4];
                for(int i=0;i<values.Length;i++)Line(9+i*4.6,y-values[i]*.65,9+i*4.6,y+values[i]*.4,emphasized&&i is >=3 and <=7?signal:shade,1.4);
            }
            void Rows(double x,double y,int count,double width=36,int selected=-1)
            {
                for(int i=0;i<count;i++)
                {
                    Brush color=i==selected?signal:shade;
                    Box(x,y+i*6,width-i%2*7,2,1,color);
                }
            }
            void Clock(double x,double y,bool stop=false)
            {
                dc.DrawEllipse(panel,new Pen(shade,1),new Point(x,y),10,10);
                Line(x,y,x,y-6,signal,1.2);Line(x,y,x+5,y+2,signal,1.2);
                if(stop)Box(x-4,y-14,8,2,1,ink);
            }
            void Grid(bool wider=false)
            {
                int columns=wider?5:4;
                for(int r=0;r<2;r++)for(int c=0;c<columns;c++)Box(11+c*(wider?9:12),9+r*13,8,8,2,c==1&&r==0?signal:panel,shade);
            }

            Box(0,0,66,40,6,Accessibility.HighContrast?SystemColors.WindowBrush:light?LightBackground:DarkBackground,
                Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.LineSoft);
            switch(figure)
            {
                case Figure.LibraryLauncher:
                    Window(9,7,48,26);
                    for(int column=0;column<3;column++)
                    {
                        Box(18+11*column,15,7,6,1.5,enabled?signal:panel,shade);
                        Box(18+11*column,23,7,6,1.5,enabled?detail:panel,shade);
                    }
                    break;
                case Figure.LibraryRefresh:
                    for(int i=0;i<4;i++)Box(11+i%2*12,9+i/2*12,9,9,2,i==3&&enabled?signal:panel,shade);
                    dc.DrawGeometry(null,new Pen(enabled?signal:shade,1.4),libraryRefreshArrow);
                    break;
                case Figure.LibraryColumns or Figure.LibraryRows:
                    bool across=figure==Figure.LibraryColumns;
                    int count=source is Slider gridSize?(int)gridSize.Value:4;
                    int columns=across?Math.Clamp(count,3,10):4;
                    int rows=across?2:Math.Clamp(count,1,6);
                    for(int row=0;row<rows;row++)
                    for(int column=0;column<columns;column++)
                    {
                        double width=43d/columns,height=23d/rows;
                        bool highlight=across?column==columns-1:row==rows-1;
                        Box(9+column*width,7+row*height,width-1.6,height-1.5,1,highlight?signal:panel,shade);
                    }
                    if(across){Arrow(11,34,53,34);Line(9,32,9,36,signal);}
                    else{Arrow(57,8,57,31);Line(55,6,59,6,signal);}
                    break;
                case Figure.LibraryIconSize:
                    double size=9+fraction*13;
                    Box(33-size/2,20-size/2,size,size,3,signal,shade);
                    Box(10,16,8,8,2,panel,shade);Box(48,16,8,8,2,panel,shade);
                    if(identity=="All icon size")Line(13,8,53,8,shade);
                    else Line(27,34,39,34,shade);
                    break;
                case Figure.LibraryHorizontalGap or Figure.LibraryVerticalGap:
                    bool horizontal=figure==Figure.LibraryHorizontalGap;
                    double gap=6+fraction*(horizontal?19:11);
                    bool all=identity.StartsWith("All ",StringComparison.Ordinal);
                    if(horizontal)
                    {
                        Box(23-gap/2,11,10,10,2,panel,shade);
                        Box(33+gap/2,11,10,10,2,all?detail:panel,shade);
                        Arrow(31,29,23-gap/2,29);Arrow(35,29,43+gap/2,29);
                    }
                    else
                    {
                        Box(20,12-gap/2,8,8,2,panel,shade);
                        Box(20,20+gap/2,8,8,2,all?detail:panel,shade);
                        Arrow(41,18,41,10-gap/2);Arrow(41,22,41,30+gap/2);
                    }
                    break;
                case Figure.LibrarySnap:
                    for(int row=0;row<3;row++)
                    for(int column=0;column<5;column++)Dot(13+10*column,10+10*row,1,shade);
                    if(enabled){Line(12,20,54,20,signal);Line(33,9,33,31,signal);}
                    Box(enabled?29:36,enabled?16:11,8,8,2,signal,shade);
                    break;
                case Figure.LibraryBlur or Figure.LibraryDimming:
                    Box(9,8,48,24,3,panel,shade);
                    if(figure==Figure.LibraryBlur&&!Accessibility.HighContrast&&fraction>0)
                    {
                        var fade=new LinearGradientBrush(Colors.Transparent,Colors.Transparent,0);
                        Color tint=((SolidColorBrush)detail).Color;
                        fade.GradientStops.Add(new(tint,fraction*.37));
                        fade.GradientStops.Add(new(tint,1-fraction*.37));
                        Box(13,12,28,16,2,fade);
                    }
                    else Box(13,12,28,16,2,detail);
                    Box(40,20,12,7,1.5,signal);
                    if(figure==Figure.LibraryDimming)
                    {
                        if(Accessibility.HighContrast)Line(13,28,51,12,fill,2);
                        else Box(10,9,46,22,2,new SolidColorBrush(Color.FromArgb((byte)(45+158*fraction),0,0,0)));
                    }
                    break;
                case Figure.LibraryNames:
                    for(int column=0;column<3;column++)
                    {
                        int x=13+15*column;
                        Box(x,11,10,10,2,column==1?signal:detail,shade);
                        if(enabled)Line(x-1,27,x+11,27,ink,1.3);
                    }
                    break;
                case Figure.Transition:
                    for(int i=0;i<4;i++)Island(8+i*5,13-i*2,31+i*2,12,i==3?fill:panel);
                    Line(10,32,55,32,shade);Dot(10+45*fraction,32,2,signal);break;
                case Figure.Pointer:
                    Island(13,19,39,13);Dot(39,13,4,panel);Dot(39,13,1.7,signal);
                    Line(45,10,49,7,ink);Line(47,14,52,14,ink);break;
                case Figure.Still:
                    Island(15,15,36,11);Line(16,32,48,8,enabled?signal:shade,1.7);break;
                case Figure.Gauge or Figure.Effects:
                    for(int i=0;i<6;i++)Box(10+i*8,30-(i+1)*3,5,(i+1)*3,1,i<=Math.Round(5*fraction)?signal:panel,shade);
                    if(figure==Figure.Effects)Dot(54,12,2.6,ink);break;
                case Figure.StageRail or Figure.StageLive or Figure.Occlusion or Figure.StageTitles or Figure.Minimized or Figure.StageSize or Figure.Privacy:
                    Desktop();Window(15,10,24,20);
                    if(figure==Figure.Privacy){Box(45,12,10,11,2,fill);Line(45,26,55,12,signal,1.4);break;}
                    if(figure==Figure.Minimized){Line(45,13,54,13,signal,1.5);Box(45,20,9,8,2,panel,shade);break;}
                    if(figure==Figure.StageSize)
                    {
                        Box(43,13,10+fraction*3,12+fraction*4,2,panel,shade);Arrow(43,30,56,30);break;
                    }
                    if(figure==Figure.Occlusion){Window(24,7,31,25);Line(48,23,56,23,shade,1.2);break;}
                    Stage(choice==1?9:46,enabled&&figure!=Figure.StageRail);
                    if(figure==Figure.StageTitles)for(int i=0;i<3;i++)Line(47,15+i*8,55,15+i*8,ink,.8);
                    break;
                case Figure.StagePages:
                    Stage(18);Stage(33);Arrow(5,20,12,20);Arrow(48,20,59,20);break;
                case Figure.StageGroups:
                    Box(7,10,52,20,5,fill,shade);Window(10,13,14,12);Window(26,13,14,12,detail);Window(42,13,14,12);break;
                case Figure.Layers or Figure.Profile or Figure.Detached:
                    Window(13,7,26,16);Window(21,12,26,16);
                    Window(figure==Figure.Detached?36:29,17,24,16,figure==Figure.Profile?detail:null);
                    if(figure==Figure.Detached)Arrow(10,30,20,22);break;
                case Figure.Media:
                    Island(7,9,52,22);Box(12,13,13,13,3,detail);Rows(29,15,2,22,0);Line(29,26,52,26,shade);break;
                case Figure.MediaInput:
                    Window(8,10,17,16);Window(24,8,17,20,detail);Arrow(43,19,54,19);Line(56,15,56,24,signal,2.4);break;
                case Figure.FollowMedia:
                    Window(6,13,16,14);Window(43,11,17,18,enabled?detail:null);
                    if(enabled)Arrow(25,20,39,20);else Line(26,20,39,20,shade,1.3);
                    Line(48,23,48,19,ink,1);Line(51,23,51,16,ink,1);Line(54,23,54,18,ink,1);
                    break;
                case Figure.BrowserMedia:
                    Window(9,8,46,24);Line(12,14,51,14,shade);
                    Line(16,11,20,11,ink,1);Line(26,18,26,26,ink);Line(26,18,35,22,ink);Line(35,22,26,26,ink);
                    if(enabled)Line(22,29,40,16,signal,2);
                    break;
                case Figure.Lyrics or Figure.Typography or Figure.Ocr:
                    if(figure==Figure.Lyrics){Island(8,7,50,25);Rows(13,12,3,37,choice%3);}
                    else if(figure==Figure.Ocr){Window(10,8,46,24);Rows(17,16,2,32);Line(14,13,14,26,signal);Line(52,13,52,26,signal);}
                    else{Text("Aa",14,11,14,ink);Text("Aa",35,11,14,signal);}
                    break;
                case Figure.Waveform or Figure.Meter or Figure.Spectrum or Figure.Ducking or Figure.EdgeMeters or Figure.StartMeters:
                    if(figure is Figure.Meter or Figure.EdgeMeters or Figure.StartMeters)Window(8,7,50,25);
                    Graph(figure==Figure.Spectrum?27:22,enabled);
                    if(figure==Figure.Ducking){Arrow(54,13,54,28);Line(9,32,37,32,shade);}
                    if(figure==Figure.EdgeMeters)Line(55,10,55,30,signal,2);
                    if(figure==Figure.StartMeters)Dot(12,12,2,signal);
                    break;
                case Figure.Mouse or Figure.Hover or Figure.Cover:
                    Island(9,8,47,9);
                    if(figure==Figure.Cover){Box(13,20,13,13,3,detail);Arrow(30,27,53,27);}
                    else if(figure==Figure.Hover){Window(17,19,36,15);Dot(46,11,2.5,signal);}
                    else{Box(26,12,15,22,7,panel,shade);Line(33,15,33,21,signal,1.4);}
                    break;
                case Figure.Island or Figure.Shape or Figure.Panel or Figure.Capsules or Figure.LeftCapsule:
                    Desktop();
                    if(figure==Figure.Island)Island((66-(22+fraction*22))/2,5,22+fraction*22,8);
                    else if(figure==Figure.Shape){Box(12,8,16,7,0,shade);Island(33,17,21,8);}
                    else if(figure==Figure.Panel){Island(12,5,42,8);Window(15,13,34,17);Rows(21,21,2,21,1);}
                    else{Island(22,7,22,8);Island(9,8,11,6,signal);Island(46,8,figure==Figure.Capsules?11:7,6,figure==Figure.Capsules?detail:panel);}
                    break;
                case Figure.Placement or Figure.Displays or Figure.Resize or Figure.ScreenGrid:
                    if(figure==Figure.Displays){Window(7,9,23,17);Window(32,7,27,20,detail);Line(13,30,24,30,shade);Line(40,32,53,32,ink);}
                    else
                    {
                        Desktop();
                        if(figure==Figure.Resize){Box(21,13,24,13,4,panel);Arrow(19,20,11,20);Arrow(47,20,55,20);}
                        else if(figure==Figure.ScreenGrid){for(int x=13;x<57;x+=7)for(int y=12;y<33;y+=6)Dot(x,y,.7,shade);Box(43,19,11,7,2,signal);}
                        else{for(int i=0;i<4;i++)Dot(i<2?8+50*i:33,i<2?19:i==2?6:34,2,i==choice?signal:shade);Island(20,7,26,7);}
                    }
                    break;
                case Figure.Tuck or Figure.TuckHotkey:
                    Desktop();Box(18,5,30,figure==Figure.TuckHotkey?4:2+fraction*5,2,signal);
                    if(figure==Figure.TuckHotkey){Text("Ctrl",15,18,8,ink);Text("+ Alt",34,18,8,shade);}else Arrow(33,14,33,8);
                    break;
                case Figure.Dock or Figure.Segments or Figure.Recent or Figure.Running or Figure.Spacing or Figure.IconSize or Figure.IconLabels or Figure.Taskbar:
                    Dock(figure==Figure.IconLabels?14:19,figure==Figure.Segments||figure==Figure.Spacing);
                    if(figure==Figure.Recent)Arrow(54,11,59,11);
                    if(figure==Figure.Running)Box(16,31,23*fraction+4,1.5,1,signal);
                    if(figure==Figure.Spacing){Arrow(29,13,22,13);Arrow(35,13,42,13);}
                    if(figure==Figure.IconSize)Box(24,8,7+fraction*5,8,2,signal);
                    if(figure==Figure.IconLabels)for(int i=0;i<4;i++)Line(13+i*10,30,20+i*10,30,ink);
                    if(figure==Figure.Taskbar)Box(8,33,50,2,1,shade);
                    break;
                case Figure.Grid or Figure.Tiles or Figure.Launcher or Figure.Library or Figure.Widget or Figure.Tools:
                    if(figure==Figure.Widget){Window(8,8,50,24);Rows(14,16,3,25,1);Box(44,19,8,8,2,signal);}
                    else if(figure==Figure.Library){Window(6,4,54,32);Grid(true);}
                    else{Grid(figure==Figure.Tiles);if(figure==Figure.Launcher)Line(11,33,49,33,shade);}
                    break;
                case Figure.Order or Figure.Carousel or Figure.PageDots:
                    if(figure!=Figure.PageDots)Rows(12,10,3,39,1);
                    for(int i=0;i<4;i++)Dot(21+i*8,figure==Figure.PageDots?20:31,i==1?2:1.3,i==1?signal:shade);
                    if(figure==Figure.Order)Arrow(51,27,51,10);break;
                case Figure.Glass or Figure.Swatches or Figure.Theme or Figure.SettingsSurface or Figure.Glow or Figure.LightPlacement:
                    if(figure==Figure.Swatches && source is ColorPicker color)
                    {Box(9,10,17,20,4,UI.Brush(color.Value),ink);Text(color.Value,29,16,7.5,ink);}
                    else if(figure==Figure.Swatches||figure==Figure.Theme)
                    {for(int i=0;i<3;i++)Box(9+i*16,10,12,20,3,i==0?fill:i==1?shade:detail,ink);}
                    else if(figure==Figure.Glow||figure==Figure.LightPlacement)
                    {
                        dc.DrawEllipse(new RadialGradientBrush(Colors.LightGreen,Colors.Transparent){Opacity=figure==Figure.Glow?.62:.4},null,new Point(figure==Figure.LightPlacement?25+choice*4:33,19),23,15);
                        Island(16,15,34,10);if(figure==Figure.LightPlacement)Arrow(45,30,55,30);
                    }
                    else{Window(8,8,30,18);Box(26,14,31,17,4,new SolidColorBrush(Color.FromArgb((byte)(55+fraction*100),124,151,177)),ink);}
                    break;
                case Figure.Refresh or Figure.Clock or Figure.Stopwatch or Figure.Focus or Figure.History or Figure.Reset:
                    Clock(figure==Figure.Clock?33:25,21,figure==Figure.Stopwatch||figure==Figure.Refresh);
                    if(figure==Figure.Focus){Box(42,11,11,6,2,signal);Box(42,19,11,6,2,panel,ink);}
                    else if(figure==Figure.Reset){Arrow(49,23,38,23);Line(49,23,49,14,shade);}
                    else if(figure!=Figure.Clock)Rows(40,16,2,15);
                    break;
                case Figure.Toast or Figure.Notices or Figure.ExternalNotice or Figure.NoticeHistory or Figure.Chime or Figure.Warning:
                    Window(figure==Figure.ExternalNotice?9:13,9,42,22);
                    Box(18,16,6,6,2,figure==Figure.Warning?detail:signal);Rows(28,17,2,20);
                    if(figure==Figure.Chime){Line(53,14,58,11,ink);Line(54,19,60,19,ink);}
                    if(figure is Figure.NoticeHistory or Figure.Notices)Line(16,34,47,34,shade);
                    break;
                case Figure.Wallpaper or Figure.VideoPause or Figure.Workshop:
                    Desktop();Line(9,27,24,13,detail,1.5);Line(24,13,35,23,detail,1.5);Line(35,23,51,12,detail,1.5);Line(51,12,57,19,detail,1.5);
                    if(figure==Figure.VideoPause){Box(28,17,3,10,1,signal);Box(34,17,3,10,1,signal);}
                    if(figure==Figure.Workshop){Dot(48,28,3.5,signal);Line(50,30,54,33,ink);}
                    break;
                case Figure.Weather:
                    Dot(19,16,5,signal);Box(17,20,13,6,3,detail);Text(choice==1?"70°":"21°",35,12,13,ink);break;
                case Figure.Pet:
                    dc.DrawEllipse(fill,new Pen(shade,1),new Point(33,20),13,12);Dot(29,20,1.4,ink);Dot(37,20,1.4,ink);
                    if(identity=="Small hat"&&enabled)Box(25,9,16,4,2,signal);break;
                case Figure.Start or Figure.Startup:
                    Desktop();Box(9,25,10,8,4,signal);Box(13,12,25,14,3,panel,shade);Rows(17,17,2,16);
                    if(figure==Figure.Startup)Arrow(43,23,54,12);break;
                case Figure.Record:
                    Desktop();Line(13,11,24,11,ink);Line(13,11,13,17,ink);Line(52,27,44,27,ink);Dot(34,20,4,signal);break;
                case Figure.Gpu or Figure.Memory or Figure.Storage:
                    Box(10,10,29,20,4,panel,shade);
                    if(figure==Figure.Gpu){Dot(20,20,4,shade);Dot(30,20,4,shade);Dot(20,20,1.5,signal);Dot(30,20,1.5,signal);}
                    else for(int i=0;i<4;i++)Box(14+6*i,14,4,11,1,i<2?signal:shade);
                    Rows(44,15,3,11);break;
                case Figure.Mixer or Figure.Controls:
                    for(int i=0;i<3;i++){Line(17+i*16,8,17+i*16,32,shade);Box(13+i*16,11+i*6,8,5,2,i==1?signal:panel,shade);}break;
                case Figure.Phone:
                    Box(10,10,20,18,3,panel,shade);Box(46,7,11,25,3,fill,ink);Arrow(32,19,44,19);Dot(51,27,1,signal);break;
                case Figure.Folder or Figure.Downloads or Figure.Drop or Figure.Clipboard or Figure.Note:
                    Box(14,12,38,20,3,panel,shade);
                    if(figure==Figure.Drop||figure==Figure.Downloads)Arrow(33,5,33,24);
                    else if(figure==Figure.Note||figure==Figure.Clipboard)Rows(20,17,3,24,1);
                    else Box(15,8,17,7,2,panel,shade);break;
                case Figure.Hotkey or Figure.Shortcut:
                    Box(9,13,18,14,3,panel,shade);Box(30,13,12,14,3,panel,shade);Box(45,13,12,14,3,panel,ink);
                    Text(figure==Figure.Hotkey?"Ctrl":"Win",11,16,8,ink);Text("Alt",30,16,8,ink);Text("I",49,16,8,signal);break;
                case Figure.Search:
                    Box(8,13,50,14,4,panel,shade);dc.DrawEllipse(null,new Pen(ink,.9),new Point(15,19),3,3);
                    Line(17,21,20,24,ink);Line(24,20,47,20,signal);break;
                case Figure.Rules or Figure.Chat or Figure.Diagnostic or Figure.Information or Figure.Update:
                    Window(10,8,45,24);Rows(17,16,3,figure==Figure.Chat?23:30,figure==Figure.Rules?1:-1);
                    if(figure==Figure.Update)Arrow(47,25,47,15);if(figure==Figure.Information)Text("i",48,14,11,signal);
                    if(figure==Figure.Diagnostic)Dot(48,26,2,signal);break;
                case Figure.Switch:
                    Line(10,14,25,14,ink,1.1);Line(10,22,29,22,shade);Line(10,28,22,28,shade);
                    Box(36,14,20,12,6,enabled?signal:panel,shade);Dot(enabled?50:42,20,3.6,enabled?fill:ink);break;
                case Figure.Range:
                    Line(9,26,57,26,shade,1.4);Line(9,26,9+48*fraction,26,signal,1.6);Dot(9+48*fraction,26,2.6,ink);
                    if(source is Slider numeric)Text(numeric.Value.ToString("0.##",CultureInfo.CurrentCulture),25,8,9,ink);break;
                case Figure.Selection:
                    Box(7,12,52,16,4,panel,shade);
                    if(source is ComboBox menu){Text((menu.SelectedIndex+1)+"/"+menu.Items.Count,12,15,9,ink);Line(49,18,52,22,signal);Line(52,22,55,18,signal);}
                    else{Rows(12,18,1,26);Line(40,16,40,24,signal);}
                    break;
            }
            dc.Pop();
        }
    }
}
