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
    private FrameworkElement LockClockCard(Settings preferences,Action<Border> wallpaper,out Action render)
    {
        var looks=new UniformGrid{Columns=2};
        var next=new UniformGrid{Columns=4};
        string[] hints=["Fade","Always","Hide"];
        var hint=StartChoice("Key hint¦lock",["Fades after 3 seconds¦lock","Always¦lock","Do not show¦lock"],
            Array.IndexOf(hints,preferences.WallpaperLiveLockHint),index=>{preferences.WallpaperLiveLockHint=hints[index];});
        var card=PageCard("Clock on the lock screen¦lock",
            CardBlock("How the clock looks¦lock","The MayBi screen that comes before signing in to Windows.¦lock",looks),
            CardBlock("Next to the clock¦lock","",next),
            CardRow("Key hint¦lock","",hint));
        var readings=new LiveLockReadings(new DateTime(2026,12,24,12,30,0),"snow",Localization.Text("−1°, snow by evening¦lock sample"),
            "18:00 "+Localization.Text("Team call¦lock sample"),
            new LiveLockMusic(Localization.Text("Northern wind¦lock sample"),Localization.Text("Quiet ocean¦lock sample"),null,true,.38));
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
            var icon=Icons.Create(glyph,16,SettingsTheme.Bone);icon.Margin=new(0,0,9,0);icon.VerticalAlignment=VerticalAlignment.Center;
            var name=UI.Caption(title,13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.VerticalAlignment=VerticalAlignment.Center;
            var line=new DockPanel();
            DockPanel.SetDock(mark,Dock.Right);DockPanel.SetDock(icon,Dock.Left);line.Children.Add(mark);line.Children.Add(icon);line.Children.Add(name);
            var button=UI.CaptionButton(title,()=>{change(!chosen);Save();Render();});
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
                var tile=PetTile(Picture(look),title,note,preferences.WallpaperLiveLockClock==look,()=>{preferences.WallpaperLiveLockClock=look;Save();Render();},true);
                AutomationProperties.SetAutomationId(tile,"lock-clock:"+look);
                looks.Children.Add(tile);
            }
            // The clock as it was before shows only the date.
            bool more=preferences.WallpaperLiveLockClock!="Classic";
            next.Children.Clear();
            next.Children.Add(Part("Date¦lock","calendar",preferences.WallpaperLiveLockDate,true,on=>preferences.WallpaperLiveLockDate=on));
            next.Children.Add(Part("Weather¦lock","weather",preferences.WallpaperLiveLockWeather,more,on=>preferences.WallpaperLiveLockWeather=on));
            next.Children.Add(Part("Music¦lock","music",preferences.WallpaperLiveLockMusic,more,on=>preferences.WallpaperLiveLockMusic=on));
            next.Children.Add(Part("Event¦lock","clock",preferences.WallpaperLiveLockEvent,more,on=>preferences.WallpaperLiveLockEvent=on));
        }
        next.SizeChanged+=(_,_)=>next.Columns=next.ActualWidth<520*Accessibility.TextScale?2:4;
        render=Render;
        return card;
    }
}
