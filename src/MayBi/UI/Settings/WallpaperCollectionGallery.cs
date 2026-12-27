using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static WallpaperCollectionGallery BuildWallpaperGallery(ListBox library,CancellationToken cancellation)
        =>new(library,cancellation);
    // Library order chosen on the Wallpapers page; kept while MayBi runs.
    private static string wallpaperLibrarySort="new";

    private sealed class WallpaperCollectionGallery
    {
        private const int CardGap=12;
        private const int CacheLimit=96;
        private const int ThumbnailPixels=420;
        private const long ThumbnailFileLimit=64L*1024*1024;
        private static readonly SemaphoreSlim Decoders=new(2);
        private static readonly FontFamily Symbols=new("Segoe Fluent Icons, Segoe MDL2 Assets");

        private readonly ListBox library;
        private readonly CancellationToken cancellation;
        private readonly TextBox search=new();
        private readonly TextBlock empty;
        private readonly WallpaperFilterGroup source=new("from","Where from¦wallpaper",2,("steam","From Steam¦wallpaper"),("maybi","From MayBi¦wallpaper"),("files","My files¦wallpaper"),("favorite","Favourites¦wallpaper"));
        private readonly WallpaperFilterGroup kinds=new("kind","Type¦wallpaper",2,("scene","Scene"),("video","Video"),("web","Web¦wallpaper"),("image","Photo¦wallpaper"));
        private readonly WallpaperFilterGroup places=new("place","Where it stands¦wallpaper",1,("desktop","On the desktop¦wallpaper"),("lock","On the lock screen¦wallpaper"));
        private readonly WallpaperFilterGroup screens=new("screen","Screen¦wallpaper",1,("mine","Fits my screen¦workshop"),("tall","Vertical¦wallpaper"),("wide","Ultrawide¦wallpaper"));
        private readonly WallpaperFilterGroup genres=new("genre","Category¦workshop",2,("Nature","Nature"),("Landscape","Landscapes¦workshop"),("Technology","Technology¦workshop"),("Anime","Anime"),
            ("Game","Games¦workshop"),("Abstract","Abstract¦workshop"),("Vehicle","Cars¦workshop"),("Pixel art","Pixels¦workshop"));
        private readonly WallpaperFilterGroup skills=new("skill","They can¦workshop",1,("sound","Move to music¦workshop"),("colors","Change colors and details¦workshop"));
        private readonly WallpaperFilterGroup ages=new("age","Age¦workshop",1,("Everyone","For everyone¦workshop"),("Questionable","Questionable¦workshop"),("Mature","Adults only¦workshop")){Open=false};
        // What the files say about themselves; read away from the window and filled in as it comes.
        private Dictionary<string,WallpaperInfo> facts=new(StringComparer.Ordinal);
        private readonly Dictionary<string,(BitmapSource? Image,bool Animated)> thumbnails=new(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<string> thumbnailOrder=new();
        private readonly Dictionary<Border,TextBlock> paintedPhotos=new();
        private IReadOnlyList<WallpaperEntry> entries=Array.Empty<WallpaperEntry>();
        private bool scanScheduled;
        private bool loadingThumbnails;
        private bool showBadges=true;
        private int viewportVersion;

        // The cards alone; the search line and the filters are placed by the page.
        internal StackPanel Root { get; }=new();
        internal Border SearchField { get; }
        internal ComboBox SortBox { get; }
        internal WallpaperFilterCard Filters { get; }
        internal WallpaperEntry? Selected { get; private set; }
        internal bool IsUpdating { get; private set; }
        // Where a wallpaper stands now: "Display 1", or nothing.
        internal Func<WallpaperEntry,string> Place { get; set; }=_=>"";
        internal Func<WallpaperEntry,bool> IsLock { get; set; }=_=>false;
        internal Func<WallpaperEntry,bool> IsOwn { get; set; }=_=>false;
        internal event Action<WallpaperEntry>? FavoriteChanged;

        internal WallpaperCollectionGallery(ListBox library,CancellationToken cancellation)
        {
            this.library=library;
            this.cancellation=cancellation;

            WallpaperArea(search,"wallpaper-gallery:search","Search wallpapers");
            SearchField=WallpaperSearchField(search,"Search the library¦wallpaper");
            Filters=new("wallpaper-gallery:filters","Filter wallpapers",source,kinds,screens,genres,skills,places,ages);
            Filters.Changed+=()=>{if(!IsUpdating)RefreshVisibleEntries();};
            SortBox=new ComboBox{SelectedValuePath="Tag",Width=164*Accessibility.TextScale,VerticalAlignment=VerticalAlignment.Center};
            WallpaperArea(SortBox,"wallpaper-gallery:sort","Sort wallpapers");
            foreach(var (id,label) in new[]{("new","Newest first"),("name","By name"),("kind","By type"),("favorite","Favorites first")})
                SortBox.Items.Add(new ComboBoxItem{Tag=id,Content=Localization.Text(label)});
            SortBox.SelectedValue=wallpaperLibrarySort;
            if(SortBox.SelectedIndex<0)SortBox.SelectedIndex=0;
            SortBox.SelectionChanged+=(_,_)=>
            {
                if(SortBox.SelectedValue is not string order)return;
                wallpaperLibrarySort=order;
                if(!IsUpdating)RefreshVisibleEntries();
            };

            ConfigureList();
            Root.Children.Add(library);
            empty=UI.Caption("Add wallpapers to start your collection.",12,SettingsTheme.Quiet);
            empty.Margin=new Thickness(0,4,0,14);
            AutomationProperties.SetAutomationId(empty,"wallpaper-gallery:empty");
            Root.Children.Add(empty);

            search.TextChanged+=(_,_)=>{if(!IsUpdating)RefreshVisibleEntries();};
            library.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((_,args)=>
            {
                if(args.OriginalSource is ToggleButton {Tag:"favorite",DataContext:WallpaperEntry entry})
                {
                    FavoriteChanged?.Invoke(entry);
                    if(source.Chosen.Contains("favorite")||wallpaperLibrarySort=="favorite")RefreshVisibleEntries();
                }
            }));
            library.SelectionChanged+=(_,args)=>
            {
                if(!IsUpdating&&ReferenceEquals(args.Source,library))Selected=library.SelectedItem as WallpaperEntry;
            };
        }

        internal void ReplaceEntries(IReadOnlyList<WallpaperEntry> newEntries,string? selectedId)
        {
            entries=newEntries;
            Selected=entries.FirstOrDefault(entry=>entry.Id==selectedId)??entries.FirstOrDefault();
            if(Selected!=null&&!Matches(Selected))
            {
                IsUpdating=true;
                try
                {
                    search.Clear();
                    Filters.Clear();
                }
                finally { IsUpdating=false; }
            }
            RefreshVisibleEntries();
            _=ReadFacts(newEntries);
        }

        internal event Action? FactsRead;
        internal WallpaperInfo? Facts(WallpaperEntry entry)=>facts.GetValueOrDefault(entry.Id);
        private async System.Threading.Tasks.Task ReadFacts(IReadOnlyList<WallpaperEntry> list)
        {
            try
            {
                var read=await System.Threading.Tasks.Task.Run(()=>list.DistinctBy(entry=>entry.Id).ToDictionary(entry=>entry.Id,entry=>WallpaperMetadata.Read(entry,cancellation),StringComparer.Ordinal),cancellation);
                if(cancellation.IsCancellationRequested||!ReferenceEquals(entries,list))return;
                facts=read;RefreshVisibleEntries();FactsRead?.Invoke();
            }
            catch(OperationCanceledException){}
        }

        // "4K" is easier to compare than two numbers; an unusual size stays as it is.
        internal static string SizeName(WallpaperInfo? info)
        {
            if(info is not {Width:>0,Height:>0})return "";
            int side=Math.Max(info.Width,info.Height);
            return side>=7680?"8K":side>=3840?"4K":side>=2560?"2K":side>=1920?"Full HD":info.Width+" × "+info.Height;
        }
        private static bool FitsScreen(WallpaperInfo info)
        {
            if(info.Width<=0||info.Height<=0)return false;
            var screen=(System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0]).Bounds;
            return info.Width>=screen.Width*.95&&Math.Abs(info.Width/(double)info.Height/(screen.Width/(double)screen.Height)-1)<.06;
        }

        // Redraws the cards, for example after a wallpaper was put on a screen.
        internal void Refresh()=>RefreshVisibleEntries();

        internal void ShowBadges(bool show)
        {
            if(showBadges==show)return;
            StopHover();
            showBadges=show;
            library.ItemTemplate=CardTemplate(show);
            ScheduleThumbnails();
        }

        private bool Matches(WallpaperEntry entry)
            =>source.Any(entry.WorkshopId.Length>0?"steam":IsOwn(entry)?"maybi":"files",entry.Favorite?"favorite":null)&&
                kinds.Any(KindId(entry))&&Known(entry)&&places.Any(Place(entry).Length>0?"desktop":null,IsLock(entry)?"lock":null)&&
                entry.Name.Contains(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase);

        private bool Known(WallpaperEntry entry)
        {
            var info=Facts(entry)??new WallpaperInfo();
            return screens.Any(FitsScreen(info)?"mine":null,info.Orientation=="Portrait"?"tall":null,info.Height>0&&info.Width/(double)info.Height>2.1?"wide":null)&&
                genres.Any(info.Tags.ToArray())&&skills.Any(info.Sound?"sound":null,info.Colors?"colors":null)&&ages.Any(info.Rating);
        }

        internal void Select(string id)=>library.SelectedItem=library.Items.OfType<WallpaperEntry>().FirstOrDefault(entry=>entry.Id==id)??library.SelectedItem;

        private void RefreshVisibleEntries()
        {
            StopHover();
            var order=entries.Select((entry,index)=>(entry,index)).Where(item=>Matches(item.entry));
            // Older entries have no date: library order stands in, later entries counting as newer.
            var visible=(wallpaperLibrarySort switch
            {
                "name"=>order.OrderBy(item=>item.entry.Name,StringComparer.CurrentCultureIgnoreCase),
                "kind"=>order.OrderBy(item=>KindId(item.entry)).ThenBy(item=>item.entry.Name,StringComparer.CurrentCultureIgnoreCase),
                "favorite"=>order.OrderByDescending(item=>item.entry.Favorite).ThenByDescending(item=>item.entry.AddedAt??DateTime.MinValue).ThenByDescending(item=>item.index),
                _=>order.OrderByDescending(item=>item.entry.AddedAt??DateTime.MinValue).ThenByDescending(item=>item.index)
            }).Select(item=>item.entry).ToArray();
            IsUpdating=true;
            try
            {
                library.ItemsSource=visible;
                library.SelectedItem=visible.Contains(Selected)?Selected:null;
            }
            finally { IsUpdating=false; }
            library.Visibility=visible.Length>0?Visibility.Visible:Visibility.Collapsed;
            empty.Visibility=visible.Length==0?Visibility.Visible:Visibility.Collapsed;
            empty.Text=Localization.Text(entries.Count==0?"Add wallpapers to start your collection.":"No matches. Try a different search or filter.");
            ScheduleThumbnails();
        }

        private void ConfigureList()
        {
            library.DisplayMemberPath="";
            library.MinHeight=0;
            library.MaxHeight=560*Accessibility.TextScale;
            library.BorderThickness=new Thickness(0);
            library.Background=Brushes.Transparent;
            library.Padding=new Thickness(0);
            library.Margin=new Thickness(0,0,-CardGap,0);
            MayFinderAppearance.Preserve(library);
            ScrollViewer.SetHorizontalScrollBarVisibility(library,ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(library,ScrollBarVisibility.Auto);
            ScrollViewer.SetCanContentScroll(library,false);
            VirtualizingPanel.SetIsVirtualizing(library,false);
            var panel=new FrameworkElementFactory(typeof(WrapPanel));
            panel.SetBinding(WrapPanel.ItemWidthProperty,new Binding(nameof(FrameworkElement.Tag))
            {
                RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(ListBox),1)
            });
            library.ItemsPanel=new ItemsPanelTemplate(panel);
            var cards=CardStyle();
            cards.Setters.Add(new EventSetter(UIElement.MouseEnterEvent,new System.Windows.Input.MouseEventHandler((sender,_)=>AwaitHover((ListBoxItem)sender))));
            cards.Setters.Add(new EventSetter(UIElement.MouseLeaveEvent,new System.Windows.Input.MouseEventHandler((_,_)=>StopHover())));
            library.ItemContainerStyle=cards;
            hoverDelay.Tick+=(_,_)=>PlayHover();
            library.Unloaded+=(_,_)=>StopHover();
            library.IsVisibleChanged+=(_,_)=>{if(!library.IsVisible)StopHover();};
            library.ItemTemplate=CardTemplate(showBadges);
            library.Tag=160d;
            library.IsVisibleChanged+=(_,_)=>ScheduleThumbnails();
            library.Loaded+=(_,_)=>ScheduleThumbnails();
            library.SizeChanged+=(_,_)=>ScheduleThumbnails();
            library.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((_,_)=>ScheduleThumbnails()));
        }

        private static Style CardStyle()
        {
            var style=new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(AutomationProperties.NameProperty,new Binding(nameof(WallpaperEntry.Name))));
            style.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(0,0,CardGap,CardGap)));
            style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));
            var frame=new FrameworkElementFactory(typeof(Border));
            frame.SetValue(Border.BackgroundProperty,Brushes.Transparent);
            frame.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            style.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(ListBoxItem)){VisualTree=frame}));
            return style;
        }

        // Mockup mk28-14: the picture is the whole card. The name and the kind sit on a shade at the bottom,
        // "live" and the heart at the top, and the accent pill says where the wallpaper stands.
        private DataTemplate CardTemplate(bool showBadges)
        {
            bool contrast=Accessibility.HighContrast;
            Brush ink=contrast?SystemColors.WindowTextBrush:Brushes.White;
            var photo=new FrameworkElementFactory(typeof(Border),"CardPhoto");
            photo.SetValue(Border.CornerRadiusProperty,new CornerRadius(15));
            photo.SetBinding(FrameworkElement.HeightProperty,new Binding(nameof(FrameworkElement.Tag))
                {RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(ListBox),1),Converter=HeightConverter.Instance});
            photo.SetValue(Border.BackgroundProperty,SettingsTheme.IconSurface);
            photo.SetValue(Border.BorderBrushProperty,SettingsTheme.Line);
            photo.SetValue(Border.BorderThicknessProperty,new Thickness(2));
            var artwork=new FrameworkElementFactory(typeof(Grid));
            var fallback=new FrameworkElementFactory(typeof(TextBlock),"CardFallback");
            fallback.SetValue(TextBlock.FontFamilyProperty,Symbols);
            fallback.SetValue(TextBlock.FontSizeProperty,24d);
            fallback.SetValue(TextBlock.ForegroundProperty,SettingsTheme.Quiet);
            fallback.SetValue(TextBlock.TextProperty,"\uEB9F");
            fallback.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            fallback.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            artwork.AppendChild(fallback);

            var clip=new FrameworkElementFactory(typeof(Border));
            clip.SetValue(UIElement.ClipToBoundsProperty,true);
            var motion=new FrameworkElementFactory(typeof(Image),"CardMotion");
            motion.SetValue(Image.StretchProperty,Stretch.UniformToFill);
            motion.SetValue(UIElement.IsHitTestVisibleProperty,false);
            clip.AppendChild(motion);artwork.AppendChild(clip);

            var shade=new FrameworkElementFactory(typeof(Border));
            shade.SetValue(Border.CornerRadiusProperty,new CornerRadius(0,0,13,13));
            shade.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Bottom);
            shade.SetValue(Border.PaddingProperty,new Thickness(11,26,9,9));
            shade.SetValue(Border.BackgroundProperty,contrast?SystemColors.WindowBrush:new LinearGradientBrush(Color.FromArgb(0,0,0,0),Color.FromArgb(214,0,0,0),90));
            // The name has a line of its own; the pill stands beside the kind, so neither is cut.
            var foot=new FrameworkElementFactory(typeof(DockPanel));
            var place=Pill(SettingsTheme.NeutralAccent,new Thickness(8,0,0,0));
            place.SetValue(DockPanel.DockProperty,Dock.Right);place.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Bottom);
            place.SetBinding(UIElement.VisibilityProperty,new Binding{Converter=new PlaceConverter(this)});
            var placeLine=new FrameworkElementFactory(typeof(StackPanel));placeLine.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
            var padlock=new FrameworkElementFactory(typeof(TextBlock));padlock.SetValue(TextBlock.FontFamilyProperty,Symbols);padlock.SetValue(TextBlock.TextProperty,"\uE72E");
            padlock.SetValue(TextBlock.FontSizeProperty,9.5*Accessibility.TextScale);padlock.SetValue(TextBlock.ForegroundProperty,SettingsTheme.NeutralAccentInk);
            padlock.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);padlock.SetValue(FrameworkElement.MarginProperty,new Thickness(0,1,4,0));
            padlock.SetBinding(UIElement.VisibilityProperty,new Binding{Converter=new PlaceConverter(this),ConverterParameter="lock"});placeLine.AppendChild(padlock);
            var placeText=Label(10.5,SettingsTheme.NeutralAccentInk);placeText.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);
            placeText.SetBinding(TextBlock.TextProperty,new Binding{Converter=new PlaceConverter(this)});
            placeLine.AppendChild(placeText);place.AppendChild(placeLine);foot.AppendChild(place);
            place.SetBinding(FrameworkElement.ToolTipProperty,new Binding{Converter=new PlaceConverter(this),ConverterParameter="name"});
            var words=new FrameworkElementFactory(typeof(StackPanel));
            var title=Label(13,ink);title.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);
            title.SetBinding(TextBlock.TextProperty,new Binding(nameof(WallpaperEntry.Name)));words.AppendChild(title);
            var kind=Label(11,contrast?ink:UI.Brush("#D8FFFFFF"));kind.SetValue(FrameworkElement.MarginProperty,new Thickness(0,1,0,0));
            kind.SetBinding(TextBlock.TextProperty,new Binding{Converter=new CaptionConverter(this)});kind.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);foot.AppendChild(kind);
            words.AppendChild(foot);shade.AppendChild(words);artwork.AppendChild(shade);

            var top=new FrameworkElementFactory(typeof(DockPanel));
            top.SetValue(DockPanel.LastChildFillProperty,false);
            top.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Top);
            artwork.AppendChild(top);
            var alive=Pill(contrast?SystemColors.WindowBrush:UI.Brush("#C41A1A1A"),new Thickness(8,8,0,0));
            if(showBadges)alive.SetBinding(UIElement.VisibilityProperty,new Binding(nameof(WallpaperEntry.Kind)){Converter=LiveConverter.Instance});
            else alive.SetValue(UIElement.VisibilityProperty,Visibility.Collapsed);
            var aliveText=Label(10.5,ink);aliveText.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);
            aliveText.SetValue(TextBlock.TextProperty,"\u25B6 "+Localization.Text("live¦wallpaper"));alive.AppendChild(aliveText);
            top.AppendChild(alive);
            // Marks a cover that has nothing to play on hover; it is only read, never shown.
            var still=new FrameworkElementFactory(typeof(Border),"CardStill");
            still.SetValue(UIElement.VisibilityProperty,Visibility.Collapsed);
            still.SetValue(FrameworkElement.WidthProperty,0d);
            top.AppendChild(still);

            var heart=new FrameworkElementFactory(typeof(ToggleButton),"CardFavorite");
            heart.SetValue(FrameworkElement.TagProperty,"favorite");
            heart.SetValue(DockPanel.DockProperty,Dock.Right);
            heart.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Top);
            heart.SetValue(FrameworkElement.MarginProperty,new Thickness(0,5,5,0));
            heart.SetValue(FrameworkElement.StyleProperty,FavoriteStyle());
            heart.SetValue(AutomationProperties.NameProperty,Localization.Text("Favorite"));
            heart.SetBinding(ToggleButton.IsCheckedProperty,new Binding(nameof(WallpaperEntry.Favorite)){Mode=BindingMode.TwoWay});
            top.AppendChild(heart);
            photo.AppendChild(artwork);

            var template=new DataTemplate(typeof(WallpaperEntry)){VisualTree=photo};
            foreach(var (property,brush) in new[]{(UIElement.IsMouseOverProperty,SettingsTheme.Quiet),(ListBoxItem.IsSelectedProperty,SettingsTheme.NeutralAccent),(UIElement.IsKeyboardFocusWithinProperty,SettingsTheme.NeutralAccent)})
            {
                var trigger=new DataTrigger{Binding=new Binding(property.Name){RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(ListBoxItem),1)},Value=true};
                trigger.Setters.Add(new Setter(Border.BorderBrushProperty,brush,"CardPhoto"));
                template.Triggers.Add(trigger);
            }
            return template;

            static FrameworkElementFactory Label(double size,Brush ink)
            {
                var text=new FrameworkElementFactory(typeof(TextBlock));
                text.SetValue(TextBlock.FontSizeProperty,size*Accessibility.TextScale);
                text.SetValue(TextBlock.ForegroundProperty,ink);
                text.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
                return text;
            }
            static FrameworkElementFactory Pill(Brush fill,Thickness margin)
            {
                var pill=new FrameworkElementFactory(typeof(Border));
                pill.SetValue(Border.CornerRadiusProperty,new CornerRadius(9.5));
                pill.SetValue(Border.PaddingProperty,new Thickness(8,2.5,9,3.5));
                pill.SetValue(FrameworkElement.MarginProperty,margin);
                pill.SetValue(Border.BackgroundProperty,fill);
                return pill;
            }
        }

        // Heart in the card corner: always shown when set, otherwise only while the card is hovered or selected.
        private static Style FavoriteStyle()
        {
            var style=new Style(typeof(ToggleButton));
            var frame=new FrameworkElementFactory(typeof(Border),"Frame");
            frame.SetValue(FrameworkElement.WidthProperty,26d);frame.SetValue(FrameworkElement.HeightProperty,26d);
            frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(13));
            frame.SetValue(Border.BackgroundProperty,Accessibility.HighContrast?SystemColors.WindowBrush:Brushes.Transparent);
            var glyph=new FrameworkElementFactory(typeof(TextBlock),"Glyph");
            glyph.SetValue(TextBlock.FontFamilyProperty,Symbols);
            glyph.SetValue(TextBlock.FontSizeProperty,14d);
            glyph.SetValue(TextBlock.TextProperty,"\uEB51");
            glyph.SetValue(TextBlock.ForegroundProperty,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White);
            glyph.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            glyph.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            frame.AppendChild(glyph);
            var template=new ControlTemplate(typeof(ToggleButton)){VisualTree=frame};
            var on=new Trigger{Property=ToggleButton.IsCheckedProperty,Value=true};
            on.Setters.Add(new Setter(TextBlock.TextProperty,"\uEB52","Glyph"));
            on.Setters.Add(new Setter(TextBlock.ForegroundProperty,Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#FFFF6B8B"),"Glyph"));
            template.Triggers.Add(on);
            style.Setters.Add(new Setter(Control.TemplateProperty,template));
            style.Setters.Add(new Setter(UIElement.OpacityProperty,0d));
            style.Setters.Add(new Setter(Control.CursorProperty,System.Windows.Input.Cursors.Hand));
            var checkedShown=new Trigger{Property=ToggleButton.IsCheckedProperty,Value=true};
            checkedShown.Setters.Add(new Setter(UIElement.OpacityProperty,1d));
            style.Triggers.Add(checkedShown);
            foreach(var property in new[]{UIElement.IsMouseOverProperty,ListBoxItem.IsSelectedProperty,UIElement.IsKeyboardFocusWithinProperty})
            {
                var shown=new DataTrigger{Binding=new Binding(property.Name){RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(ListBoxItem),1)},Value=true};
                shown.Setters.Add(new Setter(UIElement.OpacityProperty,1d));
                style.Triggers.Add(shown);
            }
            return style;
        }

        // The pill's words, and whether there is a pill at all.
        private sealed class PlaceConverter(WallpaperCollectionGallery gallery):IValueConverter
        {
            public object Convert(object value,Type targetType,object parameter,CultureInfo culture)
            {
                string place=value is WallpaperEntry shown?gallery.Place(shown):"";
                bool locked=place.Length==0&&value is WallpaperEntry entry&&gallery.IsLock(entry);
                if(parameter is "lock")return locked?Visibility.Visible:Visibility.Collapsed;
                // The lock screen is told by a padlock and its clock, as on the screen itself.
                string text=!locked?place:parameter is "name"?Localization.Text("Lock screen"):DateTime.Now.ToString("t",Localization.DisplayCulture);
                return targetType==typeof(Visibility)?text.Length>0?Visibility.Visible:Visibility.Collapsed:text;
            }
            public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>Binding.DoNothing;
        }

        private sealed class HeightConverter:IValueConverter
        {
            internal static readonly HeightConverter Instance=new();
            public object Convert(object value,Type targetType,object parameter,CultureInfo culture)=>value is double width?Math.Round((width-CardGap)*.66):120d;
            public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>Binding.DoNothing;
        }

        private sealed class LiveConverter:IValueConverter
        {
            internal static readonly LiveConverter Instance=new();
            public object Convert(object value,Type targetType,object parameter,CultureInfo culture)=>value is "Image"?Visibility.Collapsed:Visibility.Visible;
            public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>Binding.DoNothing;
        }

        // A card plays while the pointer rests on it: one muted preview at a time, back to the still on leave.
        private readonly DispatcherTimer hoverDelay=new(){Interval=TimeSpan.FromMilliseconds(250)};
        private WallpaperInlinePreview? hoverPlayer;
        private ListBoxItem? hoverTile;
        private Image? hoverImage;
        private Border? hoverBadge;
        private CancellationTokenSource? hoverRequest;
        private bool motionAllowed=true;
        internal bool Motion {get=>motionAllowed;set{motionAllowed=value;if(!value)StopHover();}}
        internal bool HoverPlaying=>hoverImage!=null;
        internal event Action? HoverChanged;

        private void AwaitHover(ListBoxItem tile)
        {
            StopHover();
            if(!Motion)return;
            hoverTile=tile;hoverDelay.Start();
        }

        private async void PlayHover()
        {
            hoverDelay.Stop();
            if(!Motion||hoverTile is not {IsMouseOver:true,Content:WallpaperEntry entry} tile||
                Part<Image>(tile,"CardMotion") is not {} image||Part<Border>(tile,"CardStill") is not {} badge)return;
            string path=WallpaperPreviewFrames.MotionPath(entry);
            if(path.Length==0||badge.Visibility==Visibility.Visible)return;
            using var request=CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            hoverRequest=request;hoverImage=image;hoverBadge=badge;
            HoverChanged?.Invoke();
            try
            {
                hoverPlayer??=new WallpaperInlinePreview(frame=>{if(hoverImage!=null)hoverImage.Source=frame;},_=>MarkStill());
                if(entry.Kind=="Video"&&path==entry.Path)hoverPlayer.PlayVideo(path);
                else
                {
                    var bytes=await WallpaperPreviewFrames.ReadGifAsync(path,request.Token);
                    request.Token.ThrowIfCancellationRequested();
                    if(!await hoverPlayer.ShowImageAsync(bytes,request.Token)&&ReferenceEquals(hoverRequest,request))MarkStill();
                }
            }
            catch(OperationCanceledException){}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or InvalidOperationException or System.Runtime.InteropServices.ExternalException)
            {if(ReferenceEquals(hoverRequest,request))MarkStill();}
            finally{if(ReferenceEquals(hoverRequest,request))hoverRequest=null;}
        }

        private void MarkStill()
        {
            if(hoverBadge!=null)hoverBadge.Visibility=Visibility.Visible;
            StopHover();
        }

        internal void StopHover()
        {
            hoverDelay.Stop();hoverTile=null;hoverPlayer?.Stop();
            hoverRequest?.Cancel();hoverRequest=null;
            if(hoverImage==null)return;
            hoverImage.Source=null;hoverImage=null;hoverBadge=null;
            HoverChanged?.Invoke();
        }

        private void ScheduleThumbnails()
        {
            viewportVersion++;
            if(scanScheduled||loadingThumbnails||cancellation.IsCancellationRequested||!library.IsVisible)return;
            scanScheduled=true;
            _=library.Dispatcher.InvokeAsync(LoadVisibleThumbnails,DispatcherPriority.Background);
        }

        private async void LoadVisibleThumbnails()
        {
            scanScheduled=false;
            if(cancellation.IsCancellationRequested||!library.IsVisible||FindChild<ScrollViewer>(library) is not {} viewport)return;
            double width=viewport.ViewportWidth;
            if(!double.IsFinite(width)||width<=0)return;
            double scale=Accessibility.TextScale;
            int columns=width>=620*scale?3:width>=300*scale?2:1;
            double tileWidth=Math.Floor(width/columns);
            if(!Equals(library.Tag,tileWidth))
            {
                library.Tag=tileWidth;
                ScheduleThumbnails();
                return;
            }

            loadingThumbnails=true;
            int version=viewportVersion;
            try
            {
                var bounds=new Rect(0,0,viewport.ActualWidth,viewport.ActualHeight);
                var visible=new Dictionary<Border,(TextBlock Fallback,WallpaperEntry Entry)>();
                for(int index=0;index<library.Items.Count;index++)
                {
                    if(library.ItemContainerGenerator.ContainerFromIndex(index) is not ListBoxItem tile||
                        !tile.IsVisible||!tile.IsDescendantOf(viewport)||
                        !bounds.IntersectsWith(tile.TransformToAncestor(viewport).TransformBounds(new Rect(tile.RenderSize)))||
                        tile.Content is not WallpaperEntry entry||Part<Border>(tile,"CardPhoto") is not {} photo||
                        Part<TextBlock>(tile,"CardFallback") is not {} fallback)continue;
                    visible.Add(photo,(fallback,entry));
                }
                foreach(var photo in paintedPhotos.Keys.Where(photo=>!visible.ContainsKey(photo)).ToArray())
                {
                    photo.ClearValue(Border.BackgroundProperty);
                    paintedPhotos[photo].ClearValue(UIElement.VisibilityProperty);
                    paintedPhotos.Remove(photo);
                }

                foreach(var (photo,(fallback,entry)) in visible.OrderBy(card=>card.Value.Entry.Kind=="Video"))
                {
                    if(cancellation.IsCancellationRequested||version!=viewportVersion)break;
                    if(paintedPhotos.ContainsKey(photo))continue;
                    string motionPath=WallpaperPreviewFrames.MotionPath(entry);
                    var badge=photo.TemplatedParent is ContentPresenter owner?library.ItemTemplate.FindName("CardStill",owner) as Border:null;
                    if(motionPath.Length==0&&badge!=null)badge.Visibility=Visibility.Visible;
                    var (thumbnail,path)=await Thumbnail(entry);
                    if(cancellation.IsCancellationRequested)break;
                    if(version!=viewportVersion)continue;
                    if(!thumbnail.Animated&&motionPath==path&&WallpaperLibraryService.IsAnimatedCover(path)&&badge!=null)
                        badge.Visibility=Visibility.Visible;
                    if(thumbnail.Image is not {} bitmap)continue;
                    var brush=new ImageBrush(bitmap){Stretch=Stretch.UniformToFill};
                    brush.Freeze();
                    photo.Background=brush;
                    fallback.Visibility=Visibility.Collapsed;
                    paintedPhotos.Add(photo,fallback);
                }
            }
            catch(OperationCanceledException) when(cancellation.IsCancellationRequested) { }
            finally
            {
                loadingThumbnails=false;
                if(version!=viewportVersion)ScheduleThumbnails();
            }
        }

        // The still of a wallpaper, decoded once and kept for the cards, the lock screen tiles and the playlists.
        private async Task<((BitmapSource? Image,bool Animated) Still,string Path)> Thumbnail(WallpaperEntry entry)
        {
            string path=entry.PreviewPath;
            if(path.Length==0&&KindId(entry)=="image")path=entry.Path;
            bool cover=(WallpaperLibraryService.Kind(path)=="Image"||WallpaperLibraryService.IsAnimatedCover(path))&&File.Exists(path);
            bool video=!cover&&entry.Kind=="Video";
            if(video)path=entry.Path;
            if(path.Length==0||!cover&&!video)return default;
            if(thumbnails.TryGetValue(path,out var known))return (known,path);
            (BitmapSource? Image,bool Animated) still;
            await Decoders.WaitAsync(cancellation);
            try
            {
                still=video?(await WallpaperLockScreen.VideoPreviewAsync(path,ThumbnailPixels,cancellation),false)
                    :await Task.Run(()=>DecodeThumbnail(path),cancellation);
            }
            finally { Decoders.Release(); }
            if(!thumbnails.ContainsKey(path))
            {
                if(thumbnails.Count>=CacheLimit)thumbnails.Remove(thumbnailOrder.Dequeue());
                thumbnails.Add(path,still);
                thumbnailOrder.Enqueue(path);
            }
            return (still,path);
        }

        // Paints a tile elsewhere on the page as soon as the picture is ready.
        internal async void Paint(Border tile,WallpaperEntry entry)
        {
            try
            {
                if((await Thumbnail(entry)).Still.Image is not {} bitmap)return;
                var brush=new ImageBrush(bitmap){Stretch=Stretch.UniformToFill};brush.Freeze();
                tile.Background=brush;
            }
            catch(OperationCanceledException){}
            catch(Exception error) when(error is IOException or InvalidOperationException or NotSupportedException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException){}
        }

        // Names given to template factories live in the template's namescope, not on the elements.
        private T? Part<T>(ListBoxItem tile,string name) where T:FrameworkElement=>
            FindChild<ContentPresenter>(tile) is {} presenter?library.ItemTemplate.FindName(name,presenter) as T:null;

        private static T? FindChild<T>(DependencyObject node) where T:FrameworkElement
        {
            for(int index=0;index<VisualTreeHelper.GetChildrenCount(node);index++)
            {
                var child=VisualTreeHelper.GetChild(node,index);
                if(child is T match)return match;
                if(FindChild<T>(child) is {} descendant)return descendant;
            }
            return null;
        }

        private static (BitmapSource? Image,bool Animated) DecodeThumbnail(string path)
        {
            try
            {
                using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                if(stream.Length>ThumbnailFileLimit)return default;
                var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.OnDemand);
                var frame=decoder.Frames[0];
                bool animated=WallpaperPreviewFrames.CanAnimateGif(decoder,stream.Length);
                int width=frame.PixelWidth,height=frame.PixelHeight;
                if((long)width*height>100_000_000)return default;
                stream.Position=0;
                var bitmap=new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption=BitmapCacheOption.OnLoad;
                if(width>=height)bitmap.DecodePixelWidth=ThumbnailPixels;
                else bitmap.DecodePixelHeight=ThumbnailPixels;
                bitmap.StreamSource=stream;
                bitmap.EndInit();
                bitmap.Freeze();
                return (bitmap,animated);
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException or FormatException)
            {
                return default;
            }
        }

        private static string KindId(WallpaperEntry entry)=>entry.Kind switch
        {
            "Image"=>"image",
            "Video"=>"video",
            "Engine"=>"scene",
            "Web"=>"web",
            _=>""
        };

        private sealed class CaptionConverter(WallpaperCollectionGallery gallery):IValueConverter
        {
            public object Convert(object value,Type targetType,object parameter,CultureInfo culture)
            {
                if(value is not WallpaperEntry entry)return "";
                string caption=entry.Kind switch
                {
                    "Image"=>"Photo¦wallpaper",
                    "Video"=>"Video",
                    "Engine"=>"Scene",
                    "Web"=>"Web¦wallpaper",
                    _=>"Wallpaper"
                };
                string size=SizeName(gallery.Facts(entry));
                return Localization.Text(caption)+(size.Length>0?" · "+size:"");
            }

            public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>Binding.DoNothing;
        }
    }
}
