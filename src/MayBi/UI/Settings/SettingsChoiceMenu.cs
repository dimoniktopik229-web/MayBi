using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class SettingsChoiceMenu
{
    private static readonly Lazy<ResourceDictionary> templates = new(() => new ResourceDictionary
    {
        Source = new Uri("pack://application:,,,/UI/Settings/SettingsChoiceMenu.xaml")
    });

    internal static Style ItemStyle => (Style)templates.Value["SettingsChoiceMenuItem"];
    internal static Style StartupModeItemStyle => (Style)templates.Value["SettingsStartupModeItem"];
    internal static DataTemplate StartupModeTemplate => (DataTemplate)templates.Value["SettingsStartupModeOption"];

    internal static void Install(ResourceDictionary resources)
    {
        resources[typeof(ComboBox)] = templates.Value["SettingsChoiceMenuBox"];
        UpdateColors(resources);
    }

    internal static Style SegmentsStyle => (Style)templates.Value["SettingsSegments"];

    // Settings-only slider and text field styles; other windows keep the shared ones in Theme.xaml.
    internal static void InstallControls(ResourceDictionary resources)
    {
        resources[typeof(Slider)] = templates.Value["SettingsSlider"];
        resources[typeof(TextBox)] = templates.Value["SettingsField"];
    }

    internal static void UpdateColors(ResourceDictionary resources)
    {
        bool contrast = Accessibility.HighContrast;
        bool light = MayFinderAppearance.Light;
        resources["SettingsChoiceSurface"] = contrast ? SystemColors.WindowBrush : UI.Brush(light ? "#F8F6F2" : "#202022");
        resources["SettingsChoiceBorder"] = contrast ? SystemColors.WindowTextBrush : UI.Brush(light ? "#BCB6AE" : "#555152");
        resources["SettingsChoiceText"] = contrast ? SystemColors.WindowTextBrush : UI.Brush(light ? "#272522" : "#F1EEE8");
        resources["SettingsChoiceSelected"] = contrast ? SystemColors.HighlightBrush : UI.Brush(light ? "#E9E4DD" : "#353335");
        resources["SettingsChoiceHover"] = contrast ? SystemColors.HighlightBrush : UI.Brush(light ? "#F0EBE4" : "#2C2B2D");
        resources["SettingsChoiceActiveText"] = contrast ? SystemColors.HighlightTextBrush : resources["SettingsChoiceText"];
        resources["SettingsChoiceOutline"] = contrast ? SystemColors.WindowTextBrush : UI.Brush(light ? "#756D63" : "#B8B1A9");
        resources["SettingsChoiceMark"] = contrast ? SystemColors.HighlightTextBrush : UI.Brush(light ? "#69615A" : "#DAD4CC");
        resources["SettingsChoiceMarkInk"] = contrast ? SystemColors.HighlightBrush : UI.Brush(light ? "#FFFFFF" : "#242223");
        // Switch rows, slider knobs and chevron plates. High contrast keeps hover plates clear so
        // row text never sits on the highlight color; lines use the window text color instead.
        resources["SettingsRowHover"] = contrast ? Brushes.Transparent : UI.Brush(light ? "#0B000000" : "#10FFFFFF");
        resources["SettingsSwitchLine"] = contrast ? SystemColors.WindowTextBrush : UI.Brush(light ? "#1A000000" : "#14FFFFFF");
        resources["SettingsSwitchHoverLine"] = contrast ? SystemColors.WindowTextBrush : UI.Brush(light ? "#40000000" : "#38FFFFFF");
        resources["SettingsKnobLine"] = contrast ? Brushes.Transparent : UI.Brush(light ? "#33000000" : "#00000000");
        resources["SettingsSliderKnob"] = contrast ? SystemColors.WindowBrush : UI.Brush(light ? "#FFFFFF" : "#1C1C1F");
    }
}
