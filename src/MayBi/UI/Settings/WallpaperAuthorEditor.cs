using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly Regex AuthorMarkup=new(@"</?(?:small|b|strong|i|em|span|font|br)(?:\s+[^<>]*)?\s*/?>",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
    private static readonly Regex AuthorComparison=new(
        @"^\s*(?<key>[a-zA-Z0-9_]+)\.value\s*(?<operator>==|!=)\s*(?<value>[^<>=!]+?)\s*$",
        RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);

    private static TextBlock WallpaperSectionHeading(string label)
    {
        var heading=UI.Caption(label,13,SettingsTheme.Bone);
        heading.Margin=new(0,11,0,5);
        heading.FontWeight=FontWeights.SemiBold;
        AutomationProperties.SetHeadingLevel(heading,AutomationHeadingLevel.Level3);
        return heading;
    }

    private static string WallpaperAuthorCaption(string text)
    {
        string caption=WebUtility.HtmlDecode(AuthorMarkup.Replace(text," ")).Trim(' ','\t','\r','\n','\u200e','\u200f','\u200b','\ufeff');
        return caption=="ui_browse_properties_scheme_color"?Localization.Text("Scene color scheme"):caption;
    }

    // The Workshop condition can only compare primitive settings. Keep an unfamiliar
    // condition visible so a valid property is never silently hidden.
    private static bool WallpaperAuthorCondition(string condition,Func<string,JsonElement> resolve)
    {
        if(string.IsNullOrWhiteSpace(condition)||condition.Length>1024)return true;
        return condition.Split("||").Any(or=>or.Split("&&").All(clause=>
        {
            var match=AuthorComparison.Match(clause);
            if(!match.Success)return true;
            var actual=resolve(match.Groups["key"].Value);
            string expected=match.Groups["value"].Value.Trim('\'','"');
            bool equal;
            switch(actual.ValueKind)
            {
                case JsonValueKind.True:
                case JsonValueKind.False:
                    if(!bool.TryParse(expected,out bool boolean))return true;
                    equal=actual.GetBoolean()==boolean;
                    break;
                case JsonValueKind.Number:
                    if(!actual.TryGetDouble(out double number)||
                        !double.TryParse(expected,NumberStyles.Float,CultureInfo.InvariantCulture,out double expectedNumber))return true;
                    equal=number==expectedNumber;
                    break;
                case JsonValueKind.String:
                    equal=string.Equals(actual.GetString(),expected,StringComparison.Ordinal);
                    break;
                default:
                    return true;
            }
            return match.Groups["operator"].Value=="=="?equal:!equal;
        }));
    }

    private static WrapPanel WallpaperAuthorPanel()
    {
        var panel=new WrapPanel();
        void Fit()
        {
            if(panel.ActualWidth<=0)return;
            foreach(var row in panel.Children.OfType<FrameworkElement>())row.Width=row.Tag is double word&&word+40<=panel.ActualWidth/2?Math.Floor(panel.ActualWidth/2):panel.ActualWidth;
        }
        panel.SizeChanged+=(_,args)=>{if(args.WidthChanged)Fit();};panel.Loaded+=(_,_)=>Fit();
        return panel;
    }

    private static FrameworkElement WallpaperAuthorControl(WallpaperProperty property,JsonElement value,Action<JsonElement> setValue)
    {
        var row=new StackPanel{Margin=new(0,3,0,8)};
        string caption=WallpaperAuthorCaption(property.Caption);
        if(caption.Length==0)caption=property.Key;
        void Name(FrameworkElement element)
        {
            UI.Named(element,caption);
            AutomationProperties.SetAutomationId(element,"wallpaper-author:"+property.Key);
        }
        if(property.Type is not ("bool" or "color"))row.Children.Add(UI.Text(caption,12));
        switch(property.Type)
        {
            case "bool":
                // Mockup mk60-panel: a small switch with its words beside it, two to a line; long words take the whole line.
                var check=new CheckBox{IsChecked=value.ValueKind==JsonValueKind.True,MinHeight=0,Margin=new(-14,0,8,0),VerticalAlignment=VerticalAlignment.Center};
                check.Resources["SwitchWidth"]=28d;check.Resources["SwitchHeight"]=16d;check.Resources["SwitchKnobSize"]=11d;check.Resources["SwitchKnobPressed"]=13d;
                Name(check);
                check.Checked+=(_,_)=>setValue(JsonSerializer.SerializeToElement(true));
                check.Unchecked+=(_,_)=>setValue(JsonSerializer.SerializeToElement(false));
                var words=UI.Text(caption,12,SettingsTheme.Bone);words.TextWrapping=TextWrapping.Wrap;words.VerticalAlignment=VerticalAlignment.Center;words.Cursor=System.Windows.Input.Cursors.Hand;
                words.MouseLeftButtonUp+=(_,_)=>check.IsChecked=check.IsChecked!=true;
                var line=new DockPanel{Margin=new(0,0,8,0)};DockPanel.SetDock(check,Dock.Left);line.Children.Add(check);line.Children.Add(words);
                row.Children.Add(line);
                // Two to a line only while no word of it has to break.
                var longest=new TextBlock{Text=caption.Split(' ').OrderByDescending(word=>word.Length).First(),FontSize=words.FontSize,FontFamily=words.FontFamily,FontWeight=words.FontWeight};
                longest.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
                if(caption.Length<=26)row.Tag=longest.DesiredSize.Width;
                break;
            case "slider":
                var slider=new Slider{Minimum=property.Minimum,Maximum=property.Maximum,Margin=new(0,4,0,3)};
                slider.Value=value.ValueKind==JsonValueKind.Number&&value.TryGetDouble(out double number)?number:property.Minimum;
                slider.SmallChange=Math.Max(.01,(property.Maximum-property.Minimum)/100);
                var current=UI.Text(slider.Value.ToString("0.##",CultureInfo.CurrentCulture),11,UI.Muted);
                Name(slider);
                slider.ValueChanged+=(_,_)=>{current.Text=slider.Value.ToString("0.##",CultureInfo.CurrentCulture);setValue(JsonSerializer.SerializeToElement(slider.Value));};
                row.Children.Add(slider);row.Children.Add(current);
                break;
            case "combo":
                var combo=new ComboBox{Margin=new(0,4,0,0)};
                Name(combo);
                foreach(var option in property.Options)
                    combo.Items.Add(new ComboBoxItem{Content=WallpaperAuthorCaption(option.Text),Tag=option.Value});
                combo.SelectedIndex=property.Options.ToList().FindIndex(x=>x.Value.GetRawText()==value.GetRawText());
                combo.SelectionChanged+=(_,_)=>{if(combo.SelectedItem is ComboBoxItem {Tag:JsonElement picked})setValue(picked);};
                row.Children.Add(combo);
                break;
            case "color":
                var parts=(value.ValueKind==JsonValueKind.String?value.GetString()??"":"").Split(' ',StringSplitOptions.RemoveEmptyEntries);
                byte Channel(int index)=>parts.Length>index&&double.TryParse(parts[index],NumberStyles.Float,CultureInfo.InvariantCulture,out double channel)&&
                    double.IsFinite(channel)?(byte)Math.Round(Math.Clamp(channel,0,1)*255):byte.MaxValue;
                var swatch=new ColorPicker(caption,ColorPicker.Format(Color.FromRgb(Channel(0),Channel(1),Channel(2))),[],[],color=>
                {
                    var rgb=(Color)ColorConverter.ConvertFromString(color);
                    setValue(JsonSerializer.SerializeToElement(FormattableString.Invariant($"{rgb.R/255d:G6} {rgb.G/255d:G6} {rgb.B/255d:G6}")));
                },_=>{});
                Name(swatch);
                var colored=new DockPanel();DockPanel.SetDock(swatch,Dock.Right);colored.Children.Add(swatch);
                var colorName=UI.Text(caption,12,SettingsTheme.Bone);colorName.VerticalAlignment=VerticalAlignment.Center;colored.Children.Add(colorName);
                row.Children.Add(colored);
                break;
            default:
                var input=new TextBox{Text=value.ValueKind==JsonValueKind.String?value.GetString()??"":value.ToString(),MaxLength=4096,Margin=new(0,4,0,0)};
                Name(input);
                input.TextChanged+=(_,_)=>setValue(JsonSerializer.SerializeToElement(input.Text));
                row.Children.Add(input);
                break;
        }
        return row;
    }
}
