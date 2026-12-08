using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace MayBi;

// "All presets": every appearance pack as a large thumbnail over the settings page. A click puts the
// pack into the draft (Apply or Cancel at the bottom still decide), and the current look can be saved.
public sealed partial class SettingsWindow
{
    private Border? presetsGallery;

    private UIElement? presetsCovered;

    private void InitializePresetsGallery(Grid host,UIElement covered)
    {
        presetsCovered=covered;
        presetsGallery=new Border{Visibility=Visibility.Collapsed,Background=Accessibility.HighContrast?SystemColors.WindowBrush:new SolidColorBrush(Color.FromRgb(0x17,0x18,0x19))};
        AutomationProperties.SetAutomationId(presetsGallery,"presets-gallery");
        UI.LocalizedName(presetsGallery,"All presets");
        presetsGallery.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){ClosePresets();e.Handled=true;}};
        Grid.SetRow(presetsGallery,0);Panel.SetZIndex(presetsGallery,50);
        host.Children.Add(presetsGallery);
    }

    private void ClosePresets()
    {
        if(presetsGallery!=null)presetsGallery.Visibility=Visibility.Collapsed;
        if(presetsCovered!=null)presetsCovered.Visibility=Visibility.Visible;
    }

    private void OpenPresets()
    {
        if(presetsGallery==null)return;
        var s=Draft;
        var title=UI.Text(Localization.Text("All presets"),28,SettingsTheme.Bone);
        title.FontFamily=SettingsTheme.Display;title.FontWeight=FontWeights.Bold;
        var close=Icons.Button("x",Localization.Text("Close"),ClosePresets,false,34);
        DockPanel.SetDock(close,Dock.Right);close.VerticalAlignment=VerticalAlignment.Center;
        var head=new DockPanel{Margin=new(0,0,0,6),Children={close,title}};
        var hint=UI.Caption("A click puts the preset into the draft. Apply keeps it, Cancel returns your look.",12,SettingsTheme.Quiet);
        hint.Margin=new(0,0,0,18);
        var grid=new WrapPanel();
        void Add(string caption,AppearancePack pack,bool custom)
        {
            var label=UI.Text(caption,13,SettingsTheme.Bone);label.TextTrimming=TextTrimming.CharacterEllipsis;label.TextWrapping=TextWrapping.NoWrap;label.Margin=new(2,8,2,0);
            var card=new Button{Content=new StackPanel{Width=236,Children={PresetThumbnail(pack,236,142),label}},Padding=new(6),Margin=new(0,0,14,16),
                Background=Brushes.Transparent,BorderThickness=new(0),Tag=new CornerRadius(14),Cursor=Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Left};
            AutomationProperties.SetName(card,Localization.Text("Apply appearance pack")+": "+caption);
            AutomationProperties.SetAutomationId(card,"preset-card:"+caption);
            card.Click+=(_,_)=>{AppearancePackPolicy.Apply(s,pack);Save();ClosePresets();Navigate(current);};
            var cell=new Grid{Children={card}};
            if(custom)
            {
                var remove=UI.CaptionButton("Remove appearance pack",()=>{s.AppearancePacks.Remove(pack);Save();OpenPresets();});
                remove.Content=Icons.Create("trash",13,MayFinderAppearance.Ink);remove.Width=30;remove.Height=30;remove.Padding=new(4);remove.Tag=new CornerRadius(15);
                remove.HorizontalAlignment=HorizontalAlignment.Right;remove.VerticalAlignment=VerticalAlignment.Top;remove.Margin=new(0,12,26,0);
                cell.Children.Add(remove);
            }
            grid.Children.Add(cell);
        }
        foreach(var (caption,pack) in AppearancePackPolicy.BuiltIn)Add(Localization.Text(caption),pack,false);
        foreach(var pack in s.AppearancePacks.ToArray())Add(pack.Name,pack,true);
        // Save the current look as a new preset.
        var name=UI.Input("Appearance pack name","","Appearance pack name");name.MaxLength=64;name.Width=260;
        var status=UI.Caption("",11,SettingsTheme.Quiet);status.Margin=new(12,0,0,0);status.VerticalAlignment=VerticalAlignment.Center;
        var save=UI.CaptionButton("Save current appearance pack",()=>
        {
            string text=name.Text.Trim();
            if(text.Length==0){status.Text=Localization.Text("Enter an appearance pack name.");return;}
            var same=s.AppearancePacks.FirstOrDefault(p=>p.Name.Equals(text,StringComparison.CurrentCultureIgnoreCase));
            if(same==null&&s.AppearancePacks.Count>=32){status.Text=Localization.Text("You can save up to 32 appearance packs.");return;}
            if(same!=null)s.AppearancePacks[s.AppearancePacks.IndexOf(same)]=AppearancePackPolicy.Capture(s,text);
            else s.AppearancePacks.Add(AppearancePackPolicy.Capture(s,text));
            Save();OpenPresets();
        });
        save.Margin=new(10,0,0,0);
        var saveRow=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,8,0,0),Children={name,save,status}};
        var body=new StackPanel{Margin=new(36,26,28,28),Children={head,hint,grid,saveRow}};
        presetsGallery.Child=UI.Scroll(body);
        presetsGallery.Visibility=Visibility.Visible;
        // The page's live desktop scenes are drawn above ordinary content, so hide the page itself.
        if(presetsCovered!=null)presetsCovered.Visibility=Visibility.Hidden;
        close.Focus();
    }
}
