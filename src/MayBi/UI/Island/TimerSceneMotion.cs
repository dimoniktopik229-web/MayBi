using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace MayBi;
internal readonly record struct TimerScenePose(double X,double Y,double Scale);
internal static class TimerSceneMotion
{
    internal static int Duration(PetRareScene scene)=>scene==PetRareScene.TimerFeint?4600:scene==PetRareScene.BubbleTrick?3800:3400;
    internal static TimerScenePose Pose(PetRareScene scene,double p)
    {
        p=Math.Clamp(p,0,1);
        if(scene==PetRareScene.TimerFeint)return new(0,p<.48?0:PowerCountdownAnimation.DodgeOffset((p-.48)/.52),1);
        double lift=Math.Sin(Math.PI*p),impact=Math.Sin(Math.PI*Math.Clamp((p-.28)/.72,0,1));
        return scene==PetRareScene.BubbleTrick?new(0,-12*lift,1-.1*lift):new(4*Math.Sin(p*24)*impact,-3*impact,1-.08*impact);
    }
}
internal sealed partial class PowerCountdownDrop
{
    private static readonly DependencyProperty ReactionProperty=DependencyProperty.Register("Reaction",typeof(double),typeof(PowerCountdownDrop),new PropertyMetadata(1d,(d,_)=>((PowerCountdownDrop)d).PaintReaction()));
    private readonly ScaleTransform reactionScale=new(1,1,48,19);
    private PetRareScene reactionScene;
    private Rect reactionScreen;
    private void PaintReaction()
    {
        double p=(double)GetValue(ReactionProperty);var pose=TimerSceneMotion.Pose(reactionScene,p);
        double x=pose.X,y=pose.Y;
        if(reactionScene!=PetRareScene.TimerFeint&&!placed.IsEmpty&&!reactionScreen.IsEmpty&&p>0&&p<1)
        {
            double dpi=placed.Width/96;
            double minX=(reactionScreen.Left-placed.Left)/dpi+14,maxX=(reactionScreen.Right-placed.Right)/dpi-14;
            double minY=(reactionScreen.Top-placed.Top)/dpi+7,maxY=(reactionScreen.Bottom-placed.Bottom)/dpi-7;
            x=minX<=maxX?Math.Clamp(x,minX,maxX):0;y=minY<=maxY?Math.Clamp(y,minY,maxY):0;
        }
        dodge.X=x;dodge.Y=y;reactionScale.ScaleX=reactionScale.ScaleY=pose.Scale;var skin=(PowerTimerSkin)body.Children[0];skin.ReactionScene=reactionScene;skin.ReactionProgress=p;skin.Refresh();
    }
    internal void PlayReaction(PetRareScene scene)
    {
        if(!Motion.Enabled)return;StopDodge();reactionScene=scene;
        var transform=new TransformGroup();transform.Children.Add(reactionScale);transform.Children.Add(dodge);((PowerTimerSkin)body.Children[0]).RenderTransform=transform;time.RenderTransform=transform;
        BeginAnimation(ReactionProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(TimerSceneMotion.Duration(scene))){FillBehavior=FillBehavior.Stop});
    }
    internal void DiagnosticSeekReaction(PetRareScene scene,double progress){PlayReaction(scene);BeginAnimation(ReactionProperty,null);SetValue(ReactionProperty,progress);PaintReaction();}
    internal Rect DiagnosticEffectBounds()
    {
        var skin=(PowerTimerSkin)body.Children[0];var bounds=skin.TransformToAncestor(this).TransformBounds(VisualTreeHelper.GetDescendantBounds(skin));
        return new(PointToScreen(bounds.TopLeft),PointToScreen(bounds.BottomRight));
    }
}
