using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace MayBi;
public sealed partial class OverlayWindow
{
    private ViewportThumbnails? shelfViewportThumbnails;
    private async Task<BitmapSource?> ShelfThumbnail(string path,int pixels)
    {
        try
        {
            var info=new FileInfo(path);string key=path+"|"+(info.Exists?info.LastWriteTimeUtc.Ticks:0)+"|"+pixels;
            if(shelfThumbnails.Get(key) is {} cached)return cached;
            BitmapSource? source=null;
            if(new[]{".png",".jpg",".jpeg",".bmp",".gif",".tif",".tiff"}.Contains(Path.GetExtension(path).ToLowerInvariant()) && info.Exists && info.Length<10*1024*1024)
            {
                try{source=await Task.Run(()=>{using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);return DisplayThumbnail.Decode(stream,pixels);});}catch{}
            }
            source??=pixels>64?await AppIconCache.Thumbnail(path,pixels):await AppIconCache.GetAsync(new(){Target=path});
            if(source!=null)shelfThumbnails.Add(key,source);return source;
        }
        catch{return null;}
    }
    private async Task LoadShelfThumbnail(string path,Image image)
    {image.Source=await ShelfThumbnail(path,(int)Math.Ceiling(44*VisualTreeHelper.GetDpi(this).DpiScaleX));}
    private void BuildFileShelf()
    {
        var p=app.Productivity;shelfSelection.RemoveWhere(path=>!p.Shelf.Any(x=>x.Path.Equals(path,StringComparison.OrdinalIgnoreCase)));

        var add=UI.CaptionButton("Add files…",()=>{var dialog=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Title=Localization.Text("Add to file shelf")};if(dialog.ShowDialog(this)==true)MutateUtility(()=>p.AddFiles(dialog.FileNames));});
        add.MinHeight=30;add.Padding=new(10,5,10,5);add.Margin=new(0);add.IsEnabled=p.Shelf.Count<40;
        var more=MinimalWidgets.More("File shelf actions",("Select all",()=>{foreach(var file in p.Shelf.Where(x=>x.Exists))shelfSelection.Add(file.Path);RefreshTools();}),("Clear selection",()=>{shelfSelection.Clear();RefreshTools();}));
        toolsContent.Children.Add(IslandPages.Header(Localization.Text("File shelf"),p.Shelf.Count==0?null:Localization.Format("{0} / 40", p.Shelf.Count),add,more));
        var gallery=new TileFlow{MinimumTileWidth=150,Gap=18};var viewport=UI.Scroll(gallery);viewport.Tag="panel-content-scroll";viewport.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;viewport.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;viewport.PanningMode=PanningMode.VerticalOnly;viewport.MaxHeight=Math.Clamp((app.Settings.PanelMaxHeight-160)/app.Settings.PanelScale,84,380);UI.LocalizedName(viewport,"Shelf files");toolsContent.Children.Add(viewport);
        shelfViewportThumbnails=new(viewport);
        var count=UI.Text(Localization.Text(""),11,UI.Muted);
        var package=UI.CaptionButton("Send together to phone…",async()=>await app.Tools.ReviewShelfPhonePackage(p.Shelf.Where(item=>shelfSelection.Contains(item.Path)).Select(item=>item.Path)));
        void Count()
        {
            count.Text=shelfSelection.Count>0?Localization.Format("{0} selected", shelfSelection.Count):"";
            package.Visibility=shelfSelection.Count>=2?Visibility.Visible:Visibility.Collapsed;
        }
        Count();
        foreach(var item in p.Shelf.ToArray())
        {
            var content=new StackPanel();var image=new Image{Height=142,Stretch=Stretch.Uniform,IsHitTestVisible=false};
            var preview=new Grid{Height=142,Background=Brushes.Transparent};var fallback=Icons.Create(Directory.Exists(item.Path)?"folder":"file-text",34,UI.Muted);image.Tag=fallback;preview.Children.Add(fallback);preview.Children.Add(image);
            var frame=new Border{Child=preview,CornerRadius=new(9),ClipToBounds=true,Margin=new(0,0,0,10)};
            preview.SizeChanged+=(_,_)=>frame.Clip=new RectangleGeometry(new Rect(0,0,preview.ActualWidth,preview.ActualHeight),9,9);content.Children.Add(frame);
            var name=UI.Text(item.Name,12,item.Exists?Brushes.White:UI.Muted);name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;content.Children.Add(name);
            var extension=Path.GetExtension(item.Path).TrimStart('.').ToUpperInvariant();var sub=UI.Text(item.Exists?(extension.Length>0?extension:Directory.Exists(item.Path)?"Folder":"File"):Localization.Text("File not found"),11,UI.Muted);sub.Margin=new(0,4,0,0);content.Children.Add(sub);
            var tile=new Border{Tag="file-drag",Child=content,Background=Brushes.Transparent,ToolTip=item.Path+"\nDrag out · double-click to open"};UI.Named(tile,"Shelf file "+item.Name);
            var selected=new CheckBox{IsChecked=shelfSelection.Contains(item.Path),IsEnabled=item.Exists,Style=(Style)FindResource("TaskToggle"),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(6),MinHeight=28};UI.Named(selected,"Select "+item.Name);preview.Children.Add(selected);
            selected.Checked+=(_,_)=>{shelfSelection.Add(item.Path);Count();};selected.Unchecked+=(_,_)=>{shelfSelection.Remove(item.Path);Count();};
            var remove=Icons.Button("x","Unstage "+item.Name,()=>MutateUtility(()=>p.RemoveFile(item.Path)),false,28);remove.Margin=new(6);remove.HorizontalAlignment=HorizontalAlignment.Right;remove.VerticalAlignment=VerticalAlignment.Top;remove.Background=UI.Brush("#E61A1D22");remove.ToolTip=Localization.Text("Unstage ")+item.Name;preview.Children.Add(remove);MinimalWidgets.Reveal(remove,tile);
            Point? start=null;
            tile.PreviewMouseLeftButtonDown+=(_,e)=>{if(PeekGestureBlocked(e.OriginalSource as DependencyObject))return;start=e.GetPosition(tile);if(e.ClickCount==2){try{ShortcutService.Open(new(){Target=item.Path});}catch(Exception ex){app.Notify(Localization.Text("Could not open file"),ex.Message);}start=null;e.Handled=true;}};
            tile.PreviewMouseMove+=(_,e)=>
            {
                if(start==null || e.LeftButton!=MouseButtonState.Pressed || !item.Exists)return;var delta=e.GetPosition(tile)-start.Value;
                if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;start=null;
                var paths=(shelfSelection.Contains(item.Path)?p.Shelf.Where(x=>x.Exists && shelfSelection.Contains(x.Path)).Select(x=>x.Path):new[]{item.Path}).ToArray();
                try{if(paths.Length>0)DragDrop.DoDragDrop(tile,new DataObject(DataFormats.FileDrop,paths),DragDropEffects.Copy|DragDropEffects.Link);}finally{FinishFileDrop(false);}e.Handled=true;
            };
            if(item.Exists&&QuickLook.FileOf(item.Path)!=null)QuickLookKey.Shared.Watch(tile,()=>IsVisible,()=>LookAtShelf(item.Path));
            gallery.Children.Add(tile);shelfViewportThumbnails.Add(tile,image,pixels=>ShelfThumbnail(item.Path,pixels));
        }
        if(p.Shelf.Count==0)toolsContent.Children.Add(IslandPages.Empty("folder",Localization.Text("Drop files here or add files above.")));
        var footer=new DockPanel{Margin=new(0,10,0,0)};DockPanel.SetDock(count,Dock.Right);footer.Children.Add(count);var drag=UI.Text(Localization.Text("↗  Drop files or drag out"),11,UI.Muted);drag.HorizontalAlignment=p.Shelf.Count==0?HorizontalAlignment.Center:HorizontalAlignment.Left;footer.Children.Add(drag);toolsContent.Children.Add(footer);toolsContent.Children.Add(package);
    }
}
