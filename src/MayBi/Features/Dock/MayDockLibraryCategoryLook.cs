using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Media;

namespace MayBi;

public sealed partial class Settings
{
    // Category id (Games, Applications, Utilities, System, Other) to a palette
    // colour and a glyph. A missing entry keeps the category's own look.
    public Dictionary<string,string> MayDockLibraryCategoryColors {get;set;}=new(StringComparer.Ordinal);
    public Dictionary<string,string> MayDockLibraryCategoryIcons {get;set;}=new(StringComparer.Ordinal);
}

// Own colour and icon for each library category. Only the category list, the
// list view and the settings preview read it; app icons are never recoloured.
internal static class MayDockLibraryCategoryLook
{
    internal static readonly (string Hex,string Caption)[] Palette=
    [
        ("#5B8CFF","Blue"),("#38BDF8","Sky"),("#2DD4BF","Teal"),("#4ADE80","Green"),("#FACC15","Yellow"),
        ("#FB923C","Orange"),("#F87171","Red"),("#F472B6","Pink"),("#A78BFA","Violet"),("#CBD5E1","Silver"),
    ];
    internal static readonly (string Glyph,string Caption)[] Glyphs=
    [
        ("nav-launch","Applications"),("gamepad","Games"),("nav-tools","Tools"),("windows-settings","System"),("folder","Folder"),
        ("tiles","Tiles"),("sparkles","Sparkles"),("music","Music"),("image","Pictures"),("settings-film","Video"),
        ("chat","Messages"),("notes","Notes"),("settings-cpu","Chip"),("layers","Layers"),("downloads","Downloads"),("coffee","Coffee"),
    ];

    internal static string DefaultGlyph(string? category)=>category switch
    {
        null or "All"=>"tiles",
        "Games"=>"gamepad",
        "Utilities"=>"nav-tools",
        "System"=>"windows-settings",
        "Other"=>"folder",
        _=>"nav-launch",
    };

    internal static bool Customizable(string? category)=>category!=null&&MayDockCategorization.Categories.Contains(category);

    internal static string Glyph(Settings s,string? category)
        =>Customizable(category)&&s.MayDockLibraryCategoryIcons.TryGetValue(category!,out var glyph)&&IsGlyph(glyph)?glyph:DefaultGlyph(category);

    internal static Color? Tint(Settings s,string? category)
    {
        if(!Customizable(category)||!s.MayDockLibraryCategoryColors.TryGetValue(category!,out var hex))return null;
        return TryParse(hex,out var color)?color:null;
    }

    internal static bool IsCustomized(Settings s,string category)
        =>s.MayDockLibraryCategoryColors.ContainsKey(category)||s.MayDockLibraryCategoryIcons.ContainsKey(category);

    internal static void SetColor(Settings s,string category,string? hex)
    {
        if(!Customizable(category))return;
        if(hex!=null&&TryParse(hex,out _))s.MayDockLibraryCategoryColors[category]=hex.ToUpperInvariant();
        else s.MayDockLibraryCategoryColors.Remove(category);
    }

    internal static void SetGlyph(Settings s,string category,string? glyph)
    {
        if(!Customizable(category))return;
        // Choosing the category's own glyph is the same as no choice at all.
        if(glyph!=null&&IsGlyph(glyph)&&glyph!=DefaultGlyph(category))s.MayDockLibraryCategoryIcons[category]=glyph;
        else s.MayDockLibraryCategoryIcons.Remove(category);
    }

    internal static void Reset(Settings s,string? category=null)
    {
        if(category==null){s.MayDockLibraryCategoryColors.Clear();s.MayDockLibraryCategoryIcons.Clear();return;}
        s.MayDockLibraryCategoryColors.Remove(category);s.MayDockLibraryCategoryIcons.Remove(category);
    }

    internal static void Normalize(Settings s)
    {
        var colors=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var (key,value) in s.MayDockLibraryCategoryColors??[])
            if(Canonical(key) is {} category&&value!=null&&TryParse(value,out _))colors[category]=value.Trim().ToUpperInvariant();
        var icons=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var (key,value) in s.MayDockLibraryCategoryIcons??[])
            if(Canonical(key) is {} category&&IsGlyph(value)&&value!=DefaultGlyph(category))icons[category]=value;
        s.MayDockLibraryCategoryColors=colors;s.MayDockLibraryCategoryIcons=icons;
    }

    internal static bool IsGlyph(string? glyph)=>glyph!=null&&Glyphs.Any(g=>g.Glyph==glyph);

    // Any #RRGGBB is accepted so a hand-edited or newer backup keeps its colour.
    internal static bool TryParse(string? hex,out Color color)
    {
        color=default;hex=hex?.Trim();
        if(hex is not {Length:7}||hex[0]!='#'||!uint.TryParse(hex.AsSpan(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out uint value))return false;
        color=Color.FromRgb((byte)(value>>16),(byte)(value>>8),(byte)value);return true;
    }

    internal static Color WithAlpha(Color color,double alpha)=>Color.FromArgb((byte)Math.Round(Math.Clamp(alpha,0,1)*255),color.R,color.G,color.B);

    // Lifts dark choices so the glyph stays readable on the dark library glass.
    internal static Color Readable(Color color)
    {
        double luminance=(.2126*color.R+.7152*color.G+.0722*color.B)/255;
        if(luminance>=.45)return color;
        double mix=Math.Clamp((.45-luminance)/.45,0,1)*.6;
        byte Lift(byte channel)=>(byte)Math.Round(channel+(255-channel)*mix);
        return Color.FromRgb(Lift(color.R),Lift(color.G),Lift(color.B));
    }

    private static string? Canonical(string? key)=>MayDockCategorization.Categories.FirstOrDefault(c=>c.Equals(key,StringComparison.OrdinalIgnoreCase));
}
