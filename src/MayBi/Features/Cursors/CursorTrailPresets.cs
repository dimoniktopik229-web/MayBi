using System;
using System.Globalization;
using System.Linq;
using System.Windows.Media;

namespace MayBi;

// How a trail is drawn. A ribbon follows the pointer as one smooth tapering band; a comet adds a
// bright head and a few sparks; lightning crackles along the path; particles are left behind and
// move on their own. "None" draws only the click effect.
internal enum TrailKind {None,Ribbon,Comet,Lightning,Particles}
internal enum TrailShape {Circle,Glow,Spark,Star,Twinkle,Bubble,Heart,Petal,Flake,Square,Confetti}
internal enum TrailClick {None,Ring,Ripple,Burst,Pulse}

// One preset: the look and the motion of its particles. Sizes are in pixels at 100 % scale,
// speeds in pixels a second, life in seconds.
internal sealed record CursorTrailPreset(string Id,string Title,TrailKind Kind,string[] Colors,double Width,double Life,double Glow,TrailClick Click,
    TrailShape Shape=TrailShape.Circle,double Spacing=12,double Speed=0,double Gravity=0,double Drag=1.5,double Inherit=0,double Grow=0,double Spin=0,
    bool Rainbow=false,bool Snap=false);

internal static class CursorTrailPresets
{
    internal static readonly CursorTrailPreset[] All=
    [
        new("Neon","Neon",TrailKind.Ribbon,["#3CF0FF","#7C5CFF","#FF4FD8"],7,.42,1,TrailClick.Ring),
        new("Rainbow","Rainbow",TrailKind.Ribbon,["#FF4D4D"],8,.55,.6,TrailClick.Ripple,Rainbow:true),
        new("Accent","Accent color",TrailKind.Ribbon,["Accent"],5,.34,.5,TrailClick.Ring),
        new("Minimal","Minimal",TrailKind.Ribbon,["#FFFFFF"],3,.24,0,TrailClick.Pulse),
        new("Aurora","Aurora",TrailKind.Ribbon,["#3BFFB0","#3B9BFF","#B04BFF"],12,.7,.8,TrailClick.Ripple),
        new("Laser","Laser",TrailKind.Ribbon,["#FF2D55","#FF8A8A"],2.6,.3,1.3,TrailClick.Pulse),
        new("Comet","Comet",TrailKind.Comet,["#FFFFFF","#9CC4FF","#5B7CFF"],9,.5,.9,TrailClick.Burst,TrailShape.Twinkle,Spacing:26,Speed:40,Drag:3),
        new("Lightning","Lightning",TrailKind.Lightning,["#E6FBFF","#58C8FF"],2.4,.32,1.4,TrailClick.Burst,TrailShape.Spark,Speed:420,Drag:4),
        new("Fire","Fire",TrailKind.Particles,["#FFF3A0","#FFB23B","#FF5A1F","#B3200F"],10,.6,0,TrailClick.Burst,TrailShape.Glow,Spacing:6,Speed:50,Gravity:-260,Drag:2,Inherit:.08,Grow:-.6),
        new("Sparks","Sparks",TrailKind.Particles,["#FFF0B0","#FFC04A","#FF7A1A"],3,.55,0,TrailClick.Burst,TrailShape.Spark,Spacing:7,Speed:260,Gravity:900,Drag:.8,Inherit:.15),
        new("Stars","Stars",TrailKind.Particles,["#FFF6C2","#FFD45C","#FFFFFF"],9,.8,0,TrailClick.Burst,TrailShape.Star,Spacing:16,Speed:40,Gravity:60,Drag:1.2,Spin:2.2),
        new("Smoke","Smoke",TrailKind.Particles,["#E4E8EF","#AAB2C0","#7B8494"],16,1.1,0,TrailClick.Pulse,TrailShape.Glow,Spacing:9,Speed:22,Gravity:-40,Drag:1.6,Inherit:.05,Grow:1.6),
        new("Galaxy","Galaxy",TrailKind.Particles,["#B388FF","#6C7BFF","#FF7AD9","#FFFFFF"],4,.9,0,TrailClick.Ripple,TrailShape.Twinkle,Spacing:5,Speed:70,Drag:2.4,Spin:3),
        new("Bubbles","Bubbles",TrailKind.Particles,["#9EE8FF","#E8FBFF"],10,1,0,TrailClick.Ring,TrailShape.Bubble,Spacing:22,Speed:30,Gravity:-120,Drag:1.4,Grow:.4),
        new("Hearts","Hearts",TrailKind.Particles,["#FF5C8A","#FF8FB1","#FFC2D4"],11,.9,0,TrailClick.Burst,TrailShape.Heart,Spacing:24,Speed:30,Gravity:-90,Drag:1.4,Spin:.8),
        new("Sakura","Sakura",TrailKind.Particles,["#FFD6E2","#F6A5C0","#FFFFFF"],10,1.2,0,TrailClick.Burst,TrailShape.Petal,Spacing:20,Speed:45,Gravity:110,Drag:1.8,Spin:3.5),
        new("Snow","Snow",TrailKind.Particles,["#FFFFFF","#DDEBFF"],9,1.2,0,TrailClick.Burst,TrailShape.Flake,Spacing:18,Speed:35,Gravity:70,Drag:1.6,Spin:1.4),
        new("Confetti","Confetti",TrailKind.Particles,["#FF4D6D","#FFC93C","#3CD3AD","#4D8DFF","#B266FF"],8,1,0,TrailClick.Burst,TrailShape.Confetti,Spacing:12,Speed:140,Gravity:520,Drag:1.2,Spin:9),
        new("Pixels","Pixels",TrailKind.Particles,["#39FF88","#00C46A","#B6FFD6"],7,.5,0,TrailClick.Ring,TrailShape.Square,Spacing:9,Snap:true),
        new("Dots","Dots",TrailKind.Particles,["#FFFFFF","#D6E4FF"],6,.45,0,TrailClick.Ring,TrailShape.Circle,Spacing:14),
        new("ClicksOnly","Clicks only",TrailKind.None,["Accent"],0,.3,0,TrailClick.Ripple),
    ];

    internal static CursorTrailPreset For(string id)=>All.FirstOrDefault(preset=>preset.Id==id)??All[0];

    internal static Color? ParseColor(string? text)
    {
        if(text==null)return null;
        text=text.Trim().TrimStart('#');
        if(text.Length!=6||!uint.TryParse(text,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out uint value))return null;
        return Color.FromRgb((byte)(value>>16),(byte)(value>>8),(byte)value);
    }

    internal static string Hex(Color color)=>FormattableString.Invariant($"#{color.R:X2}{color.G:X2}{color.B:X2}");
}

// A preset with the user's own changes on top, ready for the engine. Colors are resolved here,
// so the engine never sees "Accent".
internal sealed record CursorTrailLook(CursorTrailPreset Preset,Color[] Colors,double Width,double Life,double Opacity,double Density,TrailClick Click,bool Rainbow,double Size=1)
{
    internal TrailKind Kind=>Preset.Kind;

    internal static CursorTrailLook From(Settings settings,Color accent,string? presetId=null)
    {
        var preset=CursorTrailPresets.For(presetId??settings.CursorTrailPreset);
        Color[] colors;bool rainbow=preset.Rainbow;
        Color? chosen=settings.CursorTrailColor=="Accent"?accent:CursorTrailPresets.ParseColor(settings.CursorTrailColor);
        if(chosen is Color one){colors=Shades(one);rainbow=false;}
        else colors=preset.Colors.Select(text=>text=="Accent"?accent:CursorTrailPresets.ParseColor(text)??System.Windows.Media.Colors.White).ToArray();
        if(preset.Colors.Length==1&&preset.Colors[0]=="Accent"&&chosen==null)colors=Shades(accent);
        var click=settings.CursorTrailClick switch{"Ring"=>TrailClick.Ring,"Ripple"=>TrailClick.Ripple,"Burst"=>TrailClick.Burst,"Pulse"=>TrailClick.Pulse,"None"=>TrailClick.None,_=>preset.Click};
        return new(preset,colors,preset.Width*settings.CursorTrailSize/100.0,preset.Life*settings.CursorTrailLength/100.0,settings.CursorTrailOpacity/100.0,
            settings.CursorTrailDensity/100.0,click,rainbow,settings.CursorTrailSize/100.0);
    }

    // One chosen color becomes a small palette: a light tint, the color and a deeper shade.
    internal static Color[] Shades(Color color)=>[Mix(color,System.Windows.Media.Colors.White,.45),color,Mix(color,System.Windows.Media.Colors.Black,.25)];

    internal static Color Mix(Color a,Color b,double amount)=>Color.FromRgb((byte)Math.Round(a.R+(b.R-a.R)*amount),(byte)Math.Round(a.G+(b.G-a.G)*amount),(byte)Math.Round(a.B+(b.B-a.B)*amount));

    // A color along the palette, 0 at the head and 1 at the tail.
    internal Color At(double position,double time)
    {
        position=Math.Clamp(position,0,1);
        if(Rainbow)return Hue((time*90+position*300)%360);
        if(Colors.Length==1)return Colors[0];
        double scaled=position*(Colors.Length-1);int index=Math.Min(Colors.Length-2,(int)scaled);
        return Mix(Colors[index],Colors[index+1],scaled-index);
    }

    internal static Color Hue(double degrees)
    {
        double h=(degrees%360+360)%360/60,x=1-Math.Abs(h%2-1);
        var (r,g,b)=(int)h switch{0=>(1.0,x,0.0),1=>(x,1.0,0.0),2=>(0.0,1.0,x),3=>(0.0,x,1.0),4=>(x,0.0,1.0),_=>(1.0,0.0,x)};
        // A little white keeps the rainbow bright without turning neon-harsh.
        return Color.FromRgb((byte)(255*(.12+.88*r)),(byte)(255*(.12+.88*g)),(byte)(255*(.12+.88*b)));
    }
}
