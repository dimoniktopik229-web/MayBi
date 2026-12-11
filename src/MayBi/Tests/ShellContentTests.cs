using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Controls;
using System.Windows.Shapes;

namespace MayBi;

internal static class ShellContentTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value){if(!value)throw new InvalidOperationException("Shell content assertion failed.");}
        test("Shell content defaults retain Recent and preferences round trip",()=>
        {
            var defaults=new Settings();Assert(defaults.StartContentMode=="Recent"&&defaults.StartContentEnabled&&defaults.StartRecommendedRows==2&&defaults.StartRecommendedApps&&defaults.StartRecommendedFiles);
            var original=new Settings{StartContentMode="Recommended",StartContentEnabled=false,StartRecommendedRows=3,StartRecommendedApps=false,StartRecommendedFiles=false};
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(original))!;restored.Normalize();
            Assert(restored.StartContentMode=="Recommended"&&!restored.StartContentEnabled&&restored.StartRecommendedRows==3&&!restored.StartRecommendedApps&&!restored.StartRecommendedFiles);
            restored.StartContentMode="invalid";restored.StartRecommendedRows=99;restored.Normalize();Assert(restored.StartContentMode=="Recent"&&restored.StartRecommendedRows==3);
        });
        var now=new DateTime(2026,11,11);var fixture=Enumerable.Range(0,8).Select(i=>new StartRecentItem("Synthetic "+i,"C:/synthetic/"+i,i%2==0?"Recently installed":"Downloaded",now.AddMinutes(-i))).ToArray();
        test("Shell content recommendation capacity filters deduplicate and keep newest first",()=>
        {
            var settings=new Settings{StartContentMode="Recommended"};var visible=StartContent.Visible(fixture.Append(fixture[0] with{Path=fixture[0].Path.ToUpperInvariant()}),settings);
            Assert(visible.Length==4&&visible.Select(i=>i.Name).SequenceEqual(fixture.Take(4).Select(i=>i.Name)));
            settings.StartRecommendedApps=false;Assert(StartContent.Visible(fixture,settings).All(i=>i.Kind=="Downloaded"));
            settings.StartRecommendedFiles=false;Assert(StartContent.Visible(fixture,settings).Length==0);
            settings.StartRecommendedApps=true;settings.StartRecommendedRows=1;Assert(StartContent.Visible(fixture,settings).Length==2);
            settings.StartContentEnabled=false;Assert(StartContent.Visible(fixture,settings).Length==0);
        });
        test("Start recent items read Windows lists without failing and word times like Start",()=>
        {
            var read=StartRecent.Read();Assert(read.Length<=StartRecent.MaximumRead&&read.All(i=>i.Name.Length>0&&i.Path.Length>0));
            var now=new DateTime(2026,12,10,15,0,0);
            Assert(StartRecent.When(now,now)==Localization.Text("Just now")&&StartRecent.When(now.AddMinutes(-5),now)=="5 "+Localization.Text("min ago")
                &&StartRecent.When(now.AddHours(-3),now)=="3 "+Localization.Text("h ago")&&StartRecent.When(now.AddDays(-1),now).StartsWith(Localization.Text("Yesterday")));
        });
        test("Shell content Recent shows the four newest and expands local entries",()=>
        {
            var settings=new Settings();Assert(StartContent.Visible(fixture,settings).Length==6&&StartContent.Visible(fixture,settings,true).Length==8);
        });
        test("Shell desktop diagnostics never call the injected Shell API",()=>
        {
            var api=new DesktopApi();var desktop=new MayFinderDesktop(true,api);Assert(desktop.Read().IconsVisible&&desktop.ShowIcons(false).IconsVisible&&api.Reads==0&&api.Writes==0&&desktop.NativeWriteCount==0);
        });
        test("Shell desktop icon changes verify actual state and report Shell refusal",()=>
        {
            var api=new DesktopApi();var desktop=new MayFinderDesktop(false,api);Assert(!desktop.ShowIcons(false).IconsVisible&&api.Reads==1&&api.Writes==1);
            api.Refuse=true;var result=desktop.ShowIcons(true);Assert(result.Available&&!result.IconsVisible&&result.Status.Contains("не изменила",StringComparison.Ordinal));
            api.Fail=true;Assert(!desktop.Read().Available&&!desktop.ShowIcons(true).Available);
        });
        test("Shell power update variants retain the original icon with a small dot above",()=>
        {
            foreach(var action in new[]{StartPowerAction.UpdateShutdown,StartPowerAction.UpdateRestart})
            {
                var glyph=(Grid)StartPowerView.ActionGlyph(action,new Button());Assert(glyph.Children.Count==2&&glyph.Children[1] is Ellipse{Width:5,Height:5,VerticalAlignment:System.Windows.VerticalAlignment.Top});
                glyph.Measure(new(26,26));glyph.Arrange(new(0,0,26,26));var dot=(Ellipse)glyph.Children[1];Assert(dot.TranslatePoint(new(),glyph).Y<glyph.Children[0].TranslatePoint(new(),glyph).Y);
            }
        });
    }
    private sealed class DesktopApi:MayFinderDesktop.IApi
    {
        internal int Reads,Writes;internal bool Visible=true,Refuse,Fail;
        public bool IconsVisible(){Reads++;if(Fail)throw new COMException();return Visible;}
        public void ShowIcons(bool visible){Writes++;if(Fail)throw new COMException();if(!Refuse)Visible=visible;}
    }
}
