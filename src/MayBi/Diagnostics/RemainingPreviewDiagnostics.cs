using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace MayBi;

internal static class RemainingPreviewDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Preview coverage requires isolated diagnostics.");
        app.Settings.UiLanguage="ru";
        app.Settings.SettingsShowAll=true;
        app.Settings.ReduceMotion=true;
        // Optional: render with a given pet (--preview-pet=Spark) and only some pages (--preview-category=AI,Audio).
        var arguments=Environment.GetCommandLineArgs();
        if(Array.Find(arguments,a=>a.StartsWith("--preview-pet=",StringComparison.Ordinal)) is {} pet)app.Settings.SelectPetCharacter(pet["--preview-pet=".Length..]);
        var only=Array.Find(arguments,a=>a.StartsWith("--preview-category=",StringComparison.Ordinal))?["--preview-category=".Length..].Split(',');
        Localization.Configure(app.Settings);
        ToolSettingsPreviewTests.Run((name,test)=>
        {
            try{test();check(name,true);}
            catch(Exception exception){check(name+": "+exception.Message,false);}
        });
        var inventory=new List<object>();
        // The ordinary diagnostic app intentionally has no wallpaper controller.
        // Provide the real page with a fake desktop; no Windows wallpaper API runs.
        using var wallpaper=new WallpaperController(app.Settings,app.Store.Log,new WallpaperTests.FakeDesktop(),
            new WallpaperEngineClient(_=>{},_=>false));
        string baseline=JsonSerializer.Serialize(app.Settings);
        var window=new SettingsWindow(app){Width=1340,Height=900};
        window.UseWallpaperDiagnostics(wallpaper);
        try
        {
            window.Show();
            foreach(var category in SettingsWindow.AuditCategories.Where(c=>c.Id is not ("Home" or "Appearance" or "Ambience" or "Motion" or "Layout" or "MayDock" or "MayStage" or "MayFinder" or "StartMenu")&&(only==null||only.Contains(c.Id))))
            {
                window.OpenCategory(category.Id);
                await Task.Delay(90);
                // Lazy tool forms are materialized by expanding their actual owner.
                for(int depth=0;depth<3;depth++)
                {
                    foreach(var expander in Diagnostics.Descendants(window).OfType<Expander>().Where(e=>UI.Identity(e).StartsWith("section:")||e.Header is string).ToArray())
                        expander.IsExpanded=true;
                    await Task.Delay(35);
                }
                var selectors=Diagnostics.LogicalDescendants(window).OfType<Button>().Where(b=>
                    UI.Identity(b).StartsWith("preview:")||UI.Identity(b).StartsWith("general-preview:")||UI.Identity(b).StartsWith("illustrated-preview:")).ToArray();
                check(category.Id+" has a contextual preview selector",selectors.Length>0);
                var scene=typeof(SettingsWindow).GetField("appearancePreviewBody",BindingFlags.Instance|BindingFlags.NonPublic)!;
                foreach(var selector in selectors)
                {
                    for(DependencyObject? node=selector;node!=null;node=LogicalTreeHelper.GetParent(node))
                        if(node is Expander owner)owner.IsExpanded=true;
                    selector.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Task.Delay(45);
                    var body=(Border)scene.GetValue(window)!;
                    bool effect=body.Child is FrameworkElement&&body.Child is not SettingEffectPreview.Sample {HasVisualEffect:false};
                    check(category.Id+" / "+UI.Identity(selector)+" renders its selected effect",effect);
                    inventory.Add(new{Category=category.Id,Selector=UI.Identity(selector),Scene=body.Child?.GetType().Name,Effect=effect});
                    // One picture per setting, so weak or generic previews can be reviewed side by side.
                    if(Environment.GetCommandLineArgs().Contains("--preview-gallery")&&body.ActualWidth>0)
                    {
                        string file=string.Concat((category.Id+"__"+UI.Identity(selector)).Select(c=>char.IsLetterOrDigit(c)||c is '_' or '-'?c:'_'));
                        Directory.CreateDirectory(Path.Combine(directory,"previews"));
                        StartVisualDiagnostics.Save(body,Path.Combine(directory,"previews",file+".png"));
                    }
                }
                // Select an ordinary persisted editor, without invoking an action.
                var edit=Diagnostics.Descendants(window).OfType<CheckBox>().FirstOrDefault(t=>t.IsVisible&&t.IsEnabled&&
                    !UI.Identity(t).Contains("Show all",StringComparison.OrdinalIgnoreCase));
                if(edit!=null)
                {
                    edit.IsChecked=edit.IsChecked!=true;
                    edit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Task.Delay(75);
                    check(category.Id+" does not change saved profile while editing",JsonSerializer.Serialize(app.Settings)==baseline);
                }
                // Capture a visible, selected editor rather than a collapsed
                // disclosure's template ToggleButton or the last hidden row.
                var visible=selectors.FirstOrDefault(b=>b.IsVisible)??selectors.FirstOrDefault();
                if(visible!=null)
                {
                    for(DependencyObject? node=visible;node!=null;node=LogicalTreeHelper.GetParent(node))
                        if(node is Expander owner)owner.IsExpanded=true;
                    visible.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    visible.BringIntoView();
                    await Task.Delay(70);
                }
                StartVisualDiagnostics.Save(window,Path.Combine(directory,category.Id+"-preview.png"));
                var discard=Diagnostics.Descendants(window).OfType<Button>().FirstOrDefault(b=>UI.Identity(b)=="Discard changes");
                if(discard?.IsEnabled==true)discard.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(40);
            }
            check("Browsing every remaining preview preserves the saved profile",JsonSerializer.Serialize(app.Settings)==baseline);
        }
        finally
        {
            window.Close();
            File.WriteAllText(Path.Combine(directory,"preview-inventory.json"),JsonSerializer.Serialize(inventory,new JsonSerializerOptions{WriteIndented=true}));
        }
    }
}
