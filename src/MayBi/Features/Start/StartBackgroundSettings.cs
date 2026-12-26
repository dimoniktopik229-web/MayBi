using System;

namespace MayBi;

public sealed partial class Settings
{
    public string StartBackgroundPath {get;set;}="";
    public double StartBackgroundDim {get;set;}=48;
    public double StartBackgroundSaturation {get;set;}=100;
    public double StartBackgroundOpacity {get;set;}=100;
    public double StartBackgroundBlur {get;set;}=0;
    public double StartBackdropBlur {get;set;}=.35;
    public string StartBackgroundFit {get;set;}="Cover";
    // An opaque menu without the desktop behind it.
    public bool StartBackgroundSolid {get;set;}
    internal void NormalizeStartBackground()
    {
        StartBackgroundPath??="";
        StartBackgroundDim=double.IsFinite(StartBackgroundDim)?Math.Clamp(StartBackgroundDim,0,85):48;
        StartBackgroundSaturation=double.IsFinite(StartBackgroundSaturation)?Math.Clamp(StartBackgroundSaturation,0,200):100;
        StartBackgroundOpacity=double.IsFinite(StartBackgroundOpacity)?Math.Clamp(StartBackgroundOpacity,0,100):100;
        StartBackgroundBlur=double.IsFinite(StartBackgroundBlur)?Math.Clamp(StartBackgroundBlur,0,30):0;
        StartBackdropBlur=double.IsFinite(StartBackdropBlur)?Math.Clamp(StartBackdropBlur,0,1):.35;
        if(StartBackgroundFit is not ("Cover" or "Contain"))StartBackgroundFit="Cover";
    }
}
