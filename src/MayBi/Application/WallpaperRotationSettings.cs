using System;

namespace MayBi;

// Wallpaper playlist: MayBi puts the next wallpaper from the library on each screen every few minutes.
public sealed partial class Settings
{
    public bool WallpaperRotate {get;set;}
    // Minutes between changes: one of WallpaperRotateChoices.
    public int WallpaperRotateMinutes {get;set;}=30;
    // Only favourites take part when at least one is marked; otherwise the whole library.
    public bool WallpaperRotateFavorites {get;set;}=true;
    public bool WallpaperRotateShuffle {get;set;}
    // Holds the current wallpaper while a game is in front or the Gaming mode is on.
    public bool WallpaperRotatePauseGames {get;set;}=true;

    internal static readonly int[] WallpaperRotateChoices=[5,10,15,30,60,180,720,1440];

    internal void NormalizeWallpaperRotation()
    {
        if(Array.IndexOf(WallpaperRotateChoices,WallpaperRotateMinutes)<0)WallpaperRotateMinutes=30;
    }
}
