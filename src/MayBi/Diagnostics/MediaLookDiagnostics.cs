using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// The media library, the timeline with its small windows and the photo viewer in both themes, beside the mockup mk63-media.
// --diagnostics <dir> --isolated-diagnostics --media-look-only
internal static class MediaLookDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        Directory.CreateDirectory(directory);
        var s=app.Settings;s.UiLanguage="ru";s.ReduceMotion=true;Localization.Configure(s);
        void Look(string style,string? accent){s.MayFinderStyle=style;ThemePalette.SetOwn(ThemeSurface.Settings,s,accent);app.ChangeSettings();MediaPalette.Refresh();}
        string files=Path.Combine(directory,"files");Directory.CreateDirectory(files);
        string photo=Path.Combine(files,"photo.png"),song=Path.Combine(files,"Дорога домой.mp3"),clip=Path.Combine(files,"Отпуск на море.mp4");
        var visual=new DrawingVisual();using(var drawing=visual.RenderOpen())drawing.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x3A,0x6E,0xA5),Color.FromRgb(0xE8,0xB0,0x7A),45),null,new Rect(0,0,640,400));
        var bitmap=new RenderTargetBitmap(640,400,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using(var stream=File.Create(photo))png.Save(stream);
        foreach(string path in new[]{song,clip})File.WriteAllText(path,"sample");
        async Task Picture(Window window,string name)
        {
            window.ShowActivated=false;window.WindowStartupLocation=WindowStartupLocation.Manual;window.Left=window.Top=20;window.Show();await Task.Delay(600);
            Save(window,name);
            check("The colours can still change after "+name+" "+MediaPalette.Sealed,MediaPalette.Sealed=="");
        }
        void Save(Window window,string name)=>StartVisualDiagnostics.Save((FrameworkElement)window.Content,Path.Combine(directory,name+".png"),2,window.Background);
        Color At(Window window)=>((SolidColorBrush)window.Background).Color;
        foreach(var (look,style,accent) in new[]{("dark","Dark","#F2A07C"),("light","Light","#F2A07C"),("light-lime","Light","#C7FF91")})
        {
            Look(style,accent);
            var library=new MediaWorkspaceWindow(s,Path.Combine(directory,"library-"+look));
            try{await Picture(library,look+"-media");}finally{library.Close();}
            var timeline=new MediaTimelineWindow(null);
            try{await Picture(timeline,look+"-timeline");}finally{timeline.Close();}
            if(look=="light-lime")continue;
            var profile=Path.Combine(directory,"filled-"+look);new MediaLibraryCatalog(profile).Add(new[]{song,clip});
            var filled=new MediaWorkspaceWindow(s,profile);
            try{await Picture(filled,look+"-media-files");}finally{filled.Close();}
            var effects=new MediaClipEffectsWindow(clip);
            try{await Picture(effects,look+"-effects");}finally{effects.Close();}
            var transition=new MediaTransitionWindow(clip,clip,TimeSpan.Zero,TimeSpan.FromSeconds(5),TimeSpan.Zero,TimeSpan.FromSeconds(5));
            try{await Picture(transition,look+"-transition");}finally{transition.Close();}
            var viewer=new LocalPhotoViewerWindow(photo,s);
            try
            {
                await Picture(viewer,look+"-photo");
                check("The photo viewer stays dark in the theme "+style,ThemeInk.Luminance(At(viewer))<.05);
            }
            finally{viewer.Close();}
        }

        // An open window takes the new theme and accent, as it does when the settings file of MayBi changes.
        Look("Dark","#F2A07C");
        var open=new MediaWorkspaceWindow(s,Path.Combine(directory,"library-open"));
        try
        {
            await Picture(open,"open-1-dark");var before=At(open);
            Look("Light","#7CC4F2");await Task.Delay(200);Save(open,"open-2-light-blue");
            check("An open media library takes the light theme at once",ThemeInk.Luminance(before)<.05&&ThemeInk.Luminance(At(open))>.8);
            check("An open media library takes the new accent at once",MediaPalette.AccentOnDark.Color==Color.FromRgb(0x7C,0xC4,0xF2));
            // A pale accent turns into ink on light, as in the other windows.
            check("A pale accent of an open media library is dark on light",ThemeInk.Luminance(MediaPalette.Accent.Color)<.1);
        }
        finally{open.Close();}
        foreach(string accent in new[]{"#F2A07C","#7CC4F2","#C7FF91","#FFFFFF","#5666C8","#FFD23F"})
        {
            Look("Light",accent);
            check("Icons in the accent "+accent+" can be seen on light",ThemeInk.Contrast(MediaPalette.AccentLine.Color,Colors.White)>=3);
            foreach(string style in new[]{"Light","Dark"}){Look(style,accent);check("The caption on the accent "+accent+" can be read, "+style,ThemeInk.Contrast(MediaPalette.Accent.Color,MediaPalette.AccentInk.Color)>=4.5);}
        }

        string watched=Path.Combine(directory,"watched.json");File.WriteAllText(watched,"1");int reads=0;Settings? taken=null;
        using(MediaPalette.Watch(watched,()=>++reads<2?null:new Settings{MayFinderStyle="Light"},changed=>taken=changed))
        {
            string next=watched+".new";File.WriteAllText(next,"2");File.Move(next,watched,true);
            for(int i=0;i<40&&taken==null;i++)await Task.Delay(100);
            check("A replaced settings file reaches the open media library, also after a half written read",taken?.MayFinderStyle=="Light"&&reads==2);
        }
    }
}
