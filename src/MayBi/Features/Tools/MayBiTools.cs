using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

internal sealed record ActivityTimerControls(DateTimeOffset? Deadline,bool Running,Action Toggle);
internal sealed record MayBiActivity(string Id,string Title,string Icon,string Value,string Detail,Action Open,Action? Cancel,double? Progress,long Sequence,ActivityTimerControls? Timer=null,string? Tooltip=null);

// Ephemeral per-visit browsing state. Never persisted or shared between
// an island visit and the standalone Finder panel.
internal sealed class ToolPageState
{
    internal string SearchQuery="";
    internal double ScrollOffset;
}

// Each inline page owns its callbacks. A completed picker or background task may
// update the shared service, but cannot reopen a page that the user has left.
internal sealed class ToolPageNavigation
{
    private readonly Func<bool> current;
    private readonly Action<string> navigate;
    private readonly Action refresh;
    private readonly Func<IDisposable> suspend;
    private bool closed;
    internal ToolPageState State {get;}
    internal ToolPageNavigation(Func<bool> current,Action<string> navigate,Action refresh,Func<IDisposable> suspend,ToolPageState? state=null)
    {this.current=current;this.navigate=navigate;this.refresh=refresh;this.suspend=suspend;State=state??new();}
    internal bool IsCurrent=>!closed && current();
    internal void Navigate(string id){if(IsCurrent)navigate(id);}
    internal void RefreshCurrent(){if(IsCurrent)refresh();}
    internal Action Guard(Action action)=>()=>{if(IsCurrent)action();};
    internal IDisposable SuspendForPicker()=>IsCurrent?suspend():new ToolPageLease(()=>{});
    internal void Close()=>closed=true;
}
internal sealed class ToolPageLease(Action release) : IDisposable
{
    private Action? release=release;
    public void Dispose(){var action=release;release=null;action?.Invoke();}
}

// Producers publish immutable observations. This registry has no native actions or timer.
internal sealed class MayBiActivityRegistry
{
    private readonly Dictionary<string,MayBiActivity> entries=new(StringComparer.Ordinal);
    private long sequence;
    private MayBiActivity[]? ordered;
    private string[] cachedKinds=[],cachedEnabled=[];
    private Dictionary<string,string> cachedPlaces=new();
    private bool manuallySelected;
    internal string FrontId {get;private set;}="";
    internal static string Kind(string id)=>id.StartsWith(ContentPlaces.Prefix,StringComparison.Ordinal)?id[ContentPlaces.Prefix.Length..].Split(':')[0]:NamedTimerSchedule.IsTimer(id)?"timer":id.Contains("record",StringComparison.OrdinalIgnoreCase)?"record":id.Contains("power",StringComparison.OrdinalIgnoreCase)?"power":id.Contains("event",StringComparison.OrdinalIgnoreCase)?"event":id.Contains("phone",StringComparison.OrdinalIgnoreCase)||id.Contains("transfer",StringComparison.OrdinalIgnoreCase)?"transfer":id=="workspace-restore"?"workspace":"";
    internal bool Publish(string id,string title,string icon,string value,string detail,Action open,Action? cancel,double? progress,ActivityTimerControls? timer=null,string? tooltip=null)
    {
        if(string.IsNullOrWhiteSpace(id)||id.Length>100)throw new ArgumentException("Activity ID is empty or too long.",nameof(id));
        ArgumentNullException.ThrowIfNull(open);bool added=!entries.TryGetValue(id,out var previous);
        var observation=new MayBiActivity(id,title??"",icon??"timer",value??"",detail??"",open,cancel,progress.HasValue&&double.IsFinite(progress.Value)?Math.Clamp(progress.Value,0,1):null,added?++sequence:previous!.Sequence,timer,tooltip);
        bool changed=observation!=previous;
        if(changed){entries[id]=observation;ordered=null;}
        // Weather or battery never push a running recording aside: they wait for their turn in the chosen order.
        if(timer==null&&!id.StartsWith(ContentPlaces.Prefix,StringComparison.Ordinal)&&(added||FrontId.Length==0)&&!entries.Values.Any(activity=>activity.Timer!=null))
        {FrontId=id;manuallySelected=false;}
        return changed;
    }
    internal bool Remove(string id){bool changed=entries.Remove(id);if(changed)ordered=null;if(FrontId==id){FrontId="";manuallySelected=false;}return changed;}
    private static bool Matches(string[] previous,List<string> values)
    {
        if(previous.Length!=values.Count)return false;
        for(int i=0;i<previous.Length;i++)if(previous[i]!=values[i])return false;
        return true;
    }
    // The capsule can read the same immutable snapshot on unrelated producer ticks.
    // Compare contents, not Settings list identity: its priority and visibility are edited in place.
    internal MayBiActivity[] OrderedSnapshot(Settings s)
    {
        bool kindsChanged=!Matches(cachedKinds,s.ActivityKindOrder),enabledChanged=!Matches(cachedEnabled,s.ActivityEnabledKinds);
        bool placesChanged=cachedPlaces.Count!=s.ContentPlaces.Count||s.ContentPlaces.Any(place=>cachedPlaces.GetValueOrDefault(place.Key)!=place.Value);
        if(ordered!=null&&!kindsChanged&&!enabledChanged&&!placesChanged)return ordered;
        if(placesChanged)cachedPlaces=new(s.ContentPlaces);
        if(kindsChanged)cachedKinds=s.ActivityKindOrder.ToArray();if(enabledChanged)cachedEnabled=s.ActivityEnabledKinds.ToArray();
        return ordered=entries.Values.Where(a=>InCapsule(a,s))
            .OrderBy(a=>a.Timer!=null?-1:Rank(a,s)).ThenBy(a=>a.Timer?.Deadline??DateTimeOffset.MaxValue).ThenBy(a=>a.Sequence).ToArray();
    }
    private static int Rank(MayBiActivity activity,Settings s){int index=s.ActivityKindOrder.IndexOf(Kind(activity.Id));return index<0?int.MaxValue:index;}
    private static bool InCapsule(MayBiActivity activity,Settings s)=>NamedTimerSchedule.IsTimer(activity.Id)||activity.Timer!=null&&Kind(activity.Id)!="timer"
        ?ContentPlaces.NamedTimersInCapsule(s):Kind(activity.Id) is {Length:>0} kind&&ContentPlaces.Of(s,kind)==ContentPlaces.Capsule;
    // What the closed island shows of these, when the person sent the kind there. Calm kinds give way to music.
    internal MayBiActivity? OnIsland(Settings s,bool calm)
    {
        MayBiActivity? best=null;
        foreach(var activity in entries.Values)
        {
            string kind=Kind(activity.Id);
            bool here=NamedTimerSchedule.IsTimer(activity.Id)?!calm&&!ContentPlaces.NamedTimersInCapsule(s)&&ContentPlaces.TimerOnIsland(s):
                kind.Length>0&&!ContentPlaces.DrawnByIsland(kind)&&ContentPlaces.Calm(kind)==calm&&ContentPlaces.Of(s,kind)==ContentPlaces.Island;
            if(here&&(best==null||(Rank(activity,s),activity.Sequence).CompareTo((Rank(best,s),best.Sequence))<0))best=activity;
        }
        return best;
    }
    // Preserve independent snapshots for callers that need an array of their own.
    internal MayBiActivity[] Ordered(Settings s)=>(MayBiActivity[])OrderedSnapshot(s).Clone();
    internal MayBiActivity? Front(Settings s){var list=OrderedSnapshot(s);if(list.Length==0)return null;foreach(var activity in list)if(activity.Id==FrontId)return activity;return list[0];}
    internal void Select(string id){if(entries.ContainsKey(id)){FrontId=id;manuallySelected=true;}}
    internal void Cycle(Settings s,int direction){var list=OrderedSnapshot(s);if(list.Length==0||direction==0)return;int i=0;for(int j=0;j<list.Length;j++)if(list[j].Id==FrontId){i=j;break;}Select(list[(int)(((long)i+direction)%list.Length+list.Length)%list.Length].Id);}
    internal bool SelectNextTimer(Settings settings)
    {
        if(manuallySelected&&FrontId.Length>0)return false;
        var first=OrderedSnapshot(settings).FirstOrDefault();
        if(first?.Timer==null||first.Id==FrontId)return false;
        FrontId=first.Id;
        manuallySelected=false;
        return true;
    }
}

internal sealed partial class MayBiTools : IDisposable
{
    internal App App {get;}
    internal MayBiActivityRegistry ActivityRegistry {get;}=new();
    internal event Action? Changed;
    internal bool IsDisposed {get;private set;}
    internal MayBiTools(App app)
    {
        App=app;InitializeEventTools();InitializeWarningTools();InitializeCaptureTools();InitializeDesktopTools();
        App.PowerTimer.Changed+=PowerActivityChanged;PowerActivityChanged();
    }
    internal void InitializeExpandedFeatures()
    {InitializeOrganizationFeatures();InitializeModeFeatures();InitializeCaptureExpansion();InitializeCustomWidgets();}
    partial void InitializeCaptureTools();
    partial void DisposeCaptureTools();
    partial void InitializeDesktopTools();
    partial void DisposeDesktopTools();
    internal void PublishActivity(string id,string title,string icon,string value,string detail,Action open,Action? cancel=null,double? progress=null,string? tooltip=null)
    {
        if(IsDisposed)return;if(!App.Dispatcher.CheckAccess()){App.Dispatcher.BeginInvoke(()=>PublishActivity(id,title,icon,value,detail,open,cancel,progress,tooltip));return;}
        ActivityRegistry.Publish(id,title,icon,value,detail,open,cancel,progress,tooltip:tooltip);RaiseChanged();
    }
    internal void RemoveActivity(string id){if(IsDisposed)return;if(!App.Dispatcher.CheckAccess()){App.Dispatcher.BeginInvoke(()=>RemoveActivity(id));return;}if(ActivityRegistry.Remove(id))RaiseChanged();}
    internal void RaiseChanged(){if(IsDisposed)return;if(!App.Dispatcher.CheckAccess()){App.Dispatcher.BeginInvoke(RaiseChanged);return;}Changed?.Invoke();}
    internal void OpenPage(string id,FrameworkElement? invoker=null){if(IsDisposed)return;if(!App.Dispatcher.CheckAccess()){App.Dispatcher.BeginInvoke(()=>OpenPage(id,invoker));return;}App.MayFinder?.ShowPanel(id,invoker);}
    internal void Navigate(ToolPageNavigation? navigation,string id){if(navigation==null)OpenPage(id);else navigation.Navigate(id);}
    internal FrameworkElement Page(string id,ToolPageNavigation? navigation=null,bool settingsPresentation=false,Settings? draft=null,Action? stage=null)
    {
        FrameworkElement? body=id switch{"tools"=>ToolsPage(navigation),"tools-event"=>EventPage(navigation),"tools-warnings"=>WarningsPage(navigation,draft,stage),"tools-activities"=>ActivityPage(navigation,draft,stage),"tools-widget-builder"=>WidgetBuilderPage(navigation,settingsPresentation,draft,stage),"tools-screenshot"=>ScreenshotPage(navigation),"tools-world-hours"=>WorldHoursPage(),"tools-daily-plan"=>DailyPlanPage(),"tools-resource-budget"=>ResourceBudgetPage(),_=>CapturePage(id,navigation)??DesktopPage(id,navigation)??CaptureExpansionPage(id,navigation)??ModeFeaturesPage(id,navigation,settingsPresentation,draft,stage)??OrganizationFeaturesPage(id,navigation)};
        body??=ToolText("Tool unavailable.");if(navigation==null||settingsPresentation)MayFinderAppearance.Apply(body);else ApplyInlineAppearance(body,compact:id!="tools-phone");return body;
    }
    private static readonly Lazy<(string Id,string Title,string Icon)[]> allEntries=new(()=>[
        ("tools-workspaces","Workspaces","workspaces"),("tools-record","Screen recording","screen"),("tools-ocr","Text from screen","scan"),("tools-note","Floating note","notes"),("tools-event","Until an event","timer"),("tools-phone","Phone transfer","phone"),("tools-ducking","Quieter while speaking","volume"),("tools-warnings","Smart warnings","bell"),("tools-activities","Activity capsules","settings"),
        ("tools-screenshot","Screenshot editor","image"),("tools-pin","Pinned screenshot","pinned-image"),("tools-mini-player","MayBi media player","screen"),("tools-downloads","Download manager","downloads"),("tools-history","Local activity history","clock"),("tools-pc-health","PC status","gauge"),("tools-world-hours","Working hours across cities","clock"),("tools-daily-plan","Three tasks for today","check"),("tools-resource-budget","MayBi resource budget","chip"),..ModeFeatureEntries!,..CustomWidgetEntries!]);
    internal static (string Id,string Title,string Icon)[] Entries=>allEntries.Value;
    private FrameworkElement ToolsPage(ToolPageNavigation? navigation)
    {
        var list=new StackPanel();
        var search=UI.Input("Search tools",navigation?.State.SearchQuery??"", "Search tools");search.MaxLength=120;list.Children.Add(search);
        var rows=new List<(Button Button,string Corpus)>();
        foreach(var item in Entries)
        {
            var saved=item;var button=ToolButton(item.Title,()=>Navigate(navigation,saved.Id));
            System.Windows.Automation.AutomationProperties.SetAutomationId(button,"inline-tool-link:"+item.Id);
            string glyph=navigation==null?item.Icon:item.Id switch{"tools-workspaces"=>"nav-launch","tools-ocr"=>"file-text","tools-event"=>"nav-focus",_=>item.Icon};
            var symbol=Icons.Create(FunctionIconCatalog.Resolve(App.Settings,item.Id,glyph),17,MayFinderAppearance.Ink);
            var row=new Grid();row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
            if(navigation==null){symbol.Margin=new(0,0,9,0);row.Children.Add(symbol);}
            else
            {
                var well=new Border{Width=30,Height=30,CornerRadius=new(9),Margin=new(0,0,10,0),Child=symbol,BorderThickness=new(Accessibility.HighContrast?1:.7)};
                well.SetResourceReference(Border.BackgroundProperty,"ControlFill");well.SetResourceReference(Border.BorderBrushProperty,"ControlBorder");row.Children.Add(well);
            }
            var caption=ToolText(item.Title);caption.Margin=new(0);Grid.SetColumn(caption,1);row.Children.Add(caption);
            button.Content=row;list.Children.Add(button);rows.Add((button,ToolSearchPolicy.Corpus(item.Id,item.Title,Localization.Text(item.Title))));
        }
        var empty=ToolText("No tools found",11,true);empty.Visibility=Visibility.Collapsed;list.Children.Add(empty);
        void Filter()
        {
            if(navigation!=null)navigation.State.SearchQuery=search.Text;
            string[] terms=ToolSearchPolicy.Terms(search.Text);
            foreach(var row in rows)row.Button.Visibility=ToolSearchPolicy.Matches(row.Corpus,terms)?Visibility.Visible:Visibility.Collapsed;
            empty.Visibility=rows.All(row=>row.Button.Visibility==Visibility.Collapsed)?Visibility.Visible:Visibility.Collapsed;
        }
        search.TextChanged+=(_,_)=>Filter();
        search.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key is not (Key.Enter or Key.Down or Key.Up))return;
            var visible=rows.Where(row=>row.Button.Visibility==Visibility.Visible).Select(row=>row.Button).ToArray();
            if(visible.Length==0||(e.Key==Key.Enter&&ToolSearchPolicy.Terms(search.Text).Length==0))return;
            var selected=e.Key==Key.Up?visible[^1]:visible[0];
            if(e.Key==Key.Enter)selected.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            else{selected.BringIntoView();selected.Focus();}
            e.Handled=true;
        };
        Filter();
        return list;
    }
    internal static bool InlineGlass=>App.Current?.Settings is {} settings && settings.MayFinderStyle=="Glass" && !IslandPalette.CustomColors(settings) && !Accessibility.HighContrast;
    private static bool InlineLight=>App.Current?.Settings is {} settings && IslandPalette.CustomColors(settings)?IslandPalette.ToneFor(IslandPalette.Background(settings))==Tone.Light:MayFinderAppearance.Light;
    internal static Brush InlineInk=>Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush(InlineLight?"#202020":"#F2F3F5");
    private static Brush InlineMuted=>IslandCaptionInk.Secondary(InlineLight,InlineGlass);
    internal static void ApplyInlinePalette(FrameworkElement body,Settings? draft=null)
    {
        bool light=draft==null?InlineLight:IslandCaptionInk.Light(draft);
        bool glass=draft==null?InlineGlass:IslandCaptionInk.Glass(draft);
        var ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush(light?"#202020":"#F2F3F5");var inverse=Accessibility.HighContrast?SystemColors.HighlightTextBrush:UI.Brush(light?"#FFFFFF":"#181818");
        body.Resources["ControlText"]=ink;body.Resources["SelectionText"]=Accessibility.HighContrast?SystemColors.HighlightTextBrush:ink;
        // The neutral graphite surface preserves legible ink over pale glass.
        var fill=Accessibility.HighContrast?SystemColors.WindowBrush:glass?GlassTransparency.Apply(UI.Brush("#B8121212"),draft,minimumAlpha:.4):UI.Brush(light?"#0D000000":"#18FFFFFF");
        var border=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush(light?"#26000000":"#40FFFFFF");
        body.Resources["ControlFill"]=fill;body.Resources["ControlBorder"]=border;
        body.Resources["SelectionFill"]=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush(light?"#18000000":"#26FFFFFF");
        body.Resources["Accent"]=body.Resources["CheckedFill"]=Accessibility.HighContrast?SystemColors.HighlightBrush:ink;
        body.Resources["AccentText"]=body.Resources["CheckedText"]=inverse;body.Resources["SwitchKnob"]=ink;
        body.Resources["TrackFill"]=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush(light?"#30000000":"#40FFFFFF");
        // Dropdowns need an opaque reading surface while they cover the page.
        body.Resources["PopupText"]=ink;body.Resources["PopupSelectionText"]=Accessibility.HighContrast?SystemColors.HighlightTextBrush:ink;
        body.Resources["PopupFill"]=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(light?"#FAFAFA":"#181818");
        body.Resources["PopupBorder"]=border;
        body.Resources["PopupSelectionFill"]=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush(light?"#E4E4E4":"#343434");
    }
    // Retain the native round indicator; the caption stays on the island.
    private static readonly ControlTemplate inlineGlassCheck=(ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="CheckBox">
          <Border x:Name="Frame" Background="Transparent" Padding="0,3">
            <Grid><Grid.ColumnDefinitions><ColumnDefinition Width="26"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
              <Border x:Name="Ring" Width="18" Height="18" CornerRadius="9" Background="{DynamicResource ControlFill}" BorderBrush="{DynamicResource ControlBorder}" BorderThickness="1.2" VerticalAlignment="Center" HorizontalAlignment="Left">
                <Path x:Name="Tick" Data="M4,8 L7,11 12,5" Stroke="{DynamicResource AccentText}" StrokeThickness="1.7" StrokeStartLineCap="Round" StrokeEndLineCap="Round" Visibility="Hidden"/>
              </Border><ContentPresenter Grid.Column="1" VerticalAlignment="Center"/>
            </Grid>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsChecked" Value="True"><Setter TargetName="Ring" Property="Background" Value="{DynamicResource Accent}"/><Setter TargetName="Ring" Property="BorderBrush" Value="{DynamicResource Accent}"/><Setter TargetName="Tick" Property="Visibility" Value="Visible"/></Trigger>
            <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Ring" Property="BorderBrush" Value="{DynamicResource ControlText}"/><Setter TargetName="Ring" Property="BorderThickness" Value="2"/></Trigger>
            <Trigger Property="IsEnabled" Value="False"><Setter TargetName="Frame" Property="Opacity" Value="0.4"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
        """);
    internal static void ApplyInlineSmallCaption(TextBlock text,bool glass,bool simplifyEffects)
    {
        if(text.FontSize>12 || UI.IsHeading(text))return;
        // Keep small explanations legible in all themes without introducing text
        // plates, modifying ambient color, or changing the controls' surfaces.
        text.FontSize=Math.Max(12,text.FontSize);
        if(text.FontWeight.ToOpenTypeWeight()<FontWeights.Medium.ToOpenTypeWeight())text.FontWeight=FontWeights.Medium;
        if(glass && !simplifyEffects && !Accessibility.HighContrast)text.Effect=QuickAccessView.InlineSecondaryGlassInk;
    }
    internal static void ApplyInlineAppearance(FrameworkElement body,bool compact=false)
    {
        // The island remains the only page surface. Grouping is spacing; fields
        // and actions alone receive the same neutral native control treatment.
        bool glass=InlineGlass;
        var ink=InlineInk;var muted=InlineMuted;
        ApplyInlinePalette(body);
        if(glass)
        {
            // Source lists can add captions after the initial page is built.
            // Keep their ink treatment in the inherited scope as well.
            if(!Motion.SimplifyEffects)
            {
                var captions=new Style(typeof(TextBlock),body.TryFindResource(typeof(TextBlock)) as Style);
                captions.Setters.Add(new Setter(UIElement.EffectProperty,QuickAccessView.InlineGlassInk));
                foreach(double size in new[]{11d,12d})
                {
                    var small=new Trigger{Property=TextBlock.FontSizeProperty,Value=size};
                    small.Setters.Add(new Setter(UIElement.EffectProperty,QuickAccessView.InlineSecondaryGlassInk));captions.Triggers.Add(small);
                }
                body.Resources[typeof(TextBlock)]=captions;
            }
            var checks=new Style(typeof(CheckBox),body.TryFindResource(typeof(CheckBox)) as Style);
            checks.Setters.Add(new Setter(Control.TemplateProperty,inlineGlassCheck));body.Resources[typeof(CheckBox)]=checks;
        }
        DataTemplate CaptionTemplate(bool ellipsis=false,bool onIsland=false)
        {
            var label=new FrameworkElementFactory(typeof(TextBlock));label.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding());
            label.SetValue(TextBlock.TextWrappingProperty,ellipsis?TextWrapping.NoWrap:TextWrapping.Wrap);label.SetValue(TextBlock.VerticalAlignmentProperty,VerticalAlignment.Center);
            if(ellipsis)label.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
            // Filled controls carry their own contrast. Checkbox captions sit
            // directly on glass and retain the same subtle ink as other labels.
            label.SetValue(UIElement.EffectProperty,onIsland && glass && !Motion.SimplifyEffects?QuickAccessView.InlineGlassInk:null);
            return new DataTemplate{VisualTree=label};
        }
        var seen=new HashSet<DependencyObject>();
        void Visit(DependencyObject node)
        {
            if(!seen.Add(node))return;
            if(node is TextBlock text)
            {
                text.Foreground=Equals(text.Foreground,MayFinderAppearance.Muted) || Equals(text.Foreground,UI.Muted)?muted:ink;
                if(glass && !Motion.SimplifyEffects)text.Effect=QuickAccessView.InlineGlassInk;
                ApplyInlineSmallCaption(text,glass,Motion.SimplifyEffects);
                text.Margin=new(text.Margin.Left,Math.Min(text.Margin.Top,compact?2:3),text.Margin.Right,Math.Min(text.Margin.Bottom,compact?3:5));
                if(text.FontSize>=13 && text.FontSize<16){text.FontSize=13;text.FontWeight=FontWeights.Medium;}
            }
            if(node is Control control)
            {
                control.SetResourceReference(Control.ForegroundProperty,"ControlText");
                if(control is Button button)
                {
                    control.SetResourceReference(Control.BackgroundProperty,"ControlFill");
                    control.SetResourceReference(Control.BorderBrushProperty,"ControlBorder");control.BorderThickness=new(Accessibility.HighContrast?1:.7);
                    bool compactIcon=double.IsFinite(button.Width) && button.Width<=40;
                    button.Padding=compactIcon?new(4):compact?new(8,4,8,4):new(10,6,10,6);button.Margin=compact?new(0,1,0,2):new(0,2,0,3);button.MinHeight=compactIcon?28:compact?30:32;
                    if(System.Windows.Automation.AutomationProperties.GetAutomationId(button).StartsWith("inline-tool-link:",StringComparison.Ordinal))
                    {button.Background=Brushes.Transparent;button.BorderThickness=new(Accessibility.HighContrast?1:0);button.Padding=new(0,3,0,3);button.MinHeight=36;}
                    // DataTemplate also wraps captions assigned later by live state.
                    if(button.Content is string)button.ContentTemplate=CaptionTemplate();
                    if(Equals(button.Content,Localization.Text("Select text area…")))
                    {button.ToolTip??=button.Content;button.Content=Localization.Text("Select an area…");}
                }
                else if(control is TextBox input)
                {
                    input.SetResourceReference(Control.BackgroundProperty,"ControlFill");input.Padding=compact?new(9,4,9,4):new(9,6,9,6);input.Margin=compact?new(0,2,0,3):new(0,3,0,5);
                    input.MinHeight=Math.Max(compact?30:32,input.MinHeight);
                }
                else if(control is ComboBox choice)
                {
                    choice.SetResourceReference(Control.BackgroundProperty,"ControlFill");choice.MinHeight=compact?30:32;choice.Margin=compact?new(0,2,0,3):new(0,3,0,5);
                    if(choice.ItemTemplate==null)choice.ItemTemplate=CaptionTemplate(true);
                }
                else if(control is CheckBox check)
                {
                    check.Margin=compact?new(0,1,0,2):new(0,3,0,3);check.MinHeight=compact?25:26;
                    if(glass)check.Template=inlineGlassCheck;
                    check.Background=Brushes.Transparent;
                    if(check.Content is string)check.ContentTemplate=CaptionTemplate(onIsland:true);
                }
            }
            if(node is Border border && (Equals(border.Background,MayFinderAppearance.Tile) || border.Tag as string is "MayFinderSurface" or "ToolGroup"))
            {
                border.Background=Brushes.Transparent;border.BorderThickness=new(0);border.Padding=new(0);border.Margin=compact?new(0,2,0,5):new(0,3,0,8);
                if(border is SurfaceBorder surface)surface.InlineTool=true;
            }
            if(node is System.Windows.Shapes.Path path){if(path.Stroke!=null)path.Stroke=ink;if(path.Fill!=null && path.Fill!=System.Windows.Media.Brushes.Transparent)path.Fill=ink;}
            foreach(var child in LogicalTreeHelper.GetChildren(node))if(child is DependencyObject next)Visit(next);
        }
        Visit(body);
    }
    private void PowerActivityChanged(){if(App.PowerTimer.Due is {} due&&due>DateTimeOffset.UtcNow)PublishActivity("power-countdown",Localization.Text("Power countdown"),"timer",Countdown.FormatSeconds((due-DateTimeOffset.UtcNow).TotalSeconds),Localization.Text(StartPower.Name(App.PowerTimer.Action)),App.OpenPowerTimer,App.PowerTimer.Cancel);else RemoveActivity("power-countdown");}
    private static TextBlock ToolText(string text,double size=12,bool muted=false)=>new(){Text=Localization.Text(text),FontSize=size,TextWrapping=TextWrapping.Wrap,Foreground=muted?MayFinderAppearance.Muted:MayFinderAppearance.Ink,Margin=new(0,3,0,5)};
    private static Button ToolButton(string text,Action action,bool authored=true){var button=authored?UI.CaptionButton(text,action):UI.Button(text,action);button.Background=MayFinderAppearance.Tile;button.Foreground=MayFinderAppearance.Ink;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Margin=new(0,3,0,3);button.Padding=new(10,8,10,8);button.Tag=new CornerRadius(11);return button;}
    private static Border ToolCard(UIElement child)=>new(){Background=MayFinderAppearance.Tile,CornerRadius=new(14),Padding=new(11),Margin=new(0,4,0,7),Tag="ToolGroup",Child=child};
    public void Dispose(){if(IsDisposed)return;IsDisposed=true;App.PowerTimer.Changed-=PowerActivityChanged;DisposeContent();DisposeCustomWidgets();DisposeCaptureExpansion();DisposeModeFeatures();DisposeOrganizationFeatures();DisposeCaptureTools();DisposeDesktopTools();DisposeEventTools();DisposeWarningTools();Changed=null;}
}
