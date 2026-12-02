using System;
using System.Windows;

namespace MayBi;

internal static class MayFinderPopupPlacementTests
{
    internal static void Run(Action<string,bool> test)
    {
        test("MayFinder disconnected source has no fabricated screen bounds and does not throw",MayFinderWindow.ScreenBounds(new System.Windows.Controls.Grid()).IsEmpty);
        var work=new Rect(8,8,1904,1024);var button=new Rect(1200,12,32,30);var size=new Size(314,420);
        var below=MayFinderPopupPlacement.Place(button,button,work,size,false);
        test("MayFinder popup centers below its actual invoking button",below.Top==50 && below.Left+below.Width/2==1216);
        var traffic=new Rect(710,12,96,36);var network=MayFinderPopupPlacement.Place(traffic,traffic,work,size,false);
        test("MayFinder traffic details remain beneath the traffic source",network.Left+network.Width/2==758 && network.Top==56);
        var bottomButton=new Rect(1200,970,32,30);var above=MayFinderPopupPlacement.Place(bottomButton,bottomButton,work,size,false);
        test("MayFinder popup flips above a bottom-edge button",above.Bottom==962);
        var owner=new Rect(8,300,480,732);var widget=new Rect(32,500,200,70);
        var right=MayFinderPopupPlacement.Place(widget,owner,work,size,true);
        test("MayFinder Start widget detail opens beside its source menu",right.Left==496 && right.Top==500 && !right.IntersectsWith(owner));
        owner=new Rect(1432,300,480,732);widget=new Rect(1450,500,200,70);var left=MayFinderPopupPlacement.Place(widget,owner,work,size,true);
        test("MayFinder Start widget detail chooses the free left side",left.Right==1424 && !left.IntersectsWith(owner));
        var negativeWork=new Rect(-1272,-712,1264,704);var edge=new Rect(-40,-700,30,30);
        var clamped=MayFinderPopupPlacement.Place(edge,edge,negativeWork,new Size(420,900),false);
        test("MayFinder popup clamps to work area on negative-origin monitors",negativeWork.Contains(clamped) && clamped.Height==704);
        var origin=MayFinderPopupPlacement.Origin(widget,left);
        test("MayFinder side popup animation originates toward its invoking widget",origin.X==1 && origin.Y>0 && origin.Y<1);
        var scale=1.5;var scaledWork=new Rect(work.X/scale,work.Y/scale,work.Width/scale,work.Height/scale);var scaledButton=new Rect(button.X/scale,button.Y/scale,button.Width/scale,button.Height/scale);
        var scaled=MayFinderPopupPlacement.Place(scaledButton,scaledButton,scaledWork,size,false);
        test("MayFinder popup keeps source alignment at fractional monitor DPI",Math.Abs((scaled.Left+scaled.Width/2)*scale-(button.Left+button.Width/2))<.001 && Math.Abs(scaled.Top*scale-(button.Bottom+8*scale))<.001);
    }
}
