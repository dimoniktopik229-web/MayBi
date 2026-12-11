using System;
using System.Linq;

namespace MayBi;

public sealed partial class Settings
{
    // The theme applied last; "Custom" once the owner changes a value by hand.
    public string MayDockLibraryTheme {get;set;}="Custom";
}

// One-click looks for the library. A theme only sets existing library
// preferences, so every value stays adjustable afterwards.
internal static class MayDockLibraryThemes
{
    internal sealed record Theme(string Id,string Caption,string Note,int Blur,int Dim,string Shape,int Shadow,string LabelMode,int LabelSize);
    internal static readonly Theme[] All=
    [
        new("Glass","Glass","Soft blurred wallpaper and rounded icons with a gentle shadow.",40,12,"Rounded",35,"Always",13),
        new("Minimal","Minimal","Clear wallpaper, original icons, names only on hover.",0,0,"Original",0,"Hover",12),
        new("Neon","Neon","Dark backdrop, round icons with a strong glow.",0,55,"Circle",85,"Always",13),
    ];
    internal static Theme? Find(string? id)=>All.FirstOrDefault(t=>t.Id.Equals(id,StringComparison.OrdinalIgnoreCase));

    internal static bool Apply(Settings s,string id)
    {
        if(Find(id) is not {} theme)return false;
        s.MayDockLibraryBlur=theme.Blur;s.MayDockLibraryDim=theme.Dim;s.MayDockLibraryIconShape=theme.Shape;
        s.MayDockLibraryShadow=theme.Shadow;s.MayDockLibraryLabelMode=theme.LabelMode;s.MayDockLibraryLabelSize=theme.LabelSize;
        s.MayDockLibraryShowNames=true;s.MayDockLibraryTheme=theme.Id;
        // Page overrides would hide the theme on those pages.
        foreach(var page in s.MayDockLibraryPages)
        {page.IconShape="Inherit";page.Blur=null;page.Shadow=null;page.LabelMode="Inherit";page.LabelSize=null;page.ShowNames=null;}
        return true;
    }

    internal static void Normalize(Settings s)
    {if(s.MayDockLibraryTheme!="Custom"&&Find(s.MayDockLibraryTheme)==null)s.MayDockLibraryTheme="Custom";}
}
