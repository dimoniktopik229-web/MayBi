using System;
using System.IO;
using System.Windows;

namespace MayBi;

// A recording can become a GIF instead of a video (approved mockup mk42-gif): the file goes to the
// recordings folder and to the clipboard at once.
internal sealed partial class MayBiTools
{
    internal static readonly int[] GifRates=[10,15,24];
    internal static bool Gif(Settings settings)=>settings.CaptureFormat=="Gif";
    // The words in place of "1080p · 60" on the island.
    internal static string GifQuality(int rate)=>rate==24?Localization.Text("GIF, 24 frames"):Localization.Format("GIF, {0} frames",rate);
    private RecordingAreaBar RecordingArea(Action record,Action close)=>new(App.Settings,CaptureKeep,record,close);

    private void GifReady(string path)
    {
        bool copied=false;
        try{Clipboard.SetFileDropList(new(){path});copied=true;}
        catch(Exception error) when(error is System.Runtime.InteropServices.ExternalException or InvalidOperationException){App.Store.Log(error);}
        App.PostNotice(GifNotice(path,copied));
    }
    internal static InternalNotice GifNotice(string path,bool copied)
    {
        string size="";try{size=ProgressText.Bytes(new FileInfo(path).Length);}catch(Exception error) when(error is IOException or UnauthorizedAccessException){}
        string detail=copied?Localization.Text("paste with Ctrl + V"):Localization.Text("in the recordings folder");
        return new("gif",Localization.Text(copied?"GIF copied":"GIF saved"),size.Length>0?size+", "+detail:detail,[path]);
    }
}
