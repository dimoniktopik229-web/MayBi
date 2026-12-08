using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace MayBi;

// "All presets": the person's own saved settings presets over the settings page. A click puts a
// preset into the draft (Apply or Cancel at the bottom still decide), and the current settings can be saved.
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

    private void OpenPresets(bool focusSave=false)
    {
        if(presetsGallery==null)return;
        var library=LoadPresets();
        var title=UI.Text(Localization.Text("All presets"),28,SettingsTheme.Bone);
        title.FontFamily=SettingsTheme.Display;title.FontWeight=FontWeights.Bold;
        var close=Icons.Button("x",Localization.Text("Close"),ClosePresets,false,34);
        DockPanel.SetDock(close,Dock.Right);close.VerticalAlignment=VerticalAlignment.Center;
        var head=new DockPanel{Margin=new(0,0,0,6),Children={close,title}};
        var hint=UI.Caption("A preset keeps all your MayBi settings. A click puts it into the draft: Apply keeps it, Cancel returns your settings.",12,SettingsTheme.Quiet);
        hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new(0,0,0,18);
        // Save the current settings first, so the field is the first thing on the page.
        var name=UI.Input("Preset name","","Preset name");name.MaxLength=48;name.Width=280;
        var status=UI.Caption("",11,SettingsTheme.Quiet);status.Margin=new(12,0,0,0);status.VerticalAlignment=VerticalAlignment.Center;
        void SaveCurrent()
        {
            var fresh=LoadPresets();
            if(name.Text.Trim().Length==0){status.Text=Localization.Text("Enter a preset name.");return;}
            if(!SettingsPresetPolicy.Save(fresh,name.Text,Draft,DateTime.UtcNow)){status.Text=Localization.Text("You can save up to 24 presets.");return;}
            StorePresets(fresh);OpenPresets();
        }
        var save=UI.CaptionButton("Save current as preset",SaveCurrent,true);
        save.Margin=new(10,0,0,0);
        name.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){SaveCurrent();e.Handled=true;}};
        var saveRow=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,0,0,22),Children={name,save,status}};
        var grid=new WrapPanel();
        foreach(var preset in library.Presets)
        {
            var chosen=preset;
            var label=UI.Text(preset.Name,15,SettingsTheme.Bone);label.TextTrimming=TextTrimming.CharacterEllipsis;
            var when=UI.Caption(preset.Saved.ToLocalTime().ToString("d MMMM yyyy, HH:mm",Localization.DisplayCulture),11,SettingsTheme.Quiet);when.Margin=new(0,4,0,0);
            // The card shows the preset itself: its island and dock on a desktop, and what it would change.
            var stored=SettingsPresetPolicy.Read(preset.Snapshot);
            FrameworkElement picture;
            if(stored!=null&&!Accessibility.HighContrast)
            {
                var desk=new StudioDesktop(false,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter,new Size(244,128));
                desk.Paint(stored);
                picture=new Border{Width=244,Height=128,CornerRadius=new(11),ClipToBounds=true,Child=desk,Margin=new(0,0,0,12)};
                picture.SizeChanged+=(_,_)=>picture.Clip=new RectangleGeometry(new Rect(picture.RenderSize),11,11);
            }
            else
            {
                picture=new Border{Width=40,Height=40,CornerRadius=new(12),Background=SettingsTheme.LimeWash,Margin=new(0,0,0,14),HorizontalAlignment=HorizontalAlignment.Left,
                    Child=Icons.Create("layers",19,SettingsTheme.Lime)};
                ((FrameworkElement)((Border)picture).Child).HorizontalAlignment=HorizontalAlignment.Center;((FrameworkElement)((Border)picture).Child).VerticalAlignment=VerticalAlignment.Center;
            }
            var areas=new WrapPanel{Margin=new(0,10,0,0)};
            var changes=stored==null?[]:SettingsPresetPolicy.Changes(stored,Draft);
            if(changes.Count==0)areas.Children.Add(UI.Caption("Same as your current settings",11,SettingsTheme.Quiet));
            foreach(var area in changes.Take(5))
                areas.Children.Add(new Border{CornerRadius=new(9),Padding=new(8,2,8,3),Margin=new(0,0,5,5),Background=SettingsTheme.LimeWash,
                    Child=UI.Caption(area,10.5,SettingsTheme.Bone)});
            if(changes.Count>5)areas.Children.Add(UI.Caption("+"+(changes.Count-5),10.5,SettingsTheme.Quiet));
            var card=new Button{Content=new StackPanel{Width=244,Children={picture,label,when,areas}},Padding=new(14,14,14,12),Margin=new(0,0,14,14),
                Background=SettingsTheme.Card,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),Tag=new CornerRadius(16),Cursor=Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Left};
            AutomationProperties.SetName(card,Localization.Text("Apply preset")+": "+preset.Name);
            AutomationProperties.SetAutomationId(card,"preset-card:"+preset.Name);
            card.Click+=(_,_)=>{ClosePresets();ApplySettingsPreset(chosen);};
            var remove=UI.CaptionButton("Remove preset",()=>{var fresh=LoadPresets();fresh.Presets.RemoveAll(p=>p.Name==chosen.Name);StorePresets(fresh);OpenPresets();});
            remove.Content=Icons.Create("trash",13,MayFinderAppearance.Ink);remove.Width=30;remove.Height=30;remove.Padding=new(4);remove.Tag=new CornerRadius(15);
            remove.HorizontalAlignment=HorizontalAlignment.Right;remove.VerticalAlignment=VerticalAlignment.Top;remove.Margin=new(0,20,34,0);
            grid.Children.Add(new Grid{Children={card,remove}});
        }
        FrameworkElement list=grid;
        if(library.Presets.Count==0)
        {
            var empty=UI.Caption("No presets yet. Give your current settings a name above to keep them.",13,SettingsTheme.Quiet);
            empty.Margin=new(2,6,0,0);list=empty;
        }
        var body=new StackPanel{Margin=new(36,26,28,28),Children={head,hint,saveRow,list}};
        if(library.Before!=null)
        {
            var back=UI.CaptionButton("Back to before",()=>{ClosePresets();RestoreBeforePreset();});
            back.HorizontalAlignment=HorizontalAlignment.Left;back.Margin=new(0,12,0,0);
            body.Children.Add(back);
        }
        presetsGallery.Child=UI.Scroll(body);
        presetsGallery.Visibility=Visibility.Visible;
        // The page's live desktop scenes are drawn above ordinary content, so hide the page itself.
        if(presetsCovered!=null)presetsCovered.Visibility=Visibility.Hidden;
        if(focusSave)Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,new Action(()=>{name.Focus();Keyboard.Focus(name);}));
        else close.Focus();
    }
}
