using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace MayBi;
public sealed partial class SettingsWindow
{
    private void ModeFeaturesSettings()
    {
        page.Children.Add(Section("Profiles and local rules",ToolSettingsHost(
            MayBiTools.ModeFeatureEntries.Where(e=>e.Id is "tools-profiles" or "tools-rules").ToArray())));
    }
    // Feature-specific settings live beside their primary controls. Avoid
    // creating tool pages (and their live subscriptions) until explicitly opened.
    private Expander LazyToolSettings(string route)
    {
        var entry=MayBiTools.ModeFeatureEntries.Single(item=>item.Id==route);
        var expander=new Expander{Header=Localization.Text(entry.Title),Margin=new(0,8,0,3)};
        UI.LocalizedName(expander,entry.Title);
        void Open()
        {
            if(expander.IsExpanded && expander.Content==null)
                expander.Content=ToolSettingsHost([entry]);
        }
        expander.Expanded+=(_,e)=>{if(ReferenceEquals(e.OriginalSource,expander))Open();};
        expander.Collapsed+=(_,e)=>{if(ReferenceEquals(e.OriginalSource,expander))expander.Content=null;};
        expander.Loaded+=(_,_)=>Open();
        expander.Unloaded+=(_,_)=>expander.Content=null;
        return expander;
    }
    // The same service-backed tool forms are embedded in Settings rather than
    // opening a second floating menu. Their navigation context dies with the host.
    private FrameworkElement ToolSettingsHost((string Id,string Title,string Icon)[] entries)
    {
        var root=new StackPanel();var chooser=new ComboBox();
        foreach(var entry in entries)
        {
            var option=new ComboBoxItem{Content=Localization.Text(entry.Title),Tag=entry.Id};
            System.Windows.Automation.AutomationProperties.SetAutomationId(option,"SettingsFeatureOption:"+entry.Id);
            System.Windows.Automation.AutomationProperties.SetName(option,Localization.Text(entry.Title));
            chooser.Items.Add(option);
        }
        chooser.SelectedIndex=0;
        UI.LocalizedName(chooser,"Choose a feature");if(entries.Length>1)root.Children.Add(chooser);
        var host=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};root.Children.Add(host);
        ToolPageNavigation? context=null;string route=entries[0].Id;
        void Render()
        {
            context?.Close();ToolPageNavigation? next=null;
            next=new(()=>ReferenceEquals(context,next) && root.IsLoaded,id=>{if(entries.Any(e=>e.Id==id)){route=id;Render();}},Render,()=>new ToolPageLease(()=>{}));
            context=next;
            var tool=app.Tools.Page(route,next,settingsPresentation:true,draft:Draft,stage:Save);
            System.Windows.Automation.AutomationProperties.SetAutomationId(tool,"settings-tool-page:"+route);
            CompactSettingRows(tool);
            // Loose notes of a tool page read as quiet help under the rows, starting where row names start.
            if(tool is StackPanel notes)
                foreach(var note in notes.Children.OfType<TextBlock>().Where(text=>text.FontWeight<=FontWeights.Normal&&text.FontSize<=13.5))
                {note.FontSize=12;note.Foreground=SettingsTheme.Quiet;}
            InsetLooseNotes(tool);
            var previewSection=new Border{Tag=route,Child=tool};
            host.Content=previewSection;
            previewSection.Loaded+=(_,_)=>
            {
                if(!ReferenceEquals(host.Content,previewSection))return;
                AttachPrecisePreviews([previewSection],reset:false);
                if(UsesDesktopPreviewRail(current)&&sectionDefaultPreview.TryGetValue(route,out var select))select();
            };
            MayFinderAppearance.Apply(host);
            // Switches keep the settings window's own on and off colors, like every other row (template v3).
            if(!Accessibility.HighContrast)foreach(string key in new[]{"CheckedFill","CheckedText","SwitchKnob","TrackFill"}){host.Resources.Remove(key);tool.Resources.Remove(key);}
        }
        chooser.SelectionChanged+=(_,_)=>{if(chooser.SelectedIndex>=0){route=entries[chooser.SelectedIndex].Id;Render();}};
        root.Unloaded+=(_,_)=>context?.Close();Render();return root;
    }
}
