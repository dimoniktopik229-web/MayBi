using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly AppearanceGroup[] MotionGroups=
    [
        new("Motion","Motion","Transitions and response to your actions.","art-motion-transitions",
        [
            new("duration","Animation duration","Transition time between island states. Set 0 ms for instant changes.","timer"),
            new("feedback","Interaction feedback","Visual response to hovering and pressing the island.","activity"),
            new("activity","Live activity","Moves the waveform, playback progress and focus breathing.","activity"),
            new("reduce","Reduce motion","Stops continuous motion and skips animated transitions.","eye")
        ]),
        new("Animation performance","Smoothness & power","Choose a frame-rate profile and see rendering statistics.","art-motion-performance",
        [
            new("performance","Performance profile","Auto follows the display. Save power lowers the frame cap.","activity"),
            new("stats","Render statistics","Animation follows the Windows compositor. Actual frame rates depend on the display and GPU load.","window")
        ])
    ];

    private GeometrySettingsPreview? geometryPreview;
    private AppearanceOption? activeGeometryOption;
    private Func<string>? activeGeometryValue;
    private string? paintedGeometryId;
    private bool geometryPreviewScheduled,geometryRowActivated,syncingGeometryInputs;
    private Func<bool>? geometrySecondaryDisplay;
    private Action<string>? pickIslandEdge;
    private double geometryViewportLimit=double.PositiveInfinity;

    private static bool UsesGeometryPage(string category)=>category is "Motion" or "Layout";

    private void MotionSettingsNative()
    {
        Settings s=Draft;
        if(frameStatus.Parent is Panel old)old.Children.Remove(frameStatus);
        frameStatus.Text=Localization.Text(FrameTelemetry.Status);
        var editors=new Dictionary<string,AppearanceEditor>(StringComparer.Ordinal)
        {
            ["duration"]=GeometryRange(s.AnimationMs,0,600,"ms",value=>s.AnimationMs=value,10),
            ["feedback"]=GeometryChoice("feedback",s.InteractionMotion,["Off","Subtle","Expressive"],["Off","Subtle feedback","Expressive"],value=>s.InteractionMotion=value),
            ["activity"]=GeometrySwitch(s.LiveActivity,value=>s.LiveActivity=value),
            ["reduce"]=GeometrySwitch(s.ReduceMotion,value=>s.ReduceMotion=value),
            ["performance"]=GeometryChoice("performance",s.Performance,["Auto","Hemat","Maksimal"],
                ["Auto (recommended)","Save power","Smoother motion"],value=>s.Performance=value),
            ["stats"]=new(frameStatus,()=>Localization.Text("Example"))
        };
        BuildGeometryPage(MotionGroups,editors);
    }

    private AppearanceEditor GeometrySwitch(bool value,Action<bool> stage)
    {
        var input=GeneralSwitch(value,stage);
        return new(input,()=>Localization.Text(input.IsChecked==true?"On":"Off"));
    }

    private AppearanceEditor GeometryRange(double value,double min,double max,string unit,Action<double> stage,double step=1,double usual=double.NaN)
    {
        var editor=IllustratedSlider(value,min,max,unit,stage,step,()=>!syncingGeometryInputs,usual:usual);
        var slider=SettingTree(editor).OfType<Slider>().Single();
        return new(editor,()=>slider.Value.ToString("0.#",Localization.DisplayCulture)+" "+Localization.Text(unit));
    }

    private AppearanceEditor GeometryChoice(string id,string selected,string[] ids,string[] captions,Action<string> stage)
    {
        var names=captions.Select(Localization.Text).ToArray();
        var choice=new ComboBox
        {
            ItemsSource=names,SelectedIndex=Math.Max(0,Array.IndexOf(ids,selected)),
            HorizontalContentAlignment=HorizontalAlignment.Stretch
        };
        AppearanceOptions.Decorate(choice,"geometry-"+id,Draft,ids,value=>value.ToString()??"");
        choice.SelectionChanged+=(_,_)=>
        {
            if(choice.SelectedIndex<0)return;
            stage(ids[choice.SelectedIndex]);
            Save();
        };
        return new(choice,()=>choice.SelectedIndex<0?"":names[choice.SelectedIndex]);
    }

    private Action BuildGeometryPage(AppearanceGroup[] groups,Dictionary<string,AppearanceEditor> editors,Func<AppearanceOption,bool>? available=null,
        Func<AppearanceGroup,GeometryComposer,UIElement[]?>? compose=null)
    {
        var rows=new Dictionary<string,(Border Frame,Button Selector,AppearanceOption Option)>(StringComparer.Ordinal);
        var disclosures=new List<Expander>();
        string prefix=current.ToLowerInvariant(),fallback=groups[0].Options[0].Id;
        string? initial=illustratedPreviewId;
        Button? selectedButton=null;
        Border? selectedFrame=null;
        bool Available(AppearanceOption option)=>(ShowAllSettings||!option.Detailed)&&(available?.Invoke(option)??true);
        void Select(string id,bool reveal=false)
        {
            if(!rows.TryGetValue(id,out var row))return;
            if(!Available(row.Option))
            {
                var alternative=groups.First(group=>group.Options.Any(option=>option.Id==id)).Options.FirstOrDefault(Available);
                if(alternative!=null)Select(alternative.Id,reveal);
                return;
            }
            if(selectedButton!=null)AutomationProperties.SetItemStatus(selectedButton,"");
            selectedFrame=row.Frame;
            selectedButton=row.Selector;
            illustratedPreviewId=id;
            activeGeometryOption=row.Option;
            activeGeometryValue=editors[id].Value;
            geometryRowActivated|=current=="Layout";
            AutomationProperties.SetItemStatus(selectedButton,Localization.Text("Selected for live preview"));
            if(reveal)selectedFrame.BringIntoView();
            RequestGeometryPreview();
        }
        void RefreshVisibility()
        {
            foreach(var row in rows.Values)row.Frame.Visibility=Available(row.Option)?Visibility.Visible:Visibility.Collapsed;
            if(illustratedPreviewId is {} id&&rows.TryGetValue(id,out var active)&&!Available(active.Option))Select(id);
        }
        illustratedPreview=Select;
        foreach(var group in groups)
        {
            var made=new Dictionary<string,(Border Frame,Button Selector)>(StringComparer.Ordinal);
            Border Row(string id)
            {
                var option=group.Options.First(candidate=>candidate.Id==id);
                var input=editors[id].View;
                string inputId=input is ComboBox?IllustratedControlId(id):prefix+"-control:"+id;
                string glyph=GeometrySettingsArtwork.RowGlyph(id)??option.Icon;
                var frame=CreateContextRow(option with{Icon=glyph},input,()=>Select(id),prefix+"-row:",inputId,out var selector,
                    fullWidth:id is "placement" or "stats");
                made.Add(id,(frame,selector));
                return frame;
            }
            // A page may arrange its rows in cards of its own; otherwise they simply follow each other.
            var cards=compose?.Invoke(group,new(Row,(id,frame,selector)=>made.Add(id,(frame,selector)),id=>Select(id)));
            var body=new StackPanel{Margin=cards==null?new(10,3,10,8):new(0,0,0,4)};
            foreach(var element in cards??group.Options.Select(option=>(UIElement)Row(option.Id)).ToArray())body.Children.Add(element);
            foreach(var option in group.Options)
            {
                string id=option.Id;
                var input=editors[id].View;
                var (frame,selector)=made[id];
                rows.Add(id,(frame,selector,option));
                var combo=input as ComboBox??SettingTree(input).OfType<ComboBox>().FirstOrDefault();
                if(combo!=null)combo.SelectionChanged+=(_,_)=>{Select(id);RefreshVisibility();};
                if(input is CheckBox check)
                {
                    check.Checked+=(_,_)=>{Select(id);RefreshVisibility();};
                    check.Unchecked+=(_,_)=>{Select(id);RefreshVisibility();};
                }
                if(input is not ComboBox and not CheckBox && id is not ("placement" or "profile" or "stats"))
                    if(SettingTree(input).OfType<Slider>().FirstOrDefault() is {} slider)slider.ValueChanged+=(_,_)=>{if(!syncingGeometryInputs)Select(id);};
            }
            var card=CreateContextCard(group,body,out var disclosure);
            page.Children.Add(card);
            disclosures.Add(disclosure);
            disclosure.Expanded+=(_,eventArgs)=>
            {
                if(restoringAppearanceDisclosures||!ReferenceEquals(eventArgs.OriginalSource,disclosure))return;
                foreach(var other in disclosures.Where(other=>other!=disclosure&&other.IsExpanded))other.IsExpanded=false;
                var option=group.Options.FirstOrDefault(candidate=>candidate.Id==illustratedPreviewId&&Available(candidate))??group.Options.FirstOrDefault(Available);
                if(option!=null)Select(option.Id);
            };
        }
        page.Children.Add(CompactReset(()=>ResetPreferences(prefix=="layout"?"Layout":"Motion"),prefix+"-reset"));
        RefreshVisibility();
        restoreWorkspacePreview=()=>Select(fallback);
        Select(initial!=null&&rows.ContainsKey(initial)?initial:fallback);
        return RefreshVisibility;
    }

    private sealed record GeometryComposer(Func<string,Border> Row,Action<string,Border,Button> Register,Action<string> Select);

    private void RequestGeometryPreview()
    {
        if(!UsesGeometryPage(current)||geometryPreviewScheduled)return;
        geometryPreviewScheduled=true;
        _=Dispatcher.BeginInvoke(DispatcherPriority.Render,() =>
        {
            geometryPreviewScheduled=false;
            if(!UsesGeometryPage(current)||activeGeometryOption==null||illustratedPreviewId==null)return;
            if(geometryPreview==null)
            {
                geometryPreview=new GeometrySettingsPreview(current){PickEdge=edge=>pickIslandEdge?.Invoke(edge)};
                geometryPreview.SetViewportLimit(geometryViewportLimit);
                appearancePreviewBody.Child=geometryPreview;
            }
            if(paintedGeometryId!=illustratedPreviewId)appearanceRailScroll?.ScrollToTop();
            bool tall=current=="Layout"&&GeometrySettingsPreview.Tall(illustratedPreviewId);
            if(tall!=edgePreviewTall){edgePreviewTall=tall;refreshSettingsLayout?.Invoke();}
            paintedGeometryId=illustratedPreviewId;
            appearancePreviewName.Text=Localization.Text(activeGeometryOption.Title);
            appearancePreviewValue.Text=activeGeometryValue?.Invoke()??"";
            appearancePreviewNote.Text="";
            bool activateRow=geometryRowActivated;
            geometryRowActivated=false;
            geometryPreview.Update(Draft,illustratedPreviewId,activateRow,geometrySecondaryDisplay?.Invoke()==true,
                app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter);
        });
    }

    private void ClearGeometryPreview()
    {
        geometryPreview?.Stop();
        if(ReferenceEquals(appearancePreviewBody.Child,geometryPreview))appearancePreviewBody.Child=null;
        geometryPreview=null;
        activeGeometryOption=null;
        activeGeometryValue=null;
        paintedGeometryId=null;
        geometryRowActivated=false;
        geometrySecondaryDisplay=null;pickIslandEdge=null;
    }
}
