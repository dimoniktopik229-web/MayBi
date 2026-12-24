using System;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// The cover of the current track, told apart by its bytes. A player can publish the new title first
// and swap the picture later, so the title alone never proves that the shown cover is still right.
internal sealed record MediaCover(byte[] Hash,ImageSource Image)
{
    // The same bytes give back the same object, so an unchanged cover never replays its transition.
    internal static MediaCover Read(MemoryStream data,MediaCover? shown)
    {
        data.Position=0;var hash=SHA256.HashData(data);
        if(shown!=null && hash.AsSpan().SequenceEqual(shown.Hash))return shown;
        data.Position=0;var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=160;
        bitmap.StreamSource=data;bitmap.EndInit();return new(hash,DisplayThumbnail.Detach(bitmap));
    }
}

// Some browser sessions replace the picture without any event. After a track change that kept the old
// cover, or brought none, the picture is read again twice and then left alone: never a running timer.
internal sealed class LateCoverCheck
{
    private static readonly int[] waits={1200,2500};
    private int left;
    internal int? Wait=>left>0?waits[waits.Length-left]:null;
    internal void Observe(bool newTrack,MediaCover? before,MediaCover? now)
    {
        bool arrived=now!=null && !ReferenceEquals(before,now);
        if(arrived)left=0;else if(newTrack)left=waits.Length;
    }
    internal void Spend(){if(left>0)left--;}
    internal void Stop()=>left=0;
}
