using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// The Inner ambience page of mockup v3-12: the light inside the island is picked by pictures of its color
// and movement, and the real island above glows with the draft.
public sealed partial class SettingsWindow
{
    private const string AmbienceRareName="Rare ambience settings";
    private static readonly string[] AmbienceSources=["Album cover","Accent color","Custom color","Custom blend"];
    // The sample track's cover and the two colors the app would read from it.
    private static readonly CoverPalette SampleCover=new(Color.FromRgb(255,122,138),Color.FromRgb(122,91,214));
    private static readonly Brush SampleCoverArt=FrozenCover();
    private AmbienceStage? ambienceStage;

    private static Brush FrozenCover()
    {
        var brush=new LinearGradientBrush(new GradientStopCollection{new(SampleCover.Primary,0),new(SampleCover.Secondary,.55),new(Color.FromRgb(47,181,208),1)},new Point(0,0),new Point(1,1));
        brush.Freeze();return brush;
    }

    private void AmbiencePage()
    {
        var s=Draft;ambienceStage=null;
        Border albumRow=null!,firstColor=null!,secondColor=null!,widgetRow=null!;
        void ShowRows()
        {
            static void Set(UIElement row,bool on)=>row.Visibility=on?Visibility.Visible:Visibility.Collapsed;
            Set(albumRow,s.AmbientColorSource=="Album cover");
            Set(firstColor,s.AmbientColorSource is "Custom color" or "Custom blend");
            Set(secondColor,s.AmbientColorSource=="Custom blend");
            Set(widgetRow,s.AmbientScope=="Selected widgets");
        }

        var arts=AmbienceSources.Select(_=>new Border{Height=112}).ToArray();
        void PaintColors(){for(int i=0;i<arts.Length;i++)arts[i].Child=GlowColorArt(s,AmbienceSources[i]);}
        PaintColors();
        var sources=StageTiles("Light color source",new[]
            {("From the cover¦glow","Changes with the song"),("Accent¦glow","The theme color"),("Own¦glow","One color¦glow"),("Own, of two¦glow","A blend¦glow")}
            .Select((item,index)=>(item.Item1,item.Item2,(FrameworkElement)arts[index],(Func<bool>)(()=>s.AmbientColorSource==AmbienceSources[index]),
                (Action)(()=>{s.AmbientColorSource=AmbienceSources[index];ShowRows();}))).ToArray());
        ColorPicker Picker(string title,string value,string[] presets,Action<string> change)
        {
            ColorPicker? picker=null;
            return picker=new ColorPicker(title,value,presets,s.RecentColors,color=>{change(color);PaintColors();Save();},color=>
            {
                s.RecentColors.RemoveAll(item=>item.Equals(color,StringComparison.OrdinalIgnoreCase));
                s.RecentColors.Insert(0,color);
                s.RecentColors=s.RecentColors.Take(8).ToList();
                picker?.SetRecent(title,s.RecentColors);
                Save();
            });
        }
        albumRow=CardRow("Colors from the cover¦glow","",StartChoice("Album colors",["One¦glow","Two¦glow"],s.AmbientPalette=="Single color"?0:1,index=>s.AmbientPalette=index==0?"Single color":"Cover blend"));
        firstColor=CardBlock("Own color¦glow","",Picker("Custom light color",s.AmbientCustomColor,["#7AA8DC","#D9A46D","#B4A0DC","#73BFA6"],color=>s.AmbientCustomColor=color));
        secondColor=CardBlock("Second color¦glow","",Picker("Second light color",s.AmbientSecondaryColor,["#CB72D9","#50BBD7","#E6AF62","#76C18E"],color=>s.AmbientSecondaryColor=color));
        page.Children.Add(TaggedCard("Ambient color",PageCard("Where the color comes from¦card",CardBlock("Glow color¦row","",sources),albumRow,firstColor,secondColor)));

        FrameworkElement Percent(string label,string key,double value,double min,double max,double usual,Action<double> change,double step=1)
            =>TrackNumber(label,key,Math.Round(value*100),min,max,usual," %",number=>change(number/100),step);
        string[] motions=["Still","Breathe","Drift"];
        var movement=StageTiles("Light movement",new[]
            {("Still¦glow","An even light"),("Breathes¦glow","Slowly flares up and fades"),("Drifts¦glow","Gently sways")}
            .Select((item,index)=>(item.Item1,item.Item2,(FrameworkElement)GlowMotionArt(s,motions[index]),(Func<bool>)(()=>s.AmbientMotion==motions[index]),(Action)(()=>s.AmbientMotion=motions[index]))).ToArray());
        // Pointing at a movement tries it on the island above.
        foreach(var (tile,motion) in movement.Children.OfType<Button>().Zip(motions))
        {
            tile.MouseEnter+=(_,_)=>ambienceStage?.Try(motion);
            tile.MouseLeave+=(_,_)=>ambienceStage?.Try(null);
        }
        page.Children.Add(TaggedCard("Ambient geometry",PageCard("Brightness and shape¦card",
            CardRow("Brightness¦glow","The strongest glow, with music too.",Percent("Light brightness","ambience-strength",s.AmbientStrength,0,100,50,value=>s.AmbientStrength=value)),
            CardRow("Softness¦glow","",Percent("Light softness","ambience-softness",s.AmbientSoftness,0,100,50,value=>s.AmbientSoftness=value)),
            CardRow("Width¦glow","",Percent("Light spread","ambience-spread",s.AmbientSpread,25,250,75,value=>s.AmbientSpread=value)),
            CardBlock("Movement of the light","",movement))));

        string[] scopes=["All widgets","Music only","Selected widgets"];
        widgetRow=CardBlock("Tabs that glow¦glow","Press a tab to switch its light on or off.",GlowWidgets(s));
        page.Children.Add(TaggedCard("Ambient coverage",PageCard("Where to glow¦card",
            CardRow("On which tabs¦glow","",StartChoice("Light coverage",["All¦glow","Music only¦glow","Selected¦glow"],Math.Max(0,Array.IndexOf(scopes,s.AmbientScope)),index=>{s.AmbientScope=scopes[index];ShowRows();})),
            widgetRow)));

        string[] directions=["Bottom","Top","Left","Right","Surround"],responses=["Off","Soft","Responsive","Punchy"];
        page.Children.Add(TaggedCard("Ambient music",new Border{Child=RareSettings(AmbienceRareName,"7 rare settings: switching off, side of the light and reaction to music",
            PageCard(null,
                CardRow("Glow on¦row","The light inside the island and its tabs.",GestureSwitch("Ambient light",s.CoverAmbient,on=>s.CoverAmbient=on)),
                CardRow("Glow on the closed island¦row","Only while something is playing or running.",GestureSwitch("Light on the compact island",s.ClosedAmbient,on=>s.ClosedAmbient=on)),
                CardRow("Side of the light¦row","",StartChoice("Light direction",["Below¦glow","Above¦glow","Left¦glow","Right¦glow","Around¦glow"],Math.Max(0,Array.IndexOf(directions,s.AmbientDirection)),index=>s.AmbientDirection=directions[index])),
                CardRow("Height of the light¦row","",Percent("Light reach","ambience-reach",s.AmbientHeight,25,200,100,value=>s.AmbientHeight=value)),
                CardRow("Balance of two colors¦row","",Percent("Two-color balance","ambience-balance",s.AmbientBalance,0,100,50,value=>s.AmbientBalance=value)),
                CardRow("Reaction to music¦row","",StartChoice("React to music",["Off¦glow","Gentle¦glow","Lively¦glow","Sharp¦glow"],Math.Max(0,Array.IndexOf(responses,s.AmbientAudioResponse)),index=>s.AmbientAudioResponse=responses[index])),
                CardRow("Sensitivity to music¦row","Makes the glow stronger on quiet songs.",Percent("Light sensitivity","ambience-sensitivity",s.AmbientSensitivity,50,300,140,value=>s.AmbientSensitivity=value,5))))}));
        ShowRows();
    }

    private WrapPanel GlowWidgets(Settings s)
    {
        var list=new WrapPanel();
        foreach(var (id,name) in Settings.Names.Where(pair=>pair.Key!="tools").Select(pair=>(pair.Key,pair.Value)).Append(("ai","AI companion")))
        {
            Button chip=null!;
            void Show()
            {
                bool on=s.AmbientWidgets.Contains(id);
                MarkTile(chip,on);chip.Opacity=on?1:.62;
                AutomationProperties.SetItemStatus(chip,Localization.Text(on?"On":"Off"));
            }
            chip=PagePill(name,()=>{if(!s.AmbientWidgets.Remove(id))s.AmbientWidgets.Add(id);Show();Save();});
            chip.Margin=new(0,0,8,8);
            AutomationProperties.SetAutomationId(chip,"ambience-widget-toggle:"+id);
            Show();list.Children.Add(chip);
        }
        return list;
    }

    // ---- Pictures

    private static CoverPalette GlowColors(Settings s)
    {
        try{return AmbientPolicy.ColorsFor(s,SampleCover);}
        catch(FormatException){return SampleCover;}
    }

    private static Border GlowColorArt(Settings settings,string source)
    {
        var s=PreferenceReset.CloneOf(settings);s.AmbientColorSource=source;
        var colors=GlowColors(s);
        FrameworkElement sample=source=="Album cover"?new Border{Width=62,Height=62,CornerRadius=new(12),Background=SampleCoverArt}
            :new Ellipse{Width=62,Height=62,Fill=colors.Primary==colors.Secondary?new SolidColorBrush(colors.Primary):new LinearGradientBrush(colors.Primary,colors.Secondary,45)};
        static byte Half(byte value)=>(byte)(value*.42+14);
        return PetScene(Color.FromRgb(Half(colors.Primary.R),Half(colors.Primary.G),Half(colors.Primary.B)),112,(sample,0,0));
    }

    // The real island with the sample track, lit from inside by the given settings.
    private static (Grid Island,IslandSurface Surface,Size Size) GlowIsland(Settings settings,bool assistant,bool character)
    {
        var s=PreferenceReset.CloneOf(settings);
        s.ShowDate=false;s.DockEdge="Top";if(s.Preset!="Mac"){s.AlwaysTucked=false;s.SetIslandShape("Drop");}
        ActivityVisual Wave(double width,double height,bool slender){var wave=new ActivityVisual{Width=width,Height=height,WaveOnly=true,Slender=slender};wave.Sample(.6,1d/30,0,false,false,false,1,sensitivity:1);return wave;}
        var size=new Size(s.HoverWidth,s.HoverHeight);
        var surface=new IslandSurface{IsHitTestVisible=false,SharedMaterial=true,Width=size.Width,Height=size.Height};
        IslandProfilePreview.ApplySurface(surface,s,false,"Top");
        surface.BeginUpdate();surface.SurfaceWidth=size.Width;surface.SurfaceHeight=size.Height;surface.EndUpdate();surface.Refresh();
        var content=new IslandProfilePreview(s,true,assistant,character,SampleCoverArt).Hover(size.Width,size.Height,surface.Notch,true,"media",null,Wave);
        content.HorizontalAlignment=HorizontalAlignment.Center;content.VerticalAlignment=VerticalAlignment.Top;
        var body=new Grid{Width=size.Width,Height=size.Height,Clip=surface.Contour,Children={content}};
        return(new Grid{Width=size.Width,Height=size.Height,IsHitTestVisible=false,Children={surface,body}},surface,size);
    }

    private static void Light(IslandSurface surface,Settings s,string motion,bool running)
        =>surface.SetAmbient(GlowColors(s),AmbientPolicy.Includes(s,"media")?s.AmbientStrength:0,s.AmbientSpread,motion,running,AmbientLook.From(s));

    private Border GlowMotionArt(Settings settings,string motion)
    {
        // The picture explains the movement, so its light is on whatever the draft says.
        var s=PreferenceReset.CloneOf(settings);s.CoverAmbient=true;s.AmbientScope="All widgets";s.AmbientStrength=Math.Max(.7,s.AmbientStrength);
        var (island,surface,size)=GlowIsland(s,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter);
        Light(surface,s,motion,false);
        double scale=Math.Min(150/size.Width,84/size.Height),width=size.Width*scale,height=size.Height*scale;
        island.LayoutTransform=new ScaleTransform(scale,scale);
        var body=new Canvas{Width=240};
        if(motion=="Breathe")
            foreach(var (grow,ink) in new[]{(24d,"#6BFFFFFF"),(12d,"#B8FFFFFF")})
                Put(body,new Path{Data=IslandGeometry.Create(width+grow*2,height+grow,16+grow*.6,true),Stroke=UI.Brush(ink),StrokeThickness=1.3,StrokeDashArray=new([3.2,2.8])},120-width/2-grow,-1);
        Put(body,island,120-width/2,0);
        if(motion=="Drift")
        {
            bool across=s.AmbientDirection is "Left" or "Right";
            Put(body,new Path{Data=Geometry.Parse(across?"M0,5 H64 M5,0 L0,5 5,10 M59,0 L64,5 59,10":"M5,0 V46 M0,5 L5,0 10,5 M0,41 L5,46 10,41"),Stroke=Brushes.White,StrokeThickness=2,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round},across?88:120+width/2+10,across?height+10:height/2-14);
        }
        return MotionArt(body,124,true);
    }

    // ---- Preview

    private void ShowAmbienceStage()
    {
        ambienceStage??=new(Draft,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter);
        ambienceStage.Show(Draft);
        ambienceStage.Scene.Height=CardSceneHeight;
        desktopOverviewScene=ambienceStage.Scene;
        appearancePreviewBody.Child=ambienceStage.Scene;
        var s=Draft;
        appearancePreviewName.Text=desktopOverviewTitle=Localization.Text(!s.CoverAmbient||s.AmbientStrength<=0?"The glow is off¦preview":s.AmbientColorSource switch
            {"Album cover"=>"Color from the cover¦preview","Accent color"=>"Theme color¦preview","Custom color"=>"Own color¦preview",_=>"Two own colors¦preview"});
        appearancePreviewValue.Text=s.CoverAmbient&&s.AmbientStrength>0&&s.AmbientColorSource=="Album cover"?"«"+Localization.Text("Quiet road")+"»":"";
    }

    private sealed class AmbienceStage
    {
        private readonly IslandSurface surface;
        private Settings shown;
        private string? tried;
        internal CardScene Scene {get;}
        internal bool Lit=>surface.AmbientVisible;

        internal AmbienceStage(Settings settings,bool assistant,bool character)
        {
            shown=settings;
            var (island,face,size)=GlowIsland(settings,assistant,character);surface=face;
            double scale=Math.Min(.86,Math.Min(400/size.Width,196/size.Height));
            island.LayoutTransform=new ScaleTransform(scale,scale);
            island.HorizontalAlignment=HorizontalAlignment.Center;island.VerticalAlignment=VerticalAlignment.Top;
            Scene=new CardScene(island){Background=Brushes.Transparent};
            AutomationProperties.SetAutomationId(Scene,"ambience-stage");
        }

        internal void Show(Settings s){shown=s;Paint();}
        internal void Try(string? motion){tried=motion;Paint();}
        private void Paint()=>Light(surface,shown,tried??shown.AmbientMotion,!shown.ReduceMotion);
    }
}
