using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private enum PreviewRequest { Edit, ToggleInline, Compare }
    private Border? inspector;
    private readonly Border inspectorBody=new();
    private readonly TextBlock inspectorTitle=UI.Text("",17);
    private Border? inlineSettingPreview;
    private FrameworkElement? inspectedSetting;
    private FrameworkElement? drawnDesktopSetting;
    private Func<bool,FrameworkElement>? renderInspectedSetting;
    private FrameworkElement? returningPreviewFocus;
    private bool inspectorRefreshQueued,comparisonRequested;
    private double InspectorWidth {get;set;}
    // Dedicated appearance, geometry and wallpaper pages supply their own previews.
    private static bool UsesDesktopPreviewRail(string category)=>
        category is not ("Home" or "Updates" or "Appearance" or IslandPetCategory or "Ambience" or "Motion" or "Layout" or "Colors" or "Effects" or "Cursors" or "Sounds" or "FrameGlow" or "Sandbox" or StartMenuAppearanceCategory);

    private void InitializeSettingInspector(Grid workspace)
    {
        var close=Icons.Button("x",Localization.Text("Close preview"),()=>
        {
            var previous=inspectedSetting;
            SetComparison(false);
            returningPreviewFocus=previous;
            try{previous?.Focus();}
            finally{returningPreviewFocus=null;}
        },false,32);
        AutomationProperties.SetAutomationId(close,"setting-preview:close");
        var header=new DockPanel {Margin=new(0,0,0,12)};
        DockPanel.SetDock(close,Dock.Right);
        header.Children.Add(close);
        var labels=new StackPanel();
        labels.Children.Add(UI.Caption("Live preview",11,SettingsTheme.Quiet));
        inspectorTitle.FontWeight=FontWeights.SemiBold;
        labels.Children.Add(inspectorTitle);
        header.Children.Add(labels);
        var layout=new DockPanel();
        DockPanel.SetDock(header,Dock.Top);
        layout.Children.Add(header);
        layout.Children.Add(UI.Scroll(inspectorBody));
        inspector=new Border
        {
            Child=layout,Margin=new(0,15,14,15),Padding=new(12),
            BorderThickness=new(1),BorderBrush=SettingsTheme.Line,Background=SettingsTheme.FloatingSurface,
            CornerRadius=new(14),Visibility=Visibility.Collapsed
        };
        UI.LocalizedName(inspector,"Selected setting preview");
        UI.LocalizedName(inspectorBody,"Setting preview comparison");
        Grid.SetColumn(inspector,1);
        Grid.SetRow(inspector,1);
        workspace.Children.Add(inspector);
    }

    private void InspectSetting(FrameworkElement setting,Border inline,Func<bool,FrameworkElement> render,PreviewRequest request)
    {
        if(ReferenceEquals(setting,returningPreviewFocus))return;
        if(ReferenceEquals(setting,inspectedSetting))
        {
            if(UsesDesktopPreviewRail(current))RefreshSelectedSetting();
            else if(request==PreviewRequest.ToggleInline)CloseSettingInspector();
            else if(request==PreviewRequest.Compare)
            {
                SetComparison(!comparisonRequested||InspectorWidth==0);
                if(InspectorWidth==0)inline.BringIntoView();
            }
            else RefreshSelectedSetting();
            return;
        }
        if(inlineSettingPreview!=null)
        {
            Outline(inlineSettingPreview,false);
            inlineSettingPreview.Child=null;
            inlineSettingPreview.Visibility=Visibility.Collapsed;
        }
        inspectorBody.Child=null;
        inlineSettingPreview=inline;
        bool desktopRail=UsesDesktopPreviewRail(current);
        inline.Visibility=desktopRail?Visibility.Collapsed:Visibility.Visible;
        Outline(inline,true);
        inspectedSetting=setting;
        renderInspectedSetting=render;
        // A sample carries the source control and section it was created for.
        // Reusing it after selecting another row refreshes the wrong setting.
        if(desktopRail)
        {
            appearanceRailScroll?.ScrollToTop();
        }
        closePrecisePreview=CloseSettingInspector;
        inspectorTitle.Text=Localization.Text(AutomationProperties.GetName(setting));
        AutomationProperties.SetHelpText(inline,inspectorTitle.Text);
        AutomationProperties.SetHelpText(inspectorBody,inspectorTitle.Text);
        if(!desktopRail)SetComparison(request==PreviewRequest.Compare);
        RefreshSelectedSetting();
        if(!desktopRail&&request!=PreviewRequest.Edit&&InspectorWidth==0)
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>{if(ReferenceEquals(inline,inlineSettingPreview))inline.BringIntoView();});
    }

    private void CloseSettingInspector()
    {
        if(UsesDesktopPreviewRail(current))
        {
            desktopPreviewKey=null;
            drawnDesktopSetting=null;
            appearancePreviewBody.Child=null;
            appearancePreviewName.Text=Localization.Text("Select a setting to see its effect.");
            appearancePreviewValue.Text="";
        }
        if(inlineSettingPreview!=null)
        {
            Outline(inlineSettingPreview,false);
            inlineSettingPreview.Child=null;
            inlineSettingPreview.Visibility=Visibility.Collapsed;
        }
        inlineSettingPreview=null;
        inspectedSetting=null;
        renderInspectedSetting=null;
        inspectorBody.Child=null;
        closePrecisePreview=null;
        SetComparison(false);
    }

    private void SetComparison(bool show)
    {
        if(comparisonRequested==show)return;
        comparisonRequested=show;
        refreshSettingsLayout?.Invoke();
    }
    private void Outline(Border preview,bool on)
    {
        if(preview.Tag is not Border row)return;
        // The control keeps its own keyboard focus ring; the selected preview
        // row only needs a leading mark and background, not a second frame.
        row.BorderThickness=on?new(2,0,0,1):new(0,0,0,1);
        row.CornerRadius=new(0);
        row.BorderBrush=on?SettingsTheme.NeutralAccent:SettingsTheme.LineSoft;
        row.Background=on?(Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.SelectionSurface):Brushes.Transparent;
        if(row.Tag is Button disclosure)
        {
            AutomationProperties.SetItemStatus(disclosure,Localization.Text(on?"Selected":"Not selected"));
        }
    }

    private void DrawSelectedSetting()
    {
        if(renderInspectedSetting==null||inlineSettingPreview==null)return;
        if(UsesDesktopPreviewRail(current))
        {
            if(appearanceRailScroll?.IsVisible!=true)return;
            if(ReferenceEquals(drawnDesktopSetting,inspectedSetting)&&StagedScene.Unwrap(appearancePreviewBody.Child) is SettingEffectPreview.Sample sample)
                sample.Refresh();
            else appearancePreviewBody.Child=StageForCard(renderInspectedSetting(false));
            if(StagedScene.Unwrap(appearancePreviewBody.Child) is SettingEffectPreview.Sample {HasVisualEffect:false})
            {
                ShowDesktopOverview();
                return;
            }
            drawnDesktopSetting=inspectedSetting;
            appearancePreviewName.Text=inspectorTitle.Text;
            appearancePreviewValue.Text=inspectedSetting is {} source?SettingEffectPreview.SelectedValue(source):"";
            return;
        }
        Draw(inlineSettingPreview,true);
        if(InspectorWidth>0)Draw(inspectorBody,false);

        void Draw(Border target,bool compact)
        {
            if(target.Child is SettingEffectPreview.Sample sample)sample.Refresh();
            else target.Child=renderInspectedSetting(compact);
        }
    }

    private void RefreshSelectedSetting()
    {
        if(renderInspectedSetting==null||inspectorRefreshQueued)return;
        inspectorRefreshQueued=true;
        Dispatcher.BeginInvoke(DispatcherPriority.Render,()=>
        {
            inspectorRefreshQueued=false;
            DrawSelectedSetting();
        });
    }
}
