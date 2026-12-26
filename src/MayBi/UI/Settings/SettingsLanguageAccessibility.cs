using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void AddGeneralAccessibilityControls(Dictionary<string,Control> controls)
    {
        var settings = Draft;
        string[] codes = ["ru","en","es","id"];
        var language = new ComboBox
        {
            ItemsSource = new[] { "Русский", "English", "Español", "Bahasa Indonesia" },
            SelectedIndex = Array.IndexOf(codes,settings.UiLanguage),
            Tag=DropdownChoice,Width=236,FontSize=13
        };
        // Mockup mk53-lang: an accent frame while open and a plain accent tick beside the chosen language.
        if(!Accessibility.HighContrast)
        {
            language.Resources["SettingsChoiceOutline"]=SettingsTheme.NeutralAccent;
            language.Resources["SettingsChoiceSelected"]=UI.Brush(MayFinderAppearance.Light?"#E9E4DD":"#45423E");
            language.Resources["SettingsChoiceMark"]=System.Windows.Media.Brushes.Transparent;
            language.Resources["SettingsChoiceMarkInk"]=SettingsTheme.NeutralAccent;
            language.Resources["SettingsChoiceText"]=UI.Brush(MayFinderAppearance.Light?"#4A4743":"#DCD8D2");
            language.Resources["SettingsChoiceActiveText"]=SettingsTheme.Bone;
            // The frame inside the list is for the keyboard only; with the mouse the grey fill is enough.
            language.Resources["SettingsChoiceItemOutline"]=System.Windows.Media.Brushes.Transparent;
            language.PreviewKeyDown+=(_,_)=>language.Resources["SettingsChoiceItemOutline"]=SettingsTheme.NeutralAccent;
            language.PreviewMouseDown+=(_,_)=>language.Resources["SettingsChoiceItemOutline"]=System.Windows.Media.Brushes.Transparent;
        }
        language.Loaded+=(_,_)=>
        {
            if(language.ReadLocalValue(ItemsControl.ItemContainerStyleProperty)!=DependencyProperty.UnsetValue||language.TryFindResource("SettingsChoiceMenuItem") is not Style plain)return;
            var item=new Style(typeof(ComboBoxItem),plain);
            item.Setters.Add(new Setter(Control.FontSizeProperty,14d));
            item.Setters.Add(new Setter(Control.FontWeightProperty,FontWeights.Medium));
            var chosen=new Trigger{Property=ComboBoxItem.IsSelectedProperty,Value=true};
            chosen.Setters.Add(new Setter(Control.FontWeightProperty,FontWeights.SemiBold));
            item.Triggers.Add(chosen);
            language.ItemContainerStyle=item;
        };
        // Four names never scroll; without this the list keeps room for a bar on the right.
        language.DropDownOpened+=(_,_)=>
        {
            if(language.Template.FindName("PopupScroll",language) is not ScrollViewer scroll)return;
            scroll.ApplyTemplate();
            if(scroll.Template.FindName("ScrollGutter",scroll) is ColumnDefinition gutter)gutter.Width=new GridLength(0);
        };
        language.SelectionChanged+=(_,_) =>
        {
            if(language.SelectedIndex<0) return;
            settings.UiLanguage=codes[language.SelectedIndex];
            Save();
        };
        double[] sizes = [1,1.1,1.25,1.5];
        var scale = new ComboBox
        {
            ItemsSource = new[] {"100%","110%","125%","150%"},
            SelectedIndex = Array.FindIndex(sizes,value=>value>=settings.AccessibilityTextScale)
        };
        scale.SelectionChanged+=(_,_) =>
        {
            if(scale.SelectedIndex<0) return;
            settings.AccessibilityTextScale=sizes[scale.SelectedIndex];
            Save();
        };
        controls["language"]=language;
        controls["textSize"]=scale;
        controls["contrast"]=GeneralSwitch(settings.AccessibilityHighContrast,value=>settings.AccessibilityHighContrast=value);
        controls["motion"]=GeneralSwitch(settings.ReduceMotion,value=>settings.ReduceMotion=value);
    }
}
