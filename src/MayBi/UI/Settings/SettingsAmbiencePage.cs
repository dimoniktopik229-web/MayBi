using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly AppearanceGroup[] AmbienceGroups =
    [
        new("Ambient coverage","Where the light appears","Enable light, cover the compact island and choose widgets.","coverage",
        [
            new("enabled","Ambient light","Lights the surface of the island and eligible widgets.","sun"),
            new("closed","Light on the compact island","Lights the island during activity. The glow fades when idle or tucked.","island"),
            new("scope","Light coverage","All widgets, only music and volume, or widgets you select.","grid"),
            new("widgets","Selected widgets","Choose which widgets glow and inspect them in the preview.","check")
        ]),
        new("Ambient color","Light color","Use the album cover, the MayBi accent or your own colors.","color",
        [
            new("source","Light color source","Choose where the light colors come from.","droplet"),
            new("palette","Album colors","Use the main color or blend two colors from the album cover.","image"),
            new("primary","Custom light color","The main color for custom lighting.","paint"),
            new("secondary","Second light color","The second color in the blend. Color balance controls its share.","palette")
        ]),
        new("Ambient geometry","How the light spreads","Direction, brightness and how gently the color fades.","geometry",
        [
            new("strength","Light brightness","Sets the strongest glow, including when responding to music.","brightness"),
            new("direction","Light direction","Light moves inward from the chosen edge or around the whole outline.","align-bottom"),
            new("balance","Two-color balance","Shift the blend toward the first or second color.","contrast"),
            new("reach","Light reach","Changes how far the light travels inward from the edge.","maximize",true),
            new("softness","Light softness","Changes how smoothly the light fades toward the center.","diamond",true),
            new("spread","Light spread","Controls how broadly the glow covers the surface.","layers",true)
        ]),
        new("Ambient music","Music and motion","Control how the light follows music and moves.","music",
        [
            new("response","React to music","Sets how quickly brightness follows changes in volume.","music-outline"),
            new("sensitivity","Light sensitivity","Amplifies the glow for quiet tracks without changing playback volume.","sliders",true),
            new("motion","Light movement","Keep the light still, let it breathe, or let it drift slightly.","sparkles")
        ])
    ];
    private AmbiencePreviewScene? ambienceScene;
    private AppearanceOption? activeAmbienceOption;
    private Func<string>? activeAmbienceValue;
    private bool ambiencePreviewScheduled;
    private string? paintedAmbienceId;
    private string ambientGeometryPhase="closed";

    private void AmbiencePage()
    {
        Settings s=Draft;
        var editors=new Dictionary<string,AppearanceEditor>(StringComparer.Ordinal);
        var rows=new Dictionary<string,(Border Frame,Button Selector,AppearanceOption Option)>(StringComparer.Ordinal);
        var disclosures=new List<Expander>();
        string? selected=illustratedPreviewId;
        Button? activeSelector=null;
        Border? activeFrame=null;
        (string Id,string Name)[] widgets=Settings.Names.Where(pair=>pair.Key!="tools")
            .Select(pair=>(Id:pair.Key,Name:pair.Value)).Append(("ai","AI companion")).ToArray();
        var widgetList=new UniformGrid{Columns=2,Margin=new(0,3,0,5)};
        var widgetScroll=UI.Scroll(widgetList);
        widgetScroll.MaxHeight=346;
        widgetScroll.Margin=new(0,1,0,3);
        AutomationProperties.SetAutomationId(widgetScroll,"ambience-widget-list");
        string WidgetCount()=>string.Format(Localization.DisplayCulture,Localization.Text("{0} of {1} widgets"),
            widgets.Count(widget=>s.AmbientWidgets.Contains(widget.Id)),widgets.Length);
        bool Available(AppearanceOption option)=>(ShowAllSettings||!option.Detailed)&&(option.Id switch
        {
            "widgets"=>s.AmbientScope=="Selected widgets",
            "palette"=>s.AmbientColorSource=="Album cover",
            "primary"=>s.AmbientColorSource is "Custom color" or "Custom blend",
            "secondary"=>s.AmbientColorSource=="Custom blend",
            // Balance remains editable with a single-color draft. The scene uses a
            // temporary blend and explains which source it needs on the real island.
            _=>true
        });
        void UpdateRows()
        {
            foreach(var row in rows.Values)row.Frame.Visibility=Available(row.Option)?Visibility.Visible:Visibility.Collapsed;
            widgetScroll.Visibility=s.AmbientScope=="Selected widgets"?Visibility.Visible:Visibility.Collapsed;
        }
        void Select(string request,bool reveal=false)
        {
            string id=request.StartsWith("widget:",StringComparison.Ordinal)?"widgets":request;
            if(!rows.TryGetValue(id,out var row))return;
            if(!Available(row.Option))
            {
                string fallback=id switch {"widgets"=>"scope","primary" or "secondary" or "palette"=>"source",_=>"strength"};
                Select(fallback,reveal);
                return;
            }
            if(activeFrame!=null)
            {
                activeFrame.BorderBrush=NeutralRowDivider();
                activeFrame.Background=Brushes.Transparent;
            }
            if(activeSelector!=null)AutomationProperties.SetItemStatus(activeSelector,"");
            activeFrame=row.Frame;
            activeSelector=row.Selector;
            illustratedPreviewId=request;
            activeAmbienceOption=row.Option;
            activeAmbienceValue=editors[id].Value;
            if(id!=request)
            {
                string widget=request[7..];
                var item=widgets.FirstOrDefault(option=>option.Id==widget);
                if(item.Name!=null)activeAmbienceOption=row.Option with {Title=item.Name};
                activeAmbienceValue=()=>Localization.Text(s.AmbientWidgets.Contains(widget)?"Included in light coverage":"Excluded from light coverage");
            }
            row.Frame.BorderBrush=SettingsTheme.NeutralAccent;
            if(!Accessibility.HighContrast)
                row.Frame.Background=UI.Brush(MayFinderAppearance.Light?"#E6E2DD":"#262629");
            AutomationProperties.SetItemStatus(row.Selector,Localization.Text("Selected for live preview"));
            if(reveal)row.Frame.BringIntoView();
            RequestAmbiencePreview();
        }
        void Switch(string id,bool value,Action<bool> stage)
        {
            var input=GeneralSwitch(value,stage);
            editors.Add(id,new(input,()=>Localization.Text(input.IsChecked==true?"On":"Off")));
        }
        void Range(string id,double value,double min,double max,Action<double> stage,double step=1)
        {
            var control=IllustratedSlider(value*100,min,max,"%",number=>{stage(number/100);Select(id);},step,adaptive:true);
            var slider=SettingTree(control).OfType<Slider>().Single();
            editors.Add(id,new(control,()=>slider.Value.ToString("0",Localization.DisplayCulture)+" %"));
        }
        void Choice(string id,string current,string[] values,Action<string> stage,string[]? captions=null)
        {
            var labels=(captions??values).Select(Localization.Text).ToArray();
            var combo=new ComboBox{ItemsSource=labels,SelectedIndex=Math.Max(0,Array.IndexOf(values,current)),HorizontalContentAlignment=HorizontalAlignment.Stretch};
            AppearanceOptions.Decorate(combo,"ambient-"+id,s,values,item=>item.ToString()??"");
            combo.SelectionChanged+=(_,_)=>
            {
                if(combo.SelectedIndex<0)return;
                stage(values[combo.SelectedIndex]);
                Select(id);
                UpdateRows();
                Save();
            };
            editors.Add(id,new(combo,()=>combo.SelectedIndex<0?"":labels[combo.SelectedIndex]));
        }
        void ColorChoice(string id,string title,string value,string[] presets,Action<string> stage)
        {
            ColorPicker? picker=null;
            picker=new ColorPicker(title,value,presets,s.RecentColors,color=>{Select(id);stage(color);Save();},color=>
            {
                s.RecentColors.RemoveAll(item=>item.Equals(color,StringComparison.OrdinalIgnoreCase));
                s.RecentColors.Insert(0,color);
                s.RecentColors=s.RecentColors.Take(8).ToList();
                picker?.SetRecent(title,s.RecentColors);
                Save();
            });
            editors.Add(id,new(picker,()=>picker.Value));
        }

        Switch("enabled",s.CoverAmbient,value=>s.CoverAmbient=value);
        Switch("closed",s.ClosedAmbient,value=>s.ClosedAmbient=value);
        Choice("scope",s.AmbientScope,["All widgets","Music only","Selected widgets"],value=>s.AmbientScope=value);
        editors.Add("widgets",new(new Border{Visibility=Visibility.Collapsed},WidgetCount));
        Choice("source",s.AmbientColorSource,["Album cover","Accent color","Custom color","Custom blend"],value=>s.AmbientColorSource=value,
            ["Album cover","MayBi accent","Own color","Two own colors"]);
        Choice("palette",s.AmbientPalette,["Single color","Cover blend"],value=>s.AmbientPalette=value,["Single color","Two album colors"]);
        ColorChoice("primary","Custom light color",s.AmbientCustomColor,["#7AA8DC","#D9A46D","#B4A0DC","#73BFA6"],value=>s.AmbientCustomColor=value);
        ColorChoice("secondary","Second light color",s.AmbientSecondaryColor,["#CB72D9","#50BBD7","#E6AF62","#76C18E"],value=>s.AmbientSecondaryColor=value);
        Range("strength",s.AmbientStrength,0,100,value=>s.AmbientStrength=value);
        Choice("direction",s.AmbientDirection,["Bottom","Top","Left","Right","Surround"],value=>s.AmbientDirection=value,
            ["From bottom","From top","From left","From right","Around the outline"]);
        Range("balance",s.AmbientBalance,0,100,value=>s.AmbientBalance=value);
        Range("reach",s.AmbientHeight,25,200,value=>s.AmbientHeight=value);
        Range("softness",s.AmbientSoftness,0,100,value=>s.AmbientSoftness=value);
        Range("spread",s.AmbientSpread,25,250,value=>s.AmbientSpread=value);
        Choice("response",s.AmbientAudioResponse,["Off","Soft","Responsive","Punchy"],value=>s.AmbientAudioResponse=value,
            ["Off","Gentle response","Responsive reaction","Fast reaction"]);
        Range("sensitivity",s.AmbientSensitivity,50,300,value=>s.AmbientSensitivity=value,5);
        Choice("motion",s.AmbientMotion,["Still","Breathe","Drift"],value=>s.AmbientMotion=value,["No motion","Breathing light","Drifting light"]);

        foreach(var widget in widgets)
        {
            string id=widget.Id;
            var name=Localization.Text(widget.Name);
            var show=UI.Button(name,()=>Select("widget:"+id));
            show.Padding=new(5,3,5,3);
            show.Margin=new(0);
            show.HorizontalContentAlignment=HorizontalAlignment.Left;
            show.Content=UI.Text(name,11,SettingsTheme.Bone);
            AutomationProperties.SetAutomationId(show,"ambience-widget-preview:"+id);
            var toggle=GeneralSwitch(s.AmbientWidgets.Contains(id),enabled=>
            {
                if(enabled&&!s.AmbientWidgets.Contains(id))s.AmbientWidgets.Add(id);
                if(!enabled)s.AmbientWidgets.Remove(id);
                Select("widget:"+id);
            });
            if(!Accessibility.HighContrast)
            {
                toggle.Resources.Remove("CheckedFill");
                toggle.Resources.Remove("CheckedText");
            }
            AutomationProperties.SetName(toggle,Localization.Text("Light coverage")+" · "+name);
            AutomationProperties.SetAutomationId(toggle,"ambience-widget-toggle:"+id);
            toggle.GotKeyboardFocus+=(_,_)=>Select("widget:"+id);
            DockPanel.SetDock(toggle,Dock.Right);
            widgetList.Children.Add(new DockPanel{Margin=new(2),Children={toggle,show}});
        }
        widgetScroll.SizeChanged+=(_,_)=>widgetList.Columns=widgetScroll.ActualWidth>=320*Accessibility.TextScale?2:1;

        illustratedPreview=Select;
        foreach(var group in AmbienceGroups)
        {
            var body=new StackPanel{Margin=new(10,3,10,8)};
            SettingsTheme.UseNeutralControls(body.Resources);
            foreach(var option in group.Options)
            {
                var editor=editors[option.Id];
                string controlId=editor.View is ComboBox?IllustratedControlId(option.Id):"ambience-control:"+option.Id;
                var frame=CreateContextRow(option,editor.View,()=>Select(option.Id),"ambience-row:",controlId,out var selector,
                    fullWidth:editor.View is DockPanel,divided:true);
                rows.Add(option.Id,(frame,selector,option));
                body.Children.Add(frame);
                if(option.Id=="widgets")body.Children.Add(widgetScroll);
            }
            string glyph=group.Art switch
            {
                "coverage"=>"grid","color"=>"droplet","geometry"=>"brightness",_=>"activity"
            };
            var card=CreateContextCard(group,body,"ambience-"+group.Art,out var disclosure,glyph);
            page.Children.Add(card);
            disclosures.Add(disclosure);
            disclosure.Expanded+=(_,eventArgs)=>
            {
                if(restoringAppearanceDisclosures||!ReferenceEquals(eventArgs.OriginalSource,disclosure))return;
                foreach(var other in disclosures.Where(other=>other!=disclosure&&other.IsExpanded))other.IsExpanded=false;
                var choice=group.Options.FirstOrDefault(option=>option.Id==illustratedPreviewId&&Available(option))??group.Options.First(Available);
                Select(choice.Id);
            };
        }
        var reset=UI.CaptionButton("Reset this category",()=>ResetPreferences("Ambience"));
        reset.Margin=new(0,3,0,4);
        AutomationProperties.SetAutomationId(reset,"ambience-reset");
        page.Children.Add(reset);
        UpdateRows();
        restoreWorkspacePreview=()=>Select("enabled");
        Select(selected??"enabled");
    }

    private void RequestAmbiencePreview()
    {
        if(current!="Ambience"||ambiencePreviewScheduled)return;
        ambiencePreviewScheduled=true;
        _=Dispatcher.BeginInvoke(DispatcherPriority.Render,() =>
        {
            ambiencePreviewScheduled=false;
            if(current!="Ambience"||activeAmbienceOption==null||illustratedPreviewId==null)return;
            if(ambienceScene==null)
            {
                ambienceScene=new AmbiencePreviewScene(ambientGeometryPhase);
                ambienceScene.SetGeometryViewport(ambienceGeometryViewportLimit);
                appearancePreviewBody.Child=ambienceScene;
            }
            if(paintedAmbienceId!=illustratedPreviewId)appearanceRailScroll?.ScrollToTop();
            paintedAmbienceId=illustratedPreviewId;
            appearancePreviewName.Text=Localization.Text(activeAmbienceOption.Title);
            appearancePreviewValue.Text=activeAmbienceValue?.Invoke()??"";
            appearancePreviewNote.Text=Localization.Text(activeAmbienceOption.Help);
            ambienceScene.Update(Draft,illustratedPreviewId,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter);
        });
    }

    private void ClearAmbiencePreview()
    {
        if(ambienceScene!=null)ambientGeometryPhase=ambienceScene.GeometryPhase;
        ambienceScene?.Stop();
        if(ReferenceEquals(appearancePreviewBody.Child,ambienceScene))appearancePreviewBody.Child=null;
        ambienceScene=null;
        activeAmbienceOption=null;
        activeAmbienceValue=null;
        paintedAmbienceId=null;
    }
}
