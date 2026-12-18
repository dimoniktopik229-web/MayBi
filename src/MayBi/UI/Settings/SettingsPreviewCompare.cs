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
        button.Content=PreviewToolGlyph("M12,3 V21 M12,6 H5 V18 H12 M12,6 H19 V18 H12");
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
