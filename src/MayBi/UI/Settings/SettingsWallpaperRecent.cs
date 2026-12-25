using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

// Mockups 42 "Recent" and "Wallpaper by link"; the functions behind them live in WallpaperController.
public sealed partial class SettingsWindow
{
    private const int RecentTiles=6;

    private (FrameworkElement View,Action Refresh) WallpaperRecentStrip(WallpaperCollectionGallery gallery,WallpaperController manager,
        Func<IReadOnlyList<WallpaperMonitor>> monitors,Action<Exception> report,Action changed)
    {
        var heading=new Grid{Margin=new(2,10,2,8)};
        var title=UI.Caption("Recent wallpapers",14,SettingsTheme.Bone);title.FontWeight=FontWeights.SemiBold;title.VerticalAlignment=VerticalAlignment.Center;
        var clear=PagePill("Clear recent wallpapers",()=>{});clear.Content=Localization.Text("Clear¦recent");clear.HorizontalAlignment=HorizontalAlignment.Right;
        heading.Children.Add(title);heading.Children.Add(clear);
        var tiles=new UniformGrid{Columns=RecentTiles};
        var all=UI.Caption("All wallpapers",14,SettingsTheme.Bone);all.FontWeight=FontWeights.SemiBold;all.Margin=new(2,12,2,10);
        var view=new StackPanel{Children={heading,tiles,all}};

        void Refresh()
        {
            var recent=manager.Recent().Take(RecentTiles).ToArray();
            view.Visibility=recent.Length==0?Visibility.Collapsed:Visibility.Visible;
            // With only what is on the screens there is nothing to clear.
            clear.IsEnabled=recent.Any(item=>!item.Current);
            tiles.Children.Clear();
            foreach(var item in recent)
            {
                var entry=item.Entry;
                var picture=new Border{Height=74,CornerRadius=new(12),Background=SettingsTheme.IconSurface,BorderThickness=new(item.Current?2:1)};
                if(item.Current)picture.SetResourceReference(Border.BorderBrushProperty,"Accent");else picture.BorderBrush=SettingsTheme.LineSoft;
                gallery.Paint(picture,entry);
                var label=UI.Text(item.Label,12,SettingsTheme.Quiet);label.Margin=new(2,5,2,0);
                if(item.Current)label.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
                var tile=new Button{Content=new StackPanel{Children={picture,label}},Template=BareButtonTemplate(),Margin=new(4,0,4,0),Cursor=Cursors.Hand,
                    HorizontalContentAlignment=HorizontalAlignment.Stretch,ToolTip=entry.Name};
                System.Windows.Automation.AutomationProperties.SetName(tile,entry.Name+(item.Label.Length>0?", "+item.Label:""));
                System.Windows.Automation.AutomationProperties.SetAutomationId(tile,"wallpaper-recent:"+entry.Id);
                tile.Click+=(_,_)=>
                {
                    try
                    {
                        var chosen=monitors();if(chosen.Count==0)return;
                        manager.PutBack(entry,chosen);app.ChangeSettings();gallery.Select(entry.Id);changed();
                    }
                    catch(Exception error){report(error);}
                };
                tiles.Children.Add(tile);
            }
        }
        clear.Click+=(_,_)=>{manager.ClearRecent();app.ChangeSettings();};
        void Follow()
        {
            if(Dispatcher.CheckAccess())Refresh();else Dispatcher.BeginInvoke(Refresh);
        }
        bool following=false;
        view.Loaded+=(_,_)=>{if(!following){manager.Changed+=Follow;following=true;}Refresh();};
        view.Unloaded+=(_,_)=>{manager.Changed-=Follow;following=false;};
        Refresh();
        return (view,Refresh);
    }

    // The address, a picture of how the site will look, and "Add to the library".
    private void OpenWallpaperLink(WallpaperController manager,Action<WallpaperEntry> added,Action<Exception> report)
    {
        var address=UI.Input("Site or video address","");address.MinHeight=38;address.MaxLength=2000;
        var picture=new Image{Stretch=Stretch.UniformToFill};
        var badge=new TextBlock{FontSize=12.5,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White};
        var badgeFrame=new Border{Child=badge,Background=UI.Brush("#C0141414"),CornerRadius=new(11),Padding=new(11,5,11,6),Margin=new(12),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,Visibility=Visibility.Collapsed};
        var wait=UI.Text("",12.5,SettingsTheme.Quiet);wait.TextWrapping=TextWrapping.Wrap;wait.HorizontalAlignment=HorizontalAlignment.Center;wait.VerticalAlignment=VerticalAlignment.Center;wait.Margin=new(16);wait.TextAlignment=TextAlignment.Center;
        var stage=new Border{Height=270,CornerRadius=new(14),Margin=new(0,12,0,0),Background=SettingsTheme.IconSurface,ClipToBounds=true,Child=new Grid{Children={picture,wait,badgeFrame}}};
        stage.SizeChanged+=(_,args)=>stage.Clip=new RectangleGeometry(new Rect(args.NewSize),14,14);
        var note=UI.Caption("The page updates over the internet. It does not get the mouse or the keys.",12,SettingsTheme.Quiet);note.TextWrapping=TextWrapping.Wrap;note.Margin=new(0,10,0,0);

        WallpaperLinkPreview? preview=null;CancellationTokenSource? opening=null;string opened="";bool kept=false;
        var cancel=PagePill("Cancel",()=>{});cancel.Content=Localization.Text("Cancel");cancel.Margin=new(0,0,10,0);
        var add=PrimaryPill("Add to the library",()=>{});add.Content=Localization.Text("Add to the library");add.IsEnabled=false;
        var title=UI.Caption("Wallpaper by link",17,SettingsTheme.Bone);title.FontWeight=FontWeights.SemiBold;title.Margin=new(0,0,0,12);
        var body=new StackPanel{Margin=new(22,18,22,18),Children={title,address,stage,note,
            new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,14,0,0),Children={cancel,add}}}};
        var dialog=new Window
        {
            Owner=this,Title=Localization.Text("Wallpaper by link"),Width=560,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,Background=SettingsTheme.Card,Content=body
        };
        dialog.Resources.MergedDictionaries.Add(Resources);

        async void Open()
        {
            string text=address.Text.Trim();
            if(text.Length==0||text==opened)return;
            opened=text;opening?.Cancel();var mine=opening=new CancellationTokenSource();
            preview?.Discard();preview=null;add.IsEnabled=false;picture.Source=null;badgeFrame.Visibility=Visibility.Collapsed;
            wait.Text=Localization.Text("Opening the page…");
            try
            {
                var answer=await manager.PreviewLink(text,mine.Token);
                if(mine.IsCancellationRequested){answer.Discard();return;}
                preview=answer;wait.Text="";
                picture.Source=ReadLinkPicture(answer.PicturePath);
                badge.Text=Localization.Text(answer.Video?"The video works as a wallpaper":"The site works as a wallpaper");badgeFrame.Visibility=Visibility.Visible;
                add.IsEnabled=true;
            }
            catch(OperationCanceledException){}
            catch(Exception error)
            {
                if(mine.IsCancellationRequested)return;
                // A failed address may be tried again; these errors already carry a caption for people.
                opened="";wait.Text=error.Message;
                if(error is not (InvalidDataException or WallpaperLinkException))app.Store.Log(error);
            }
        }
        // The page opens once typing pauses, on Enter, or when the box is left.
        var pause=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1.2)};
        pause.Tick+=(_,_)=>{pause.Stop();if(address.Text.Contains('.'))Open();};
        address.TextChanged+=(_,_)=>{pause.Stop();add.IsEnabled=preview!=null&&address.Text.Trim()==opened;pause.Start();};
        address.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){pause.Stop();Open();e.Handled=true;}};
        address.LostKeyboardFocus+=(_,_)=>{if(dialog.IsActive&&address.Text.Contains('.'))Open();};
        cancel.Click+=(_,_)=>dialog.Close();
        dialog.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){dialog.Close();e.Handled=true;}};
        add.Click+=(_,_)=>
        {
            if(preview==null)return;
            try{var entry=manager.AddLink(preview);kept=true;added(entry);dialog.Close();}
            catch(Exception error){report(error);dialog.Close();}
        };
        dialog.Closed+=(_,_)=>{pause.Stop();opening?.Cancel();if(!kept)preview?.Discard();};
        dialog.Loaded+=(_,_)=>address.Focus();
        dialog.ShowDialog();
    }

    private static BitmapSource? ReadLinkPicture(string file)
    {
        try
        {
            var image=new BitmapImage();
            using var stream=File.OpenRead(file);
            image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=1040;image.StreamSource=stream;image.EndInit();image.Freeze();
            return image;
        }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException){return null;}
    }
}
