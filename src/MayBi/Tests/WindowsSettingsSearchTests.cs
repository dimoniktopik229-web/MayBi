using System;
using System.Linq;
using System.Xml.Linq;

namespace MayBi;

internal static class WindowsSettingsSearchTests
{
    private static XElement Page(string id,string policies,string title,string words,string? group=null)=>new("SearchableContent",new XElement("Filename","AAA_"+id+group),
        new XElement("SettingIdentity",new XElement("SettingPaths",new XElement("Path",new XElement("PageID",id),group==null?null:new XElement("GroupID",group),new XElement("PolicyIds",policies)))),
        new XElement("SettingInformation",new XElement("Description",title),new XElement("HighKeywords",words)));
    private static XElement Panel(string link,string title,string words,string? condition=null,string? group=null)=>new("SearchableContent",new XElement("Filename","Classic"),
        new XElement("ApplicationInformation",new XElement("DeepLink",link)),new XElement("SettingIdentity",new XElement("PageID","{1}"),group==null?null:new XElement("GroupID",group),condition==null?null:new XElement("Condition",condition)),
        new XElement("SettingInformation",new XElement("Description",title),new XElement("Keywords",words)));
    private static readonly XDocument source=new(new XElement("PCSettings",
        Page("Devices","bluetooth;connecteddevices","Bluetooth и другие устройства","блютуз;наушники"),
        Page("Air","proximity;network-airplanemode","Режим «в самолёте»","bluetooth;wifi"),
        Page("Display","display;display-advanced","Дисплей","экран;яркость"),Page("Display","display","Ночной свет","сон;тёплый экран","Night"),
        Page("Power","energyrecommendations;powersleep;presence","Питание","сон"),Page("Wifi","network-wifi;wifi-provisioning","Wi-Fi","сеть"),
        Page("Lens","privacy-holographic-environment","Шлем",""),Page("Empty","about","",""),
        Panel(@"Microsoft.PowerOptions\pagePlanSettings","Изменение схемы электропитания","питание"),Panel(@"%windir%\system32\OptionalFeatures.exe","Компоненты Windows","",@"shcond://v1#IsServer;1"),
        Panel(@"%windir%\system32\msdt.exe -id Audio","Устранение неполадок",""),Panel("Microsoft.Fonts","Шрифты","",null,"(filtered)"),Panel("calc.exe","Чужая программа",""),
        Panel(@"%windir%\system32\rundll32.exe sysdm.cpl,EditEnvironmentVariables","Переменные среды","path",@"shcond://v1#RegvalExists;0;Regkey;HKEY_LOCAL_MACHINE\Fixture;Regval;Known")));
    private static WindowsSetting[] Read(string? visibility=null,object? value=null)=>WindowsSettingsSearch.Read(source,text=>text,visibility,(_,_)=>value);

    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string message){if(!value)throw new InvalidOperationException(message);}
        test("Start reads the list of settings Windows keeps for its own search",()=>
        {
            var list=Read();string Target(string title)=>list.Single(item=>item.Title==title).Target;
            Assert(Target("Bluetooth и другие устройства")=="ms-settings:bluetooth"&&Target("Питание")=="ms-settings:powersleep"&&Target("Дисплей")=="ms-settings:display","A page opens at the wrong address.");
            Assert(list.Single(item=>item.Title=="Ночной свет").Place=="Дисплей"&&list.Single(item=>item.Title=="Дисплей").Place=="Windows settings","A setting does not say where it stands.");
            Assert(!list.Any(item=>item.Title is "Шлем" or "" or "Устранение неполадок" or "Шрифты" or "Чужая программа" or "Переменные среды"),"Something that is not there, or is not a setting, is offered.");
            Assert(Read(value:1).Any(item=>item.Title=="Переменные среды")&&list.Any(item=>item.Title=="Компоненты Windows"),"A condition of Windows is read the wrong way round.");
        });
        test("Pages an organization hides are not offered",()=>
        {
            Assert(!Read("hide:Bluetooth;about").Any(item=>item.Target=="ms-settings:bluetooth")&&Read("hide:about").Any(item=>item.Target=="ms-settings:bluetooth"),"A hidden page is offered.");
            Assert(Read("showonly:display").Where(item=>item.Modern).All(item=>item.Target=="ms-settings:display"),"More than the allowed pages is offered.");
        });
        test("The name of a setting of Windows decides before its other words",()=>
        {
            var list=Read();string[] Find(string text)=>WindowsSettingsSearch.Find(list,text,3).Select(item=>item.Title).ToArray();
            Assert(Find("bluetooth")[0]=="Bluetooth и другие устройства"&&Find("блют")[0]=="Bluetooth и другие устройства","The page with that name does not lead.");
            Assert(Find("wifi")[0]=="Wi-Fi"&&Find("wi-fi")[0]=="Wi-Fi","Wi-Fi is not found with and without the dash.");
            Assert(Find("самолете")[0].StartsWith("Режим",StringComparison.Ordinal)&&Find("схема пит").Length==0&&Find("схемы эл").Length==1,"Words are not found by their beginnings.");
            Assert(Find("gbnfybt")[0]=="Питание"&&Find("цшаш")[0]=="Wi-Fi","A name typed in the other keyboard layout is not found.");
            Assert(Find("2+2").Length==0&&Find(@"C:\Дисплей").Length==0&&Find("%сон%").Length==0&&Find("с:").Length==0,"A sum or a path finds settings.");
            Assert(Find("экран").Length==1&&Find("н").Length==0&&Find("ход").Length==0,"One page stands twice, or a piece from the middle of a word is enough.");
        });
        test("The Control Panel opens at the page Windows names",()=>
        {
            var plan=Read().Single(item=>item.Title=="Изменение схемы электропитания").Start();
            Assert(plan.FileName.EndsWith(@"\control.exe",StringComparison.OrdinalIgnoreCase)&&plan.Arguments=="/name Microsoft.PowerOptions /page pagePlanSettings","The page of the Control Panel is lost.");
            var path=Read(value:1).Single(item=>item.Title=="Переменные среды").Start();
            Assert(path.FileName.EndsWith(@"\system32\rundll32.exe",StringComparison.OrdinalIgnoreCase)&&path.Arguments=="sysdm.cpl,EditEnvironmentVariables","A program of Windows lost its arguments.");
        });
        test("Start asks the index of Windows only for the beginnings of words in names",()=>
        {
            Assert(WindowsFileIndex.Question("отчёт-2026 \"*' OR 1=1")?.Contains("'\"отчёт*\" AND \"2026*\" AND \"OR*\" AND \"1*\" AND \"1*\"'")==true&&WindowsFileIndex.Question(" *'\" ")==null,"A sign of the question got into the query.");
            string[] paths=[@"C:\Fixture\My plan.docx","relative.txt",@"C:\Fixture\Plan.lnk",@"C:\Fixture\plan B.txt"];
            Assert(WindowsFileIndex.Choose(paths,"plan").SequenceEqual([@"C:\Fixture\plan B.txt",@"C:\Fixture\My plan.docx"]),"The files stand in the wrong order, or a shortcut is among them.");
        });
        test("Settings of Windows lead only when they are named like the question",()=>
        {
            var s=new Settings();s.Normalize();var list=Read();
            string[] Groups(string text)=>QuickFind.Find(text,QuickFind.All,s,[],[],[],null,most=>WindowsSettingsSearch.Find(list,text,most)).Select(group=>group.Title).ToArray();
            Assert(Groups("ночной свет").Contains("Windows settings")&&!QuickFind.Find("ночной свет",QuickFind.All,s,[],[],[]).Any(group=>group.Title=="Windows settings"),"The settings of Windows are not among the answers.");
        });
    }
}
