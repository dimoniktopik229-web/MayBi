using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MayBi;
public sealed partial class Settings
{
 public string MayFinderStyle {get;set;}="Glass";
 public bool MayFinderRightCapsuleEnabled {get;set;}=true;
 public bool MayFinderTrafficEnabled {get;set;}=true;
 public bool MayFinderCpuEnabled {get;set;}=true;
 public bool MayFinderRamEnabled {get;set;}=true;
 public bool MayFinderGpuEnabled {get;set;}=true;
 public bool MayFinderNetworkEnabled {get;set;}=true;
 public bool NetworkCountersAutomatic {get;set;}=false;
}
internal static class MayFinderAppearance
{
 private static readonly DependencyProperty PreserveProperty=DependencyProperty.RegisterAttached("MayFinderOwnColors",typeof(bool),typeof(MayFinderAppearance),new PropertyMetadata(false));
 internal static void Preserve(FrameworkElement element)=>element.SetValue(PreserveProperty,true);
 internal static string EffectiveStyle=>Live.Style;
 internal static string ResolveStyle(string? style,bool systemLight)=>style=="System"?(systemLight?"Light":"Dark"):style??"Glass";
 internal static bool Light=>EffectiveStyle=="Light";
 internal static Brush Surface=>Live.Surface;
 internal static Brush Capsule=>Live.Capsule;
 internal static Brush Ink=>Live.Ink;
 internal static Brush Muted=>Live.Muted;
 internal static Brush Tile=>Live.Tile;
 internal static Brush Line=>Live.Line;
 internal static Brush Island=>Accessibility.HighContrast?SystemColors.WindowBrush:!Motion.SimplifyEffects&&App.Current?.Settings?.MayFinderStyle=="Glass"?GlassTransparency.Apply(SurfaceMaterial.GlassIsland):Surface;
 // SurfaceBorder retains the .7 DIP child inset in every theme and paints only
 // its single inset highlight in Glass, avoiding a second standard Border rim.
 internal static Border Card(UIElement child,double radius=18,bool capsule=false)=>Live.Card(child,radius,capsule);
 internal static Palette Live=>default;
 internal static Palette For(Settings draft)=>new(draft);
 internal readonly struct Palette(Settings? draft)
 {
  private Settings? Settings=>draft??App.Current?.Settings;
  internal string Style=>ResolveStyle(Settings?.MayFinderStyle,ThemeInk.SystemLight);
  internal bool Light=>Style=="Light";
  private bool Simplified=>draft!=null?MonitoringPolicy.SimplifyEffects(draft):Motion.SimplifyEffects;
  private bool Glass=>!Simplified&&!Accessibility.HighContrast&&Settings?.MayFinderStyle=="Glass";
  internal Brush Surface=>GlassTransparency.Apply(Accessibility.HighContrast?SystemColors.WindowBrush:
      Style switch{"Light"=>SurfaceMaterial.Light,"Dark"=>SurfaceMaterial.Dark,_=>Simplified?SurfaceMaterial.Dark:SurfaceMaterial.Glass},draft);
  internal Brush Capsule=>Glass?GlassTransparency.Apply(SurfaceMaterial.GlassLens,draft):Surface;
  internal Brush Ink=>Accessibility.HighContrast?SystemColors.WindowTextBrush:Light?UI.Brush("#202331"):Brushes.White;
  internal Brush Muted=>Accessibility.HighContrast?SystemColors.GrayTextBrush:UI.Brush(Light?"#626575":Style=="Dark"?"#ADB0C0":"#E6E6E6");
  internal Brush Tile=>Accessibility.HighContrast?SystemColors.WindowBrush:Light?UI.Brush("#EDF1F4"):Style=="Dark"?UI.Brush("#15191D"):GlassTransparency.Apply(SurfaceMaterial.GlassTile,draft);
  internal Brush Line=>Accessibility.HighContrast?SystemColors.WindowTextBrush:Light?UI.Brush("#D3DCE3"):Style=="Dark"?UI.Brush("#343C43"):GlassTransparency.Apply(SurfaceMaterial.Highlight,draft);
  internal Border Card(UIElement child,double radius=18,bool capsule=false)=>new SurfaceBorder
  {
   Capsule=capsule,GlassOverride=draft==null?null:Glass,Background=capsule?Capsule:Surface,
   BorderBrush=Line,BorderThickness=new(.7),Padding=capsule?new Thickness(SurfaceBorder.CapsuleShoulderPadding,0,SurfaceBorder.CapsuleShoulderPadding,0):new Thickness(0),
   CornerRadius=new(radius),Tag="MayFinderSurface",Child=child
  };
 }
 private static bool SharedSurface(Brush? brush)=>GlassTransparency.Is(brush,SurfaceMaterial.Glass)||GlassTransparency.Is(brush,SurfaceMaterial.GlassLens)||ReferenceEquals(brush,SurfaceMaterial.Dark)||ReferenceEquals(brush,SurfaceMaterial.Light);
 private static bool SharedTile(Brush? brush)=>GlassTransparency.Is(brush,SurfaceMaterial.GlassTile)||brush is SolidColorBrush solid&&solid.Color.ToString() is "#FFEDF1F4" or "#FF15191D" or "#FFE4E4EC" or "#FF30323E";
 private static bool IsThemeInk(Color color)=>color.ToString() is "#FF202331" or "#FFFFFFFF" or "#FFF2F3F5";
 private static bool Neutral(Brush? brush)=>brush is SolidColorBrush solid && !SettingsTheme.Owns(solid) && solid.Color.A>0 && solid.Color.R<85 && solid.Color.G<85 && solid.Color.B<95 && Math.Abs(solid.Color.R-solid.Color.G)<18;
 internal static void Apply(FrameworkElement root)
 {
  // A dropdown overlays existing content. Keep its separate opaque surface even
  // when the control itself uses glass; its template opts out of surface repaint.
  root.Resources["PopupFill"]=Accessibility.HighContrast?SystemColors.WindowBrush:Light?SurfaceMaterial.Light:SurfaceMaterial.Dark;
  root.Resources["PopupText"]=Ink;root.Resources["PopupBorder"]=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush(Light?"#9EAAB6":"#48525C");
  root.Resources["PopupSelectionFill"]=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush(Light?"#DCE5EE":"#303B46");
  root.Resources["PopupSelectionText"]=Accessibility.HighContrast?SystemColors.HighlightTextBrush:Ink;
  root.Resources["ControlFill"]=Tile;root.Resources["ControlBorder"]=Line;root.Resources["ControlText"]=Ink;root.Resources["SelectionFill"]=Tile;root.Resources["SelectionText"]=Ink;root.Resources["Accent"]=Light?UI.Brush("#5666C8"):Ink;root.Resources["TrackFill"]=Light?UI.Brush("#BFC3D2"):Tile;root.Resources["SwitchKnob"]=Ink;root.Resources["CheckedFill"]=Light?UI.Brush("#5666C8"):Ink;root.Resources["CheckedText"]=Light?Brushes.White:Tile;
  if(!hooked.TryGetValue(root,out _)){hooked.Add(root,new());root.Loaded+=(_,_)=>{root.ApplyTemplate();ApplyCore(root,new());};}
  root.ApplyTemplate();ApplyCore(root,new());
 }
 private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement,object> hooked=new();
 private static void ApplyCore(FrameworkElement root,HashSet<DependencyObject> seen)
 {
  if(!seen.Add(root) || (bool)root.GetValue(PreserveProperty))return;
  if(root.Tag is string marker && marker=="MayFinderPreserve")return;
  if(root is TextBlock text){var color=(text.Foreground as SolidColorBrush)?.Color;var ui=(UI.Muted as SolidColorBrush)?.Color;text.Foreground=color==(SettingsTheme.Quiet as SolidColorBrush)?.Color?SettingsTheme.Quiet:color==ui || color?.ToString() is "#FFADB0C0" or "#FF626575" or "#FF858C96" or "#FFE2EDF4" or "#FFE6E6E6"?Muted:Ink;}
  if(root is Control control){control.Foreground=Ink;if(SharedSurface(control.Background))control.Background=Surface;else if(SharedTile(control.Background)||Neutral(control.Background))control.Background=Tile;}
  if(root is System.Windows.Shapes.Path icon){if(icon.Fill is SolidColorBrush fill && (IsThemeInk(fill.Color)||fill.Color.R>180 && fill.Color.G>180 && fill.Color.B>180))icon.Fill=Ink;if(icon.Stroke is SolidColorBrush stroke && (IsThemeInk(stroke.Color)||stroke.Color.R>180 && stroke.Color.G>180 && stroke.Color.B>180))icon.Stroke=Ink;}
  if(root is Border border){if(border.Tag is string surfaceTag && surfaceTag=="MayFinderSurface")border.Background=border is SurfaceBorder {Capsule:true}?Capsule:Surface;else if(SharedSurface(border.Background))border.Background=Surface;else if(SharedTile(border.Background)||Neutral(border.Background))border.Background=Tile;if(border.BorderThickness!=new Thickness(0)&&(border.BorderBrush==null||!SettingsTheme.Owns(border.BorderBrush)))border.BorderBrush=Line;}
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)if(VisualTreeHelper.GetChild(root,i) is FrameworkElement child)ApplyCore(child,seen);
  foreach(var logical in LogicalTreeHelper.GetChildren(root))if(logical is FrameworkElement element)ApplyCore(element,seen);
 }
}
