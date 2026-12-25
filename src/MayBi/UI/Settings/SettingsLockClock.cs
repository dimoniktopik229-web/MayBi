using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

// Mockup mk45-clock: how the clock looks on MayBi's own lock screen and what stands next to it.
public sealed partial class SettingsWindow
{
    private FrameworkElement LockClockCard(Settings preferences,Action<Border> wallpaper,Action changed,out Action render)
    {
        var looks=new UniformGrid{Columns=2};
        var next=new UniformGrid{Columns=4};
        string[] hints=["Fade","Always","Hide"];
        var hint=StartChoice("Key hint¦lock",["Fades after 3 seconds¦lock","Always¦lock","Do not show¦lock"],
            Array.IndexOf(hints,preferences.WallpaperLiveLockHint),index=>{preferences.WallpaperLiveLockHint=hints[index];changed();});
        var card=PageCard("Clock on the lock screen¦lock",
            CardBlock("How the clock looks¦lock","The MayBi screen that comes before signing in to Windows.¦lock",looks),
            CardBlock("Next to the clock¦lock","",next),
            CardRow("Key hint¦lock","",hint));
        var readings=LockSample(new DateTime(2026,12,24,12,30,0));
        FrameworkElement Picture(string look)
        {
            var copy=PreferenceReset.CloneOf(preferences);
            copy.WallpaperLiveLockClock=look;
            // The capsule is there for the music, so its tile always shows it.
            if(look=="Capsule")copy.WallpaperLiveLockMusic=true;
            var back=new Border{Background=SettingsTheme.IconSurface,CornerRadius=new(44,44,12,12)};
            wallpaper(back);
            var face=new LiveLockFace(copy,true){IsHitTestVisible=false};
            face.Update(readings);
            var screen=new Grid{Width=LiveLockFace.UnitWidth,Height=LiveLockFace.UnitHeight,ClipToBounds=true,Children={back,face}};
            return new Border{Child=new Viewbox{Child=screen}};
        }
        Button Part(string title,string glyph,bool chosen,bool enabled,Action<bool> change)
        {
            var mark=new Border{Width=18,Height=18,CornerRadius=new(9),BorderThickness=new(chosen?0:1.5),BorderBrush=SettingsTheme.Quiet,
                Background=chosen?SettingsTheme.NeutralAccent:Brushes.Transparent,VerticalAlignment=VerticalAlignment.Center};
            if(chosen)mark.Child=Icons.Create("check",11,SettingsTheme.Void);
            var drawing=new System.Windows.Shapes.Path{Data=Geometry.Parse("F1 "+glyph),Fill=SettingsTheme.Bone,Width=20,Height=20,Stretch=Stretch.None};
            var icon=new Viewbox{Width=19,Height=19,Child=drawing,Margin=new(0,0,10,0),VerticalAlignment=VerticalAlignment.Center};
            var name=UI.Caption(title,13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.VerticalAlignment=VerticalAlignment.Center;
            var line=new DockPanel();
            DockPanel.SetDock(mark,Dock.Right);DockPanel.SetDock(icon,Dock.Left);line.Children.Add(mark);line.Children.Add(icon);line.Children.Add(name);
            var button=UI.CaptionButton(title,()=>{change(!chosen);Save();Render();changed();});
            button.Content=line;button.Padding=new(12);button.Margin=new(0,0,8,8);button.Tag=new CornerRadius(14);
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Background=SettingsTheme.CardRaised;button.Cursor=System.Windows.Input.Cursors.Hand;
            button.IsEnabled=enabled;button.Opacity=enabled?1:.45;
            UI.LocalizedName(button,title);
            MarkTile(button,chosen);
            MayFinderAppearance.Preserve(button);
            return button;
        }
        void Render()
        {
            looks.Children.Clear();
            foreach(var (look,title,note) in new[]{("Classic","As now¦lock","Semibold, with a shadow¦lock"),("Center","In the middle¦lock","Thin and large¦lock"),
                ("Side","At the side¦lock","The picture stays free¦lock"),("Capsule","With a capsule¦lock","Music and its buttons under the clock¦lock")})
            {
                var tile=PetTile(Picture(look),title,note,preferences.WallpaperLiveLockClock==look,()=>{preferences.WallpaperLiveLockClock=look;Save();Render();changed();},true);
                AutomationProperties.SetAutomationId(tile,"lock-clock:"+look);
                looks.Children.Add(tile);
            }
            // The clock as it was before shows only the date.
            bool more=preferences.WallpaperLiveLockClock!="Classic";
            next.Children.Clear();
            next.Children.Add(Part("Date¦lock","M5.5 3A2.5 2.5 0 0 0 3 5.5V6h14v-.5A2.5 2.5 0 0 0 14.5 3zM17 7H3v7.5A2.5 2.5 0 0 0 5.5 17h9a2.5 2.5 0 0 0 2.5-2.5zm-9 3a1 1 0 1 1-2 0 1 1 0 0 1 2 0m-1 4a1 1 0 1 1 0-2 1 1 0 0 1 0 2m4-4a1 1 0 1 1-2 0 1 1 0 0 1 2 0m-1 4a1 1 0 1 1 0-2 1 1 0 0 1 0 2m4-4a1 1 0 1 1-2 0 1 1 0 0 1 2 0",preferences.WallpaperLiveLockDate,true,on=>preferences.WallpaperLiveLockDate=on));
            next.Children.Add(Part("Weather¦lock","M10 2c.41 0 .75.34.75.75v2.19l1.47-1.47a.75.75 0 1 1 1.06 1.06l-2.53 2.53v2.19h2.19l2.53-2.53a.75.75 0 1 1 1.06 1.06l-1.47 1.47h2.19a.75.75 0 0 1 0 1.5h-2.19l1.47 1.47a.75.75 0 1 1-1.06 1.06l-2.53-2.53h-2.19v2.19l2.53 2.53a.75.75 0 1 1-1.06 1.06l-1.47-1.47v2.19a.75.75 0 0 1-1.5 0v-2.19l-1.47 1.47a.75.75 0 0 1-1.06-1.06l2.53-2.53v-2.19H7.06l-2.53 2.53a.75.75 0 0 1-1.06-1.06l1.47-1.47H2.75a.75.75 0 0 1 0-1.5h2.19L3.47 7.78a.75.75 0 0 1 1.06-1.06l2.53 2.53h2.19V7.06L6.72 4.53a.75.75 0 0 1 1.06-1.06l1.47 1.47V2.75c0-.41.34-.75.75-.75",preferences.WallpaperLiveLockWeather,more,on=>preferences.WallpaperLiveLockWeather=on));
            next.Children.Add(Part("Music¦lock","M15.99 3.02a1 1 0 0 0-1.29-.8l-7 2.2a1 1 0 0 0-.7.95v8.13q-.64-.48-1.5-.5A2.5 2.5 0 1 0 8 15.5V8.37l7-2.19v5.32q-.64-.48-1.5-.5a2.5 2.5 0 1 0 2.5 2.5V3.18z",preferences.WallpaperLiveLockMusic,more,on=>preferences.WallpaperLiveLockMusic=on));
            next.Children.Add(Part("Event¦lock","M10 2a8 8 0 1 1 0 16 8 8 0 0 1 0-16m-.5 3a.5.5 0 0 0-.5.5v5.09a.5.5 0 0 0 .5.41h3.09a.5.5 0 0 0-.09-1H10V5.41A.5.5 0 0 0 9.5 5",preferences.WallpaperLiveLockEvent,more,on=>preferences.WallpaperLiveLockEvent=on));
        }
        next.SizeChanged+=(_,_)=>next.Columns=next.ActualWidth<520*Accessibility.TextScale?2:4;
        render=Render;
        return card;
    }

    // The words the mockup shows beside the clock, for the tiles and the big preview.
    private static LiveLockReadings LockSample(DateTime now)=>new(now,"snow",Localization.Text("−1°, snow by evening¦lock sample"),
        "18:00 "+Localization.Text("Team call¦lock sample"),
        new LiveLockMusic(Localization.Text("Northern wind¦lock sample"),Localization.Text("Quiet ocean¦lock sample"),PreviewArtwork.Coast,true,.38));
}
