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
        private const int ThumbnailPixels=256;
        private const long ThumbnailFileLimit=64L*1024*1024;
        private static readonly SemaphoreSlim Decoders=new(2);
        private static readonly FontFamily Symbols=new("Segoe Fluent Icons, Segoe MDL2 Assets");

        private readonly ListBox library;
        private readonly CancellationToken cancellation;
        private readonly TextBox search;
        private readonly TextBlock count;
        private readonly TextBlock empty;
        private readonly Grid heading;
        private readonly Grid searchField;
        private readonly WrapPanel filters;
        private readonly Dictionary<string,(BitmapSource? Image,bool Animated)> thumbnails=new(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<string> thumbnailOrder=new();
        private readonly Dictionary<Border,TextBlock> paintedPhotos=new();
        private IReadOnlyList<WallpaperEntry> entries=Array.Empty<WallpaperEntry>();
        private string filter="all";
        private bool scanScheduled;
        private bool loadingThumbnails;
        private bool showBadges=true;
        private int viewportVersion;

        internal StackPanel Root { get; }=new();
        internal WallpaperEntry? Selected { get; private set; }
        internal bool IsUpdating { get; private set; }
        // Tells whether a wallpaper is on a screen now, for the "On screen" mark.
        internal Func<WallpaperEntry,bool> IsActive { get; set; }=_=>false;
        internal event Action<WallpaperEntry>? FavoriteChanged;

        internal WallpaperCollectionGallery(ListBox library,CancellationToken cancellation)
        {
            this.library=library;
            this.cancellation=cancellation;

            var headingText=UI.Caption("Collection",17,SettingsTheme.Bone);
            headingText.FontFamily=SettingsTheme.Display;
            headingText.FontWeight=FontWeights.SemiBold;
            count=UI.Text("0",12,SettingsTheme.Quiet);
            count.Margin=new Thickness(8,0,0,0);
            AutomationProperties.SetAutomationId(count,"wallpaper-gallery:count");
            var help=UI.Caption("Choose a wallpaper to edit its settings.",12,SettingsTheme.Quiet);
            help.Margin=new Thickness(0,4,0,0);
            var headingContent=new StackPanel();
            headingContent.Children.Add(UI.Row(headingText,count));
            headingContent.Children.Add(help);

            search=new TextBox{MinHeight=32*Accessibility.TextScale,Margin=new Thickness(0),Padding=new Thickness(0,4,6,4),
                BorderThickness=new Thickness(0),Background=Brushes.Transparent,VerticalContentAlignment=VerticalAlignment.Center};
            WallpaperArea(search,"wallpaper-gallery:search","Search wallpapers");
            var searchIcon=UI.Text("\uE721",13,SettingsTheme.Quiet);
            searchIcon.FontFamily=Symbols;
            searchIcon.HorizontalAlignment=HorizontalAlignment.Center;
            searchIcon.IsHitTestVisible=false;
            var placeholder=UI.Caption("Search wallpapers",12,SettingsTheme.Quiet);
            placeholder.Margin=new Thickness(0,0,6,0);
            placeholder.IsHitTestVisible=false;
            placeholder.TextWrapping=TextWrapping.NoWrap;
            searchField=new Grid{VerticalAlignment=VerticalAlignment.Bottom,ClipToBounds=true};
            searchField.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(28*Accessibility.TextScale)});
            searchField.ColumnDefinitions.Add(new ColumnDefinition());
            var searchFrame=new Border{CornerRadius=new CornerRadius(8),BorderBrush=SettingsTheme.Line,
                BorderThickness=new Thickness(1),Background=SettingsTheme.Card};
            Grid.SetColumnSpan(searchFrame,2);
            Grid.SetColumn(search,1);
            Grid.SetColumn(placeholder,1);
            searchField.Children.Add(searchFrame);
            searchField.Children.Add(search);
            searchField.Children.Add(searchIcon);
            searchField.Children.Add(placeholder);
            heading=new Grid{Margin=new Thickness(0,0,0,12)};
            heading.ColumnDefinitions.Add(new ColumnDefinition());
            heading.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            heading.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            heading.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            heading.Children.Add(headingContent);
            heading.Children.Add(searchField);
            Root.Children.Add(heading);

            filters=new WrapPanel{Margin=new Thickness(0,0,0,10)};
            WallpaperArea(filters,"wallpaper-gallery:filters","Filter wallpapers");
            var filterStyle=ChipStyle();
            foreach(var (id,label) in new[]{("all","All"),("favorite","Favorites"),("image","Images"),("video","Videos"),("scene","Scenes"),("web","Web")})
            {
                var chip=new RadioButton{Content=UI.Caption(label,12,SettingsTheme.Bone),Style=filterStyle,IsChecked=id==filter};
                WallpaperArea(chip,"wallpaper-gallery:filter:"+id,label);
                chip.Checked+=(_,_)=>
                {
                    filter=id;
                    if(!IsUpdating)RefreshVisibleEntries();
                };
                filters.Children.Add(chip);
            }
            var sortBox=new ComboBox{SelectedValuePath="Tag",MinWidth=150*Accessibility.TextScale,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(8,0,0,10)};
            WallpaperArea(sortBox,"wallpaper-gallery:sort","Sort wallpapers");
            foreach(var (id,label) in new[]{("new","Newest first"),("name","By name"),("kind","By type"),("favorite","Favorites first")})
                sortBox.Items.Add(new ComboBoxItem{Tag=id,Content=Localization.Text(label)});
            sortBox.SelectedValue=wallpaperLibrarySort;
            if(sortBox.SelectedIndex<0)sortBox.SelectedIndex=0;
            sortBox.SelectionChanged+=(_,_)=>
            {
                if(sortBox.SelectedValue is not string order)return;
                wallpaperLibrarySort=order;
                if(!IsUpdating)RefreshVisibleEntries();
            };
            filters.Children.Add(sortBox);
            Root.Children.Add(filters);

            ConfigureList();
            Root.Children.Add(library);
            empty=UI.Caption("Add wallpapers to start your collection.",12,SettingsTheme.Quiet);
            empty.Margin=new Thickness(0,4,0,14);
            AutomationProperties.SetAutomationId(empty,"wallpaper-gallery:empty");
            Root.Children.Add(empty);

            Root.SizeChanged+=(_,_)=>ArrangeHeading();
            search.TextChanged+=(_,_)=>
            {
                placeholder.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
                if(!IsUpdating)RefreshVisibleEntries();
            };
            library.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((_,args)=>
            {
                if(args.OriginalSource is ToggleButton {Tag:"favorite",DataContext:WallpaperEntry entry})
                {
                    FavoriteChanged?.Invoke(entry);
                    if(filter=="favorite"||wallpaperLibrarySort=="favorite")RefreshVisibleEntries();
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
                    ((RadioButton)filters.Children[0]).IsChecked=true;
                }
                finally { IsUpdating=false; }
            }
            RefreshVisibleEntries();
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
            =>(filter=="all"||filter=="favorite"&&entry.Favorite||KindId(entry)==filter)&&
                entry.Name.Contains(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase);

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
            count.Text=visible.Length.ToString(CultureInfo.CurrentCulture);
            library.Visibility=visible.Length>0?Visibility.Visible:Visibility.Collapsed;
            empty.Visibility=visible.Length==0?Visibility.Visible:Visibility.Collapsed;
            empty.Text=Localization.Text(entries.Count==0?"Add wallpapers to start your collection.":"No matches. Try a different search or filter.");
            ScheduleThumbnails();
        }

        private void ArrangeHeading()
        {
            bool compact=Root.ActualWidth<385*Accessibility.TextScale;
            searchField.Width=compact?double.NaN:200*Accessibility.TextScale;
            searchField.Margin=compact?new Thickness(0,10,0,0):new Thickness(12,0,0,0);
            Grid.SetColumn(searchField,compact?0:1);
            Grid.SetRow(searchField,compact?1:0);
        }

        private void ConfigureList()
        {
            library.DisplayMemberPath="";
            library.MinHeight=0;
            library.MaxHeight=400*Accessibility.TextScale;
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

        private static Style ChipStyle()
        {
            var style=new Style(typeof(RadioButton));
            var frame=new FrameworkElementFactory(typeof(Border));
            frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(8));
            frame.SetValue(Border.PaddingProperty,new Thickness(11,6,11,6));
            frame.SetValue(Border.BorderThicknessProperty,new Thickness(1));
            frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
            frame.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));
            frame.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            style.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(RadioButton)){VisualTree=frame}));
            style.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.Transparent));
            style.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(0,0,5,4)));
            var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};
            hover.Setters.Add(new Setter(Control.BackgroundProperty,SettingsTheme.Card));
            style.Triggers.Add(hover);
            var selected=new Trigger{Property=ToggleButton.IsCheckedProperty,Value=true};
            selected.Setters.Add(new Setter(Control.BackgroundProperty,Accessibility.HighContrast?SettingsTheme.IconSurface:SettingsTheme.SelectionSurface));
            selected.Setters.Add(new Setter(Control.BorderBrushProperty,Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Line));
            style.Triggers.Add(selected);
            var focused=new Trigger{Property=UIElement.IsKeyboardFocusedProperty,Value=true};
            focused.Setters.Add(new Setter(Control.BorderBrushProperty,SettingsTheme.NeutralAccent));
            style.Triggers.Add(focused);
            return style;
        }

        private static Style CardStyle()
        {
            var style=new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(AutomationProperties.NameProperty,new Binding(nameof(WallpaperEntry.Name))));
            style.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(0,0,CardGap,14)));
            style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));
            var frame=new FrameworkElementFactory(typeof(Border));
            frame.SetValue(Border.BackgroundProperty,Brushes.Transparent);
            frame.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            style.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(ListBoxItem)){VisualTree=frame}));
            return style;
        }

        private DataTemplate CardTemplate(bool showBadges)
        {
            var stack=new FrameworkElementFactory(typeof(StackPanel));
            var photo=new FrameworkElementFactory(typeof(Border),"CardPhoto");
            photo.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
            photo.SetValue(Border.HeightProperty,108d);
            photo.SetValue(Border.BackgroundProperty,SettingsTheme.IconSurface);
            photo.SetValue(Border.BorderBrushProperty,SettingsTheme.Line);
            photo.SetValue(Border.BorderThicknessProperty,new Thickness(2));
            var artwork=new FrameworkElementFactory(typeof(Grid));
            artwork.SetValue(UIElement.ClipToBoundsProperty,true);
            var fallback=new FrameworkElementFactory(typeof(TextBlock),"CardFallback");
            fallback.SetValue(TextBlock.FontFamilyProperty,Symbols);
            fallback.SetValue(TextBlock.FontSizeProperty,24d);
            fallback.SetValue(TextBlock.ForegroundProperty,SettingsTheme.Quiet);
            fallback.SetValue(TextBlock.TextProperty,"\uEB9F");
            fallback.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            fallback.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            artwork.AppendChild(fallback);

            var motion=new FrameworkElementFactory(typeof(Image),"CardMotion");
            motion.SetValue(Image.StretchProperty,Stretch.UniformToFill);
            motion.SetValue(UIElement.IsHitTestVisibleProperty,false);
            artwork.AppendChild(motion);

            var top=new FrameworkElementFactory(typeof(DockPanel));
            top.SetValue(DockPanel.LastChildFillProperty,true);
            top.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Top);
            artwork.AppendChild(top);
            var badges=new FrameworkElementFactory(typeof(WrapPanel));
            badges.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Bottom);
            badges.SetValue(FrameworkElement.MarginProperty,new Thickness(4,0,4,4));
            artwork.AppendChild(badges);

            var still=new FrameworkElementFactory(typeof(Border),"CardStill");
            still.SetValue(UIElement.VisibilityProperty,Visibility.Collapsed);
            still.SetValue(FrameworkElement.MarginProperty,new Thickness(2,0,2,0));
            still.SetValue(Border.PaddingProperty,new Thickness(6,3,6,3));
            still.SetValue(Border.CornerRadiusProperty,new CornerRadius(5));
            still.SetValue(Border.BackgroundProperty,SettingsTheme.FloatingSurface);
            var stillLabel=Label(10,SettingsTheme.Bone);
            stillLabel.SetValue(TextBlock.TextProperty,Localization.Text("Static preview"));
            still.AppendChild(stillLabel);badges.AppendChild(still);

            var badge=new FrameworkElementFactory(typeof(Border));
            badge.SetValue(UIElement.VisibilityProperty,showBadges?Visibility.Visible:Visibility.Collapsed);
            badge.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Right);
            badge.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Bottom);
            badge.SetValue(FrameworkElement.MarginProperty,new Thickness(2,0,2,0));
            badge.SetValue(Border.PaddingProperty,new Thickness(6,3,6,3));
            badge.SetValue(Border.CornerRadiusProperty,new CornerRadius(5));
            badge.SetValue(Border.BackgroundProperty,Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#EC191A1D"));
            var kind=Label(10,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White);
            kind.SetBinding(TextBlock.TextProperty,new Binding(nameof(WallpaperEntry.Kind)){Converter=CaptionConverter.Instance});
            badge.AppendChild(kind);
            badges.AppendChild(badge);

            var active=new FrameworkElementFactory(typeof(Border));
            active.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Left);
            active.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Top);
            active.SetValue(FrameworkElement.MarginProperty,new Thickness(6));
            active.SetValue(Border.PaddingProperty,new Thickness(7,3,8,3));
            active.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));
            active.SetValue(Border.BackgroundProperty,Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#E6101113"));
            active.SetBinding(UIElement.VisibilityProperty,new Binding{Converter=new ActiveConverter(this)});
            var activeRow=new FrameworkElementFactory(typeof(DockPanel));
            var dot=new FrameworkElementFactory(typeof(Border));
            dot.SetValue(FrameworkElement.WidthProperty,6d);dot.SetValue(FrameworkElement.HeightProperty,6d);
            dot.SetValue(Border.CornerRadiusProperty,new CornerRadius(3));
            dot.SetValue(Border.BackgroundProperty,UI.Brush("#FF5BD68A"));
            dot.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,5,0));
            dot.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            dot.SetValue(DockPanel.DockProperty,Dock.Left);
            activeRow.AppendChild(dot);
            var activeText=Label(10,Accessibility.HighContrast?SystemColors.HighlightTextBrush:Brushes.White);
            activeText.SetValue(TextBlock.TextProperty,Localization.Text("On screen"));
            activeRow.AppendChild(activeText);
            active.AppendChild(activeRow);

            var heart=new FrameworkElementFactory(typeof(ToggleButton),"CardFavorite");
            heart.SetValue(FrameworkElement.TagProperty,"favorite");
            heart.SetValue(DockPanel.DockProperty,Dock.Right);
            heart.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Right);
            heart.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Top);
            heart.SetValue(FrameworkElement.MarginProperty,new Thickness(5));
            heart.SetValue(FrameworkElement.StyleProperty,FavoriteStyle());
            heart.SetValue(AutomationProperties.NameProperty,Localization.Text("Favorite"));
            heart.SetBinding(ToggleButton.IsCheckedProperty,new Binding(nameof(WallpaperEntry.Favorite)){Mode=BindingMode.TwoWay});
            top.AppendChild(heart);top.AppendChild(active);
            photo.AppendChild(artwork);
            stack.AppendChild(photo);

            var title=Label(13,SettingsTheme.Bone);
            title.SetValue(FrameworkElement.MarginProperty,new Thickness(1,7,1,2));
            title.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);
            title.SetBinding(TextBlock.TextProperty,new Binding(nameof(WallpaperEntry.Name)));
            stack.AppendChild(title);
            var source=Label(11,SettingsTheme.Quiet);
            source.SetValue(FrameworkElement.MarginProperty,new Thickness(1,0,1,0));
            source.SetBinding(TextBlock.TextProperty,new Binding(nameof(WallpaperEntry.WorkshopId)){Converter=CaptionConverter.Instance,ConverterParameter="source"});
            stack.AppendChild(source);

            var template=new DataTemplate(typeof(WallpaperEntry)){VisualTree=stack};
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
        }

        // Heart in the card corner: always shown when set, otherwise only while the card is hovered or selected.
        private static Style FavoriteStyle()
        {
            var style=new Style(typeof(ToggleButton));
            var frame=new FrameworkElementFactory(typeof(Border),"Frame");
            frame.SetValue(FrameworkElement.WidthProperty,26d);frame.SetValue(FrameworkElement.HeightProperty,26d);
            frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(13));
            frame.SetValue(Border.BackgroundProperty,Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#C8101113"));
            var glyph=new FrameworkElementFactory(typeof(TextBlock),"Glyph");
            glyph.SetValue(TextBlock.FontFamilyProperty,Symbols);
            glyph.SetValue(TextBlock.FontSizeProperty,12d);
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

        private sealed class ActiveConverter(WallpaperCollectionGallery gallery):IValueConverter
        {
            public object Convert(object value,Type targetType,object parameter,CultureInfo culture)
                =>value is WallpaperEntry entry&&gallery.IsActive(entry)?Visibility.Visible:Visibility.Collapsed;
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
            int columns=width>=570*scale?3:width>=300*scale?2:1;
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
                    string path=entry.PreviewPath;
                    if(path.Length==0&&KindId(entry)=="image")path=entry.Path;
                    bool cover=(WallpaperLibraryService.Kind(path)=="Image"||WallpaperLibraryService.IsAnimatedCover(path))&&File.Exists(path);
                    bool video=!cover&&entry.Kind=="Video";
                    if(video)path=entry.Path;
                    if(path.Length==0||!cover&&!video)continue;
                    if(!thumbnails.TryGetValue(path,out var thumbnail))
                    {
                        await Decoders.WaitAsync(cancellation);
                        try
                        {
                            thumbnail=video?(await WallpaperLockScreen.VideoPreviewAsync(path,ThumbnailPixels,cancellation),false)
                                :await Task.Run(()=>DecodeThumbnail(path),cancellation);
                        }
                        finally { Decoders.Release(); }
                        if(cancellation.IsCancellationRequested)break;
                        if(thumbnails.Count>=CacheLimit)thumbnails.Remove(thumbnailOrder.Dequeue());
                        thumbnails.Add(path,thumbnail);
                        thumbnailOrder.Enqueue(path);
                    }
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

        private sealed class CaptionConverter:IValueConverter
        {
            internal static readonly CaptionConverter Instance=new();
            public object Convert(object value,Type targetType,object parameter,CultureInfo culture)
            {
                string caption=parameter is "source"?value is string {Length:>0}?"Steam Workshop":"Local file":value switch
                {
                    "Image"=>"Image",
                    "Video"=>"Video",
                    "Engine"=>"Scene",
                    "Web"=>"Web",
                    _=>"Wallpaper"
                };
                return Localization.Text(caption);
            }

            public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>Binding.DoNothing;
        }
    }
}
