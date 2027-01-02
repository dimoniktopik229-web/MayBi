using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// Visual properties only: the pack deliberately does not contain placement,
// pins, pages, accounts or any application/launch configuration.
public sealed class AppearancePack
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Name {get;set;}="";
    public string Style {get;set;}="Glass";
    public string Palette {get;set;}="Neutral";
    public string Tint {get;set;}="#909090";
    public double TintStrength {get;set;}=.65;
    public double GlassOpacity {get;set;}=.65;
    public double GlassStrength {get;set;}=1;
    public double CornerRadius {get;set;}=16;
    public string Accent {get;set;}="#FFFFFF";
    public string UiAccent {get;set;}=SettingsTheme.DefaultAccent;
    public Dictionary<string, string>? SurfaceAccents {get;set;}
    public string IslandColor {get;set;}="#000000";
    public bool? SameColor {get;set;}
    public string CollapsedColor {get;set;}="#000000";
    public double CollapsedOpacity {get;set;}=1;
    public bool BoldHeadings {get;set;}=true;
    public bool BoldMediaTitle {get;set;}=true;
    public string IconShape {get;set;}="Rounded";
    public int IconShadow {get;set;}
    public int LibraryLabelSize {get;set;}=13;
}

public sealed partial class Settings
{
    public List<AppearancePack> AppearancePacks {get;set;}=[];
    public AppearancePack? PreviousAppearance {get;set;}
    // Shared accent for MayBi surfaces.
    public string UiAccent {get;set;}=SettingsTheme.DefaultAccent;
}

internal static class AppearancePackPolicy
{
    internal static readonly (string Caption,AppearancePack Pack)[] BuiltIn=
    [
        ("Wallpaper glass",new(){Style="Glass",GlassOpacity=.55,GlassStrength=1,Palette="Wallpaper",TintStrength=.75,CornerRadius=20,IconShadow=10,UiAccent="#D9CCFF"}),
        ("Pure white",new(){Style="Light",GlassOpacity=.65,CornerRadius=16,IconShape="Rounded",IconShadow=6,UiAccent="#4F6BFF",Accent="#4F6BFF"}),
        ("Pure black",new(){Style="Dark",GlassOpacity=.9,GlassStrength=.4,CornerRadius=16,IconShape="Rounded",IconShadow=0,UiAccent="#FFFFFF"}),
        ("Graphite",new(){Style="Glass",GlassOpacity=.85,GlassStrength=.6,Palette="Custom",Tint="#6F7782",TintStrength=.35,CornerRadius=16,IconShadow=4,UiAccent="#9FD3FF",Accent="#9FD3FF"}),
        ("Clear neutral glass",new(){Style="Glass",GlassOpacity=.35,GlassStrength=1,Palette="Neutral",CornerRadius=20,IconShadow=8}),
        ("Soft warm glass",new(){Style="Glass",GlassOpacity=.62,Palette="Warm",CornerRadius=18,IconShadow=18,Accent="#F1DBAD"}),
        ("Quiet matte",new(){Style="Glass",GlassOpacity=.91,GlassStrength=.65,CornerRadius=12,IconShadow=0,BoldMediaTitle=false}),
        ("Light minimal",new(){Style="Light",GlassOpacity=.65,CornerRadius=12,IconShape="Original",BoldMediaTitle=false}),
        ("Dark minimal",new(){Style="Dark",GlassOpacity=.65,CornerRadius=12,IconShape="Original",BoldMediaTitle=false})
    ];
    private static double Number(double value,double min,double max,double fallback)=>double.IsFinite(value)?Math.Clamp(value,min,max):fallback;
    private static string Color(string? color,string fallback)=>color is {Length:7 or 9}&&color[0]=='#'&&uint.TryParse(color.AsSpan(1),System.Globalization.NumberStyles.HexNumber,null,out _)?color:fallback;
    internal static AppearancePack Capture(Settings s,string name="")=>new(){Name=name,Style=s.MayFinderStyle,Palette=s.GlassPalette,Tint=s.GlassTintColor,TintStrength=s.GlassTintStrength,GlassOpacity=s.GlassOpacity,GlassStrength=s.GlassStrength,CornerRadius=s.Radius,Accent=s.Accent,UiAccent=s.UiAccent,SurfaceAccents=ThemePalette.NormalizeOverrides(s.SurfaceAccents),IslandColor=s.Background,SameColor=s.CollapsedSameColor,CollapsedColor=s.CollapsedBackground,CollapsedOpacity=s.CollapsedOpacity,BoldHeadings=s.BoldHeadings,BoldMediaTitle=s.BoldMediaTitle,IconShape=s.MayDockLibraryIconShape,IconShadow=s.MayDockLibraryShadow,LibraryLabelSize=s.MayDockLibraryLabelSize};
    internal static Dictionary<string,string> PaletteOverrides(AppearancePack pack)=>pack.SurfaceAccents is {} overrides
        ?ThemePalette.NormalizeOverrides(overrides):ThemePalette.LegacyOverrides(pack.Accent,pack.UiAccent);

    internal static Settings PreviewPalette(AppearancePack pack)=>new()
    {
        UiAccent=pack.UiAccent,SurfaceAccents=PaletteOverrides(pack),ThemeMigrated=true
    };
    internal static void Normalize(AppearancePack p)
    {
        if(!Guid.TryParseExact(p.Id,"N",out _))p.Id=Guid.NewGuid().ToString("N");p.Name=(p.Name??"").Trim();if(p.Name.Length>64)p.Name=p.Name[..64];
        if(p.Style is not ("Glass" or "Light" or "Dark" or "System"))p.Style="Glass";
        if(p.Palette is not ("Neutral" or "Original" or "Warm" or "Custom" or "Wallpaper" or "Paint"))p.Palette="Neutral";
        p.Tint=Color(p.Tint,"#909090");p.Accent=Color(p.Accent,"#FFFFFF");p.UiAccent=Color(p.UiAccent,SettingsTheme.DefaultAccent);p.IslandColor=Color(p.IslandColor,"#000000");p.CollapsedColor=Color(p.CollapsedColor,"#000000");
        if(p.SurfaceAccents!=null)p.SurfaceAccents=ThemePalette.NormalizeOverrides(p.SurfaceAccents);
        p.TintStrength=Number(p.TintStrength,0,1,.65);p.GlassOpacity=Number(p.GlassOpacity,.2,1,.65);p.GlassStrength=Number(p.GlassStrength,0,1,1);p.CornerRadius=Number(p.CornerRadius,0,64,16);p.CollapsedOpacity=Number(p.CollapsedOpacity,.2,1,1);
        if(!MayDockLibraryAdvanced.Shapes.Contains(p.IconShape))p.IconShape="Rounded";p.IconShadow=Math.Clamp(p.IconShadow,0,100);p.LibraryLabelSize=Math.Clamp(p.LibraryLabelSize,10,20);
    }
    internal static void Normalize(Settings s){s.UiAccent=Color(s.UiAccent,SettingsTheme.DefaultAccent);s.AppearancePacks=(s.AppearancePacks??[]).Where(p=>p!=null).Take(32).ToList();foreach(var p in s.AppearancePacks)Normalize(p);s.AppearancePacks=s.AppearancePacks.DistinctBy(p=>p.Id).ToList();if(s.PreviousAppearance!=null)Normalize(s.PreviousAppearance);}
    internal static void Apply(Settings s,AppearancePack p,bool remember=true)
    {
        Normalize(p);if(remember)s.PreviousAppearance=Capture(s);
        s.MayFinderStyle=p.Style;s.GlassPalette=p.Palette;s.GlassTintColor=p.Tint;s.GlassTintStrength=p.TintStrength;s.GlassOpacity=p.GlassOpacity;s.GlassStrength=p.GlassStrength;s.Radius=p.CornerRadius;s.Accent=p.Accent;s.UiAccent=p.UiAccent;s.Background=p.IslandColor;s.CollapsedSameColor=p.SameColor;s.CollapsedBackground=p.CollapsedColor;s.CollapsedOpacity=p.CollapsedOpacity;s.BoldHeadings=p.BoldHeadings;s.BoldMediaTitle=p.BoldMediaTitle;s.MayDockLibraryIconShape=p.IconShape;s.MayDockLibraryShadow=p.IconShadow;s.MayDockLibraryLabelSize=p.LibraryLabelSize;
        s.SurfaceAccents=PaletteOverrides(p);s.ThemeMigrated=true;
    }
    internal static bool Restore(Settings s){if(s.PreviousAppearance is not {} p)return false;Apply(s,p);return true;}
}
