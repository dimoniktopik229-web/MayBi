using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;

namespace MayBi;

internal static class MayStageUpgradeTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
        var work=new Rect(0,0,1920,1040);
        var rightStage=new Rect(1700,200,212,640);
        var leftStage=new Rect(8,200,212,640);

        test("MayStage arranging moves a window out from under a right-side Stage",()=>
        {
            var frame=new Rect(1300,100,600,500);
            var aside=MayStageArrange.Target(frame,work,rightStage,false,"Aside",16,true);
            Assert(aside is {} a&&a.Right<=rightStage.Left-16+.5&&a.Width==600&&a.Top==100,"Aside did not clear the Stage while keeping the size.");
            var fill=MayStageArrange.Target(frame,work,rightStage,false,"Fill",16,true)!.Value;
            Assert(fill.Left==16&&fill.Top==16&&Math.Abs(fill.Right-(rightStage.Left-16))<1&&fill.Bottom==work.Bottom-16,"Fill did not use the free area with the gap.");
            var center=MayStageArrange.Target(frame,work,rightStage,false,"Center",16,true)!.Value;
            var free=MayStageArrange.FreeArea(work,rightStage,false,16);
            Assert(Math.Abs(center.X+center.Width/2-(free.X+free.Width/2))<1&&center.Width==600,"Center did not center the window in the free area.");
        });
        test("MayStage arranging mirrors for a left-side Stage and respects fixed-size windows",()=>
        {
            var frame=new Rect(50,300,700,400);
            var aside=MayStageArrange.Target(frame,work,leftStage,true,"Aside",12,false)!.Value;
            Assert(aside.Left>=leftStage.Right+12-.5&&aside.Width==700&&aside.Height==400,"Aside moved a fixed window onto the Stage or resized it.");
            var fill=MayStageArrange.Target(frame,work,leftStage,true,"Fill",12,false);
            Assert(fill is {} f&&f.Width==700&&f.Height==400,"Fill resized a window that cannot be resized.");
        });
        test("MayStage arranging leaves clear, oversized or unknown cases alone",()=>
        {
            var clear=new Rect(200,100,800,600);
            Assert(MayStageArrange.Target(clear,work,rightStage,false,"Aside",16,true)==null,"A window clear of the Stage was moved.");
            Assert(MayStageArrange.Target(clear,work,rightStage,false,"Off",16,true)==null,"Off still moved the window.");
            Assert(MayStageArrange.Target(clear,work,rightStage,false,"Diagonal",16,true)==null,"An unknown mode moved the window.");
            var wide=new Rect(0,0,1900,500);
            Assert(MayStageArrange.Target(wide,work,rightStage,false,"Aside",16,false)==null,"A fixed window wider than the free area was moved.");
            var tiny=new Rect(0,0,1920,1040);
            Assert(MayStageArrange.Target(new Rect(10,10,300,300),tiny,new Rect(100,0,1800,1040),false,"Fill",16,true)==null,"A free area too narrow for a window was used.");
        });
        test("MayStage look settings normalize unknown values and survive a round trip",()=>
        {
            var settings=new Settings{MayStageCardStyle="neon",MayStageOrder="random",MayStageMiddleClick="explode",MayStageArrange="fill",MayStageArrangeGap=900};
            MayStagePolicy.Normalize(settings);
            Assert(settings.MayStageCardStyle=="Glass"&&settings.MayStageOrder=="Opened"&&settings.MayStageMiddleClick=="None","Unknown choices were kept.");
            Assert(settings.MayStageArrange=="Fill"&&settings.MayStageArrangeGap==48,"Arrange mode case or gap limit was not normalized.");
            settings.MayStageCardStyle="Soft";settings.MayStageOrder="Recent";settings.MayStageTitlesOnHover=true;settings.MayStageHighlightActive=false;
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;
            Assert(restored.MayStageCardStyle=="Soft"&&restored.MayStageOrder=="Recent"&&restored.MayStageTitlesOnHover&&!restored.MayStageHighlightActive,"MayStage look settings were lost.");
            var defaults=new Settings();
            Assert(defaults.MayStageArrange=="Off"&&defaults.MayStageMiddleClick=="None"&&defaults.MayStageOrder=="Opened"&&defaults.MayStageCardStyle=="Glass","New MayStage features must be off by default.");
        });
        test("MayStage card styles keep the live preview corners inside the rounded frame",()=>
        {
            foreach(string style in MayStagePolicy.CardStyles)
            {
                var look=new StageLook(style,true,false);
                // A rectangle inset by i clears a corner of radius r when i >= r·(1−1/√2).
                Assert(look.ThumbnailInset>=look.Radius*(1-1/Math.Sqrt(2)),style+" lets a preview corner poke through.");
                Assert(look.OutlineThickness<=look.ThumbnailInset+1,style+" outline would be hidden under the preview.");
            }
            var settings=new Settings{MayStageTitlesOnHover=true,MayStageShowWindowTitle=true};
            Assert(!StageLook.From(settings).TitlesOnHover,"Hover titles must not apply while titles are always shown.");
            settings.MayStageShowWindowTitle=false;
            Assert(StageLook.From(settings).TitlesOnHover,"Hover titles were ignored.");
        });
        test("MayStage outline ring shows groups, framed cards, the active window and hover",()=>
        {
            var glass=new StageLook("Glass",true,false);var framed=new StageLook("Framed",false,false);
            Assert(!MayStageWindow.StageCard.Ring(glass,false,false,false).Visible,"Plain glass cards should have no ring.");
            Assert(MayStageWindow.StageCard.Ring(glass,true,false,false).Visible,"Groups lost their frame.");
            Assert(MayStageWindow.StageCard.Ring(glass,false,true,false) is {Visible:true,Accent:true},"The window in front was not highlighted.");
            Assert(MayStageWindow.StageCard.Ring(glass with{HighlightActive=false},false,true,false) is {Visible:false},"Highlight could not be turned off.");
            Assert(MayStageWindow.StageCard.Ring(framed,false,false,false) is {Visible:true,Accent:false},"Framed cards lost their frame.");
            Assert(MayStageWindow.StageCard.Ring(glass,false,false,true).Visible,"Hover did not light the ring.");
        });
        test("MayStage recent order puts the last used windows first",()=>
        {
            DockWindow W(int id)=>new(new(id),(uint)id,"C:/app"+id+".exe","App "+id,"Window "+id,"",false);
            var windows=new[]{W(1),W(2),W(3),W(4)};
            var used=new Dictionary<IntPtr,long>{[new(3)]=5,[new(1)]=7};
            var order=MayStageWindow.RecentOrder(windows,used).Select(w=>(int)w.Handle).ToArray();
            Assert(order.SequenceEqual(new[]{1,3,2,4}),"Recent order was wrong: "+string.Join(",",order));
        });
        test("MayStage page dots appear for a few pages and fall back to numbers",()=>
        {
            var host=MayStageWindow.CreateNavigation(_=>{},out _,out _,out var total,out var dots);
            MayStageWindow.ShowPages(total,dots,1,3);
            Assert(dots.Visibility==Visibility.Visible&&dots.Children.Count==3&&total.Visibility==Visibility.Hidden,"Three pages should show dots.");
            Assert(((System.Windows.Controls.Border)dots.Children[1]).Width>((System.Windows.Controls.Border)dots.Children[0]).Width,"The current page dot is not wider.");
            MayStageWindow.ShowPages(total,dots,4,9);
            Assert(dots.Visibility==Visibility.Collapsed&&total.Visibility==Visibility.Visible&&total.Text=="5/9","Many pages should show numbers.");
            Assert(host.Child!=null,"Navigation has no content.");
        });
    }
}
