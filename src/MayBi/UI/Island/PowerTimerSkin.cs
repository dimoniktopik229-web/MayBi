using System;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

// The live oval and seekable preview share the MayFinder lens material.
// The live window supplies the native backdrop; this retained paint is also
// readable in an exported preview where no desktop compositor is available.
internal sealed class PowerTimerSkin:FrameworkElement
{
    internal PetRareScene? ReactionScene {get;set;}
    internal double ReactionProgress {get;set;}=1;
    internal TimerAppearance Mode {get;set;}
    internal double Progress {get;set;}=1;
    internal Brush Fill=>MayFinderAppearance.Capsule;
    internal Geometry Shape=>PowerCountdownAnimation.Shape(Progress,Mode);
    internal void Refresh()=>InvalidateVisual();
    protected override void OnRender(DrawingContext dc)
    {
        var shape=Shape;
        if(ReactionScene is PetRareScene scene&&ReactionProgress>0&&ReactionProgress<1)
        {
            double rp=ReactionProgress;var pen=new Pen(Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#DBE9F3"),1.2);
            if(scene==PetRareScene.BubbleTrick&&rp>.15&&rp<.88){dc.PushOpacity(Math.Sin((rp-.15)/.73*Math.PI));dc.DrawEllipse(null,pen,new(48,19),56,24);dc.Pop();}
            if(scene==PetRareScene.StarBurst&&rp>.28&&rp<.95){dc.PushOpacity(Math.Sin((rp-.28)/.67*Math.PI));for(int i=0;i<8;i++){double a=i*Math.PI/4,r=51+8*Math.Sin(rp*Math.PI);double px=48+Math.Cos(a)*r,py=19+Math.Sin(a)*25;dc.DrawLine(pen,new(px-2,py),new(px+2,py));dc.DrawLine(pen,new(px,py-2),new(px,py+2));}dc.Pop();}
        }

        if(Accessibility.HighContrast){dc.DrawGeometry(SystemColors.WindowBrush,new Pen(SystemColors.WindowTextBrush,1),shape);return;}
        dc.DrawGeometry(Fill,null,shape);
        if(App.Current?.Settings?.MayFinderStyle!="Glass")
        {dc.DrawGeometry(null,new Pen(MayFinderAppearance.Line,.7),shape);return;}
        dc.PushClip(shape);
        // Use the same two quiet reflections as the other capsule surfaces.
        // Their reveal follows the lens deformation instead of repainting the
        // timer as an unrelated dark, opaque button.
        dc.DrawRectangle(SurfaceMaterial.GlassReflection,null,new Rect(0,3,96,32));
        dc.DrawRectangle(SurfaceMaterial.GlassSideReflection,null,new Rect(0,3,96,32));
        dc.Pop();SurfaceMaterial.Edge(dc,shape,.75);
    }
}
