using System;
using System.Windows;

namespace MayBi;

internal static class AudioFeedbackTests
{
    internal static void Run(Action<string,bool> check)
    {
        int enumerations=0,releases=0,errors=0;bool broken=false;float value=.7f;
        using var cache=new PeakCache<int>(()=>{enumerations++;return new[]{0,1};},id=>id==0?.05f:broken?throw new InvalidOperationException("fixture"):value,_=>releases++,_=>errors++);
        var now=new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero);
        check("Meter sees louder non-default output",Math.Abs(cache.Read(now)-.7)<.001);
        for(int i=0;i<59;i++)cache.Read(now.AddMilliseconds(i*30));
        check("Meter caches native discovery across frames",enumerations==1);
        broken=true;cache.Read(now.AddSeconds(1.9));
        check("Broken meter removed without losing healthy endpoint",Math.Abs(cache.Read(now.AddSeconds(1.95))-.05)<.001 && errors==1);
        broken=false;value=.9f;
        check("Meter retries failed device on next bounded lease",Math.Abs(cache.Read(now.AddSeconds(2.1))-.9)<.001 && enumerations==2 && releases==2);
        var wave=new ActivityVisual();wave.Sample(0,.1,0,false,false,true,1,true,true);
        check("Playing decorative waveform has subtle motion at silence",wave.Envelope>0 && wave.Envelope<.15);
        wave.Sample(0,.1,0,false,false,false,2,true,true);
        check("Stopped waveform returns to quiet baseline",wave.Envelope==0);
        wave.Sample(0,.1,0,false,false,true,3,true,false);
        check("Real-only waveform stays quiet without a peak",wave.Envelope==0);
        wave.Sample(.64,.1,0,false,false,true,4,true,false);
        check("Real waveform responds to measured output",wave.Envelope>.4);
        VolumePlacement(check);
        VolumeKeys(check);
    }

    private static void VolumePlacement(Action<string,bool> check)
    {
        var display=new Rect(-1920,-180,1920,1080);
        var island=new Rect(-1120,-180,320,36);
        var size=new Size(149,30);
        Rect top=VolumeIndicatorPlacement.Place(island,display,size,"Top",1);
        Rect bottom=VolumeIndicatorPlacement.Place(new Rect(-1120,864,320,36),display,size,"Bottom",1);
        Rect left=VolumeIndicatorPlacement.Place(new Rect(-1920,200,36,200),display,size,"Left",1);
        Rect right=VolumeIndicatorPlacement.Place(new Rect(-36,200,36,200),display,size,"Right",1);
        check("Volume placement follows the top island seam on a negative-origin monitor",top==new Rect(-1034,-146,149,30));
        check("Volume placement follows the bottom island seam",bottom==new Rect(-1034,836,149,30));
        check("Volume placement grows inward from left and right edges",left.Left==-1886&&right.Right==-34&&left.Top==285&&right.Top==285);
        foreach(string style in VolumeIndicatorVisual.Styles)
        foreach(double scale in new[]{1d,1.25,1.5,2})
        foreach(string edge in new[]{"Top","Bottom","Left","Right"})
        {
            Size natural=VolumeIndicatorVisual.SizeFor(style);
            Rect placed=VolumeIndicatorPlacement.Place(new Rect(-1940,-200,36,36),display,natural,edge,scale);
            check($"Volume {style}/{edge}/{scale}: physical bounds fit the selected monitor",display.Contains(placed)&&placed.Width==Math.Ceiling(natural.Width*scale)&&placed.Height==Math.Ceiling(natural.Height*scale));
        }
        Rect tiny=VolumeIndicatorPlacement.Place(new Rect(100,100,300,30),new Rect(0,0,40,20),new Size(209,36),"Top",2);
        check("Volume placement safely contains a HUD larger than the display",tiny==new Rect(0,0,40,20));
        check("Volume styles have stable IDs and a safe fallback",VolumeIndicatorVisual.Styles.Count==5&&VolumeIndicatorVisual.NormalizeStyle("glass")=="Glass"&&VolumeIndicatorVisual.NormalizeStyle("unknown")=="Seam");
        foreach(string edge in new[]{"Top","Bottom","Left","Right"})
        {
            var shell=VolumeIndicatorVisual.ShellFor("Seam",edge);
            Size seam=VolumeIndicatorVisual.SizeFor("Seam");
            check($"Volume seam attaches its flat corners to the {edge} island edge",
                shell.FillContains(new Point(1,1))==(edge is "Top" or "Left")&&
                shell.FillContains(new Point(seam.Width-1,1))==(edge is "Top" or "Right")&&
                shell.FillContains(new Point(1,seam.Height-1))==(edge is "Bottom" or "Left")&&
                shell.FillContains(new Point(seam.Width-1,seam.Height-1))==(edge is "Bottom" or "Right"));
        }
    }

    private static void VolumeKeys(Action<string,bool> check)
    {
        var policy=new VolumeKeyPolicy();int callbacks=0;
        bool Accept(VolumeKeyAction action){callbacks++;return true;}
        bool unrelated=policy.Process(0x41,true,Accept);
        check("Volume key policy leaves unrelated input untouched",!unrelated&&callbacks==0);
        bool down=policy.Process(0xAF,true,Accept),repeat=policy.Process(0xAF,true,Accept),up=policy.Process(0xAF,false,Accept);
        check("Accepted volume key owns repeats and its matching release",down&&repeat&&up&&callbacks==2);
        bool fallbackDown=policy.Process(0xAE,true,_=>false);
        int before=callbacks;bool fallbackRepeat=policy.Process(0xAE,true,Accept),fallbackUp=policy.Process(0xAE,false,Accept);
        check("Passed volume gesture keeps repeats and release on the original route",!fallbackDown&&!fallbackRepeat&&!fallbackUp&&callbacks==before);
        bool first=policy.Process(0xAF,true,Accept),lost=policy.Process(0xAF,true,_=>false);
        before=callbacks;bool remainsPassed=policy.Process(0xAF,true,Accept),release=policy.Process(0xAF,false,Accept);
        check("Availability loss passes the rest of the gesture without taking it back",first&&!lost&&!remainsPassed&&!release&&callbacks==before);
        bool recovered=policy.Process(0xAF,true,Accept),recoveredUp=policy.Process(0xAF,false,Accept);
        check("A new volume gesture can recover after fallback",recovered&&recoveredUp);
        bool exception=policy.Process(0xAD,true,_=>throw new InvalidOperationException("fixture"));
        bool exceptionUp=policy.Process(0xAD,false,Accept);
        check("Volume key callback failure preserves the Windows fallback",!exception&&!exceptionUp);
        check("A volume key hook that Windows dropped is renewed, a working or unused one is left alone",VolumeKeyHook.NeedsRenewal(false,true)&&!VolumeKeyHook.NeedsRenewal(true,true)&&!VolumeKeyHook.NeedsRenewal(false,false));
        VolumeKeyAction? received=null;bool mute=policy.Process(0xAD,true,action=>{received=action;return true;});
        bool muteUp=policy.Process(0xAD,false,Accept);
        check("Mute virtual key maps to the mute action",mute&&muteUp&&received==VolumeKeyAction.Mute);
    }
}
