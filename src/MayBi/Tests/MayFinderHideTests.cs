using System;
using System.Windows;
namespace MayBi;
internal static class MayFinderHideTests
{
    internal static void Run(Action<string,Action> test)
    {
        VisibilitySyncTests.Run(test);
        test("Tray custom popup foreground is only pending until a fresh menu-start event proves it",()=>
        {
            var evidence=new MayFinderTrayPopupEvidence(42,71);var window=new IntPtr(100);
            if(!evidence.Pending(window,42,71,0x96000000,10)||evidence.Contains(window)||evidence.Confirm(window,42,71,0x96000000,10,false))throw new Exception("Unproven foreground became a menu");
            if(!evidence.Confirm(window,42,71,0x96000000,16,true)||!evidence.Contains(window)||evidence.Pending(window,42,71,0x96000000,16))throw new Exception("Fresh unowned custom menu was not admitted");
            if(MayFinderHidePolicy.DismissOnSwitch(true,false,!evidence.Contains(window),new IntPtr(1),window))throw new Exception("Verified custom menu dismissed tray");
        });
        test("Tray ordinary app transitions and unconfirmed popups retain normal dismissal",()=>
        {
            var evidence=new MayFinderTrayPopupEvidence(42,71);var window=new IntPtr(100);
            if(evidence.Pending(window,42,71,0x16cf0000,10)||evidence.Confirm(window,42,71,0x16cf0000,16,true))throw new Exception("Main app window became a menu");
            if(!MayFinderHidePolicy.DismissOnSwitch(true,false,!evidence.Contains(window),new IntPtr(1),window))throw new Exception("Unconfirmed app transition stopped dismissing tray");
        });
        test("Tray custom popup evidence rejects stale wrong-process wrong-thread and child-window events",()=>
        {
            var evidence=new MayFinderTrayPopupEvidence(42,71);var window=new IntPtr(100);
            if(evidence.Confirm(window,43,71,0x96000000,10,true)||evidence.Confirm(window,42,72,0x96000000,10,true)||evidence.Confirm(window,42,71,0xd6000000,10,true)||evidence.Confirm(window,42,71,0x96000000,-1,true)||evidence.Confirm(window,42,71,0x96000000,2000,true)||evidence.Pending(window,42,71,0x96000000,2000))throw new Exception("Unrelated or expired popup was admitted");
        });
        test("Tray custom submenu ending does not release a still-open root menu",()=>
        {
            var evidence=new MayFinderTrayPopupEvidence(42,71);var root=new IntPtr(100);var submenu=new IntPtr(101);
            if(!evidence.Confirm(root,42,71,0x96000000,10,true)||!evidence.Confirm(submenu,42,71,0x96000000,3000,true))throw new Exception("Menu chain was not admitted");
            evidence.End(submenu);if(!evidence.Contains(root)||evidence.Contains(submenu))throw new Exception("Submenu close lost its root evidence");
            evidence.End(root);if(evidence.Contains(root))throw new Exception("Closed root remained admitted");
        });
        test("MayFinder switching applications dismisses an idle popup but preserves pairing consent",()=>{var a=new IntPtr(1);var b=new IntPtr(2);if(!MayFinderHidePolicy.DismissOnSwitch(true,false,true,a,b)||MayFinderHidePolicy.DismissOnSwitch(true,true,true,a,b)||MayFinderHidePolicy.DismissOnSwitch(true,false,false,a,b)||MayFinderHidePolicy.DismissOnSwitch(true,false,true,a,a))throw new Exception("Foreground switching policy failed");});
        test("MayFinder smart hide reacts only to the overlapping capsule and keeps three DIP at the edge",()=>{var capsule=new Rect(0,0,100,36);if(!MayFinderHidePolicy.Hide(true,false,false,capsule,new Rect(50,0,100,100))||MayFinderHidePolicy.Hide(true,false,false,capsule,new Rect(200,0,100,100))||MayFinderHidePolicy.Offset(36,true)!=-33)throw new Exception("Overlap/edge policy failed");});
        test("MayFinder smart hide preserves an active flyout or edge hover and follows the island visibility",()=>{if(MayFinderHidePolicy.Hide(true,true,true,new(),new())||MayFinderHidePolicy.Hide(false,false,true,new(),new())||!MayFinderHidePolicy.Hide(true,false,true,new(),Rect.Empty))throw new Exception("Interaction visibility policy failed");});
    }
}
