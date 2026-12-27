using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Renders the game mode part of Settings in Russian with a synthetic running session and a
// synthetic finished session, so the page can be compared with its approved mockup.
// Nothing here touches the real Windows settings: no game mode runtime exists in diagnostics.
internal static class GameModeDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        island.Hide();
        var s=app.Settings;
        s.UiLanguage="ru";s.SettingsMaterial="Solid";s.MayFinderStyle="Dark";s.ReduceMotion=true;
        s.GameBoostEnabled=true;s.GameBoostCloseApps=true;s.GameBoostApps=["Discord"];s.GameBoostGames=["eldenring"];
        Localization.Configure(s);app.ChangeSettings();
        var started=DateTimeOffset.Now.AddMinutes(-42);
        var running=new GameBoostSession("Assassin's Creed Mirage","Ubisoft library",started,null,7,["Pausing search indexing needs administrator rights."]);
        var finished=running with{Ended=DateTimeOffset.Now,Changes=7};
        check("Game mode summary names the game, the time and what was put back",
            GameBoostRuntime.Summary(finished).StartsWith("Assassin's Creed Mirage · 42 мин · вернул изменений: 7",StringComparison.Ordinal));
        check("Game mode explains how a game was recognised in Russian",Localization.Text(GameBoostRuntime.Explain("Ubisoft library"))=="Узнал по библиотеке Ubisoft");

        var window=new SettingsWindow(app){Width=1200,Height=820,ShowActivated=false};
        window.UseGameBoostDiagnostics(running);
        window.Show();await Task.Delay(300);
        var preview=typeof(SettingsWindow).GetMethod("ShowIllustratedPreview",BindingFlags.Instance|BindingFlags.NonPublic)!;
        async Task Shoot(string row,string name)
        {
            window.OpenCategory("Performance");window.ShowPerformanceTab(1);await Task.Delay(200);window.UpdateLayout();
            preview.Invoke(window,new object[]{row});await Task.Delay(400);window.UpdateLayout();
            Save(window,Path.Combine(directory,name));
        }
        async Task ShootRows(string name)
        {
            if(Diagnostics.LogicalDescendants(window).OfType<FrameworkElement>().FirstOrDefault(e=>AutomationProperties.GetAutomationId(e)=="game-boost-add-never") is not {} never)return;
            foreach(var expander in Diagnostics.LogicalDescendants(window).OfType<System.Windows.Controls.Expander>().Where(x=>Diagnostics.LogicalDescendants(x).Contains(never)))expander.IsExpanded=true;
            await Task.Delay(300);window.UpdateLayout();
            never.BringIntoView();await Task.Delay(300);window.UpdateLayout();
            Save(window,Path.Combine(directory,name));
        }
        await Shoot("boost","game-mode-running.png");
        await ShootRows("game-mode-rows.png");
        check("Running session shows in the game mode preview",Diagnostics.Descendants(window).OfType<System.Windows.Controls.TextBlock>().Any(t=>t.Text=="Сейчас работает"));
        window.UseGameBoostDiagnostics(finished);
        await Shoot("boostNever","game-mode-last-session.png");
        check("Finished session shows what was put back",Diagnostics.Descendants(window).OfType<System.Windows.Controls.TextBlock>().Any(t=>t.Text=="Последняя игра"));
        check("Never start for list is on the page",Diagnostics.Descendants(window).Concat(Diagnostics.LogicalDescendants(window)).OfType<FrameworkElement>().Any(e=>AutomationProperties.GetAutomationId(e)=="game-boost-add-never"));
        File.WriteAllText(Path.Combine(directory,"game-mode-notice.txt"),Localization.Text("Game mode is off")+"\n"+GameBoostRuntime.Summary(finished));
        window.Close();
    }

    private static void Save(Window window,string path)
    {
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth),(int)Math.Ceiling(window.ActualHeight),96,96,PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file=File.Create(path);encoder.Save(file);
    }
}
