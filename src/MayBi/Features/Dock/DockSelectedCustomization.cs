using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows.Media;

namespace MayBi;

public sealed record MayDockItemAppearance(string Accent="",string Indicator="",string Background="",int SizePercent=100,string Alignment="Center",string FolderStyle="Mosaic",int BackgroundOpacity=100);
public enum MayDockDividerKind { Line, SmallSpace, LargeSpace }
public enum MayStageAppPreference { Priority, Pinned, Excluded }

public sealed partial class Settings
{
    public Dictionary<string,MayDockItemAppearance> MayDockItemAppearances {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string,MayDockDividerKind> MayDockDividers {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string,MayStageAppPreference> MayStageAppPreferences {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public List<MayDockSavedLayout> MayDockSavedLayouts {get;set;}=[];
    public MayDockDisplayProfile? MayDockPreviousLayout {get;set;}
    public MayDockLibraryLayoutSnapshot? MayDockPreviousLibraryLayout {get;set;}
}

public sealed record MayDockSavedLayout(string Name,MayDockDisplayProfile Layout,MayDockLibraryLayoutSnapshot? Library=null);

internal static class DockAppearancePolicy
{
    internal static bool ValidColor(string? color)=>color is {Length:7}&&color[0]=='#'&&color.Skip(1).All(Uri.IsHexDigit);
    private static string NormalizeColor(string? color)=>ValidColor(color)?color!.ToUpperInvariant():"";
    internal static MayDockItemAppearance Normalize(MayDockItemAppearance value)=>new(
        NormalizeColor(value.Accent),NormalizeColor(value.Indicator),NormalizeColor(value.Background),
        Math.Clamp(value.SizePercent,65,100),value.Alignment is "Center" or "Leading" or "Trailing"?value.Alignment:"Center",
        value.FolderStyle is "Mosaic" or "Glyph" or "Stack"?value.FolderStyle:"Mosaic",Math.Clamp(value.BackgroundOpacity,0,100));
    internal static MayDockItemAppearance Get(IMayDockSurfaceSettings settings,string id)=>settings.MayDockItemAppearances.TryGetValue(id,out var value)&&value!=null?value:new();
    internal static Brush? Brush(string? color,byte opacity=255)
    {
        if(Accessibility.HighContrast||!ValidColor(color))return null;
        var c=(Color)ColorConverter.ConvertFromString(color!)!;var brush=new SolidColorBrush(Color.FromArgb(opacity,c.R,c.G,c.B));brush.Freeze();return brush;
    }
    internal static void Set(IMayDockSurfaceSettings settings,string id,MayDockItemAppearance appearance)
    {
        if(!DockPersonalization.ValidId(id))return;appearance=Normalize(appearance);
        if(appearance==new MayDockItemAppearance())settings.MayDockItemAppearances.Remove(id);else settings.MayDockItemAppearances[id]=appearance;
    }
    internal static void ApplyArtwork(System.Windows.Controls.Border frame,MayDockItemAppearance value,bool horizontal=true)
    {
        var background=Brush(value.Background,(byte)(220*value.BackgroundOpacity/100))??Brush(value.Accent,(byte)(56*value.BackgroundOpacity/100));
        if(background==null&&value.BackgroundOpacity!=100){background=frame.Background.CloneCurrentValue();background.Opacity*=value.BackgroundOpacity/100d;background.Freeze();}
        if(background!=null)frame.Background=background;
        var outline=Brush(value.Accent,220);
        if(outline!=null){frame.BorderBrush=outline;frame.BorderThickness=new(.85);}
        double scale=value.SizePercent/100d;frame.LayoutTransform=new ScaleTransform(scale,scale);
        frame.HorizontalAlignment=horizontal?value.Alignment switch{"Leading"=>System.Windows.HorizontalAlignment.Left,"Trailing"=>System.Windows.HorizontalAlignment.Right,_=>System.Windows.HorizontalAlignment.Center}:System.Windows.HorizontalAlignment.Center;
        frame.VerticalAlignment=!horizontal?value.Alignment switch{"Leading"=>System.Windows.VerticalAlignment.Top,"Trailing"=>System.Windows.VerticalAlignment.Bottom,_=>System.Windows.VerticalAlignment.Center}:System.Windows.VerticalAlignment.Center;
    }
    internal static void FolderArtwork(System.Windows.Controls.Border frame,string style,double size,bool tile=false)
    {
        if(tile){frame.Background=DockTileLook.Plate;frame.Child=null;}double part=tile?.82:1;
        if(style=="Glyph"){frame.Child=Icons.Create("folder",size*.82*part,MayFinderAppearance.Ink);return;}
        var grid=new System.Windows.Controls.Grid{Width=size,Height=size};
        for(int i=0;i<3;i++)
        {
            var layer=Icons.Create("folder",size*.72*part,MayFinderAppearance.Ink);
            layer.HorizontalAlignment=System.Windows.HorizontalAlignment.Center;layer.VerticalAlignment=System.Windows.VerticalAlignment.Center;
            layer.RenderTransform=new TranslateTransform((i-1)*size*.12,(i-1)*size*.10);layer.Opacity=.60+i*.2;grid.Children.Add(layer);
        }
        frame.Child=grid;
    }
    internal static void Normalize(IMayDockSurfaceSettings settings)
    {
        settings.MayDockItemAppearances=(settings.MayDockItemAppearances??new()).Where(p=>DockPersonalization.ValidId(p.Key)&&p.Value!=null)
            .DistinctBy(p=>p.Key,StringComparer.OrdinalIgnoreCase).Take(4096).Select(p=>new KeyValuePair<string,MayDockItemAppearance>(p.Key,Normalize(p.Value)))
            .Where(p=>p.Value!=new MayDockItemAppearance()).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.OrdinalIgnoreCase);
        settings.MayDockDividers=(settings.MayDockDividers??new()).Where(p=>DockPersonalization.ValidId(p.Key)&&Enum.IsDefined(p.Value))
            .DistinctBy(p=>p.Key,StringComparer.OrdinalIgnoreCase).Take(256).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.OrdinalIgnoreCase);
        settings.MayStageAppPreferences=(settings.MayStageAppPreferences??new()).Where(p=>ValidStageId(p.Key)&&Enum.IsDefined(p.Value))
            .DistinctBy(p=>p.Key,StringComparer.OrdinalIgnoreCase).Take(4096).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.OrdinalIgnoreCase);
    }
    private static bool ValidStageId(string id)=>DockPersonalization.ValidId(id)&&!DockPersonalization.Utility(id)&&!DockAppGroupPolicy.IsGroupId(id);
    internal static MayStageAppPreference? StagePreference(IMayDockSurfaceSettings settings,DockWindow window)
    {
        if(!DockPinPolicy.Valid(window.Shortcut))return null;
        return settings.MayStageAppPreferences.TryGetValue(DockPinPolicy.Identity(window.Shortcut),out var value)?value:null;
    }
    internal static DockWindow[] StageOrder(IMayDockSurfaceSettings settings,IEnumerable<DockWindow> stable)=>stable
        .Where(w=>StagePreference(settings,w)!=MayStageAppPreference.Excluded)
        .OrderBy(w=>StagePreference(settings,w) switch{MayStageAppPreference.Pinned=>0,MayStageAppPreference.Priority=>1,_=>2}).ToArray();
    internal static string Signature(IMayDockSurfaceSettings settings)=>JsonSerializer.Serialize(settings.MayDockItemAppearances)+"/"+JsonSerializer.Serialize(settings.MayDockDividers);
}

internal static class DockSavedLayoutPolicy
{
    internal static MayDockDisplayProfile Capture(IMayDockSurfaceSettings settings)=>MayDockDisplayProfilePolicy.Capture(settings,"saved-layout","Saved layout");
    internal static MayDockSavedLayout Capture(Settings global,IMayDockSurfaceSettings surface,string name)
        =>new(name,Capture(surface),DockMineLayoutPolicy.Capture(global));
    internal static bool ValidName(string? name)=>DockPersonalization.ValidName(name);
    internal static void Normalize(MayDockSavedLayout item)
    {
        item.Layout.Normalize();if(item.Library!=null)DockMineLayoutPolicy.Normalize(item.Library);
    }
    internal static void Normalize(Settings settings)
    {
        settings.MayDockSavedLayouts=(settings.MayDockSavedLayouts??[]).Where(l=>l!=null&&ValidName(l.Name)&&l.Layout!=null)
            .DistinctBy(l=>l.Name,StringComparer.OrdinalIgnoreCase).Take(48).ToList();
        foreach(var item in settings.MayDockSavedLayouts)Normalize(item);
        settings.MayDockPreviousLayout?.Normalize();
        if(settings.MayDockPreviousLayout==null)settings.MayDockPreviousLibraryLayout=null;
        else if(settings.MayDockPreviousLibraryLayout!=null)DockMineLayoutPolicy.Normalize(settings.MayDockPreviousLibraryLayout);
    }
    // Keep legacy, surface-only layouts compatible. They never replace Mine,
    // and their previous-state recovery also leaves Mine alone.
    internal static void Apply(Settings global,IMayDockSurfaceSettings target,MayDockDisplayProfile source)
        =>Apply(global,target,new MayDockSavedLayout("",source));
    internal static void Apply(Settings global,IMayDockSurfaceSettings target,MayDockSavedLayout source)
    {
        var monitor=target.MayDockMonitor;var stageMonitor=target.MayStageMonitor;
        global.MayDockPreviousLayout=Capture(target);
        global.MayDockPreviousLibraryLayout=source.Library==null?null:DockMineLayoutPolicy.Capture(global);
        // Legacy layouts captured shared metadata before personal pages could be
        // explicitly included. Do not overwrite current Mine names and icons.
        var legacyMetadata=source.Library==null&&ReferenceEquals(global,target)?DockMineLayoutPolicy.CaptureMetadata(global):null;
        if(source.Library!=null)DockMineLayoutPolicy.Apply(global,source.Library);
        MayDockDisplayProfilePolicy.Copy(source.Layout,target);MayDockDisplayProfilePolicy.Normalize(target);
        if(legacyMetadata!=null)DockMineLayoutPolicy.RestoreMetadata(global,legacyMetadata);
        // A layout imported from another machine must not select an absent screen.
        target.MayDockMonitor=monitor;target.MayStageMonitor=stageMonitor;
    }
    internal static MayDockSavedLayout? Previous(Settings global,IMayDockSurfaceSettings target)
    {
        if(global.MayDockPreviousLayout is not {} previous||!string.Equals(previous.MayDockMonitor,target.MayDockMonitor,StringComparison.OrdinalIgnoreCase)
            ||!string.Equals(previous.MayStageMonitor,target.MayStageMonitor,StringComparison.OrdinalIgnoreCase))return null;
        return new("",previous,global.MayDockPreviousLibraryLayout);
    }
}