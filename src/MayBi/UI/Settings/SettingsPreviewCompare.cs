using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace MayBi;

public sealed partial class SettingsWindow
{
    // True only while the compare button is held, so nothing can be edited in the meantime.
    private bool comparingSaved;

    private Button CompareButton()
    {
        var button=UI.CaptionButton("Hold to compare with saved settings",()=>{});
        button.Content=PreviewToolGlyph("M10,3.4 H14.2 A2.4,2.4 0 0 1 16.6,5.8 V14.2 A2.4,2.4 0 0 1 14.2,16.6 H10 M10,1.4 V18.6","M10,3.4 H5.8 A2.4,2.4 0 0 0 3.4,5.8 V14.2 A2.4,2.4 0 0 0 5.8,16.6 H10 Z");
        button.ToolTip=Localization.Text("Hold to compare with saved settings");
        AutomationProperties.SetAutomationId(button,"preview-compare");
        void Compare(bool on)
        {
            if(comparingSaved==on)return;
            comparingSaved=on;
            RequestAppearancePreview();RequestAmbiencePreview();RequestGeometryPreview();
            previewRevision++;InvalidateExamples(null);RefreshPreview();RequestDesktopOverviewRefresh();RefreshSelectedSetting();
            if(workspaceSelection is {} open&&studioStages.TryGetValue(open.Section,out var studio))studio.Repaint?.Invoke();
            if(illustratedPreviewId is {} shown)illustratedPreview?.Invoke(shown,false);
        }
        button.PreviewMouseLeftButtonDown+=(_,_)=>Compare(true);
        button.PreviewMouseLeftButtonUp+=(_,_)=>Compare(false);
        button.LostMouseCapture+=(_,_)=>Compare(false);
        button.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Space)Compare(true);};
        button.PreviewKeyUp+=(_,e)=>{if(e.Key==Key.Space)Compare(false);};
        button.LostKeyboardFocus+=(_,_)=>Compare(false);
        return button;
    }
}
