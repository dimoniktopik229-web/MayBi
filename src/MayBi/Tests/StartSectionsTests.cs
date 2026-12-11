using System;
using System.Linq;

namespace MayBi;

internal static class StartSectionsTests
{
    internal static void Run(Action<string,Action> test)
    {
        test("Start sections preview and menu agree for empty, filtered and populated sections",()=>
        {
            var now=new DateTime(2026,12,10,15,0,0);
            StartRecentItem[] file=[new("Document",@"C:\fixtures\test.txt","Recently opened",now)];
            StartRecentItem[] installed=[new("New app",@"C:\fixtures\test.lnk","Recently installed",now)];
            var settings=new Settings{Shortcuts=[]};
            Verify([],"greeting","search","tools");
            Verify(file,"greeting","search","recent","tools");
            settings.StartRecommendedFiles=false;
            Verify(file,"greeting","search","tools");
            Verify(installed,"greeting","search","recent","tools");
            settings.Shortcuts.Add(new(){Name="Fixture",Target="example.exe"});
            settings.StartRecommendedApps=false;
            Verify(installed,"greeting","search","pinned","tools");
            settings.StartHideEmpty=false;
            settings.Shortcuts.Clear();
            Verify([],"greeting","search","pinned","recent","tools");
            settings.StartShowGreeting=settings.StartShowPinned=settings.StartShowTools=settings.StartContentEnabled=false;
            Verify(installed,"search");

            void Verify(StartRecentItem[] items,params string[] expected)
            {
                var parts=StartSectionsPreview.Parts(settings,items);
                var visible=StartContent.Visible(items,settings);
                if(!parts.SequenceEqual(expected)||parts.Contains("pinned")!=StartContent.ShowPinned(settings,settings.Shortcuts.Count)||
                    parts.Contains("recent")!=StartContent.ShowRecent(settings,visible.Length))
                    throw new InvalidOperationException("Unexpected Start sections: "+string.Join(", ",parts));
            }
        });
    }
}
