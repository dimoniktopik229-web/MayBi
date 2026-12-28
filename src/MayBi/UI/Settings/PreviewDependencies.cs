using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class Settings
{
    // Nested collections are shared. Preview overrides must replace a collection
    // before editing any of its entries.
    internal Settings CopyForPreview()=> (Settings)MemberwiseClone();
}

internal static class PreviewDependencies
{
    internal const string AmbientDisabled="Light is temporarily on in the preview. To use it on the desktop, turn on Ambient light and choose Apply.";
    internal const string AmbientZero="The example uses a visible light strength. Increase the strength and choose Apply to see light on the desktop.";
    internal static string EnabledOnly(string setting)=>Localization.Format(
        "Enabled only for this preview. To use this setting, turn on “{0}” and choose Apply.",Localization.Text(setting));

    internal static Settings Ambient(Settings draft,string row,List<string> notes,bool showClosedGeometry=false)
    {
        if(row=="enabled")return draft;
        var sample=draft.CopyForPreview();
        if(!draft.CoverAmbient)
        {
            sample.CoverAmbient=true;
            notes.Add(AmbientDisabled);
        }
        if(draft.AmbientStrength<=0&&row!="strength")
        {
            sample.AmbientStrength=.55;
            notes.Add(AmbientZero);
        }
        if(showClosedGeometry&&!draft.ClosedAmbient)
        {
            sample.ClosedAmbient=true;
            notes.Add(EnabledOnly("Light on the compact island"));
        }
        if(row=="sensitivity"&&draft.AmbientAudioResponse=="Off")
        {
            sample.AmbientAudioResponse="Responsive";
            notes.Add("The preview temporarily uses a music response. Choose a response other than Off and apply to use sensitivity on the desktop.");
        }
        if(row=="balance"&&draft.AmbientColorSource!="Custom blend"&&
            (draft.AmbientColorSource!="Album cover"||draft.AmbientPalette!="Cover blend"))
        {
            if(draft.AmbientColorSource=="Album cover")sample.AmbientPalette="Cover blend";
            else sample.AmbientColorSource="Custom blend";
            notes.Add("Two colors are used temporarily in the preview. Choose a two-color light source and apply to use balance on the desktop.");
        }
        if(row is not ("scope" or "closed" or "widgets")&&!row.StartsWith("widget:",System.StringComparison.Ordinal)&&
            !IslandPanelPresentation.Widgets(sample).Any(widget=>AmbientPolicy.Includes(sample,widget.Id))&&
            sample.AmbientStrength>0&&sample.AmbientScope!="All widgets")
        {
            sample.AmbientScope="All widgets";
            notes.Add("The preview temporarily lights the available widgets. Add an enabled widget to the light coverage and apply to see this effect on the desktop.");
        }
        return sample;
    }

    internal static FrameworkElement Notice(string text)
    {
        var label=UI.Caption(text,12,Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Bone);
        AutomationProperties.SetLiveSetting(label,AutomationLiveSetting.Polite);
        return new Border
        {
            Child=label,BorderBrush=SettingsTheme.Line,Background=SettingsTheme.CardRaised,
            BorderThickness=new(1),CornerRadius=new(8),Padding=new(9,7,9,7),Margin=new(0,0,0,8)
        };
    }
}
