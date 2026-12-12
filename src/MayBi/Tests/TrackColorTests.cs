using System;
using System.Linq;
using System.Windows.Media;

namespace MayBi;

internal static class TrackColorTests
{
    internal static void Run(Action<string,Action> test)
    {
        test("Colors from music stays off by default with safe choices",()=>
        {
            var s=new Settings();s.Normalize();
            if(s.TrackColorsEnabled||s.TrackColorSource!="Main"||s.TrackColorSpeed!="Smooth"||s.TrackColorKeepWhenPaused||
                !s.TrackColorParts.SequenceEqual(TrackColorPolicy.DefaultParts))
                throw new InvalidOperationException("Colors from music did not start off with its default choices.");
        });
        test("Colors from music repairs invalid saved choices",()=>
        {
            var s=new Settings{TrackColorStrength=double.NaN,TrackColorSource="Rainbow",TrackColorStyle="",TrackColorSpeed="Warp",
                TrackColorParts=["Dock","dock","Toaster","Wallpaper"]};
            s.Normalize();
            if(s.TrackColorStrength<.2||s.TrackColorStrength>1||s.TrackColorSource!="Main"||!TrackColorPolicy.Styles.Contains(s.TrackColorStyle)||
                s.TrackColorSpeed!="Smooth"||!s.TrackColorParts.SequenceEqual(new[]{"Dock","Wallpaper"}))
                throw new InvalidOperationException("Invalid colors from music choices were not repaired.");
        });
        test("Colors from music mixes the accent toward the cover and ignores empty covers",()=>
        {
            var s=new Settings{TrackColorSource="Main",TrackColorStyle="Vivid"};
            var red=Color.FromRgb(230,40,40);
            if(TrackColorPolicy.SongColor(s,new CoverPalette(Colors.Transparent,Colors.Transparent))!=null)
                throw new InvalidOperationException("A missing cover produced a song color.");
            var song=TrackColorPolicy.SongColor(s,new CoverPalette(red,Color.FromRgb(40,40,230)))??throw new InvalidOperationException("No song color.");
            if(song.R<=song.B)throw new InvalidOperationException("The main cover color was not used.");
            var white=Colors.White;
            if(TrackColorPolicy.Blend(white,song,0)!=white||TrackColorPolicy.Blend(white,song,1)!=song)
                throw new InvalidOperationException("Color strength does not run from the accent to the song color.");
            if(TrackColorPolicy.SchemeColor(Color.FromRgb(255,0,128))!="1 0 0.502")
                throw new InvalidOperationException("Wallpaper scheme color was not written in the invariant format.");
        });
        test("Colors from music has distinct transition speeds",()=>
        {
            if(!(TrackColorPolicy.DurationMs("Quick")<TrackColorPolicy.DurationMs("Smooth")&&TrackColorPolicy.DurationMs("Smooth")<TrackColorPolicy.DurationMs("Slow")))
                throw new InvalidOperationException("Transition speeds are not ordered.");
        });
    }
}
