using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace MayBi;

// Pages with a live scene of their own (effects, cursors, sounds…). Their sections are tabs like everywhere
// else, and the scene of the open tab stands in the shared preview card, so frame, buttons and height match.
public sealed partial class SettingsWindow
{
    private sealed class StudioStage
    {
        internal required string Title{get;init;}
        internal required Grid Host{get;init;}
        internal Action? Repaint{get;set;}
        internal Action? ValueChanged{get;set;}
        private string value="";
        // What the caption says after the page's name: the chosen style, pack or trail.
        internal string Value{get=>value;set{if(this.value==value)return;this.value=value;ValueChanged?.Invoke();}}
    }

    private readonly Dictionary<string,StudioStage> studioStages=new(StringComparer.Ordinal);
    private static readonly DependencyProperty RowNameProperty=DependencyProperty.RegisterAttached("RowName",typeof(string),typeof(SettingsWindow),new PropertyMetadata(null));

    private static bool UsesStudioPage(string category)=>category is "Effects" or "Cursors" or "Sounds" or "FrameGlow" or "Sandbox" or StartMenuAppearanceCategory;

    // "fitted" scenes have a size of their own and shrink with the card; the others fill it.
    private StudioStage CreateStudioStage(string title,FrameworkElement scene,bool fitted=false,Brush? background=null,params UIElement[] overlays)
    {
        var host=new Grid{Tag=PanelSettingPreviewScene.CardBleed,ClipToBounds=true,Background=background??Brushes.Transparent};
        host.Children.Add(fitted?new Viewbox{Child=scene,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly}:scene);
        foreach(var overlay in overlays)host.Children.Add(overlay);
        host.SetBinding(HeightProperty,new Binding(nameof(ActualHeight)){Source=appearanceRailScroll});
        var stage=new StudioStage{Title=title,Host=host};
        stage.ValueChanged=()=>{if(ReferenceEquals(appearancePreviewBody.Child,host))appearancePreviewValue.Text=stage.Value;};
        return stage;
    }

    private void ShowStudioStage(StudioStage stage)
    {
        appearancePreviewName.Text=Localization.Text(stage.Title);
        appearancePreviewValue.Text=stage.Value;
        appearancePreviewBody.Child=stage.Host;
    }

    private bool ShowOpenStudioStage()
    {
        if(workspaceSelection is not {} open||!studioStages.TryGetValue(open.Section,out var stage))return false;
        ShowStudioStage(stage);
        return true;
    }

    private StackPanel StudioSection(string section,StudioStage stage,string? help=null)
    {
        var body=new StackPanel();
        page.Children.Add(SectionFrame(section,section,help,body,out _));
        studioStages[section]=stage;
        return body;
    }

    // A named choice: chips or tiles under the name, a small control at the row's right end.
    private Border StudioRow(string title,FrameworkElement? control,string help="",bool below=true)
    {
        if(control is Panel chips&&below)chips.Margin=new(0);
        var row=RowFrame(RowLayout(RowHeading(RowBadge(title),RowTitle(title),help),control,below));
        AutomationProperties.SetAutomationId(row,"studio-row:"+title);
        return row;
    }

    private static TextBlock StudioNote(string text)
    {
        var note=UI.Caption(text,12,SettingsTheme.Quiet);
        note.TextWrapping=TextWrapping.Wrap;note.Margin=new(RowTextInset+2,12,0,4);
        return note;
    }

    private static void EnableRows(bool on,params IEnumerable<FrameworkElement> rows)
    {
        foreach(var row in rows){row.IsEnabled=on;row.Opacity=on?1:.75;}
    }

    // Switches and sliders that stand alone in a section get the badge, spacing and hairline of every other row.
    private void DressRows(Panel body)
    {
        foreach(var anchor in body.Children.OfType<FrameworkElement>().ToArray())
        {
            if(anchor is StackPanel nested){DressRows(nested);continue;}
            string? name=anchor is CheckBox check?check.GetValue(RowNameProperty) as string
                :anchor is Grid or DockPanel?SettingTree(anchor).OfType<FrameworkElement>()
                    .Select(part=>part is ArcDial dial?dial.Label:part.GetValue(RowNameProperty) as string).FirstOrDefault(label=>label is {Length:>0}):null;
            if(name==null)continue;
            int at=body.Children.IndexOf(anchor);
            body.Children.RemoveAt(at);
            var badge=RowBadge(name);badge.Margin=new(0,0,RowTextInset-badge.Width,0);
            DockPanel.SetDock(badge,Dock.Left);
            var row=RowFrame(new DockPanel{Children={badge,anchor}});
            row.SetBinding(VisibilityProperty,new Binding(nameof(Visibility)){Source=anchor});
            body.Children.Insert(at,row);
        }
    }
}
