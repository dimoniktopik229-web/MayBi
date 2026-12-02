using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;

namespace MayBi;

internal static class MayDockLibraryAdvancedTests
{
    internal static void Run(Action<string,Action> test)
    {
        MayDockLibraryGuideLayoutTests.Run(test);
        static void Assert(bool value,string message){if(!value)throw new Exception(message);}
        static Shortcut App(string name,string directory="Apps")=>new(){Name=name,Target=@"C:\Synthetic\"+directory+"\\"+name+".exe"};
        test("Library advanced smart rules update dynamically without curating Mine",()=>
        {
            var s=new Settings();var editor=App("Editor","Work");var game=App("Game","Games");var other=App("Other","Work");
            MayDockLibraryPolicy.DiscoverCatalog(s,new[]{editor,game,other});MayDockLibraryPolicy.Add(s,game);MayDockLibraryPolicy.EnsurePersonalPages(s,6);
            string before=JsonSerializer.Serialize(s.MayDockLibraryPages);var collection=new MayDockSmartCollection{Name="Work",TargetContains="Work",NameContains="Edit"};
            Assert(MayDockLibraryAdvanced.Collection(s,collection).Select(a=>a.Name).SequenceEqual(new[]{"Editor"}),"Combined name and target rules failed.");
            collection.UsedOnly=true;Assert(MayDockLibraryAdvanced.Collection(s,collection).Count==0,"Used-only collection accepted unused app.");
            MayDockLibraryExtras.RecordLaunch(s,editor,1000);Assert(MayDockLibraryAdvanced.Collection(s,collection).Count==1,"Collection did not update after usage changed.");
            Assert(MayDockLibraryAdvanced.Collection(s,collection,"Game").Count==0,"Search did not combine with collection rules.");
            Assert(s.MayDockLibraryApps.Single().Name=="Game"&&JsonSerializer.Serialize(s.MayDockLibraryPages)==before,"Smart collection modified Mine or its pages.");
            var shared=new MayDockSmartCollection{Name="Both sources",TargetContains=game.Target};
            Assert(MayDockLibraryAdvanced.Collection(s,shared).Count==1,"An app present in both the installed catalog and Mine appeared twice in a collection.");
        });
        test("Library advanced page artwork persists and normalizes independently",()=>
        {
            var s=new Settings();var item=App("Editor");MayDockLibraryPolicy.Add(s,item);MayDockLibraryPolicy.EnsurePersonalPages(s,6);
            var page=s.MayDockLibraryPages[0];page.PageIcon="★";page.CoverPath=@"C:\Synthetic\cover.png";page.Material="Warm";page.MaterialOpacity=140;page.Blur=45;page.ShowNames=false;page.LabelSize=19;page.IconShape="Circle";page.Shadow=-10;
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();var p=restored.MayDockLibraryPages[0];
            Assert(p.PageIcon=="★"&&p.CoverPath==page.CoverPath&&p.Material=="Warm"&&p.MaterialOpacity==100&&p.Blur==45,"Page identity/material lost or unbounded.");
            Assert(p.ShowNames==false&&p.LabelSize==19&&p.IconShape=="Circle"&&p.Shadow==0,"Page artwork state lost.");
            Assert(restored.MayDockLibraryShowNames&&restored.MayDockLibraryLabelSize==13&&restored.MayDockLibraryIconShape=="Rounded","Page artwork contaminated defaults.");
        });
        test("Library advanced presets apply explicitly and reject protected layouts atomically",()=>
        {
            var s=new Settings();var item=App("Editor");MayDockLibraryPolicy.Add(s,item);MayDockLibraryPolicy.EnsurePersonalPages(s,6);var page=s.MayDockLibraryPages[0];string id=MayDockLibraryPolicy.Id(item);
            s.MayDockLibraryPositions.Add(new(){Id=id,X=.22,Y=.31});page.LockedIds.Add(id);string before=JsonSerializer.Serialize(s);
            Assert(!MayDockLibraryAdvanced.ApplyPreset(s,page,"Compact")&&JsonSerializer.Serialize(s)==before,"Preset changed a locked layout.");
            page.LockedIds.Clear();page.Widgets.Add(new(){Kind="Clock"});before=JsonSerializer.Serialize(s);
            Assert(!MayDockLibraryAdvanced.ApplyPreset(s,page,"Balanced")&&JsonSerializer.Serialize(s)==before,"Preset overwrote page widget geometry.");
            page.Widgets.Clear();var history=new MayDockLibraryLayoutHistory();history.Push(s,page.Id);
            Assert(MayDockLibraryAdvanced.ApplyPreset(s,page,"Compact")&&page.Columns==8&&page.Rows==4&&page.IconSize==64&&s.MayDockLibraryPositions.Count==0,"Explicit compact preset did not apply.");
            Assert(history.Undo(s,out _)&&s.MayDockLibraryPositions.Single().X==.22&&s.MayDockLibraryPages[0].Columns==null,"Preset cannot be undone.");
        });
        test("Library advanced ribbon pins remain first across recommendation changes",()=>
        {
            var s=new Settings();var a=App("First");var b=App("Second");var c=App("Third");MayDockLibraryPolicy.DiscoverCatalog(s,new[]{a,b,c});
            s.MayDockLibraryRibbonPins=[MayDockLibraryPolicy.Id(b),MayDockLibraryPolicy.Id(a),MayDockLibraryPolicy.Id(b),"missing"];
            MayDockLibraryAdvanced.Normalize(s);var result=MayDockLibraryAdvanced.Ribbon(s,new[]{c,b,a});
            Assert(result.Select(a=>a.Name).SequenceEqual(new[]{"Second","First","Third"}),"User pins were reordered or duplicated by recommendations.");
            Assert(MayDockLibraryAdvanced.Ribbon(s,new[]{a}).First().Name=="Second","Changing recommendation filter moved a fixed pin.");
        });
        test("Library advanced local icon set matches uniquely and restores across restart",()=>
        {
            var s=new Settings();var a=App("Editor");var b=App("Browser");var ambiguous=App("Browser","Other");string aid=MayDockLibraryPolicy.Id(a),bid=MayDockLibraryPolicy.Id(b);
            var matches=MayDockLibraryAdvanced.IconMatches(new[]{a,b,ambiguous},new[]{@"C:\Icons\Editor.png",@"C:\Icons\Browser.ico",@"C:\Icons\Editor.jpg",@"\\server\Icons\Editor.png"});
            Assert(matches.Count==1&&matches[0].App.Name=="Editor","Icon matching accepted ambiguity, a network file or unsupported type.");
            Assert(MayDockLibraryAdvanced.IconMatches(new[]{a},new[]{@"C:\Icons\Editor.png",@"C:\Icons\Editor.ico"}).Count==0,"Ambiguous files overwrote an icon.");
            s.MayDockCustomIcons[aid]=@"C:\Old\editor.png";s.MayDockCustomIcons["unrelated"]=@"C:\Old\other.png";
            MayDockLibraryAdvanced.ApplyImportedIcons(s,new Dictionary<string,string>{{aid,@"C:\New\editor.png"},{bid,@"C:\New\browser.png"}});
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;MayDockLibraryAdvanced.RestoreImportedIcons(restored);
            Assert(restored.MayDockCustomIcons[aid]==@"C:\Old\editor.png"&&!restored.MayDockCustomIcons.ContainsKey(bid)&&restored.MayDockCustomIcons["unrelated"]==@"C:\Old\other.png","Import restore did not preserve prior icon presence and unrelated overrides.");
        });
        test("Library advanced alignment snaps only the moving rectangle within threshold",()=>
        {
            var other=new Rect(100,100,50,50);var desired=new Rect(153,103,50,50);var aligned=MayDockLibraryAdvanced.Align(desired,new[]{other});
            Assert(aligned.Bounds.X==150&&aligned.Bounds.Y==100&&aligned.X==150&&aligned.Y==100,"Nearby edges did not align.");
            Assert(other==new Rect(100,100,50,50),"Alignment modified another item.");
            var far=MayDockLibraryAdvanced.Align(new Rect(180,180,50,50),new[]{other});Assert(far.Bounds.X==180&&far.Bounds.Y==180&&far.X==null&&far.Y==null,"Alignment crossed the snap threshold.");
        });
    }
}
