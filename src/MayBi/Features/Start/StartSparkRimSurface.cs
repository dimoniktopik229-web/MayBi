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
 readonly Model3DGroup world=new(),body,head,bootL,bootR;
 readonly Model3DGroup[] hardware=new Model3DGroup[14];
 readonly GeometryModel3D pixel, eyeL, eyeR, mouth;
 static readonly MeshGeometry3D Armor=RoundedCube();

 private double time;
 private bool right,top;
 internal double FixedUnit { get; init; }
 internal bool Enlarged { get; init; }
 internal StartSparkRimSurface()
 {
  ClipToBounds=true;
  IsHitTestVisible=false;
  using var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("MayBi.StartSparkRimMesh")!;
  using var gzip=new GZipStream(source,CompressionMode.Decompress);using var json=JsonDocument.Parse(gzip);
  head=MeshPart(json.RootElement.GetProperty("head"),false);body=MeshPart(json.RootElement.GetProperty("body"));
  AddCaseWear(head);
  bootL=MeshPart(json.RootElement.GetProperty("boot"));bootR=bootL.Clone();
  world.Children.Add(new AmbientLight(Color.FromRgb(101,101,105)));
  world.Children.Add(new DirectionalLight(Color.FromRgb(228,222,212),new(-2,-2.6,-3)));
  world.Children.Add(new DirectionalLight(Color.FromRgb(176,178,184),new(2,-1,1)));
  var amber=Material(Color.FromRgb(244,185,99),true);
  head.Children.Add(eyeL=new GeometryModel3D(Armor,amber));head.Children.Add(eyeR=new GeometryModel3D(Armor,amber));head.Children.Add(mouth=new GeometryModel3D(Armor,amber));
  world.Children.Add(head);world.Children.Add(body);world.Children.Add(bootL);world.Children.Add(bootR);
  for(int i=0;i<hardware.Length;i++)
  {
   var mat=Material(Color.FromRgb(i%7==1?(byte)115:(byte)63,i%7==1?(byte)111:(byte)62,i%7==1?(byte)110:(byte)66));
   var group=hardware[i]=new();
   group.Children.Add(new GeometryModel3D(i%7==1?Sphere():Armor,mat));
   world.Children.Add(group);
  }
  pixel=new GeometryModel3D(Armor,Material(Color.FromRgb(250,173,65),true));world.Children.Add(pixel);
  scene.Camera=camera;scene.Children.Add(new ModelVisual3D{Content=world});
  Children.Add(scene);
  SizeChanged+=(_,_)=>Paint();
 }
 internal void ShowFrame(double seconds,bool fromRight,bool fromTop=false)
 {
  time=seconds;right=fromRight;top=fromTop;Paint();
 }
 void Paint()
 {
  if(ActualWidth<1||ActualHeight<1)return;
  var b=StartSparkRimBounds.Fit(ActualWidth,ActualHeight,Enlarged,FixedUnit);
  camera.Width=b.W;camera.Position=new(b.W*.5,b.H*.5,9);
  var moment=SparkRimSequence.At(b,time,right,top);
  var pose=moment.Pose;double action=moment.ActingClock;
  double lean=moment.EntryLean;
  var c=new Point3D(pose.X,pose.Jump,0);
  var yaw=StartSparkRimRig.AroundY(pose.Yaw);
  Point3D At(double x,double y,double z)=>c+yaw.Transform(new Vector3D(x,y,z));
  double weight=StartSparkRimRig.Weight(pose,action);
  var p=At(0,.521+weight,0);
  double strain=StartSparkRimRig.Pulse(action,2.92,3.38,3.82)+.83*StartSparkRimRig.Pulse(action,4.30,4.70,5.13);
  double antic=StartSparkRimRig.Pulse(action,.42,.68,1.08), relief=StartSparkRimRig.Pulse(action,6.04,6.30,6.70);
  double recoil=StartSparkRimRig.Pulse(action,3.60,3.81,4.12)+.7*StartSparkRimRig.Pulse(action,4.94,5.075,5.28);
  body.Transform=Place(p,pose.Yaw,pose.Walk*7-7*strain+11*recoil+lean,
      (right?-1:1)*(-4*strain+Math.Sin(pose.Phase)*2.3*pose.Walk),1+.10*recoil,1-.08*recoil,1);
  head.Transform=Place(At(0,1.065+weight,0),pose.Yaw+pose.Gaze,
      -pose.Tilt-6*strain+5*recoil+lean*.35,(right?-1:1)*(3*antic-6*strain+3*relief)+Math.Sin(action*4.6)*1.1);
  // The lens is static geometry; only these three emissive shapes move.
  double eyelid=Math.Max(StartSparkRimRig.Pulse(action,1.36,1.413,1.475),StartSparkRimRig.Pulse(action,3.718,3.77,3.865));
  double eyeHeight=Math.Max(.010,(.100+.025*antic-.028*strain+.016*relief)*(1-.90*eyelid));
  double eyeX=Math.Clamp(pose.Gaze/31d,-1,1)*.069,eyeY=Math.Clamp(pose.Tilt/19d,-1,1)*.068;
  eyeL.Transform=Place(new(-.114+eyeX,.130+eyeY,.431),0,0,0,.055,eyeHeight,.013);
  eyeR.Transform=Place(new(.114+eyeX,.130+eyeY,.431),0,0,0,.055,eyeHeight*(1-.21*strain),.013);
  mouth.Transform=Place(new(.38*eyeX,-.025+.11*eyeY,.431),0,0,0,.039+.027*strain,.016+.025*relief,.013);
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
   double effort=(right?i==0:i==1)&&!a.Holding?pose.Reach:0;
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
 static void AddCaseWear(Model3DGroup frame)
 {
  // Small chips only on the metal shell; the face glass remains clean.
  var material=Material(Color.FromRgb(133,128,122));
  var soft=Material(Color.FromRgb(105,101,97));
  void Patch(Material m,Point3D a,Point3D b,Point3D c,Point3D d)
  {
   var mesh=new MeshGeometry3D{Positions=new Point3DCollection(new[]{a,b,c,d}),
    TriangleIndices=new Int32Collection(new[]{0,1,2,0,2,3})};
   mesh.Freeze();frame.Children.Add(new GeometryModel3D(mesh,m){BackMaterial=m});
  }
  Patch(material,new(-.486,.345,.369),new(-.458,.369,.369),new(-.441,.400,.369),new(-.466,.388,.369));
  Patch(soft,new(-.320,.418,.369),new(-.234,.444,.369),new(-.178,.447,.369),new(-.257,.421,.369));
  Patch(soft,new(.190,-.306,.369),new(.251,-.273,.369),new(.320,-.268,.369),new(.271,-.306,.369));
  Patch(material,new(.426,-.237,.369),new(.462,-.202,.369),new(.474,-.164,.369),new(.452,-.189,.369));
  foreach(int side in new[]{-1,1})
  {
   double x=side*.545;
   Patch(soft,new(x,.345,-.177),new(x,.337,-.134),new(x,.406,-.224),new(x,.413,-.263));
   Patch(soft,new(x,-.263,.172),new(x,-.258,.131),new(x,-.190,.202),new(x,-.198,.231));
  }
  Patch(soft,new(-.179,.232,-.420),new(-.156,.205,-.420),new(-.072,.300,-.420),new(-.097,.311,-.420));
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
