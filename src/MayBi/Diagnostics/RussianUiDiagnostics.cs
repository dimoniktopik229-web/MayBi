using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal static class RussianUiDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        check("Russian language configured",Localization.Language=="ru");
        app.Settings.SettingsShowAll=true;
        var window=new SettingsWindow(app){ShowActivated=false};
        try
        {
            window.Show();await Task.Delay(100);
            var categories=(SettingsCategory[])typeof(SettingsWindow).GetField("SettingsCategories",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;
            var navigate=typeof(SettingsWindow).GetMethod("Navigate",BindingFlags.Instance|BindingFlags.NonPublic)!;
            var audit=new System.Collections.Generic.Dictionary<string,string[]>();
            foreach(var category in categories)
            {
                navigate.Invoke(window,new object[]{category.Id});await Task.Delay(40);window.UpdateLayout();
                audit[category.Id]=Diagnostics.Descendants(window).OfType<TextBlock>().Where(t=>t.IsVisible && t.Text.Length>2 && Regex.IsMatch(t.Text,"[A-Za-z]{3}") && !Regex.IsMatch(t.Text,"[А-Яа-яЁё]"))
                    .Select(t=>t.Text).Distinct().ToArray();
                check("Russian settings renders "+category.Id,true);
            }
            navigate.Invoke(window,new object[]{"Application"});await Task.Delay(60);
            check("Russian language choice available",Diagnostics.Descendants(window).OfType<ComboBox>().Any(c=>c.Items.Cast<object>().Any(i=>i?.ToString()=="Русский")));
            var language=Diagnostics.Descendants(window).OfType<ComboBox>().Single(c=>UI.Identity(c)=="Interface language");
            var save=Diagnostics.Descendants(window).OfType<Button>().Single(c=>UI.Identity(c)=="Save language and accessibility");
            language.SelectedIndex=1;save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("English language selection persists",app.Store.Load<Settings>("settings").UiLanguage=="en");
            language.SelectedIndex=0;save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Russian language selection persists",app.Store.Load<Settings>("settings").UiLanguage=="ru");
            File.WriteAllText(Path.Combine(directory,"russian-caption-audit.json"),JsonSerializer.Serialize(audit,new JsonSerializerOptions{WriteIndented=true}));
        }
        finally{window.Close();}
    }
}
