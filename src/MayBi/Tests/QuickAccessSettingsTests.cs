using System;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal static class QuickAccessSettingsTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value){if(!value)throw new Exception("Quick access preference invariant failed.");}
        test("Function icon preferences accept only known tools and symbols",()=>
        {
            var settings=new Settings{FunctionIcons=new(){["tools-record"]="image",["tools-ocr"]="invalid",["invalid"]="screen"}};
            settings.Normalize();Assert(settings.FunctionIcons.Count==1&&FunctionIconCatalog.Resolve(settings,"tools-record","screen")=="image");
            Assert(FunctionIconCatalog.Activity(settings,"record","screen")=="image"&&FunctionIconCatalog.Resolve(settings,"tools-ocr","file-text")=="file-text");
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;restored.Normalize();Assert(restored.FunctionIcons["tools-record"]=="image");
        });
        test("Quick access suggestions skip unrelated clock, audio and system refreshes",()=>
        {
            Assert(!QuickAccessInlineHost.ContextRuntimeRelevant(RuntimeChange.Clock|RuntimeChange.Audio|RuntimeChange.System|RuntimeChange.Calendar));
            foreach(var change in new[]{RuntimeChange.Media,RuntimeChange.Countdown,RuntimeChange.Productivity,RuntimeChange.Settings,RuntimeChange.All})
                Assert(QuickAccessInlineHost.ContextRuntimeRelevant(change));
            Assert(QuickAccessInlineHost.ContextRuntimeRelevant(RuntimeChange.Clock|RuntimeChange.Countdown));
        });
        test("Quick access small captions get stronger legibility in every theme without text plates or motion",()=>
        {
            var caption=new TextBlock{FontSize=11};var originalBackground=caption.Background;
            MayBiTools.ApplyInlineSmallCaption(caption,true,false);
            Assert(caption.FontSize==12 && caption.FontWeight==FontWeights.Medium && ReferenceEquals(caption.Background,originalBackground));
            Assert(ReferenceEquals(caption.Effect,QuickAccessView.InlineSecondaryGlassInk) && QuickAccessView.InlineSecondaryGlassInk.IsFrozen);
            var simplified=new TextBlock{FontSize=11};MayBiTools.ApplyInlineSmallCaption(simplified,true,true);
            Assert(simplified.FontSize==12 && simplified.FontWeight==FontWeights.Medium && simplified.Effect==null);
            var normal=new TextBlock{FontSize=11};MayBiTools.ApplyInlineSmallCaption(normal,false,false);
            Assert(normal.FontSize==12 && normal.Effect==null && normal.FontWeight==FontWeights.Medium);
            var title=new TextBlock{FontSize=16};MayBiTools.ApplyInlineSmallCaption(title,true,false);
            Assert(title.FontSize==16 && title.Effect==null);
        });
        test("Island secondary ink remains readable on the dark and light theme surfaces",()=>
        {
            var dark=IslandCaptionInk.SecondaryColor(false,false);var light=IslandCaptionInk.SecondaryColor(true,false);
            Assert(ThemeInk.Contrast(dark,System.Windows.Media.Color.FromRgb(30,34,40))>=7);
            Assert(ThemeInk.Contrast(light,System.Windows.Media.Color.FromRgb(246,247,249))>=7);
            Assert(IslandCaptionInk.SecondaryColor(false,true).A==255);
        });
        test("Quick access scoped navigation rejects stale async callbacks and releases a picker once",()=>
        {
            bool current=true;int navigated=0,refreshed=0,restored=0,guarded=0;ToolPageNavigation? navigation=null;
            navigation=new(()=>current,_=>navigated++,()=>refreshed++,()=>new ToolPageLease(()=>{if(navigation!.IsCurrent)restored++;}));
            navigation.Navigate("tools-record");navigation.RefreshCurrent();var callback=navigation.Guard(()=>guarded++);callback();
            using(var canceled=navigation.SuspendForPicker()){}Assert(restored==1 && navigated==1 && refreshed==1 && guarded==1);
            var pending=navigation.SuspendForPicker();current=false;pending.Dispose();pending.Dispose();callback();navigation.Navigate("tools-phone");navigation.RefreshCurrent();
            Assert(restored==1 && navigated==1 && refreshed==1 && guarded==1);
            current=true;navigation.Close();callback();Assert(!navigation.IsCurrent && guarded==1);
        });
        test("Quick access keeps the tile grid and each tool's scroll position separate, ignoring stale layout callbacks",()=>
        {
            var restore=new QuickAccessScrollRestore();var grid=new ToolPageState();var tool=new ToolPageState();
            restore.Remember(grid,240);int first=restore.Begin(grid);
            // A second navigation can occur before WPF applies the first
            // restored offset. The old transient viewport must not replace it.
            restore.Remember(grid,0);Assert(grid.ScrollOffset==240);
            restore.Begin(tool);Assert(!restore.TryTake(first,grid,out _));
            restore.Remember(tool,175);int refresh=restore.Begin(tool);
            Assert(restore.TryTake(refresh,tool,out double offset)&&offset==175);
            Assert(!restore.TryTake(refresh,tool,out _));
            int back=restore.Begin(grid);Assert(restore.TryTake(back,grid,out offset)&&offset==240);
            grid.ScrollOffset=0;restore.Begin(grid);Assert(grid.ScrollOffset==0&&tool.ScrollOffset==175);
        });
        test("Quick access migration preserves existing widget order and disabled choices",()=>
        {
            var settings=JsonSerializer.Deserialize<Settings>("{\"Widgets\":[{\"Id\":\"notes\",\"Enabled\":false},{\"Id\":\"media\",\"Enabled\":true}]}")!;
            settings.Normalize();
            Assert(settings.Widgets[0].Id=="notes" && !settings.Widgets[0].Enabled && settings.Widgets[1].Id=="media");
            Assert(settings.Widgets.Last().Id==QuickAccessCatalog.PageId && settings.Widgets.Last().Enabled);
            Assert(settings.QuickAccessTiles.Count==QuickAccessCatalog.Entries.Count && settings.QuickAccessTiles.Count(tile=>tile.Enabled)==8 && settings.QuickAccessTiles.Where(tile=>tile.Enabled).Select(tile=>tile.Id).SequenceEqual(QuickAccessCatalog.DefaultEntries.Select(entry=>entry.Id)));
            settings.Widgets.Last().Enabled=false;settings.Normalize();Assert(!settings.Widgets.Single(widget=>widget.Id==QuickAccessCatalog.PageId).Enabled);
        });
        test("More tools search accepts bilingual aliases, reordered terms and ё without user data",()=>
        {
            string record=ToolSearchPolicy.Corpus("tools-record","Screen recording","Запись экрана");
            string phone=ToolSearchPolicy.Corpus("tools-phone","Phone transfer","Обмен с телефоном");
            string ocr=ToolSearchPolicy.Corpus("tools-ocr","Text from screen","Текст с экрана");
            Assert(ToolSearchPolicy.Matches(record,ToolSearchPolicy.Terms("ВИДЕО, запись")) &&
                ToolSearchPolicy.Matches(record,ToolSearchPolicy.Terms("съемка")) &&
                ToolSearchPolicy.Matches(phone,ToolSearchPolicy.Terms("файл телефон")) &&
                ToolSearchPolicy.Matches(ocr,ToolSearchPolicy.Terms("перевод текст")));
            Assert(!ToolSearchPolicy.Matches(phone,ToolSearchPolicy.Terms("видео запись")) &&
                ToolSearchPolicy.Matches(record,ToolSearchPolicy.Terms("   ")));
        });
        test("Quick access normalization preserves tile order and empty selection",()=>
        {
            var settings=new Settings();settings.QuickAccessTiles.Reverse();foreach(var tile in settings.QuickAccessTiles)tile.Enabled=false;
            var order=settings.QuickAccessTiles.Select(tile=>tile.Id).ToArray();
            settings.QuickAccessTiles.Add(new(){Id=order[0],Enabled=true});settings.QuickAccessTiles.Add(new(){Id="unknown"});settings.Normalize();settings.Normalize();
            Assert(settings.QuickAccessTiles.Select(tile=>tile.Id).SequenceEqual(order) && settings.QuickAccessTiles.All(tile=>!tile.Enabled));
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;restored.Normalize();
            Assert(restored.QuickAccessTiles.Select(tile=>tile.Id).SequenceEqual(order) && restored.QuickAccessTiles.All(tile=>!tile.Enabled));
        });
        test("Quick access profiles and defaults carry independent tile preferences",()=>
        {
            var source=FactoryDefaults.Create();source.QuickAccessTiles.Reverse();source.QuickAccessTiles[0].Enabled=false;
            var target=new Settings();CustomizationProfile.Import(CustomizationProfile.Export(source),target);
            Assert(target.QuickAccessTiles.Select(tile=>tile.Id).SequenceEqual(source.QuickAccessTiles.Select(tile=>tile.Id)) && !target.QuickAccessTiles[0].Enabled);
            Assert(FactoryDefaults.Create().QuickAccessTiles.Where(tile=>tile.Enabled).Select(tile=>tile.Id).SequenceEqual(QuickAccessCatalog.DefaultEntries.Select(entry=>entry.Id)));
            Assert(PreferenceReset.Categories["Content"].Contains(nameof(Settings.QuickAccessTiles)));
            foreach(var tile in QuickAccessCatalog.Entries.Where(tile=>tile.Id!="tools"))
                Assert(MayBiTools.Entries.Any(tool=>tool.Id==tile.Route && tool.Title==tile.Title && tool.Icon==tile.Icon));
            Assert(SettingsWindow.AuditSections("Content").Contains("Quick access tiles") && SettingsScene.Sections.Contains("Quick access tiles"));
        });
    }
}
