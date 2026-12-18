using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;

namespace MayBi;

// The big live preview card above the settings: it stays pinned while the form scrolls
// and folds into a thin strip when more room is needed.
public sealed partial class SettingsWindow
{
    private bool appearancePreviewCollapsed;
    private Button appearancePreviewCollapse=null!;

    private void ToggleAppearancePreviewCollapsed()
    {
        appearancePreviewCollapsed=!appearancePreviewCollapsed;
        PaintAppearancePreviewCollapse();
        refreshSettingsLayout?.Invoke();
    }

    private void PaintAppearancePreviewCollapse()
    {
        string label=appearancePreviewCollapsed?"Show preview":"Collapse preview";
        appearancePreviewCollapse.Content=PreviewToolGlyph(appearancePreviewCollapsed?"M6,5 L12,11 18,5 M6,12 L12,18 18,12":"M6,11 L12,5 18,11 M6,18 L12,12 18,18");
        UI.LocalizedName(appearancePreviewCollapse,label);
        appearancePreviewCollapse.ToolTip=Localization.Text(label);
        AutomationProperties.SetItemStatus(appearancePreviewCollapse,Localization.Text(appearancePreviewCollapsed?"Collapsed":"Expanded"));
    }
}

// Turns a caption into the wide-tracked uppercase style used by page titles.
internal sealed class SpacedCaption : IValueConverter
{
    internal static readonly SpacedCaption Instance=new();
    internal static readonly IValueConverter Presence=new PresenceConverter();
    public object Convert(object value,Type targetType,object parameter,CultureInfo culture)=>SettingsWindow.SpacedTitle(value as string??"");
    public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>Binding.DoNothing;

    private sealed class PresenceConverter : IValueConverter
    {
        public object Convert(object value,Type targetType,object parameter,CultureInfo culture)=>
            value is string {Length:>0}?Visibility.Visible:Visibility.Collapsed;
        public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>Binding.DoNothing;
    }
}
