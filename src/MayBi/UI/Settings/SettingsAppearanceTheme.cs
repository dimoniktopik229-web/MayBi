using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace MayBi;
public sealed partial class SettingsWindow
{
    private void ThemeControls()
    {
        var s=Draft;
        var choice=new ComboBox{ItemsSource=AppearanceTheme.Labels.Select(Localization.Text).ToArray(),SelectedIndex=Math.Max(0,Array.IndexOf(AppearanceTheme.Choices,s.MayFinderStyle))};UI.LocalizedName(choice,"Theme");
        choice.SelectionChanged+=(_,_)=>{if(choice.SelectedIndex<0)return;var value=AppearanceTheme.Choices[choice.SelectedIndex];if(s.MayFinderStyle==value)return;s.MayFinderStyle=value;Save();};
        WireSettingPreview(choice,"Theme");
        var material=new StackPanel();
        AddSlider(material,"Glass opacity",s.GlassOpacity*100,20,100,v=>s.GlassOpacity=v/100,"%",1);
        var palettes=new[]{"Neutral","Original","Warm","Custom","Wallpaper"};
        var palette=new ComboBox{ItemsSource=new[]{"Neutral glass","Original cool glass","Warm glass","Custom glass tint","Glass tinted by wallpaper"}.Select(Localization.Text).ToArray(),SelectedIndex=Math.Max(0,Array.IndexOf(palettes,GlassTransparency.Listed(s.GlassPalette)))};
        UI.LocalizedName(palette,"Glass color palette");
        material.Children.Add(UI.Caption("Glass color palette",12));material.Children.Add(palette);
        palette.SelectionChanged+=(_,_)=>{if(palette.SelectedIndex<0)return;s.GlassPalette=palettes[palette.SelectedIndex];Save();};
        ColorControl(material,"Custom glass tint",s.GlassTintColor,v=>{s.GlassTintColor=v;s.GlassPalette="Custom";palette.SelectedIndex=3;},new[]{"#909090","#FFFFFF","#1D1D1D","#B6A699","#8195B8"});
        AddSlider(material,"Glass tint intensity",s.GlassTintStrength*100,0,100,v=>s.GlassTintStrength=v/100,"%",1);
        material.Children.Add(UI.Caption("20% — clearer glass; 100% — denser glass.",11,UI.Muted));
        material.Children.Add(UI.Caption("Adjust the glass material across MayBi without fading text or icons. Individual surface opacity and readability settings still apply.",11,UI.Muted));
        page.Children.Add(Section("Theme",choice,UI.Caption("Liquid glass keeps your MayBi material. Dark and Light use solid surfaces. Follow Windows switches with the Windows app mode.",11,UI.Muted),material));
        AppearancePackControls();
    }
    private void AppearancePackControls()
    {
        var s=Draft;var surface=new StackPanel();surface.Children.Add(UI.Caption("Appearance packs change materials, icon shapes, shadows and text emphasis without moving your apps or widgets.",11,UI.Muted));
        // Presets are shown as thumbnails: a small desktop with the pack's island, dock and accent.
        var list=new WrapPanel{Margin=new(0,8,0,4)};surface.Children.Add(list);var name=UI.Input("Appearance pack name","","Appearance pack name");name.MaxLength=64;
        void Refresh(){list.Children.Clear();foreach(var (caption,pack) in AppearancePackPolicy.BuiltIn)list.Children.Add(Row(Localization.Text(caption),pack,false));foreach(var pack in s.AppearancePacks.ToArray())list.Children.Add(Row(pack.Name,pack,true));}
        FrameworkElement Row(string caption,AppearancePack pack,bool custom)
        {
            var apply=UI.CaptionButton("Apply appearance pack",()=>{AppearancePackPolicy.Apply(s,pack);Save();Navigate(current);});
            System.Windows.Automation.AutomationProperties.SetName(apply,Localization.Text("Apply appearance pack")+": "+caption);
            var label=UI.Text(caption,12);label.TextTrimming=TextTrimming.CharacterEllipsis;label.TextWrapping=TextWrapping.NoWrap;label.Margin=new(2,7,2,0);
            apply.Content=new StackPanel{Width=152,Children={PresetThumbnail(pack,152,92),label}};
            apply.Padding=new(6,6,6,8);apply.Background=System.Windows.Media.Brushes.Transparent;apply.Tag=new CornerRadius(14);apply.HorizontalContentAlignment=HorizontalAlignment.Left;
            apply.ToolTip=Localization.Text("Apply");
            var card=new Grid{Margin=new(0,0,8,8),Children={apply}};
            if(custom)
            {
                var remove=UI.CaptionButton("Remove appearance pack",()=>{s.AppearancePacks.Remove(pack);Save();Refresh();});
                remove.Content=Icons.Create("trash",13,MayFinderAppearance.Ink);remove.Width=28;remove.Height=28;remove.Padding=new(4);remove.Tag=new CornerRadius(14);
                remove.HorizontalAlignment=HorizontalAlignment.Right;remove.VerticalAlignment=VerticalAlignment.Top;remove.Margin=new(0,10,10,0);
                card.Children.Add(remove);
            }
            return card;
        }
        Refresh();surface.Children.Add(name);var status=UI.Caption("",11,UI.Muted);surface.Children.Add(UI.CaptionButton("Save current appearance pack",()=>{string title=name.Text.Trim();if(title.Length==0){status.Text=Localization.Text("Enter an appearance pack name.");return;}var same=s.AppearancePacks.FirstOrDefault(p=>p.Name.Equals(title,StringComparison.CurrentCultureIgnoreCase));if(same==null&&s.AppearancePacks.Count>=32){status.Text=Localization.Text("You can save up to 32 appearance packs.");return;}if(same!=null){s.AppearancePacks[s.AppearancePacks.IndexOf(same)]=AppearancePackPolicy.Capture(s,title);}else s.AppearancePacks.Add(AppearancePackPolicy.Capture(s,title));Save();name.Clear();status.Text=Localization.Text("Appearance pack saved.");Refresh();}));surface.Children.Add(status);
        var restore=UI.CaptionButton("Restore previous appearance",()=>{if(AppearancePackPolicy.Restore(s)){Save();Navigate(current);}});restore.IsEnabled=s.PreviousAppearance!=null;surface.Children.Add(restore);
        page.Children.Add(Section("Appearance packs",surface));
    }
    private void IslandColorControls(StackPanel colors)
    {
        var s=Draft;bool same=IslandPalette.SameColor(s);
        colors.Children.Add(Check("Use same color for both states",same,v=>{s.CollapsedSameColor=v;previewMode="Closed";Dispatcher.BeginInvoke(()=>Navigate(current));}));
        ColorControl(colors,same?"Island color":"Expanded island color",s.Background,v=>{s.Background=v;s.CollapsedSameColor??=true;},new[]{"#000000","#FFFFFF","#182028","#25221E"});
        if(!same)
        {
            ColorControl(colors,"Collapsed island color",s.CollapsedBackground,v=>{s.CollapsedBackground=v;previewMode="Closed";},new[]{"#000000","#FFFFFF","#2E3036","#3D4350"});
            AddSlider(colors,"Collapsed island opacity",s.CollapsedOpacity*100,20,100,v=>{s.CollapsedOpacity=v/100;previewMode="Closed";},"%",1);
        }
        colors.Children.Add(UI.Caption("Turn off same color to customize the collapsed dock. Its opacity affects only the surface; text stays solid. Existing glass, shape and hiding behavior are preserved.",11,UI.Muted));
        if(IslandPalette.CustomColors(s))colors.Children.Add(UI.CaptionButton("Use MayBi theme material",()=>{s.CollapsedSameColor=null;Save();Navigate(current);}));
    }
    private Tone previewSurfaceTone=Tone.Dark;
    private void ApplyPreviewReadingBacking(bool closed)
    {
        var backing=IslandPalette.ReadingBacking(Draft,closed,previewSurfaceTone);
        foreach(var text in SettingTree(preview).OfType<TextBlock>())text.Background=backing;
    }
    private void PreviewSurface(bool closed)
    {
        var s=Draft;bool custom=IslandPalette.CustomColors(s);
        preview.Background=Accessibility.HighContrast?SystemColors.WindowBrush:custom?IslandPalette.Fill(s,closed):MayFinderAppearance.Island;
        var tone=custom?IslandPalette.ToneFor(closed?IslandPalette.Collapsed(s):IslandPalette.Background(s)):MayFinderAppearance.Light?Tone.Light:Tone.Dark;
        // The chosen paint is data, including pale colors with partial alpha.
        // Only content ink is themed; remapping the border itself would turn a
        // translucent light fill into a black wash.
        previewSurfaceTone=tone;ThemeInk.SetTone(preview,Tone.Fixed);
    }
    private void ApplyPreviewSurfaceInk(bool closed)
    {
        if(preview.Child is FrameworkElement layers)ThemeInk.SetTone(layers,previewSurfaceTone);
        ThemeInk.Refresh(preview);ApplyPreviewReadingBacking(closed);
    }
}
