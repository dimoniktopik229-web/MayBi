using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
namespace MayBi;

public sealed partial class SettingsWindow
{
    private Action? paintModeBar;

    // Top bar: how MayBi behaves right now (normal or gaming) and a quick preset picker.
    // The essentials / all settings switch sits at the foot of the sidebar.
    private FrameworkElement ModeBar()
    {
        var modes=Segmented("PC mode",["Normal","Gaming"],GamingMode?1:0,index=>SetGamingMode(index==1));
        modes.Host.ToolTip=Localization.Text("Gaming: economy mode and hiding over fullscreen games. Normal: full glass and motion.");
        paintModeBar=()=>modes.Select(GamingMode?1:0);
        var preset=UI.CaptionButton("Preset",()=>{});
        preset.Content=new StackPanel{Orientation=Orientation.Horizontal,Children=
        {
            UI.Caption("Preset",12,SettingsTheme.Bone),
            new TextBlock{Text="⌄",FontSize=11,Margin=new(7,-3,0,0),Foreground=SettingsTheme.Quiet,VerticalAlignment=VerticalAlignment.Center}
        }};
        preset.Padding=new(12,5,10,6);preset.MinHeight=32;preset.Margin=new(8,0,0,0);preset.Tag=new CornerRadius(12);
        preset.Click+=(_,_)=>{var menu=PresetMenu();menu.PlacementTarget=preset;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;};
        AutomationProperties.SetAutomationId(preset,"top-preset-menu");
        var bar=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(12,0,0,0),VerticalAlignment=VerticalAlignment.Center,Children={modes.Host,preset}};
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(bar,true);
        Grid.SetColumn(bar,3);
        return bar;
    }

    private bool GamingMode=>Draft.EcoMode&&Draft.HideFullscreen;

    private void SetGamingMode(bool gaming)
    {
        if(gaming==GamingMode)return;
        Draft.EcoMode=gaming;
        if(gaming)Draft.HideFullscreen=true;
        Save();Navigate(current);
    }

    private ContextMenu PresetMenu()
    {
        var menu=new ContextMenu();
        foreach(var (caption,pack) in AppearancePackPolicy.BuiltIn)menu.Items.Add(PresetItem(Localization.Text(caption),pack));
        if(Draft.AppearancePacks.Count>0)
        {
            menu.Items.Add(new Separator());
            foreach(var pack in Draft.AppearancePacks.ToArray())menu.Items.Add(PresetItem(pack.Name,pack));
        }
        menu.Items.Add(new Separator());
        var all=new MenuItem{Header=Localization.Text("All presets…")};
        all.Click+=(_,_)=>OpenPresets();
        menu.Items.Add(all);
        return menu;
    }

    private MenuItem PresetItem(string caption,AppearancePack pack)
    {
        var item=new MenuItem{Header=caption,Icon=PresetSwatch(pack,18)};
        item.Click+=(_,_)=>{AppearancePackPolicy.Apply(Draft,pack);Save();Navigate(current);};
        return item;
    }

    private void OpenPresets()
    {
        Navigate("Appearance");
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>
        {
            ExpandSettingSection("Appearance packs");
            SettingTree(page).OfType<Border>().FirstOrDefault(section=>Equals(section.Tag,"Appearance packs"))?.BringIntoView();
        });
    }

    private void RefreshModeMenu()=>paintModeBar?.Invoke();

    // A small pill of mutually exclusive choices; the chosen one is filled.
    private static (Border Host,Action<int> Select) Segmented(string name,string[] labels,int selected,Action<int> chosen)
    {
        var row=new UniformGrid{Rows=1,Columns=labels.Length};
        var buttons=new List<Button>();
        void Paint(int at)
        {
            for(int i=0;i<buttons.Count;i++)
            {
                bool on=i==at;
                buttons[i].Background=on?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Line):Brushes.Transparent;
                if(buttons[i].Content is TextBlock text)text.Foreground=on?(Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.Bone):SettingsTheme.Quiet;
                AutomationProperties.SetItemStatus(buttons[i],on?Localization.Text("Selected"):"");
            }
        }
        for(int i=0;i<labels.Length;i++)
        {
            int index=i;
            var button=UI.CaptionButton(labels[i],()=>{Paint(index);chosen(index);});
            var text=UI.Caption(labels[i],12,SettingsTheme.Quiet);MayFinderAppearance.Preserve(text);
            button.Content=text;button.BorderThickness=new(0);button.Padding=new(12,4,12,5);button.MinHeight=26;button.Tag=new CornerRadius(10);
            MayFinderAppearance.Preserve(button);
            buttons.Add(button);row.Children.Add(button);
        }
        var host=new Border{Child=row,CornerRadius=new(13),Padding=new(2),BorderThickness=new(.7),
            BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Line,VerticalAlignment=VerticalAlignment.Center};
        UI.LocalizedName(host,name);
        Paint(selected);
        return (host,Paint);
    }
}
