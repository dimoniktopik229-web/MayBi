using System;
using System.IO;
using System.Windows.Media.Media3D;
namespace MayBi;

internal readonly record struct StartSparkRimBounds(double W,double H)
{
 internal static StartSparkRimBounds Fit(double w,double h,bool enlarged=true,double fixedUnit=0){double a=Math.Max(1,w)/Math.Max(1,h); double hh=enlarged ? Math.Max(3.4,3.30/a) : Math.Max(Math.Max(3.4,3.30/a),h/(fixedUnit>0?Math.Min(fixedUnit,w/3.30):Math.Clamp(Math.Min(w,h)/10,31,56)));return new(hh*a,hh);}
}
internal readonly record struct StartSparkRimPose(double X,double Jump,double Yaw,double Gaze,double Tilt,double Walk,double Phase,double Reach,Point3D Pix,Point3D Grip,bool Caught,string Beat)
{
 internal bool Physical {get;init;}
 internal double Spread {get;init;}
 internal double Compression {get;init;}
 internal double Slide {get;init;}
 internal double HighReach {get;init;}
 internal double GripReach {get;init;}
 internal double MotionDirection {get;init;}
}
internal static class StartSparkRimStory
{
 internal const double End=7.8,R=.078,Catch=6;
 internal static double Ease(double p){p=Math.Clamp(p,0,1);return p*p*(3-2*p);}
 static double S(double t,double a,double b)=>Ease((t-a)/(b-a));
 static double Hop(double t,double a,double b,double h){double p=Math.Clamp((t-a)/(b-a),0,1);return h*4*p*(1-p);}
 internal static bool InHead(Point3D p,double x,double jump)=>Math.Abs(p.X-x)<.65+R&&p.Y>jump+.55-R&&p.Y<jump+1.78+R;
 internal static StartSparkRimPose At(StartSparkRimBounds b,double t,bool right)
 {
  t=Math.Clamp(t,0,End);
  double start=.79,span=Math.Min(b.W-1.81,5.7), distance=span*(.48*S(t,2.14,3.38)+.52*S(t,4.22,5.48)),x=start+distance;
  double jump=Hop(t,3.04,3.78,.39)+Hop(t,4.44,5.06,.26);
  double walk=S(t,2.14,2.41)*(1-S(t,3.07,3.38))+S(t,4.22,4.46)*(1-S(t,5.18,5.48));
  double yaw=-31*S(t,1.12,1.65)-153*S(t,1.57,2.05)-94*S(t,2.05,2.63)-64*S(t,4.96,5.55)-46*StartSparkRimRig.Pulse(t,2.86,3.36,3.98)-23*StartSparkRimRig.Pulse(t,4.27,4.73,5.14);
  double reach=Math.Max(S(t,2.96,3.29)*(1-S(t,3.43,3.82)),.78*S(t,4.36,4.62)*(1-S(t,4.76,5.07)));
  reach=Math.Max(reach,S(t,5.45,Catch));
  var grip=new Point3D(x+.58,.34+jump+.045*S(t,Catch,6.35),.315);
  var free=t<.68?new Point3D(start+.90-.15*S(t,0,.68),1.31+.40*S(t,0,.68),.41):
   new(start+.75+span*(.42*S(t,.67,2.82)+.46*S(t,3.4,5.15)),1.71+.96*S(t,.78,2.52)-.48*S(t,3.58,4.22)+.33*S(t,4.22,4.60)-2.155*S(t,5.08,5.65),.39);
  free.X+=(x+.845-free.X)*S(t,4.68,5.03);
  free.X=Math.Clamp(free.X,R,b.W-R);free.Y=Math.Clamp(free.Y,.15,b.H-R);
  var p=t>=Catch?grip:free+(grip-free)*S(t,5.55,Catch);
  if(t<Catch&&InHead(p,x,jump))
  {
   double side=p.X>=x?1:-1,edge=x+side*(.65+R+.006);
   if(edge>=R&&edge<=b.W-R)p.X=edge;else p.Y=jump+1.78+R+.007;
  }
  double gaze=Math.Clamp(Math.IEEERemainder(Math.Atan2(p.X-x,p.Z+.27)*180/Math.PI-yaw,360),-31,31)*S(t,.39,.85);
  double tilt=Math.Clamp((p.Y-(1.16+jump))*15,-18,19)*S(t,.38,.82);
  string beat=t<.55?"Пиксель пролетает мимо":t<2.14?"Заметила и следит за ним":t<3.04?"Бежит по нижней рамке":
    t<3.82?"Первый прыжок: не достала":t<4.44?"Снова смотрит вверх":t<5.06?"Вторая попытка":
    t<Catch?"Пиксель спускается":"Поймала · пиксель остался в руке";
  if(right){x=b.W-x;grip.X=b.W-grip.X;p.X=b.W-p.X;yaw=-yaw;gaze=-gaze;}
  return new(x,jump,yaw,gaze,tilt,walk,distance*19,reach,p,grip,t>=Catch,beat);
 }
 internal static void Verify(string report)
 {
  int n=0;
  foreach(var (w,h) in new[]{(320,140),(640,360),(800,600),(1920,1080),(2560,1440),(3440,1440),(3840,2160),(2160,3840)})
  foreach(bool enlarged in new[]{true,false}) foreach(bool side in new[]{false,true})
  {
   var b=StartSparkRimBounds.Fit(w,h,enlarged);var prev=At(b,0,side);double x=prev.X;
   for(int f=0;f<=936;f++)
   {
    double t=f/120d;var a=At(b,t,side);
    void Check(bool ok,string why){if(!ok)throw new InvalidOperationException($"{why}: {w}×{h}, {t:F3}, mirrored={side}");}
    Check(a.X>=.69&&a.X<=b.W-.69&&a.Jump>=0&&a.Jump<=.40,"Rim or jump cap");
    Check(t>=2.14||Math.Abs(a.X-x)<1e-8,"Actor moved before looking");
    Check(a.Pix.X>=R-.0001&&a.Pix.X<=b.W-R+.0001&&a.Pix.Y>=R&&a.Pix.Y<=b.H-R+.0001,"Pixel left stage");
    Check(!InHead(a.Pix,a.X,a.Jump),"Pixel intersects the head");
    Check(!a.Caught||(a.Pix-a.Grip).Length<1e-8,"Caught pixel left hand");
    Check(t>=Catch||!a.Caught,"Pixel caught early");
    StartSparkRimRig.Verify(a,StartSparkRimRig.Sample(a,t,side,0)); StartSparkRimRig.Verify(a,StartSparkRimRig.Sample(a,t,side,1)); Check(f==0||(a.Pix-prev.Pix).Length<.075,"Pixel jumped instead of following a continuous path"); prev=a; n++;
   }
  }
  File.WriteAllText(report,$"PASS: {n} frames across 8 viewport sizes at two scales and in both directions.");
 }
}
