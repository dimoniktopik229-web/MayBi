using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;

namespace MayBi;

public sealed partial class SettingsWindow
{
    internal static string StartIconCaption(string style)=>style switch
    {
        CornerStartIcon.SparkStyle=>"Spark · seated",
        "WindowsBlue"=>"Windows · blue",
        "WindowsGray"=>"Windows · gray",
        "WindowsGlass"=>"Windows · glass",
        _=>"MayBi · concept 10"
    };

    private ComboBox StartIconDesign(Settings draft)
    {
        var picker=new ComboBox{SelectedValuePath="Tag"};
        UI.LocalizedName(picker,"Start icon");
        foreach(var style in CornerStartIcon.Styles)
        {
            var caption=Localization.Text(StartIconCaption(style));
            var choice=new ComboBoxItem{Tag=style,Content=caption,ContentTemplate=StartIconChoiceTemplate(style)};
            AutomationProperties.SetName(choice,caption);
            AutomationProperties.SetAutomationId(choice,"StartIconOption."+style);
            picker.Items.Add(choice);
        }
        picker.SelectedValue=CornerStartIcon.Normalize(draft.StartMenuIconStyle);
        picker.SelectionChanged+=(_,_)=>
        {
            if(picker.SelectedValue is not string style)return;
            draft.StartMenuIconStyle=style;
            Save();
        };
        return picker;
    }

    private static DataTemplate StartIconChoiceTemplate(string style)
    {
        var row=new FrameworkElementFactory(typeof(DockPanel));
        var art=new FrameworkElementFactory(typeof(StartIconChoiceArtwork));
        art.SetValue(StartIconChoiceArtwork.IconStyleProperty,style);
        art.SetValue(DockPanel.DockProperty,Dock.Left);
        art.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,8,0));
        row.AppendChild(art);
        var text=new FrameworkElementFactory(typeof(TextBlock));
        text.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        text.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
        text.SetBinding(TextBlock.TextProperty,new Binding());
        row.AppendChild(text);
        return new DataTemplate{VisualTree=row};
    }
}

internal sealed class StartIconChoiceArtwork:Border
{
    internal static readonly DependencyProperty IconStyleProperty=DependencyProperty.Register(
        nameof(IconStyle),typeof(string),typeof(StartIconChoiceArtwork),
        new PropertyMetadata("Concept10",Changed));

    public string IconStyle
    {
        get=>(string)GetValue(IconStyleProperty);
        set=>SetValue(IconStyleProperty,value);
    }

    public StartIconChoiceArtwork()
    {
        Width=30;Height=26;CornerRadius=new(5);
        Background=SettingsTheme.IconSurface;IsHitTestVisible=false;
        Focusable=false;
        RenderIcon();
    }

    private static void Changed(DependencyObject sender,DependencyPropertyChangedEventArgs _)
        =>((StartIconChoiceArtwork)sender).RenderIcon();

    private void RenderIcon()
    {
        var glyph=CornerStartIcon.Create(new Settings{StartMenuIconStyle=IconStyle},
            IconStyle==CornerStartIcon.SparkStyle?25:19,SettingsTheme.Bone);
        AutomationProperties.SetAutomationId(glyph,"StartIconChoiceArtwork."+IconStyle);
        Child=glyph;
    }
}
