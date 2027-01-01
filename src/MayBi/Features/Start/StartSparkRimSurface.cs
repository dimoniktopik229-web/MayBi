using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace MayBi;

internal sealed class StartSparkRimSurface : Grid
{
 readonly Viewport3D scene=new(){ClipToBounds=true,IsHitTestVisible=false};
 readonly OrthographicCamera camera=new(){LookDirection=new(0,0,-1),UpDirection=new(0,1,0)};
 readonly Model3DGroup world=new(),actor=new(),body,head,bootL,bootR;
 readonly Model3DGroup[] hardware=new Model3DGroup[14];
 readonly GeometryModel3D pixel, eyeL, eyeR, mouth;
 readonly GeometryModel3D[] display=new GeometryModel3D[8];
 static readonly MeshGeometry3D Armor=RoundedCube();

 private double time;
 private bool right,top;
 private SparkLanding landing;
 internal double FixedUnit { get; init; }
 internal bool Enlarged { get; init; }
 internal StartSparkRimSurface()
 {
  ClipToBounds=true;
  IsHitTestVisible=false;
  using var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("MayBi.StartSparkRimMesh")!;
  using var gzip=new GZipStream(source,CompressionMode.Decompress);using var json=JsonDocument.Parse(gzip);
  head=MeshPart(json.RootElement.GetProperty("head"),false);body=MeshPart(json.RootElement.GetProperty("body"));
  bootL=MeshPart(json.RootElement.GetProperty("boot"));
  StartSparkRimArtwork.Dress(head,body,bootL);
  bootR=bootL.Clone();
  world.Children.Add(new AmbientLight(Color.FromRgb(118,118,122)));
  world.Children.Add(new DirectionalLight(Color.FromRgb(228,222,212),new(-2,-2.6,-3)));
  world.Children.Add(new DirectionalLight(Color.FromRgb(176,178,184),new(2,-1,1)));
  var amber=Material(Color.FromRgb(244,185,99),true);
  head.Children.Add(eyeL=new GeometryModel3D(Armor,amber));head.Children.Add(eyeR=new GeometryModel3D(Armor,amber));head.Children.Add(mouth=new GeometryModel3D(Armor,amber));
  world.Children.Add(actor);actor.Children.Add(head);actor.Children.Add(body);actor.Children.Add(bootL);actor.Children.Add(bootR);
  for(int i=0;i<display.Length;i++)head.Children.Add(display[i]=new GeometryModel3D(Armor,amber));
  for(int i=0;i<hardware.Length;i++)
  {
   var mat=StartSparkRimArtwork.HardwareMaterial(i%7);
   var group=hardware[i]=new();
   group.Children.Add(new GeometryModel3D(i%7==1?Sphere():Armor,mat));
   StartSparkRimArtwork.DressHardware(group,i%7);
   actor.Children.Add(group);
  }
  pixel=new GeometryModel3D(Armor,Material(Color.FromRgb(250,173,65),true));world.Children.Add(pixel);
  scene.Camera=camera;scene.Children.Add(new ModelVisual3D{Content=world});
  Children.Add(scene);
  SizeChanged+=(_,_)=>Paint();
 }
 internal void ShowFrame(double seconds,bool fromRight,bool fromTop=false,SparkLanding variant=SparkLanding.Tumble)
 {
  time=seconds;right=fromRight;top=fromTop;landing=variant;Paint();
 }
 void Paint()
 {
  if(ActualWidth<1||ActualHeight<1)return;
  var b=StartSparkRimBounds.Fit(ActualWidth,ActualHeight,Enlarged,FixedUnit);
  camera.Width=b.W;camera.Position=new(b.W*.5,b.H*.5,9);
  var moment=SparkRimSequence.At(b,time,right,top,landing);
  var pose=moment.Pose;double action=moment.ActingClock;
  double lean=moment.EntryLean;
  var c=new Point3D(pose.X,pose.Jump,0);
  var yaw=StartSparkRimRig.AroundY(pose.Yaw);
  Point3D At(double x,double y,double z)=>c+yaw.Transform(new Vector3D(x,y,z));
  double weight=StartSparkRimRig.Weight(pose,action);
  var p=At(0,.521+weight,0);

  double strain=pose.HighReach, recoil=moment.Impact;
  double twist=(right?-1:1)*(Math.Sin(pose.Phase)*3*pose.Walk);
  actor.Transform=new RotateTransform3D(new AxisAngleRotation3D(new(0,0,1),moment.Roll),pose.X,pose.Jump+.69,0);
  body.Transform=Place(p,pose.Yaw,pose.Walk*9-9*strain+12*recoil+lean,twist,1+.10*recoil,1-.08*recoil,1);
  double twitch=moment.Face==SparkFace.Dazed?7*Math.Sin(action*24):0;
  head.Transform=Place(At(0,1.065+weight,0),pose.Yaw+pose.Gaze,
      -pose.Tilt-6*strain+5*recoil+lean*.35,twist*.4+twitch+(moment.Face==SparkFace.Question?-6:0),.953,1.01,1);
  double blink=Math.Pow(Math.Max(0,Math.Cos((time-1.39)*1.8)),105);
  double eyeHeight=Math.Max(.012,(.125-.023*strain)*(1-.9*blink));
  double eyeX=Math.Clamp(pose.Gaze/35d,-1,1)*.072,eyeY=Math.Clamp(pose.Tilt/27d,-1,1)*.071;
  double defaultFace=moment.Face is SparkFace.Question or SparkFace.Delight or SparkFace.Dazed?0:1;
  bool alarm=moment.Face==SparkFace.Alarm;
  double lensZ=.433;
  eyeL.Transform=Place(new(-.110+eyeX,.124+eyeY,lensZ),0,0,0,.079*defaultFace,(eyeHeight+(alarm?.041:0))*defaultFace,.014);
  eyeR.Transform=Place(new(.110+eyeX,.124+eyeY,lensZ),0,0,0,.079*defaultFace,(eyeHeight+(alarm?.041:0)-.013*strain)*defaultFace,.014);
  mouth.Transform=Place(new(.38*eyeX,-.029+.11*eyeY,lensZ),0,0,0,(alarm?.052:.064)*defaultFace,(alarm?.059:.021)*defaultFace,.014);

  int lit=0;
  void Segment(double ax,double ay,double bx,double by,double width)
  {
   double length=Math.Sqrt((bx-ax)*(bx-ax)+(by-ay)*(by-ay));
   display[lit++].Transform=Place(new((ax+bx)/2,(ay+by)/2,lensZ+.006),0,0,
        Math.Atan2(by-ay,bx-ax)*180/Math.PI,length,width,.019);
  }
  if(moment.Face==SparkFace.Question)
  {
   Segment(-.099,.212,-.065,.261,.036);Segment(-.068,.259,.052,.259,.039);
   Segment(.048,.261,.097,.215,.037);Segment(.096,.217,.089,.154,.036);
   Segment(.091,.157,.004,.095,.039);Segment(.004,.1,.004,.051,.038);
   Segment(-.016,-.020,.024,-.020,.039);
  }
  else if(moment.Face==SparkFace.Delight)
  {
   foreach(double side in new[]{-.128,.128})
   {
    // Amber four-point glints inside the CRT, not floating emoji.
    Segment(side-.052,.135,side+.052,.135,.033);
    Segment(side,.072,side,.198,.036);
   }
   Segment(-.062,.004,-.028,-.025,.021);Segment(-.032,-.025,.031,-.025,.021);
   Segment(.028,-.025,.064,.004,.021);
  }
  else if(moment.Face==SparkFace.Dazed)
  {
   foreach(double e in new[]{-.111,.111})
   {
    Segment(e-.045,.08,e+.045,.176,.024);Segment(e-.045,.176,e+.045,.08,.024);
   }
   Segment(-.052,-.022,.053,-.022,.024);
  }
  for(int i=lit;i<display.Length;i++)display[i].Transform=Place(new(0,0,-3),0,0,0,0,0,0);
  for(int i=0;i<2;i++)
  {
   int sign=i*2-1,j=i*7;var a=StartSparkRimRig.Sample(pose,action,right,i);
   (i==0?bootL:bootR).Transform=Place(a.Foot,pose.Yaw+sign*7,a.ToeAngle,0);
   hardware[j+6].Transform=Link(a.Hip,a.Foot+new Vector3D(0,.114,0),.115,.132);
   hardware[j].Transform=Link(a.Shoulder,a.Elbow,.148,.162);
   hardware[j+1].Transform=BoxAt(a.Elbow,.141,.141,.141);
   hardware[j+2].Transform=Link(a.Elbow,a.Wrist,.163,.155);
   double handYaw=a.Holding?0:pose.Yaw;
   var fingersBasis=StartSparkRimRig.AroundY(handYaw);
   var fw=a.Holding?pose.Grip+new Vector3D(0,-.04,-.027):a.Wrist;
   double propSide=pose.Pix.X>=pose.X?1:-1;
   double effort=a.Holding?0:(sign==propSide?pose.HighReach:0)+((right?i==0:i==1)?pose.GripReach*.48:0);
   var fingerPitch=new Matrix3D();fingerPitch.SetIdentity();fingerPitch.Rotate(new Quaternion(new Vector3D(1,0,0),-75*effort));
   hardware[j+3].Transform=Place(fw,handYaw,a.Holding?-24:-75*effort,0,.126,.093,.106);
   for(int k=0;k<2;k++)
   {
    double s=k*2-1;
    var finger=a.Holding?pose.Grip+new Vector3D(s*.066,-.014,.010):
      a.Wrist+fingersBasis.Transform(fingerPitch.Transform(new Vector3D(s*.048,-.061,.019)));
    hardware[j+4+k].Transform=Place(finger,handYaw,a.Holding?-25:-75*effort,s*(a.Holding?-12:7),.041,.100,.073);
   }
  }
  double pixelScale=.12*moment.PixelReveal;
  pixel.Transform=Place(pose.Pix,pose.Caught?18:time*138,pose.Caught?4:time*89,0,pixelScale,pixelScale,pixelScale);
 }
 static Transform3D Place(Point3D p,double y,double x,double z,double a=1,double b=1,double c=1)
 {
  var m=Matrix3D.Identity;m.Scale(new(a,b,c));m.Rotate(new Quaternion(new Vector3D(1,0,0),x));
  m.Rotate(new Quaternion(new Vector3D(0,0,1),z));m.Rotate(new Quaternion(new Vector3D(0,1,0),y));
  m.Translate((Vector3D)p);return new MatrixTransform3D(m);
 }
 static Matrix3D Y(double angle){var m=Matrix3D.Identity;m.Rotate(new Quaternion(new Vector3D(0,1,0),angle));return m;}
 static Transform3D BoxAt(Point3D p,double x,double y,double z)=>Place(p,0,0,0,x,y,z);
 static Transform3D Link(Point3D a,Point3D b,double w,double d)
 {
  var axis=b-a;double len=Math.Max(axis.Length,.001);axis.Normalize();var up=new Vector3D(0,1,0);
  var n=Vector3D.CrossProduct(up,axis);var m=Matrix3D.Identity;m.Scale(new(w,len,d));
  if(n.LengthSquared>.0000001)m.Rotate(new Quaternion(n,Vector3D.AngleBetween(up,axis)));
  else if(axis.Y<0)m.Rotate(new Quaternion(new Vector3D(1,0,0),180));
  m.Translate((Vector3D)(a+axis*len*.5));return new MatrixTransform3D(m);
 }
 static Model3DGroup MeshPart(JsonElement part,bool includeGlow=true)
 {
  var result=new Model3DGroup();
  foreach(var group in part.EnumerateArray())
  {
   var rgb=group[0].EnumerateArray().Select(x=>x.GetDouble()).ToArray();
   if(!includeGlow&&rgb[0]>.8)continue;
   byte R(double x)=>(byte)Math.Clamp(Math.Round(Math.Pow(x,.49)*255),0,255);
   var color = rgb[0] switch
   {
    < .03=>Color.FromRgb(21,21,23), < .072=>Color.FromRgb(44,43,46),
    < .14=>Color.FromRgb(55,54,56), < .22=>Color.FromRgb(82,80,81),
    < .7=>Color.FromRgb(123,119,117), _=>Color.FromRgb(R(rgb[0]),R(rgb[1]),R(rgb[2]))
   };
   var mat=Material(color,rgb[0]>.8);
   var verts=group[1].EnumerateArray().Select(x=>x.GetDouble()).ToArray();
   var mesh=new MeshGeometry3D();
   for(int i=0;i<verts.Length;i+=3)mesh.Positions.Add(new(verts[i],verts[i+1],verts[i+2]));
   foreach(var i in group[2].EnumerateArray())mesh.TriangleIndices.Add(i.GetInt32());
   mesh.Freeze();result.Children.Add(new GeometryModel3D(mesh,mat));
  }
  return result;
 }
 static Material Material(Color c,bool emit=false)
 {
  var b=new SolidColorBrush(c);
  var m=new MaterialGroup();m.Children.Add(new DiffuseMaterial(emit?new SolidColorBrush(Color.FromRgb(22,18,14)):b));
  if(emit)m.Children.Add(new EmissiveMaterial(b));else m.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(55,53,52)),19));
  m.Freeze();return m;
 }
 static MeshGeometry3D RoundedCube()
 {
  var m=new MeshGeometry3D();
  foreach(var n in new[]{new Vector3D(1,0,0),new Vector3D(-1,0,0),new Vector3D(0,1,0),new Vector3D(0,-1,0),new Vector3D(0,0,1),new Vector3D(0,0,-1)})
  {
   var u=Math.Abs(n.Y)>.9?new Vector3D(1,0,0):new Vector3D(0,1,0);
   var v=Vector3D.CrossProduct(n,u);
   double[] nodes=[-.50,-.472,-.421,-.35,.35,.421,.472,.50];
   int start=m.Positions.Count,side=nodes.Length;
   for(int i=0;i<side;i++)for(int j=0;j<side;j++)
   {
    var q=n*.5+u*nodes[j]+v*nodes[i];
    var core=new Vector3D(Math.Clamp(q.X,-.35,.35),Math.Clamp(q.Y,-.35,.35),Math.Clamp(q.Z,-.35,.35));
    var normal=q-core;normal.Normalize();m.Normals.Add(normal);m.Positions.Add((Point3D)(core+normal*.15));
    if(i>0&&j>0)
    {
     int a=start+(i-1)*side+j-1; foreach(int ix in new[]{a,a+1,a+side+1,a,a+side+1,a+side})m.TriangleIndices.Add(ix);
    }
   }
  }
  m.Freeze();return m;
 }

 static MeshGeometry3D Cube()
 {
  var m=new MeshGeometry3D();
  m.Positions=new Point3DCollection(new Point3D[]{new(-.5,-.5,-.5),new(.5,-.5,-.5),new(.5,.5,-.5),new(-.5,.5,-.5),new(-.5,-.5,.5),new(.5,-.5,.5),new(.5,.5,.5),new(-.5,.5,.5)});
  m.TriangleIndices=new Int32Collection(new[]{0,3,2,0,2,1,4,5,6,4,6,7,0,1,5,0,5,4,3,7,6,3,6,2,0,4,7,0,7,3,1,2,6,1,6,5});m.Freeze();return m;
 }
 static MeshGeometry3D Sphere()
 {
  var m=new MeshGeometry3D();
  const int count=12;
  for(int i=0;i<=8;i++)for(int j=0;j<=count;j++)
  {
   double p=Math.PI*i/8,q=2*Math.PI*j/count;
   m.Positions.Add(new(.5*Math.Sin(p)*Math.Cos(q),.5*Math.Cos(p),.5*Math.Sin(p)*Math.Sin(q)));
   if(i>0&&j>0)
   {
    int a=(count+1)*i+j,b=a-count-1;
    foreach(int k in new[]{a,b,b-1,a,b-1,a-1})m.TriangleIndices.Add(k);
   }
  }
  m.Freeze();return m;
 }
}
