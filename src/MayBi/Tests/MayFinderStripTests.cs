using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace MayBi;

internal static class MayFinderStripTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
        test("The strip keeps every item once and returns what an edited list lost",()=>
        {
            string order=MayFinderLayout.NormalizeOrder("Tray,Network,Tray,Nonsense|App");
            Assert(order=="Start,Find,Tray,Network|App,Language,Control,Notifications",order);
            Assert(MayFinderLayout.NormalizeOrder(null)==MayFinderLayout.DefaultOrder,"The usual order changed.");
            Assert(MayFinderLayout.NormalizeItems("Tray, App,Clock")=="App,Tray","Unknown items were kept.");
            var s=new Settings{MayFinderLayout="Ceiling",MayFinderStripItems="",MayFinderCapsuleTransparency=300,MayFinderStrips=new(){["Line"]=new(){Height=90,Transparency=-4},["Capsules"]=new(),["Roof"]=new()}};s.Normalize();
            Assert(s.MayFinderLayout=="Capsules"&&s.MayFinderCapsuleTransparency==100&&s.MayFinderStrips.Count==1&&s.MayFinderStrips["Line"] is {Height:36,Transparency:0},"Limits were not kept.");
            Assert(s.MayFinderStripItems=="","An empty strip is a choice and stays empty.");
        });
        test("An item moves to the place where it was let go, past the hidden ones",()=>
        {
            var s=new Settings{MayFinderLayout="Plates",MayFinderStripItems="App,Language,Tray,Control"};s.Normalize();
            Assert(MayFinderLayout.Move(s,"App",false,1)=="Start,Find,Network|Language,App,Tray,Control,Notifications",MayFinderLayout.Move(s,"App",false,1));
            Assert(MayFinderLayout.Move(s,"Control",true,0)=="Start,Find,Control,App,Network|Language,Tray,Notifications",MayFinderLayout.Move(s,"Control",true,0));
            Assert(MayFinderLayout.Move(s,"Language",false,9)=="Start,Find,App,Network|Tray,Control,Notifications,Language",MayFinderLayout.Move(s,"Language",false,9));
        });
        test("Every strip style keeps its own look",()=>
        {
            var s=new Settings{MayFinderLayout="Line"};MayFinderLayout.Edit(s).Transparency=70;s.MayFinderLayout="Wings";
            Assert(MayFinderLayout.Look(s).Transparency==0&&!MayFinderLayout.Reserves(s),"The wings took the look of the line.");
            s.MayFinderLayout="Line";Assert(MayFinderLayout.Look(s).Transparency==70&&MayFinderLayout.Reserves(s),"The line lost its look.");
            MayFinderLayout.Edit(s).Hide=true;Assert(!MayFinderLayout.Reserves(s),"A hidden strip still pushes the windows down.");
            s.MayFinderLayout="Capsules";Assert(!MayFinderLayout.Reserves(s)&&!MayFinderLayout.Strip(s),"The capsules act as a strip.");
        });
        test("The line is clear from the start, also over an old untouched zero",()=>
        {
            var fresh=new Settings{MayFinderLayout="Line"};fresh.Normalize();
            Assert(MayFinderLayout.Look(fresh).Transparency==100,"A new line is not clear.");
            var old=new Settings{MayFinderLayout="Line",MayFinderStrips=new(){["Line"]=new(){Height=34},["Plates"]=new()}};old.Normalize();
            Assert(old.MayFinderStrips["Line"] is {Transparency:100,Height:34}&&old.MayFinderStrips["Plates"].Transparency==0,"Only the untouched line becomes clear.");
            MayFinderLayout.Edit(old).Transparency=0;old.Normalize();Assert(MayFinderLayout.Look(old).Transparency==0,"A chosen zero was lost.");
            var kept=new Settings{MayFinderStrips=new(){["Line"]=new(){Transparency=40}}};kept.Normalize();Assert(kept.MayFinderStrips["Line"].Transparency==40,"A chosen value was changed.");
        });
        test("Start stands on the strip only while there is one",()=>
        {
            var s=new Settings{StartPlace="Finder",MayFinderLayout="Line",StartMenuEnabled=true};s.Normalize();
            Assert(s.StartPlace=="Finder"&&StartDockLayout.Active(s)&&MayFinderLayout.Side(s,true)[0]=="Start","Start is not on the strip.");
            s.MayFinderLayout="Capsules";Assert(!StartDockLayout.Active(s),"Start hangs from a strip that is not there.");
        });
        test("The strip meets the island without covering it, on both sides and for every style",()=>
        {
            const double span=900;
            foreach(var island in new[]{new StripIsland(220,32,16,true),new StripIsland(340,38,17,true),new StripIsland(200,34,16,false)})
            foreach(string layout in MayFinderLayout.Layouts.Skip(1))
            foreach(double height in new[]{26d,30,36})
            foreach(bool joined in new[]{false,true})
            foreach(bool left in new[]{true,false})
            {
                string name=$"{layout} {height} {joined} {left} {island}";
                var box=MayFinderStripShape.Box(layout,span,height,island,180,joined);var (fill,outline)=MayFinderStripShape.Create(box,span,island,left);
                double At(double fromEdge)=>left?fromEdge:span-fromEdge;
                bool Has(double fromEdge,double y)=>fill.FillContains(new Point(At(fromEdge),y));
                Assert(!fill.IsEmpty()&&!outline.IsEmpty(),"Nothing is drawn: "+name);
                bool whole=layout=="Line"||layout=="Plates"&&joined;
                Assert(Has(2,2)==whole,"The outer edge is wrong: "+name);
                if(layout=="Plates"&&!joined){Assert(Has(100,20)&&!Has(100,3)&&!Has(400,20),"The plate is not where it belongs: "+name);continue;}
                double side=span-island.Half;
                Assert(Has(side-8,height/2),"The strip does not reach the island: "+name);
                // The island paints the middle itself; two layers of glass would be darker.
                if(island.Notch)Assert(!Has(span-20,10)&&!Has(side+6,island.Height/2),"The strip lies under the island: "+name);
            }
            var empty=MayFinderStripShape.Box("Wings",span,30,new(220,32,16,true),0,false);Assert(empty.Empty,"A wing without items is drawn.");
        });
        test("The ink of a clear strip follows the wallpaper",()=>
        {
            StripBackdrop bright=new(.85,.03),night=new(.15,.03),motley=new(.6,.2);
            Assert(!StripInk.DarkOver(bright,0,"Glass")&&StripInk.DarkOver(null,0,"Light"),"Glass and the white look lost their usual ink.");
            Assert(StripInk.DarkOver(bright,1,"Glass")&&!StripInk.DarkOver(night,1,"Glass"),"Clear items cannot be read.");
            Assert(!StripInk.DarkOver(motley,1,"Glass"),"A motley wallpaper got dark ink.");
            Assert(!StripInk.DarkOver(night,1,"Light")&&StripInk.DarkOver(night,.1,"Light"),"The white look does not notice the wallpaper.");
            Assert(StripBackdrop.Of([.2,.8]) is {Light:.5,Motley:1},"Brightness is measured wrongly.");
        });
        test("MayFinder strip settings travel with profiles, resets and backups",()=>SettingPathTests.Follow(
            (nameof(Settings.MayFinderLayout),"Wings"),(nameof(Settings.MayFinderCapsuleTransparency),40),(nameof(Settings.MayFinderStrips),new Dictionary<string,MayFinderStripLook>{["Line"]=new(){Transparency=55,Height=34,Hide=true,Reserve=false}}),
            (nameof(Settings.MayFinderStripItems),"App,Tray"),(nameof(Settings.MayFinderStripOrder),"Start,Find,Network|App,Language,Tray,Control,Notifications"),
            (nameof(Settings.MayFinderWingsGrow),false),(nameof(Settings.MayFinderPlatesJoin),false),(nameof(Settings.MayFinderSmartClear),false),(nameof(Settings.MayFinderWindowButtons),true),(nameof(Settings.MayFinderGestures),false),(nameof(Settings.MayFinderAllScreens),true),(nameof(Settings.StartMenuIconBefore),"WindowsBlue"),(nameof(Settings.StartPlace),"Finder")));
    }
}
