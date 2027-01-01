using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Controls;

namespace MayBi;

internal static class RussianLocalizationTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        // A merge once took an older catalog whole and half of the interface turned English with every check green.
        test("Russian catalog keeps its translations",()=>Assert(Localization.Russian.Count>=13850,"Russian captions were lost: "+Localization.Russian.Count));
        test("Russian catalog covers base captions and preserves format arguments",()=>
        {
            foreach(string key in LocalizationCatalog.English.Keys)
            {
                Assert(Localization.Russian.TryGetValue(key,out var value) && !string.IsNullOrWhiteSpace(value),"Russian caption missing: "+key);
                var original=Regex.Matches(key,@"\{[^{}]+\}").Select(m=>m.Value).OrderBy(x=>x);
                var translated=Regex.Matches(value!,@"\{[^{}]+\}").Select(m=>m.Value).OrderBy(x=>x);
                Assert(original.SequenceEqual(translated),"Russian placeholders differ: "+key);
            }
        });
        test("Russian Settings names keep their search aliases and leave shared captions intact",()=>
        {
            try
            {
                Localization.Configure(new Settings{UiLanguage="ru"});
                var index=SettingsWindow.AuditSearchIndex();
                string Title(string id)=>Localization.Text(SettingsWindow.AuditCategories.Single(c=>c.Id==id).Title);
                string Group(string id)=>Localization.Text(SettingsWindow.SidebarGroupLabel(id)!);
                Assert(Title("Home")=="Главная","Wrong Settings home caption.");
                Assert(Title("AI")=="May Ai" && Group("AI")=="May Ai","May Ai was translated.");
                Assert(Group("Colors")=="Оформление" && Localization.Text("Appearance")=="Внешний вид","Appearance captions were mixed.");
                Assert(Group("WindowsIntegration")=="Windows" && Localization.Text("Windows")=="Окна","Windows captions were mixed.");
                foreach(var (id,alias) in new[]{("Home","Начните здесь"),("Colors","Внешний вид"),("Colors","Оформление"),("AI","ИИ-помощник"),("WindowsIntegration","Окна")})
                    Assert(index.Any(i=>i.Category==id && i.Section=="" && i.Control=="" && i.Keywords.Contains(alias,StringComparison.OrdinalIgnoreCase)),
                        "Missing Settings search term: "+alias);
                Localization.Configure(new Settings{UiLanguage="en"});
                Assert(Title("Home")=="Start here" && Group("Colors")=="Appearance" && Group("WindowsIntegration")=="Windows","English Settings captions changed.");
            }
            finally{Localization.Configure(new Settings());}
        });
        test("Russian formatted-caption matchers are allocated only for their own prefix",()=>
        {
            var first=new Localization.RussianCaptionPattern("Available: {0}","Доступно: {0}");
            var second=new Localization.RussianCaptionPattern("Memory: {0}/{1} GB","Память: {1} и {0} ГБ");
            Assert(!first.MatcherCreated&&!second.MatcherCreated,"Unused patterns constructed regex objects.");
            Assert(first.Translate("Unrelated")==null && !first.MatcherCreated,"An unrelated caption constructed a regex.");
            Assert(second.Translate("Memory: 12/32 GB")=="Память: 32 и 12 ГБ","Formatted caption placeholders were lost or reordered.");
            Assert(second.MatcherCreated&&!first.MatcherCreated,"One caption initialized an unrelated regex.");
            Assert(second.Translate("Memory: 12/32 MB")==null,"A mismatched suffix was translated.");
            Assert(second.Translate("Memory: 4/8 GB")=="Память: 8 и 4 ГБ","Repeated matching did not preserve current arguments.");
        });
        test("Russian language preserves user text and stored option identities",()=>
        {
            try
            {
                Localization.Configure(new Settings{UiLanguage="ru"});
                Assert(Localization.Text("Settings")=="Настройки","Russian language was not selected.");
                Assert(UI.Text("Settings").Text=="Settings","User text was translated.");
                var choices=new ComboBox{ItemsSource=new[]{"On","Off"},ItemTemplate=Localization.OptionTemplate,SelectedIndex=0};
                Assert((string)choices.SelectedItem=="On","Translation changed a stored option ID.");
                var template=Localization.OptionTemplate;template.Seal();var label=(TextBlock)template.LoadContent();
                var converter=label.GetBindingExpression(TextBlock.TextProperty)!.ParentBinding.Converter;
                Assert((string)converter.Convert("On",typeof(string),null!,System.Globalization.CultureInfo.InvariantCulture)=="Вкл.","Option caption was not translated.");
            }
            finally{Localization.Configure(new Settings());}
        });
        test("Weather conditions localize visible and accessible captions while English keys remain unchanged",()=>
        {
            var examples=new[]{(3,"Cloudy","Пасмурно"),(45,"Foggy","Туман"),(51,"Drizzle","Морось"),(61,"Rain","Дождь"),(71,"Snow","Снег"),(80,"Rain showers","Ливень"),(95,"Thunderstorms","Гроза")};
            try
            {
                Localization.Configure(new Settings{UiLanguage="ru"});
                foreach(var (code,english,russian) in examples)
                {
                    string condition=WeatherService.Condition(code);
                    Assert(condition==russian,"Weather condition stayed untranslated: "+english);
                    Assert(Localization.Text(condition)==russian && UI.Caption(condition).Text==russian,"An already localized weather caption changed when passed through a caption API.");
                    var button=UI.Button(condition,()=>{});
                    Assert(System.Windows.Automation.AutomationProperties.GetName(button)==russian,"The accessible condition name did not follow the visible caption.");
                }
                Localization.Configure(new Settings{UiLanguage="en"});
                foreach(var (code,english,_) in examples)Assert(WeatherService.Condition(code)==english,"English weather condition changed: "+english);
            }
            finally{Localization.Configure(new Settings());}
        });
        test("Removed GPT transports and browser assemblies are absent",()=>
        {
            var assembly=typeof(App).Assembly;
            foreach(string type in new[]{"CodexChatWindow","CodexStreamChat","DesktopChatBridge","DesktopPetVoice","ChatGptWindow"})
                Assert(assembly.GetType("MayBi."+type)==null,"Removed GPT type remains: "+type);
            // The page of the quick setup is the one place with an embedded browser. It reaches no site.
            const System.Reflection.BindingFlags own=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic;
            var browsers=assembly.GetTypes().Where(type=>type.GetFields(own).Any(field=>field.FieldType.FullName?.StartsWith("Microsoft.Web.WebView2",StringComparison.Ordinal)==true)).Select(Outer).Distinct().ToArray();
            static string Outer(Type type)=>type.DeclaringType is {} holder?Outer(holder):type.Name;
            Assert(browsers.All(name=>name=="SetupScene"),"Embedded browser outside the quick setup: "+string.Join(", ",browsers));
        });
    }
}
