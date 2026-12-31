using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

namespace MayBi;

internal sealed record PanelSettingPreview(string Category,string Section,string Control,string Key);

internal static partial class PanelSettingPreviews
{
    internal static readonly PanelSettingPreview[] All=
    [
        ..Group("MayDock","Independent displays", """
            Independent panels on every display|MayDockIndependentDisplays
            Display to configure|DisplayProfile
            """),
        ..Group("MayDock","MayDock", """
            Enable MayDock|MayDockEnabled
            Show running applications|MayDockShowRunning
            Separate running applications|MayDockSeparateRunning
            Click active app to minimize|MayDockClickMinimize
            Keep clear of Windows taskbar|MayDockRespectTaskbar
            Dock icon labels|MayDockLabelMode
            Dock background material|MayDockMaterial
            MayDock screen|MayDockMonitor
            Dock screen edge|MayDockEdge
            Dock visibility|MayDockVisibility
            Dock icon size|MayDockIconSize
            Dock icon spacing|MayDockSpacing
            Dock opacity|MayDockOpacity
            Dock corner radius|MayDockCornerRadius
            Show live window previews on hover|MayDockHoverPreviews
            Window preview delay|MayDockPreviewDelayMs
            Open folder stacks|MayDockFolderStacks
            Open dropped files with applications|MayDockFileDropEnabled
            Magnify icons on hover|MayDockMagnify
            Dock magnification|MayDockMagnification
            Grayscale icons while idle|MayDockIdleMonochrome
            Idle icon opacity|MayDockIdleOpacity
            Show dock rail while idle|MayDockIdleRail
            Hover animation duration|MayDockHoverAnimationMs
            Dock hide animation duration|MayDockHideAnimationMs
            Dock icon style|MayDockIconStyle
            Dock icon color|MayDockIconColor
            Unified Dock and library icons|MayDockSharedAppIcons
            Dock horizontal offset|MayDockOffsetX
            Dock vertical offset|MayDockOffsetY
            Dock screen zone|MayDockZonePercent
            Segmented dock|MayDockSegmented
            Separator and gap size|MayDockSeparatorSize
            Pinned section icon size|MayDockPinnedSizePercent
            Running section icon size|MayDockRunningSizePercent
            Utility section icon size|MayDockUtilitySizePercent
            Hover wave width|MayDockWaveWidth
            Running indicator shape|MayDockIndicatorStyle
            Running indicator length|MayDockIndicatorLength
            Running indicator thickness|MayDockIndicatorThickness
            Running indicator opacity|MayDockIndicatorOpacity
            Preview folders on hover|MayDockFolderHoverPreview
            """),
        ..Group("MayDock","Utility icons", """
            MayBi Start|utility:start
            Application library|utility:library
            Add item to MayDock|utility:add
            Recycle bin|utility:recycle
            MayDock settings|utility:settings
            """),
        ..Group("MayDock","Pinned items", """
            Add installed app|AddInstalled
            Add file or application|AddFile
            Add folder|AddFolder
            New application folder|NewFolder
            New launch set|LaunchSet
            Manage app folders and launch sets|ManageGroups
            Saved dock layouts…|SavedLayouts
            """),
        ..Group("MayDock","Application library", """
            Enable application library|MayDockLibraryEnabled
            Automatically update All catalog|MayDockLibraryAutoRefresh
            Library columns|MayDockLibraryColumns
            Library rows|MayDockLibraryRows
            Library icon size|MayDockLibraryIconSize
            Horizontal icon spacing|MayDockLibraryHorizontalSpacing
            Vertical icon spacing|MayDockLibraryVerticalSpacing
            Snap library icons to grid|MayDockLibrarySnapToGrid
            All icon size|MayDockLibraryAllIconSize
            All horizontal icon spacing|MayDockLibraryAllHorizontalSpacing
            All vertical icon spacing|MayDockLibraryAllVerticalSpacing
            Library background blur|MayDockLibraryBlur
            Library wallpaper dimming|MayDockLibraryDim
            Show application names in library|MayDockLibraryShowNames
            Library icon shape|MayDockLibraryIconShape
            Library icon shadow|MayDockLibraryShadow
            Application label size|MayDockLibraryLabelSize
            Application labels on hover|MayDockLibraryLabelMode
            Snap alignment guides|MayDockLibraryAlignmentGuides
            Library opens on|MayDockLibraryMode
            Library view|MayDockLibraryView
            Sort applications|MayDockLibrarySortMode
            Search the entire library|MayDockLibrarySearchAllApps
            Also search files and settings|MayDockLibrarySearchMore
            Show uninstallers and help files in All|MayDockLibraryShowUtilities
            Mark newly installed apps|MayDockLibraryNewLabels
            Open library with a shortcut|MayDockLibraryHotkeyEnabled
            Library shortcut modifiers|MayDockLibraryHotkeyModifiers
            Library shortcut key|MayDockLibraryHotkeyKey
            Run actions in screen corners|HotCornersEnabled
            Open application library|OpenLibrary
            """),
        ..Group("MayStage","Independent displays", """
            Independent panels on every display|MayDockIndependentDisplays
            Display to configure|DisplayProfile
            """),
        ..Group("MayStage","Stage placement and visibility", """
            Enable MayStage|MayStageEnabled
            MayStage screen|MayStageMonitor
            MayStage side|MayStageEdge
            MayStage visibility|MayStageVisibility
            """),
        ..Group("MayStage","Stage thumbnails", """
            Enable live stage previews|MayStageLivePreviews
            Show minimized windows|MayStageIncludeMinimized
            Hide active window preview|MayStageHideActive
            Show window titles in stage|MayStageShowWindowTitle
            Automatically size Stage previews|MayStageAutoSize
            Preview size|MayStagePreviewSize
            Windows per page|MayStageMaxCards
            """),
        ..Group("MayStage","Stage look", """
            Stage card style|MayStageCardStyle
            Highlight the window in front|MayStageHighlightActive
            Show titles on hover|MayStageTitlesOnHover
            Stage order|MayStageOrder
            """),
        ..Group("MayStage","Window arranging", """
            Arrange opened windows|MayStageArrange
            Space around windows|MayStageArrangeGap
            Middle click on a preview|MayStageMiddleClick
            """),
        ..Group("MayStage","Stage groups", """
            Group windows of the same app|MayStageGroupByApp
            Compact Stage stacks|MayStageCompactStack
            """),
        ..Group("MayStage","MayStage app rules", """
            Reset all MayStage app rules|MayStageAppPreferences
            """),
        ..StartFinderEntries(),
        ..Group("Visibility","Floating widget visibility","""
            Automatically hide MayBi Start|StartMenuAutoHide
            Automatically hide MayFinder controls|MayFinderControlsAutoHide
            Automatically hide the left capsule|MayFinderLeftCapsuleAutoHide
            Automatically hide monitoring pins|MayFinderMonitoringAutoHide
            """),
        ..Group("CaptureTools","Screen recording","""
            Recording space reserve|CaptureRecordingReserveMiB
            Warn before reaching recording reserve|CaptureRecordingWarningMinutes
            """),
        ..Group("Notifications","Notifications","""
            Notification delivery|NotificationDelivery
            Timer finished|NotifyTimer
            Focus finished|NotifyFocus
            Downloads ready|NotifyDownloads
            Update available|NotifyUpdates
            Important app failures|NotifyFailures
            """)
    ];

    private static readonly Dictionary<string,PropertyInfo> surfaceProperties=typeof(IMayDockSurfaceSettings).GetProperties().ToDictionary(property=>property.Name);
    private static readonly Dictionary<string,PropertyInfo> sharedProperties=typeof(Settings).GetProperties().ToDictionary(property=>property.Name);

    private static IEnumerable<PanelSettingPreview> Group(string category,string section,string entries)
    {
        foreach(string entry in entries.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
        {
            var fields=entry.Split('|',2);
            yield return new(category,section,fields[0],fields[1]);
        }
    }

    internal static object? Value(PanelSettingPreview entry,Settings shared,IMayDockSurfaceSettings surface)
    {
        if(entry.Key.StartsWith("MayFinderDisk:",StringComparison.Ordinal))return MayFinderDrivePins.Enabled(shared,entry.Key[14..]);
        if(surfaceProperties.TryGetValue(entry.Key,out var property))return property.GetValue(surface);
        if(sharedProperties.TryGetValue(entry.Key,out var sharedProperty))return sharedProperty.GetValue(shared);
        return entry.Key.StartsWith("utility:",StringComparison.Ordinal) && !surface.MayDockHiddenUtilities.Contains(entry.Key,StringComparer.OrdinalIgnoreCase);
    }

    internal static PanelSettingPreview? FindMonitoringOverride(string category,string section,string control)
    {
        const string prefix="Monitoring auto-hide ";
        return category=="Visibility"&&section=="Floating widget visibility"&&control.StartsWith(prefix,StringComparison.Ordinal)
            ?new(category,section,control,"MayFinderMonitoringAutoHide:"+control[prefix.Length..]):null;
    }
}

public sealed partial class SettingsWindow
{
    // The row under the pointer is framed in the accent colour, and only then offers its preview button.
    private static void OutlineOnHover(Border row)
    {
        // The row's Tag holds its preview button once the row is built.
        Button? eye=null;
        row.Loaded+=(_,_)=>
        {
            // A button that carries the row's own picture (its Tag names the glyph) stays visible.
            if(eye!=null||row.Tag is not Button found||found.Content is FrameworkElement{Tag:string})return;
            eye=found;eye.Opacity=0;
            eye.GotKeyboardFocus+=(_,_)=>found.Opacity=1;
            eye.LostKeyboardFocus+=(_,_)=>found.Opacity=row.IsMouseOver?1:0;
        };
        var rest=(row.BorderThickness,row.BorderBrush,row.Padding,row.CornerRadius);
        row.MouseEnter+=(_,_)=>
        {
            if(eye!=null)eye.Opacity=1;
            rest=(row.BorderThickness,row.BorderBrush,row.Padding,row.CornerRadius);
            var t=row.BorderThickness;var p=row.Padding;
            // Padding gives back what the frame takes, so nothing moves.
            row.Padding=new(Math.Max(0,p.Left+t.Left-1),Math.Max(0,p.Top+t.Top-1),Math.Max(0,p.Right+t.Right-1),Math.Max(0,p.Bottom+t.Bottom-1));
            row.BorderThickness=new(1);row.CornerRadius=new(10);row.BorderBrush=SettingsTheme.NeutralAccent;
        };
        row.MouseLeave+=(_,_)=>
        {
            if(eye!=null&&!eye.IsKeyboardFocused)eye.Opacity=0;
            (row.BorderThickness,row.BorderBrush,row.Padding,row.CornerRadius)=rest;
        };
    }

    private IMayDockSurfaceSettings? panelPreviewSettings;
    private Action? closePrecisePreview;
    private readonly Dictionary<string,Action> sectionDefaultPreview=new(StringComparer.Ordinal);
    private readonly Dictionary<string,Action> desktopPreviewRows=new(StringComparer.Ordinal);
    private readonly List<(string Id,string Section,Func<bool,FrameworkElement> Draw)> desktopOverviewRows=new();
    private string? desktopPreviewKey;
    private bool previewRegistrationScheduled;
    private static readonly DependencyProperty PrecisePreviewAttachedProperty=DependencyProperty.RegisterAttached(
        "PrecisePreviewAttached",typeof(bool),typeof(SettingsWindow),new PropertyMetadata(false));
    private static readonly DependencyProperty PreviewEditorScopeProperty=DependencyProperty.RegisterAttached(
        "PreviewEditorScope",typeof(bool),typeof(SettingsWindow),new FrameworkPropertyMetadata(false,FrameworkPropertyMetadataOptions.Inherits));
    private static bool previewEditorClassHandler;

    private void InitializePreviewEditorRegistration()
    {
        page.SetValue(PreviewEditorScopeProperty,true);
        if(previewEditorClassHandler)return;
        previewEditorClassHandler=true;
        // Loaded is a direct event, so a handler on the page does not observe
        // newly generated descendants. The class handler retains no window.
        EventManager.RegisterClassHandler(typeof(Control),FrameworkElement.LoadedEvent,new RoutedEventHandler((sender,args)=>
        {
            if(sender is FrameworkElement editor&&(bool)editor.GetValue(PreviewEditorScopeProperty)&&
                Window.GetWindow(editor) is SettingsWindow window)window.RegisterNewPreviewEditors(sender,args);
        }));
    }

    private void RegisterNewPreviewEditors(object sender,RoutedEventArgs args)
    {
        // The Start page shows every row on its one large menu.
        if(UsesOwnCards(current)||!UsesDesktopPreviewRail(current)||UsesIllustratedSettings(current)||previewRegistrationScheduled)return;
        previewRegistrationScheduled=true;
        int revision=navigationRevision;
        _=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,()=>
        {
            previewRegistrationScheduled=false;
            if(revision!=navigationRevision||!IsLoaded)return;
            // Feature forms may replace their own editors after a selector is
            // changed. Register those new editors without resetting selection.
            AttachPrecisePreviews(SettingTree(page).OfType<Border>()
                .Where(b=>b.Tag is string && b.Child is Expander expander && workspaceTiles.ContainsKey(expander)),reset:false);
        });
    }

    private void AttachPrecisePreviews(IEnumerable<Border> sections,bool reset=true)
    {
        if(reset)
        {
            closePrecisePreview?.Invoke();
            sectionDefaultPreview.Clear();
            desktopPreviewRows.Clear();
            desktopOverviewRows.Clear();
        }
        bool desktopRail=UsesDesktopPreviewRail(current);
        var surface=current is "MayDock" or "MayStage"?panelPreviewSettings??Draft:Draft;
        foreach(var section in sections)
        {
            string title=(string)section.Tag;
            // Picture tiles with their own three choices: no row art or previews are added to them.
            if(title=="Content places")continue;
            bool newSectionDefault=!reset;
            var options=PanelSettingPreviews.All.Where(item=>item.Category==current && item.Section==title).ToDictionary(item=>item.Control);
            var attached=new HashSet<FrameworkElement>();
            foreach(var control in SettingTree(section).OfType<FrameworkElement>().Where(element=>element is Control or ColorPicker or UniformGrid).ToArray())
            {
                string identity=UI.Identity(control);
                if((bool)control.GetValue(PrecisePreviewAttachedProperty))continue;
                // Picture tiles carry their own art.
                if(control is CheckBox {Template:var look}&&(ReferenceEquals(look,HideTileTemplate)||ReferenceEquals(look,PlainTileTemplate)))continue;
                var definition=options.GetValueOrDefault(identity)??PanelSettingPreviews.FindDrive(current,title,identity)
                    ??PanelSettingPreviews.FindMonitoringOverride(current,title,identity);
                bool SupportsSource(FrameworkElement item)=>SettingEffectPreview.Supports(item)||item is Button&&
                    (ToolSettingsPreview.SupportsAction(current,title,item)||GeneralSettingsPreview.Covers(current,title,UI.Identity(item)));
                bool supported=SupportsSource(control);
                if(definition==null && (identity.Length==0 || !supported))continue;
                FrameworkElement anchor=control;
                if(control.Parent is Grid parentRow && (definition==null || control is Slider or ComboBox))anchor=parentRow;
                if(control.Parent is DockPanel {Parent:Border orderCard}&&orderCard.Tag is string orderTag&&orderTag.StartsWith(WidgetOrderPrefix,StringComparison.Ordinal))
                    anchor=orderCard;
                if(anchor.Parent is not Panel parent || definition==null && parent is not StackPanel {Orientation:Orientation.Vertical}
                    || !attached.Add(anchor))continue;

                bool orderRow=anchor is Border {Tag:string tag}&&tag.StartsWith(WidgetOrderPrefix,StringComparison.Ordinal);
                bool islandRow=desktopRail&&UsesIslandCards(current);
                FrameworkElement[] sources=orderRow
                    ?SettingTree(anchor).OfType<CheckBox>().ToArray()
                    :definition==null && anchor is Grid compound
                    ? compound.Children.OfType<Control>().Where(item=>UI.Identity(item).Length>0 && SupportsSource(item)).ToArray()
                    : [control];
                if(sources.Length==0)continue;
                if(newSectionDefault){sectionDefaultPreview.Remove(title);newSectionDefault=false;}
                foreach(var source in sources)source.SetValue(PrecisePreviewAttachedProperty,true);
                var preview=new Border
                {
                    Visibility=Visibility.Collapsed,Margin=new(23,6,0,1),Padding=new(0)
                };
                UI.LocalizedName(preview,"Sample only");
                var row=new Grid();
                row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
                row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
                row.ColumnDefinitions.Add(new());
                row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
                row.RowDefinitions.Add(new(){Height=GridLength.Auto});
                row.RowDefinitions.Add(new(){Height=GridLength.Auto});
                var visuals=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
                var disclosures=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
                var toggles=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
                var body=new StackPanel();
                Button? firstDisclosure=null;
                foreach(var source in sources)
                {
                    string name=AutomationProperties.GetName(source);
                    string id=UI.Identity(source);
                    FrameworkElement? thumbnail=null;
                    string? glyph=islandRow?(orderRow?source.Tag as string:IslandRowGlyph(id)):null;
                    if(!orderRow&&glyph==null)
                    {
                        thumbnail=RowBadge(id);
                        thumbnail.Margin=new(0,0,RowTextInset-thumbnail.Width,0);
                        thumbnail.VerticalAlignment=VerticalAlignment.Center;
                        thumbnail.ToolTip=name;
                        visuals.Children.Add(thumbnail);
                    }
                    bool canPreview=definition!=null || GeneralSettingsPreview.Covers(current,title,id) ||
                        (source is Button ? ToolSettingsPreview.SupportsAction(current,title,source) :
                            ToolSettingsPreview.CoversOption(current,title,id) || SettingEffectPreview.HasScene(title,id,source));
                    if(!canPreview)
                    {
                        // Plain editors still receive the same spacing and art.
                        // A help-only fallback is not a visual preview and must
                        // not expose a button or switch the contextual scene.
                        if(glyph!=null)
                        {
                            var symbol=SettingsRowIcons.SectionBadge(id,Icons.Create(glyph,16,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White));
                            symbol.Margin=new(0,0,RowTextInset-symbol.Width,0);
                            symbol.IsHitTestVisible=false;
                            visuals.Children.Add(symbol);
                        }
                        continue;
                    }
                    FrameworkElement Draw(bool compact)=>definition is {} entry && source is Control registered
                        ?PanelSettingPreviewScene.Create(entry,Draft,surface,PanelSettingPreviews.Value(entry,Draft,surface),registered,
                            new Size(Math.Max(0,appearanceRailScroll?.ActualWidth-2??0),Math.Max(0,appearanceRailScroll?.ActualHeight-2??0)))
                        :GeneralSettingsPreview.TryCreate(current,title,source,Draft)
                            ??ToolSettingsPreview.TryCreate(current,title,source,Draft)
                            ??SettingEffectPreview.Create(title,source,Draft,compact);
                    string rowId=definition?.Key??id;
                    Button? selectedDisclosure=null;
                    void Activate()
                    {
                        if(ReferenceEquals(inlineSettingPreview,preview)&&preview.Tag is Border active&&
                            !ReferenceEquals(active.Tag,selectedDisclosure))Outline(preview,false);
                        if(preview.Tag is Border frame)frame.Tag=selectedDisclosure;
                        if(desktopRail)desktopPreviewKey=rowId;
                        InspectSetting(source,preview,Draw,PreviewRequest.Edit);
                    }
                    sectionDefaultPreview.TryAdd(title,Activate);
                    if(desktopRail)
                    {
                        desktopPreviewRows[rowId]=Activate;
                        if(reset)desktopOverviewRows.Add((rowId,title,Draw));
                    }
                    string enablePrefix=Localization.Text("Enable ");
                    string label=Localization.Format("Preview for {0}",orderRow&&name.StartsWith(enablePrefix,StringComparison.Ordinal)?name[enablePrefix.Length..]:name);
                    var disclose=Icons.Button("eye",label,()=>
                    {
                        if(desktopRail)
                        {
                            Activate();
                            if(islandRow&&preview.Tag is Border frame)frame.BringIntoView();
                        }
                        else InspectSetting(source,preview,Draw,PreviewRequest.ToggleInline);
                    },false,24);
                    disclose.Content=Icons.Create("eye",13,SettingsTheme.Quiet);
                    disclose.ToolTip=label;
                    selectedDisclosure=disclose;
                    firstDisclosure??=disclose;
                    disclose.Margin=new(0,0,3,0);
                    AutomationProperties.SetAutomationId(disclose,(desktopRail?"preview:":"inline-preview:")+rowId);
                    AutomationProperties.SetItemStatus(disclose,Localization.Text("Not selected"));
                    if(glyph!=null)
                    {
                        // Mockup 7: a white glyph on a coloured tile, like every other row.
                        var symbol=Icons.Create(glyph,16,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White);
                        symbol.Tag=glyph;
                        disclose.Content=SettingsRowIcons.SectionBadge(id,symbol);
                        disclose.Width=SettingsBadgeArt.Size;disclose.MinHeight=0;
                        disclose.Height=SettingsBadgeArt.Size;
                        disclose.Padding=new(0);
                        disclose.Margin=new(0,0,orderRow?12:RowTextInset-SettingsBadgeArt.Size,0);
                        disclose.Background=Brushes.Transparent;
                        disclose.BorderThickness=new(0);
                        disclose.Tag=new CornerRadius(7);
                        MayFinderAppearance.Preserve(disclose);
                    }
                    if(orderRow&&anchor is Border {Child:DockPanel order})
                    {
                        DockPanel.SetDock(disclose,Dock.Left);
                        order.Children.Insert(1,disclose);
                    }
                    else disclosures.Children.Add(disclose);
                    if(!desktopRail)
                    {
                        var toggle=Icons.Button("eye",label,()=>InspectSetting(source,preview,Draw,PreviewRequest.Compare),false,27);
                        toggle.ToolTip=label;
                        toggle.Margin=new(5,0,0,0);
                        toggle.VerticalAlignment=VerticalAlignment.Center;
                        AutomationProperties.SetAutomationId(toggle,"preview:"+rowId);
                        toggles.Children.Add(toggle);
                    }
                    else
                    {
                        source.GotKeyboardFocus+=(_,_)=>Activate();
                        if(thumbnail!=null)thumbnail.MouseLeftButtonDown+=(_,_)=>Activate();
                        if(orderRow)
                            foreach(var grip in SettingTree(anchor).OfType<Button>())grip.GotKeyboardFocus+=(_,_)=>Activate();
                        // A click anywhere on a widget or tile row (not its switch) shows that widget's own example.
                        if(orderRow)anchor.PreviewMouseLeftButtonUp+=(_,e)=>
                        {
                            for(var hit=e.OriginalSource as DependencyObject;hit!=null&&!ReferenceEquals(hit,anchor);hit=VisualTreeHelper.GetParent(hit))
                                if(hit is ToggleButton)return;
                            Activate();
                        };
                        source.Unloaded+=(_,_)=>Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>
                        {
                            if(!ReferenceEquals(inspectedSetting,source)||SettingTree(page).Contains(source))return;
                            CloseSettingInspector();
                            RestoreWorkspaceOverview();
                        });
                    }

                    void SelectPreview()
                    {
                        if(source.IsLoaded&&source.IsVisible)
                            Activate();
                    }
                    switch(source)
                    {
                        case Slider slider:
                            slider.ValueChanged+=(_,_)=>SelectPreview();
                            break;
                        case ComboBox combo:
                            combo.SelectionChanged+=(_,args)=>{if(ReferenceEquals(args.Source,combo))SelectPreview();};
                            break;
                        case ToggleButton choice:
                            choice.Checked+=(_,_)=>SelectPreview();choice.Unchecked+=(_,_)=>SelectPreview();break;
                        case ColorPicker picker:picker.PreviewValueChanged+=SelectPreview;break;
                        case UniformGrid group:group.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((_,_)=>SelectPreview()),true);break;
                        case TextBox input:input.TextChanged+=(_,_)=>SelectPreview();break;
                        case PasswordBox secret:secret.PasswordChanged+=(_,_)=>SelectPreview();break;
                        case ListBox list:list.SelectionChanged+=(_,_)=>SelectPreview();break;
                    }
                }
                int index=parent.Children.IndexOf(anchor);
                parent.Children.RemoveAt(index);
                row.Children.Add(disclosures);
                // A plain preview button waits at the row's end (mockup v3-2), so the row's icon lines up with the cards above.
                if(desktopRail&&firstDisclosure is {Content:not FrameworkElement{Tag:string}}&&disclosures.Children.Count>0)
                {// It hangs in the page margin, so every control keeps the same right edge.
                Grid.SetColumn(disclosures,3);disclosures.HorizontalAlignment=HorizontalAlignment.Right;disclosures.Margin=new(0,0,-27*disclosures.Children.Count,0);}
                Grid.SetColumn(visuals,1);row.Children.Add(visuals);
                Grid.SetColumn(anchor,2);row.Children.Add(anchor);
                // An action sits at its natural width next to the row's icon, not as a bar across the page.
                if(anchor is Button){anchor.HorizontalAlignment=HorizontalAlignment.Left;anchor.Width=double.NaN;anchor.MinWidth=0;}
                // Template v3: an action reads like every other row, its name beside the icon and its verb as a pill on the right,
                // instead of a lone pill next to an icon with no name.
                bool actionRow=anchor is Button {Content:string}&&!orderRow&&toggles.Children.Count==0&&sources.Length==1;
                if(actionRow&&anchor is Button {Content:string actionLabel} action)ShapeActionRow(action,actionLabel,row);
                Grid.SetColumn(toggles,3);row.Children.Add(toggles);
                row.SizeChanged+=(_,_) =>
                {
                    // Keep compound selectors on their own line when their
                    // values and preview buttons cannot fit side by side.
                    bool stack=sources.Length>1&&row.ActualWidth<438*Accessibility.TextScale;
                    if(actionRow)
                    {
                        visuals.Visibility=row.ActualWidth<310*Accessibility.TextScale?Visibility.Collapsed:Visibility.Visible;
                        return;
                    }
                    Grid.SetRow(anchor,stack?1:0);
                    Grid.SetColumn(anchor,stack?0:2);
                    Grid.SetColumnSpan(anchor,stack?4:1);
                    // The form control takes priority over decorative artwork.
                    visuals.Visibility=row.ActualWidth<310*Accessibility.TextScale?Visibility.Collapsed:Visibility.Visible;
                };
                var rowFrame=new Border
                {
                    Padding=new(2,0,0,0),Background=Brushes.Transparent,
                    MinHeight=(orderRow?52:64)+RowDensity,Tag=firstDisclosure
                };
                var divider=new Border{Height=1,Margin=new(RowTextInset,0,0,0),VerticalAlignment=VerticalAlignment.Bottom,Background=NeutralRowDivider(),IsHitTestVisible=false};
                body.Margin=new(0,7+RowDensity/2,0,7+RowDensity/2);
                // A page card already parts its rows with hairlines.
                if(ReferenceEquals(parent.Tag,PageCardBody))divider.Visibility=Visibility.Collapsed;
                rowFrame.Child=new Grid{Children={divider,body}};
                rowFrame.SetBinding(UIElement.VisibilityProperty,new Binding(nameof(Visibility)){Source=anchor,Mode=BindingMode.OneWay});
                OutlineOnHover(rowFrame);
                body.VerticalAlignment=VerticalAlignment.Center;
                MayFinderAppearance.Preserve(rowFrame);
                preview.Tag=rowFrame;
                if(desktopRail)rowFrame.PreviewMouseLeftButtonDown+=(_,_)=>
                {
                    if(rowFrame.Tag is Button select&&(!orderRow||!select.IsMouseOver))select.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                };
                body.Children.Add(row);
                body.Children.Add(preview);
                parent.Children.Insert(index,rowFrame);
            }
        }
    }

    // Actions whose row has its own name, explanation and verb (mockup mk70-dock).
    private static readonly Dictionary<string,(string Name,string Help,string Verb)> ActionRows=new()
    {
        ["Add folder"]=("Folder¦dockrow","Opens straight from the dock.","Choose…¦dockrow"),
        ["New application folder"]=("Application folder¦dockrow","Several programs under one icon.","Create¦dockrow"),
        ["New launch set"]=("Launch set¦dockrow","Starts several programs at once.","Create¦dockrow"),
        ["Manage app folders and launch sets"]=("Folders and sets¦dockrow","Change or delete the ones you made.","Open¦dockrow"),
    };

    // Like the Application page: the action's name on the left, a short pill with its verb on the right.
    // Labels that do not start with a verb keep the name and get a quiet arrow instead.
    private static void ShapeActionRow(Button action,string label,Grid row)
    {
        var name=new TextBlock{Text=label.TrimEnd('…','.'),FontSize=14,FontWeight=FontWeights.SemiBold,Foreground=SettingsTheme.Bone,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
        var named=ActionRows.GetValueOrDefault(AutomationProperties.GetAutomationId(action));
        FrameworkElement heading=name;
        if(named.Name!=null)
        {
            name.Text=Localization.Text(named.Name);
            var help=UI.Caption(named.Help,12,SettingsTheme.Quiet);help.Margin=new(0,3,0,0);help.TextWrapping=TextWrapping.Wrap;
            heading=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={name,help}};
        }
        Grid.SetColumn(heading,2);row.Children.Add(heading);
        Grid.SetColumn(action,3);
        action.HorizontalAlignment=HorizontalAlignment.Right;action.VerticalAlignment=VerticalAlignment.Center;action.Margin=new(16,0,0,0);
        if((named.Verb!=null?Localization.Text(named.Verb):ActionVerb(label)) is {} verb)action.Content=verb;
        else
        {
            action.Content=new TextBlock{Text="\u203A",FontSize=20,Margin=new(0,-3,0,0),Foreground=SettingsTheme.Quiet};
            action.Background=Brushes.Transparent;action.BorderThickness=new(0);
        }
    }

    private static readonly string[] EnglishVerbs=["Open","Choose","Apply","Save","Add","Restore","Resume","Delete","Preview","Confirm","Select","Reset","Show","Import","Export","Clear","Test","Check","Update","Install","Remove"];
    internal static string? ActionVerb(string label)
    {
        var words=label.TrimEnd('…','.').Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(words.Length<2)return null;
        string first=words[0];
        if(first.EndsWith("ть",StringComparison.Ordinal)||first.EndsWith("ться",StringComparison.Ordinal)||Array.IndexOf(EnglishVerbs,first)>=0)return first;
        return null;
    }
}
