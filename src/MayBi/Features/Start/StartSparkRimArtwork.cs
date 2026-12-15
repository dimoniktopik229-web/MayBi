using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace MayBi;

// Hand-painted flat chips, stamped seams and inset parts in the authorized Iskra turnaround.
// Local object space makes the same details visible as she turns in either direction.
internal static class StartSparkRimArtwork
{
    enum Side { Front, Back, Left, Right, Top }
    static readonly Material Chip = Matte(105, 103, 101);
    static readonly Material Steel = Matte(153, 149, 143);
    static readonly Material Fleck = Matte(88, 85, 83);
    static readonly Material Pale = Matte(185, 180, 170);
    static readonly Material Gunmetal = Matte(67, 65, 65);
    static readonly Material Panel = Matte(54, 53, 54);
    static readonly Material Seam = Matte(26, 26, 27);
    static readonly Material Slot = Matte(13, 13, 14);
    static readonly Material Rubber = Matte(34, 34, 36);
    static readonly Material Joint = Matte(79, 77, 75);

    internal static void Dress(Model3DGroup head, Model3DGroup body, Model3DGroup boot)
    {
        ShapeAntenna(head);
        var h = new Stamping(head);
        // Front: intersecting irregular losses at the upper left and lower right of the CRT rim,
        // not a uniform light border. Broken highlights continue round the front shoulder.
        h.ChipAt(Side.Front, Chip, (-.521,.391),(-.501,.409),(-.466,.458),(-.440,.476),(-.408,.474),(-.442,.449),(-.468,.412),(-.495,.382));
        h.ChipAt(Side.Front, Fleck, (-.400,.459),(-.335,.472),(-.282,.468),(-.307,.451),(-.352,.431),(-.386,.431));
        h.ChipAt(Side.Front, Steel, (-.465,.452),(-.434,.477),(-.407,.479),(-.427,.468),(-.454,.442));
        h.ChipAt(Side.Front, Chip, (.345,-.299),(.386,-.270),(.421,-.259),(.436,-.244),(.447,-.248),(.428,-.276),(.393,-.297),(.378,-.319));
        h.ChipAt(Side.Front, Fleck, (-.275,-.309),(-.229,-.296),(-.206,-.277),(-.167,-.278),(-.175,-.295),(-.224,-.324));
        h.ChipAt(Side.Front, Chip, (.472,-.215),(.505,-.177),(.520,-.146),(.530,-.148),(.518,-.183),(.500,-.206),(.477,-.228));
        h.ChipAt(Side.Front, Fleck, (.495,.237),(.496,.310),(.509,.327),(.515,.306),(.510,.267),(.505,.245));
        h.ChipAt(Side.Front, Fleck, (-.498,-.140),(-.480,-.108),(-.475,-.119),(-.493,-.176),(-.508,-.188));
        h.ChipAt(Side.Front, Chip, (-.121,-.332),(-.089,-.316),(-.069,-.316),(-.085,-.331),(-.099,-.337));

        h.ChipAt(Side.Front, Steel, (-.410,.480),(-.170,.483),(.073,.482),(.292,.481),(.422,.479),(.429,.470),(.285,.470),(.025,.473),(-.176,.472),(-.399,.469));
        h.ChipAt(Side.Front, Chip, (-.504,.416),(-.486,.435),(-.479,.428),(-.498,.398),(-.514,.341),(-.520,.289),(-.525,.296),(-.519,.372));
        h.ChipAt(Side.Front, Steel, (.434,.468),(.482,.450),(.494,.427),(.487,.420),(.471,.438),(.429,.459));
        h.ChipAt(Side.Front, Chip, (-.402,-.303),(-.373,-.294),(-.339,-.297),(-.279,-.297),(-.236,-.297),(-.246,-.309),(-.322,-.308),(-.373,-.307));
        h.ChipAt(Side.Front, Chip, (.497,-.121),(.507,-.087),(.514,-.041),(.519,-.047),(.515,-.115),(.510,-.144));

        foreach (var side in new[]{Side.Left, Side.Right})
        {
            h.ChipAt(side, Fleck, (.254,.391),(.285,.421),(.302,.445),(.300,.464),(.277,.452),(.258,.424),(.241,.408));
            h.ChipAt(side, Chip, (.282,.421),(.311,.464),(.305,.474),(.284,.439),(.268,.418));
            h.ChipAt(side, Fleck, (-.271,-.258),(-.225,-.222),(-.202,-.218),(-.231,-.249),(-.265,-.282));
            h.ChipAt(side, Chip, (.224,-.271),(.266,-.246),(.293,-.211),(.303,-.215),(.284,-.242),(.272,-.267),(.251,-.291));
            h.ChipAt(side, Fleck, (-.322,.233),(-.296,.276),(-.281,.297),(-.292,.262),(-.309,.241));
            // The cast air openings have a narrow exposed lip under the slot.
            foreach (double y in new[]{.028,.105,.181})
                h.ChipAt(side, Chip, (-.107,y-.030),(.094,y-.030),(.086,y-.023),(-.095,y-.023));
        }

        h.ChipAt(Side.Top, Fleck, (-.47,.209),(-.411,.237),(-.337,.219),(-.317,.181),(-.367,.152),(-.405,.172),(-.449,.167));
        h.ChipAt(Side.Top, Chip, (-.414,.223),(-.373,.227),(-.331,.218),(-.344,.199),(-.379,.206));
        h.ChipAt(Side.Top, Fleck, (.278,-.268),(.341,-.220),(.416,-.223),(.458,-.193),(.468,-.236),(.412,-.277),(.360,-.269));
        h.ChipAt(Side.Top, Chip, (.354,.278),(.395,.302),(.439,.286),(.407,.272),(.373,.265));
        // A few bolder abrasions stay legible at the actual 34-DIP scene scale.
        h.ChipAt(Side.Front, Steel, (-.510,.347),(-.496,.360),(-.495,.397),(-.507,.383),(-.525,.360),(-.528,.321));
        h.ChipAt(Side.Front, Steel, (.462,-.238),(.488,-.214),(.501,-.191),(.495,-.216),(.474,-.251),(.447,-.279),(.448,-.266));
        h.ChipAt(Side.Front, Chip, (.227,-.337),(.251,-.321),(.313,-.307),(.338,-.298),(.360,-.299),(.326,-.324),(.286,-.334));
        h.ChipAt(Side.Top, Steel, (-.447,.213),(-.419,.237),(-.368,.235),(-.378,.214),(-.408,.208));
        h.Commit();
        foreach(double x in new[]{-.438,.438})
        foreach(double y in new[]{-.239,.399})
            Bolt(head, Side.Front,x,y,.383,.025);
        foreach(double x in new[]{-.435,.435})
        foreach(double y in new[]{-.240,.403})
            Bolt(head, Side.Back,x,y,.380,.026);
        AddAntennaRim(head);

        // Visible when Iskra turns away in the race: large eight-sided access panel and lower
        // three-slot cassette. Flat rear lighting intentionally stays graphite, not chrome.
        Plate(head, Side.Back, 0, .074, .405, .345, .052, .411, Seam);
        Plate(head, Side.Back, 0, .076, .392, .333, .049, .416, Gunmetal);
        Plate(head, Side.Back, 0, .072, .376, .316, .045, .420, Panel);
        Plate(head, Side.Back, 0, -.102, .227, .119, .029, .427, Seam);
        Plate(head, Side.Back, 0, -.097, .214, .109, .023, .434, Steel);
        Plate(head, Side.Back, 0, -.102, .201, .098, .020, .440, Gunmetal);
        foreach (double row in new[]{-.157,-.106,-.055})
        {
            Plate(head, Side.Back, 0, row-.004, .157, .018, .010, .446, Chip);
            Plate(head, Side.Back, 0, row, .154, .014, .010, .449, Slot);
        }

        // Cool glancing reflection under the amber glyphs, never on top of them.
        AddGlass(head);
        Plate(body, Side.Front, 0,-.021,.319,.155,.034,.242,Seam);
        Plate(body, Side.Front, 0,-.016,.303,.146,.029,.247,Gunmetal);
        Plate(body, Side.Front, -.072,-.017,.204,.131,.025,.250,Panel);
        var b = new Stamping(body);
        b.ChipAt(Side.Front, Fleck, (-.290,-.096),(-.259,-.084),(-.241,-.102),(-.222,-.098),(-.210,-.111),(-.235,-.123),(-.254,-.115));
        b.ChipAt(Side.Front, Chip, (-.311,.082),(-.278,.106),(-.259,.108),(-.274,.094),(-.296,.075));
        b.ChipAt(Side.Front, Seam, (-.119,-.117),(-.108,-.115),(-.108,.105),(-.119,.109));
        b.ChipAt(Side.Front, Fleck, (.268,-.091),(.292,-.078),(.319,-.082),(.308,-.101),(.285,-.109));
        b.Commit();
        Plate(body, Side.Back, 0,-.010,.278,.123,.033,.243,Seam);
        Plate(body, Side.Back, 0,-.008,.264,.110,.030,.248,Gunmetal);
        foreach (double sign in new[]{-1.0,1.0})
        {
            Bolt(body, Side.Back, sign*.228,.067,.251,.019);
            Bolt(body, Side.Back, sign*.228,-.084,.251,.019);
        }

        // Wide low boots with gaps between replaceable tread blocks; sole height is unchanged.
        for (int i=0;i<4;i++)
        {
            double x=(i-1.5)*.060;
            Plate(boot,Side.Front,x,.035,.025,.024,.005,.224,Rubber);
            Plate(boot,Side.Front,x-.006,.051,.018,.008,.004,.227,Joint);
        }
        foreach(var side in new[]{Side.Left,Side.Right})
        {
            for (int i=0;i<4;i++) Plate(boot,side,-.082+i*.075,.033,.027,.023,.006,.139,Rubber);
            var p=new Stamping(boot);
            p.ChipAt(side,Fleck,(-.062,.091),(-.026,.105),(.042,.098),(.076,.105),(.089,.097),(.054,.085),(-.031,.082));
            p.Commit();
        }
    }

    // The taller stamped cap from the side/profile reference, rather than a thin knob.
    static void ShapeAntenna(Model3DGroup head)
    {
        for(int i=0;i<head.Children.Count;i++)
        {
            if(head.Children[i] is not GeometryModel3D old || old.Geometry is not MeshGeometry3D m ||
               !m.Positions.Any(p=>p.Y>.709))continue;
            var mesh=m.Clone();
            for(int j=0;j<mesh.Positions.Count;j++)
            {
                var p=mesh.Positions[j];
                if(p.Y<=.689)continue;
                double u=Math.Clamp((p.Y-.689)/.028,0,1);
                double cx=-.407-.48*(p.Y-.748),cz=-.030;
                mesh.Positions[j]=new Point3D(cx+(p.X-cx)*(1+.49*u),p.Y+.014*u,cz+(p.Z-cz)*(1+.30*u));
            }
            mesh.Freeze();head.Children[i]=new GeometryModel3D(mesh,old.Material){BackMaterial=old.BackMaterial};
        }
    }

    static void AddAntennaRim(Model3DGroup head)
    {
        var center=new Point3D(-.416,.759,-.030);
        var axis=new Vector3D(-.42,.907,0);
        var right=new Vector3D(.907,.42,0);
        var outer=new MeshGeometry3D();var rim=new MeshGeometry3D();var mid=new MeshGeometry3D();
        for(int i=0;i<8;i++)
        {
            double a=Math.PI*i/4,b=Math.PI*(i+1)/4;
            Point3D P(double y,double radius,double angle)=>center+axis*y+right*(Math.Cos(angle)*radius)+new Vector3D(0,0,Math.Sin(angle)*radius);
            void Face(MeshGeometry3D m,Point3D p,Point3D q,Point3D r,Point3D s)
            {
                int n=m.Positions.Count;m.Positions.Add(p);m.Positions.Add(q);m.Positions.Add(r);m.Positions.Add(s);
                Triangle(m,n,n+1,n+2);Triangle(m,n,n+2,n+3);
            }
            Face(outer,P(-.037,.039,a),P(-.037,.039,b),P(-.024,.045,b),P(-.024,.045,a));
            Face(mid,P(-.024,.045,a),P(-.024,.045,b),P(.031,.045,b),P(.031,.045,a));
            Face(rim,P(.031,.045,a),P(.031,.045,b),P(.039,.034,b),P(.039,.034,a));
        }
        AddMesh(head,outer,Chip);AddMesh(head,mid,Joint);AddMesh(head,rim,Steel);
    }

    internal static Material HardwareMaterial(int part) => part switch
    {
        1 => Joint, // exposed pivot housing
        2 => Gunmetal, // forged forearm, with brighter inset plates below
        3 => Rubber, // palm backing
        4 or 5 => Joint,
        _ => Panel
    };

    internal static void DressHardware(Model3DGroup part,int index)
    {
        // The same overlays rotate with each segment; they are not free-standing pose pieces.
        if(index is 0 or 2 or 6)
        {
            bool gauntlet=index==2;
            foreach(var side in new[]{Side.Front,Side.Back})
            {
                Plate(part,side,0,.082,.380,.277,.10,.467,gauntlet?Joint:Gunmetal);
                Plate(part,side,0,.075,.335,.220,.080,.484,gauntlet?Gunmetal:Panel);
                Plate(part,side,0,.249,.303,.039,.025,.483,Chip);
                Plate(part,side,0,-.218,.313,.043,.027,.470,Rubber);
            }
        }
        else if(index==1)
        {
            Bolt(part,Side.Front,0,0,.495,.195);
            Bolt(part,Side.Back,0,0,.495,.195);
        }
        else if(index is 4 or 5)
        {
            foreach(var side in new[]{Side.Front,Side.Back})
            {
                Plate(part,side,0,.042,.306,.250,.091,.480,Steel);
                Plate(part,side,0,-.151,.298,.051,.030,.492,Seam);
                Plate(part,side,0,-.305,.269,.085,.041,.466,Gunmetal);
            }
        }
    }

    static void Bolt(Model3DGroup target,Side side,double x,double y,double z,double s)
    {
        Plate(target,side,x,y,s,s,s*.37,z,Seam);
        Plate(target,side,x,y,s*.82,s*.82,s*.33,z+s*.17,Steel);
        Plate(target,side,x,y,s*.54,s*.54,s*.28,z+s*.29,Joint);
        Plate(target,side,x,y,s*.40,s*.11,s*.07,z+s*.38,Seam);
        Plate(target,side,x-s*.22,y+s*.30,s*.34,s*.11,s*.08,z+s*.40,Pale);
    }

    static void AddGlass(Model3DGroup head)
    {
        // U,V coordinates tie the highlight to the inset dark convex CRT, not viewport light.
        var gradient = new RadialGradientBrush
        {
            Center=new(.34,.14), GradientOrigin=new(.27,.055), RadiusX=.76, RadiusY=.77,
        };
        gradient.GradientStops.Add(new(Color.FromRgb(41,41,43),0));
        gradient.GradientStops.Add(new(Color.FromRgb(28,27,28),.42));
        gradient.GradientStops.Add(new(Color.FromRgb(19,18,19),1));
        gradient.Freeze();
        var material = new DiffuseMaterial(gradient);
        material.Freeze();
        var mesh = new MeshGeometry3D();
        double[] chamfer=[-.340,-.302,.302,.340,.340,.306,-.306,-.340];
        double[] y=[.312,.363,.363,.312,-.128,-.162,-.162,-.128];
        for(int i=0;i<chamfer.Length;i++)
        {
            mesh.Positions.Add(new(chamfer[i],y[i],.4162));
            mesh.TextureCoordinates.Add(new((chamfer[i]+.34)/.68,(.363-y[i])/.525));
            if(i>=2) Triangle(mesh,0,i-1,i);
        }
        AddMesh(head,mesh,material);
    }

    static void Plate(Model3DGroup target,Side side,double x,double y,double rx,double ry,double corner,double depth,Material material)
    {
        var mesh = new MeshGeometry3D();
        foreach(var (u,v) in new(double,double)[]{
            (-rx+corner,-ry),(rx-corner,-ry),(rx,-ry+corner),(rx,ry-corner),
            (rx-corner,ry),(-rx+corner,ry),(-rx,ry-corner),(-rx,-ry+corner)})
            mesh.Positions.Add(Project(side,x+u,y+v,depth));
        for(int i=2;i<8;i++) Triangle(mesh,0,i-1,i);
        AddMesh(target,mesh,material);
    }

    static Point3D Project(Side side,double u,double v,double d)=>side switch
    {
        Side.Front=>new(u,v,d), Side.Back=>new(u,v,-d),
        Side.Left=>new(-d,v,u), Side.Right=>new(d,v,u),
        _=>new(u,d,v)
    };
    static (double,double,double) Into(Side side,Point3D p)=>side switch
    {
        Side.Front=>(p.X,p.Y,p.Z),Side.Back=>(p.X,p.Y,-p.Z),
        Side.Left=>(p.Z,p.Y,-p.X),Side.Right=>(p.Z,p.Y,p.X),
        _=>(p.X,p.Z,p.Y)
    };

    static void Triangle(MeshGeometry3D mesh,int a,int b,int c)
    { mesh.TriangleIndices.Add(a);mesh.TriangleIndices.Add(b);mesh.TriangleIndices.Add(c); }

    static void AddMesh(Model3DGroup target,MeshGeometry3D mesh,Material material)
    {
        mesh.Freeze();var model=new GeometryModel3D(mesh,material){ BackMaterial=material };
        model.Freeze();target.Children.Add(model);
    }

    static Material Matte(byte r,byte g,byte b)
    {
        var m = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(r,g,b)));
        m.Freeze();return m;
    }

    // Trace decals onto the *actual* imported triangles: thin colored patches follow bevels and
    // don't turn into hovering stickers at grazing angles. Built once, then frozen and batched.
    sealed class Stamping(Model3DGroup target)
    {
        readonly (Point3D[] points,int[] triangles)[] source=target.Children.OfType<GeometryModel3D>()
            .Select(m=>m.Geometry).OfType<MeshGeometry3D>()
            .Select(m=>(m.Positions.ToArray(),m.TriangleIndices.ToArray())).ToArray();
        readonly Dictionary<Material,MeshGeometry3D> batches=new();

        internal void ChipAt(Side side,Material material,params (double U,double V)[] polygon)
        {
            if(!batches.TryGetValue(material,out var mesh)) batches[material]=mesh=new();
            var center=(U:polygon.Average(p=>p.U),V:polygon.Average(p=>p.V));
            for(int i=0;i<polygon.Length;i++)
                Tessellate(mesh,side,center,polygon[i],polygon[(i+1)%polygon.Length],2);
        }

        void Tessellate(MeshGeometry3D mesh,Side side,(double U,double V) a,(double U,double V) b,(double U,double V) c,int level)
        {
            if(level>0)
            {
                var ab=Mid(a,b);var bc=Mid(b,c);var ac=Mid(a,c);
                Tessellate(mesh,side,a,ab,ac,level-1);Tessellate(mesh,side,ab,b,bc,level-1);
                Tessellate(mesh,side,ac,bc,c,level-1);Tessellate(mesh,side,ab,bc,ac,level-1);
                return;
            }
            var aa=Depth(side,a);var bb=Depth(side,b);var cc=Depth(side,c);
            if(!double.IsFinite(aa+bb+cc))return;
            int i=mesh.Positions.Count;
            mesh.Positions.Add(Project(side,a.U,a.V,aa+.0028));
            mesh.Positions.Add(Project(side,b.U,b.V,bb+.0028));
            mesh.Positions.Add(Project(side,c.U,c.V,cc+.0028));
            Triangle(mesh,i,i+1,i+2);
        }
        static (double,double) Mid((double U,double V) a,(double U,double V) b)=>((a.U+b.U)*.5,(a.V+b.V)*.5);

        readonly Dictionary<(Side,double,double),double> depths=new();
        readonly Dictionary<Side,ProjectedTriangle[]> faces=new();
        readonly record struct ProjectedTriangle(double Ax,double Ay,double Az,
            double Bx,double By,double Bz,double Cx,double Cy,double Cz,
            double MinX,double MinY,double MaxX,double MaxY,double Inverse);

        ProjectedTriangle[] Faces(Side side)
        {
            if(faces.TryGetValue(side,out var cached))return cached;
            var list=new List<ProjectedTriangle>();
            foreach(var (points,index) in source)
            {
                for(int i=0;i<index.Length;i+=3)
                {
                    var (ax,ay,az)=Into(side,points[index[i]]);
                    var (bx,by,bz)=Into(side,points[index[i+1]]);
                    var (cx,cy,cz)=Into(side,points[index[i+2]]);
                    double det=(bx-ax)*(cy-ay)-(by-ay)*(cx-ax);
                    if(Math.Abs(det)<1e-12)continue;
                    list.Add(new(ax,ay,az,bx,by,bz,cx,cy,cz,
                        Math.Min(ax,Math.Min(bx,cx)),Math.Min(ay,Math.Min(by,cy)),
                        Math.Max(ax,Math.Max(bx,cx)),Math.Max(ay,Math.Max(by,cy)),1/det));
                }
            }
            return faces[side]=list.ToArray();
        }
        double Depth(Side side,(double U,double V) p)
        {
            var key=(side,p.U,p.V);if(depths.TryGetValue(key,out var cached))return cached;
            double result=double.NegativeInfinity;
            foreach(ref readonly var t in Faces(side).AsSpan())
            {
                if(p.U<t.MinX||p.U>t.MaxX||p.V<t.MinY||p.V>t.MaxY)continue;
                double u=((p.U-t.Ax)*(t.Cy-t.Ay)-(p.V-t.Ay)*(t.Cx-t.Ax))*t.Inverse;
                double v=((t.Bx-t.Ax)*(p.V-t.Ay)-(t.By-t.Ay)*(p.U-t.Ax))*t.Inverse;
                if(u>=0&&v>=0&&u+v<=1)result=Math.Max(result,t.Az+(t.Bz-t.Az)*u+(t.Cz-t.Az)*v);
            }
            return depths[key]=result;
        }

        internal void Commit()
        {
            foreach(var (material,mesh) in batches)
                if(mesh.Positions.Count>0)AddMesh(target,mesh,material);
        }
    }
}
