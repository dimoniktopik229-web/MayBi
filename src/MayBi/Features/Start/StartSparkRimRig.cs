using System;
using System.Windows.Media.Media3D;
namespace MayBi;

internal readonly record struct StartSparkRimLimb(Point3D Hip,Point3D Foot,Point3D Shoulder,Point3D Elbow,Point3D Wrist,bool Holding,double ToeAngle);
internal static class StartSparkRimRig
{
 internal static Matrix3D AroundY(double angle){var m=Matrix3D.Identity;m.Rotate(new Quaternion(new Vector3D(0,1,0),angle));return m;}
 internal static double Pulse(double t,double a,double m,double b)
 {
  if(t<=a||t>=b)return 0;
  return t<=m?StartSparkRimStory.Ease((t-a)/(m-a)):StartSparkRimStory.Ease((b-t)/(b-m));
 }
 internal static double Weight(StartSparkRimPose f,double t)=>.022*Math.Abs(Math.Sin(f.Phase))*f.Walk
    -.083*Pulse(t,2.76,3.025,3.14)-.095*Pulse(t,3.62,3.78,4.02)
    -.068*Pulse(t,4.27,4.42,4.55)-.078*Pulse(t,4.90,5.06,5.28)
    +.023*Pulse(t,6.07,6.22,6.52);
 internal static StartSparkRimLimb Sample(StartSparkRimPose f,double t,bool right,int side)
 {
  double sign=side==0?-1:1, direction=right?-1:1;
  bool active=right?side==0:side==1;
  var yaw=AroundY(f.Yaw);var root=new Point3D(f.X,f.Jump,0);
  Point3D Local(double x,double y,double z)=>root+yaw.Transform(new Vector3D(x,y,z));
  double weight=Weight(f,t);
  double raw=f.Phase/(2*Math.PI)+side*.5,cycle=raw-Math.Floor(raw);
  const double support=.58,stride=.332;
  bool swinging=cycle>support;double swing=Math.Clamp((cycle-support)/(1-support),0,1);
  double dx=(swinging?stride*(-.29+.58*StartSparkRimStory.Ease(swing)):stride*(.29-cycle))*f.Walk;
  var foot=Local(sign*.15,.014+(swinging?.092*Math.Sin(Math.PI*swing)*f.Walk:0),0);
  foot.X+=direction*dx;
  double tucking=Pulse(t,3.04,3.41,3.78)+.67*Pulse(t,4.44,4.72,5.06);
  foot.Y+=(side==0?.08:.125)*tucking;
  foot.Z-=.089*tucking;
  var hip=Local(sign*.151,.383+weight,0);
  var shoulder=Local(sign*.352,.535+weight,0);
  var wrist=Local(sign*.441,.253+weight*.35,.14*Math.Cos(f.Phase+side*Math.PI)*f.Walk);
  if(active && f.Caught)wrist=f.Grip+new Vector3D(-direction*.028,-.059,-.01);
  else if(active && f.Reach>0)
  {
   var target=t>=5.4?f.Grip+new Vector3D(-direction*.028,-.059,-.01):
      new Point3D(f.X+direction*.805,f.Jump+.72,.19);
   wrist+=(target-wrist)*f.Reach;
  }
  else if(!active && tucking>0)
  {
   wrist+=(Local(sign*.51,.43,-.135)-wrist)*tucking*.78;
  }
  // The TV face is large in screen projection. Constrain the whole arm,
  // not just the pixel: a hand can reach upward only outside that silhouette.
  wrist.Y=Math.Min(wrist.Y, Ceiling(f,wrist.X));
  var d=wrist-shoulder;double length=Math.Clamp(d.Length,.055,.459);
  if(d.LengthSquared<1e-8)d=new Vector3D(sign,-1,0);
  d.Normalize();
  if(!f.Caught||!active)wrist=shoulder+d*length;
  wrist.Y=Math.Min(wrist.Y,Ceiling(f,wrist.X));
  d=wrist-shoulder;length=Math.Clamp(d.Length,.055,.459);
  if(d.LengthSquared<1e-8)d=new Vector3D(sign,-1,0);d.Normalize();
  var pole=new Vector3D(active?direction*.42:sign*.35,-1,.04);
  pole-=Vector3D.DotProduct(pole,d)*d;
  if(pole.LengthSquared<.001)pole=new Vector3D(0,0,1);
  pole.Normalize();
  const double upper=.232,lower=.230;
  double along=(upper*upper-lower*lower+length*length)/(2*length);
  var elbow=shoulder+d*along+pole*Math.Sqrt(Math.Max(0,upper*upper-along*along));
  elbow.Y=Math.Min(elbow.Y,Ceiling(f,elbow.X));
  return new(hip,foot,shoulder,elbow,wrist,active&&f.Caught,
      (swinging?Math.Sin(2*Math.PI*swing)*11*f.Walk:0)-19*tucking);
 }
 internal static double Ceiling(StartSparkRimPose f,double x)=>
   f.Jump+.435+.49*StartSparkRimStory.Ease((Math.Abs(x-f.X)-.57)/.23);
 internal static void Verify(StartSparkRimPose f,StartSparkRimLimb a)
 {
  // The hand mesh extends .07 above its wrist. This is an invariant of the
  // rig, independent of render DPI and mirror direction.
  foreach(var p in new[]{a.Wrist,a.Elbow})
  {
   if(Math.Abs(p.X-f.X)<.56 && p.Y>f.Jump+.438)
       throw new InvalidOperationException("Arm entered the CRT face region");
  }
  if(a.Foot.Y+1e-8<f.Jump)throw new InvalidOperationException("Foot penetrated frame");
 }
}
