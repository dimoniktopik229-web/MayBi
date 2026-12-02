using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

internal static class LauncherPresentation
{
    internal static void ApplyHeadingTypography(DependencyObject node,bool bold)
    {
        if(node is TextBlock text && UI.IsHeading(text))text.FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal;
        foreach(var child in LogicalTreeHelper.GetChildren(node))if(child is DependencyObject element)ApplyHeadingTypography(element,bold);
    }
    internal static void ApplyMediaTypography(TextBlock current,TextBlock? outgoing,bool bold)
    {current.FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal;if(outgoing!=null)outgoing.FontWeight=current.FontWeight;}
    internal static bool ShowIcon(string mode)=>mode!="Text";
    internal static bool ShowLabel(string mode)=>mode!="Icons";
    internal static string CategoryIcon(string page)=>PanelNavigationPresentation.GetGlyph(page);
    internal static Button Shortcut(Settings settings,Shortcut shortcut,Action command,bool showTarget=true)
    {
        var button=UI.Button(shortcut.Name,command);
        button.ToolTip=showTarget?shortcut.Name+Localization.Text("\n")+shortcut.Target:shortcut.Name;button.MinHeight=44;button.Padding=new(9);button.Margin=new(0,0,10,10);button.Background=Brushes.Transparent;button.BorderThickness=new(0);
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        ShortcutIcon? icon=null;
        if(ShowIcon(settings.LaunchStyle)){icon=new ShortcutIcon(shortcut){Margin=new(0,0,ShowLabel(settings.LaunchStyle)?7:0,0)};row.Children.Add(icon);}
        var label=UI.Text(shortcut.Name,11,UI.ContrastText(settings.ControlFill));label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;label.MaxWidth=115;row.Children.Add(label);
        if(icon!=null && !ShowLabel(settings.LaunchStyle))icon.AvailabilityChanged+=available=>label.Visibility=available?Visibility.Collapsed:Visibility.Visible;
        button.Content=row;return button;
    }
}
public sealed partial class OverlayWindow
{
    private Button LaunchButton(Shortcut shortcut)=>LauncherPresentation.Shortcut(app.Settings,shortcut,()=>
    {
        try{ShortcutService.Open(shortcut);Collapse();}
        catch(Exception ex){app.Notify(Localization.Text("Could not open shortcut"),ex.Message);}
    });
    private (bool Media,bool Summary,bool Headings,bool Motion)? titleAppearance;
    private bool? bodyHeadingWeight;
    private void StyleCategory(Button button,string page,bool selected=false)
    {
        PanelNavigationPresentation.Apply(button,page,PageName(page),app.Settings.PanelNavigationStyle,selected,UI.Brush(app.Settings.SelectionFill));
    }
    private void ApplyTitleTypography(bool mediaSummary)
    {
        var key=(app.Settings.BoldMediaTitle,mediaSummary,app.Settings.BoldHeadings,Motion.Enabled);if(titleAppearance==key)return;titleAppearance=key;
        if(!Motion.Enabled)foreach(var label in marqueeLabels.Values)label.Reset();
        ApplyMediaTypography(title,app.Settings.BoldMediaTitle);
        ApplyMediaTypography(peekTitle,app.Settings.BoldMediaTitle);
        ApplyMediaTypography(artist,false);
        ApplyMediaTypography(peekSubtitle,false);
        summary.FontWeight=mediaSummary && app.Settings.BoldMediaTitle?FontWeights.SemiBold:FontWeights.Normal;
        if(bodyHeadingWeight!=app.Settings.BoldHeadings)ApplyHeadingTypography(body);
    }
    private void ApplyMediaTypography(TextBlock current,bool bold)
    {previousText.TryGetValue(current,out var outgoing);LauncherPresentation.ApplyMediaTypography(current,outgoing,bold);}
    private void ApplyHeadingTypography(DependencyObject node){LauncherPresentation.ApplyHeadingTypography(node,app.Settings.BoldHeadings);if(ReferenceEquals(node,body))bodyHeadingWeight=app.Settings.BoldHeadings;}
}
