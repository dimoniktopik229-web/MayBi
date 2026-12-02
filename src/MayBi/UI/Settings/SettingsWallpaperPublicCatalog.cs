using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private StackPanel WallpaperPublicCatalogControls(TextBox selectedWorkshopInput, CancellationToken pageCancellation)
    {
        var body = new StackPanel();
        body.Children.Add(UI.Caption("Choose from public Workshop results", 14));
        body.Children.Add(UI.Caption("Search public Wallpaper Engine items or paste an item ID. Select a result here, then open Steam to confirm your subscription. MayBi only reads public metadata and previews.", 11, UI.Muted));
        var query = new TextBox { MaxLength = 256, Margin = new(0,6,0,8) }; UI.LocalizedName(query, "Public Workshop search phrase or item ID");
        var results = new ListBox { DisplayMemberPath = "Display", MaxHeight = 230, MinHeight = 54, Margin = new(0,6,0,8),
            Background = SettingsTheme.CardRaised, Foreground = SettingsTheme.Bone, BorderBrush = SettingsTheme.Line,
            ItemContainerStyle = WallpaperLibraryItemStyle() };
        UI.LocalizedName(results, "Public Workshop results"); MayFinderAppearance.Preserve(results);
        ScrollViewer.SetHorizontalScrollBarVisibility(results, ScrollBarVisibility.Disabled);
        var image = new Image { Height = 140, Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed };
        var title = UI.Caption("Select a public Workshop item", 12);
        var tags = UI.Caption("", 11, UI.Muted);
        var status = UI.Caption("Up to 12 public results. Steam controls subscriptions and downloads.", 11, UI.Muted); Accessibility.Live(status);
        var search = UI.CaptionButton("Search public Workshop", () => { });
        var open = UI.CaptionButton("Open selected item in Steam", () => { }); open.IsEnabled = false;
        CancellationTokenSource? searching = null, previewing = null;
        search.Click += async (_, _) =>
        {
            if (query.Text.Trim().Length == 0) { Accessibility.Announce(status, Localization.Text("Enter a Workshop search phrase or item ID.")); return; }
            searching?.Cancel(); previewing?.Cancel();
            using var request = CancellationTokenSource.CreateLinkedTokenSource(pageCancellation); searching = request;
            search.IsEnabled = false; results.ItemsSource = null; image.Source = null; image.Visibility = Visibility.Collapsed; open.IsEnabled = false;
            Accessibility.Announce(status, Localization.Text("Reading public Workshop results…"));
            try
            {
                var found = await SteamWorkshopPublicCatalog.SearchAsync(query.Text, request.Token);
                request.Token.ThrowIfCancellationRequested();
                results.ItemsSource = found;
                Accessibility.Announce(status, Localization.Text(found.Count > 0 ? "Select a result to use its ID below. Subscribe in Steam, then wait for the download." :
                    "No public items were found. Try an exact Workshop item ID or open the official Workshop."));
                if (found.Count > 0) results.SelectedIndex = 0;
            }
            catch (OperationCanceledException)
            {
                if (!pageCancellation.IsCancellationRequested && !request.IsCancellationRequested)
                    Accessibility.Announce(status, Localization.Text("Public Workshop request timed out. Try again or open the official Workshop."));
            }
            catch (Exception ex)
            {
                app.Store.Log(ex);
                if (!pageCancellation.IsCancellationRequested) Accessibility.Announce(status, Localization.Text("Public Workshop search is unavailable. Try an exact item ID or use the official Workshop."));
            }
            finally { if (ReferenceEquals(searching, request)) searching = null; if (!pageCancellation.IsCancellationRequested) search.IsEnabled = true; }
        };
        results.SelectionChanged += async (_, _) =>
        {
            previewing?.Cancel(); image.Source = null; image.Visibility = Visibility.Collapsed;
            if (results.SelectedItem is not SteamWorkshopPublicItem item) { open.IsEnabled = false; title.Text = Localization.Text("Select a public Workshop item"); tags.Text = ""; return; }
            selectedWorkshopInput.Text = item.Id; open.IsEnabled = true;
            title.Text = item.Title; tags.Text = Localization.Text(item.Type) + " · " + item.Id + Environment.NewLine + item.Tags;
            if (item.Preview == null) return;
            using var request = CancellationTokenSource.CreateLinkedTokenSource(pageCancellation); previewing = request;
            try
            {
                byte[] bytes = await SteamWorkshopPublicCatalog.PreviewAsync(item.Preview, request.Token);
                var bitmap = await Task.Run(() =>
                {
                    using var stream = new MemoryStream(bytes, false);
                    var metadata = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.OnDemand);
                    if (metadata.Frames.Count == 0 || metadata.Frames[0].PixelWidth < 1 || metadata.Frames[0].PixelHeight < 1 ||
                        (long)metadata.Frames[0].PixelWidth * metadata.Frames[0].PixelHeight > 40000000)
                        throw new InvalidDataException("Unsupported Workshop preview dimensions.");
                    stream.Position = 0;
                    var decoded = new BitmapImage(); decoded.BeginInit(); decoded.CacheOption = BitmapCacheOption.OnLoad;
                    decoded.DecodePixelWidth = 320; decoded.StreamSource = stream; decoded.EndInit(); decoded.Freeze(); return decoded;
                }, request.Token);
                request.Token.ThrowIfCancellationRequested();
                if (ReferenceEquals(results.SelectedItem,item)) { image.Source = bitmap; image.Visibility = Visibility.Visible; }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { app.Store.Log(ex); } // A missing preview never blocks item selection.
            finally { if (ReferenceEquals(previewing, request)) previewing = null; }
        };
        open.Click += (_, _) =>
        {
            if (results.SelectedItem is not SteamWorkshopPublicItem item) return;
            try { Process.Start(new ProcessStartInfo(WallpaperLibraryService.WorkshopUri(item.Id).AbsoluteUri) { UseShellExecute = true }); }
            catch (Exception ex) { app.Store.Log(ex); Accessibility.Announce(status, Localization.Text("Could not open Steam. Open the official Workshop with the selected item ID.")); }
        };
        body.Children.Add(query); body.Children.Add(search); body.Children.Add(results); body.Children.Add(image);
        body.Children.Add(title); body.Children.Add(tags); body.Children.Add(open); body.Children.Add(status);
        return body;
    }
}
