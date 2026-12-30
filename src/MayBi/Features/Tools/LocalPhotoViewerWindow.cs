using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace MayBi;

internal sealed class LocalPhotoViewerWindow : StableWindow
{
    internal const int MaximumDecodeEdge = 4096;
    private static readonly string[] Extensions = [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp"];
    internal static bool IsSupportedImage(string path) => Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    internal static double FitScale(int width, int height, double viewportWidth, double viewportHeight)
        => Math.Clamp(Math.Min(viewportWidth / Math.Max(1, width), viewportHeight / Math.Max(1, height)), .01, 1);
    private readonly System.Threading.SemaphoreSlim decodeGate = new(1, 1);
    private readonly System.Threading.SemaphoreSlim editGate = new(1, 1);
    private readonly Image preview = new() { Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly ScrollViewer viewport = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
    private readonly Grid imageSurface = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly Rectangle cropOutline = new() { Stroke = Brushes.White, StrokeThickness = 2, Visibility = Visibility.Collapsed };
    private readonly DispatcherTimer correctionTimer = new() { Interval = TimeSpan.FromMilliseconds(120) };
    private readonly TextBlock status;
    private readonly TextBlock chromeName;
    private readonly TextBlock editStatus;
    private readonly TextBlock fileName, fileType, fileSize, fileLocation, zoomValue, filePosition;
    private readonly LocalMediaDisclosure disclosure;
    private readonly StackPanel editControls;
    private readonly Slider brightness, contrast;
    private readonly Button cropButton, saveCopy;
    private BitmapSource? source;
    private LocalPhotoRegion crop = LocalPhotoRegion.Full;
    private Point? cropStart;
    private readonly Canvas cropOverlay = new() { IsHitTestVisible = false };
    private readonly Rectangle[] cropShade = Enumerable.Range(0, 4).Select(_ => new Rectangle { Fill = new SolidColorBrush(Color.FromArgb(155, 0, 0, 0)) }).ToArray();
    private readonly Rectangle[] cropHandles = Enumerable.Range(0, 8).Select(_ => new Rectangle { Fill = Brushes.White, Stroke = Brushes.Black, StrokeThickness = 1, Width = 10, Height = 10 }).ToArray();
    private readonly System.Windows.Shapes.Line[] cropGrid = Enumerable.Range(0, 4).Select(_ => new System.Windows.Shapes.Line { Stroke = Brushes.White, Opacity = .55, StrokeThickness = 1 }).ToArray();
    private Rect pendingCrop, dragCrop;
    private int cropHandle = -2;
    private double cropRatio;
    private readonly StackPanel cropCommands = new() { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
    private string[] files;
    private int index, originalWidth, originalHeight, rotation, generation;
    private int editRevision;
    private Int32Rect renderedBounds;
    private double scale = 1;
    private bool fit = true, closed, cropMode, saving, resetting;
    private readonly LocalMediaComparison comparison;
    internal LocalMediaComparison Comparison => comparison;
    internal string CurrentPath => files[index];
    internal double ZoomScale => scale;
    internal int RotationDegrees => rotation;
    internal bool HasImage => preview.Source != null;

    internal LocalPhotoViewerWindow(string path, Settings? preferences = null)
    {
        if (!LocalMiniPlayerWindow.IsLocalFile(path) || !IsSupportedImage(path)) throw new ArgumentException(Localization.Text("Choose a local image file."));
        path = Path.GetFullPath(path);
        files = [path];
        Title = Localization.Text("MayBi photo viewer"); Width = 980; Height = 600; MinWidth = 325; MinHeight = 290;
        ShowInTaskbar = true; Topmost = preferences?.LocalMediaKeepOnTop ?? false;
        var windowChrome=LocalMediaDisclosure.ApplyWindowChrome(this);
        var root = new DockPanel();
        var controls = new StackPanel();
        var shell = new Border
        {
            Padding = new(16,10,16,14), Child = controls, BorderThickness=new(0,1,0,0),
            BorderBrush=LocalMediaDisclosure.Separator,
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:new LinearGradientBrush(
                Color.FromRgb(45,44,42),Color.FromRgb(31,31,30),90)
        };
        disclosure = new LocalMediaDisclosure(this,root,shell,preferences?.LocalMediaStartExpanded??false,210,showHandle:false,enableTools:true);
        LocalMediaDisclosure.AddPanelHeader(controls,Localization.Text("Photo editor"),"Close media tools",()=>disclosure.SetExpanded(false));
        chromeName=UI.Text(Path.GetFileName(path),14,LocalMediaDisclosure.PanelText);
        status = UI.Text("", 12, LocalMediaDisclosure.PanelMutedText);
        var sections = new Grid();
        var mainColumn = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
        var infoColumn = new ColumnDefinition { Width = new GridLength(0) };
        sections.ColumnDefinitions.Add(mainColumn);
        sections.ColumnDefinitions.Add(infoColumn);
        sections.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        sections.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var actions = new StackPanel();
        var info = new StackPanel();
        Grid.SetRow(info, 1);
        sections.Children.Add(actions);
        sections.Children.Add(info);
        controls.Children.Add(sections);
        sections.SizeChanged += (_, e) =>
        {
            bool sideBySide = e.NewSize.Width > 760;
            int infoRow = sideBySide ? 0 : 1;
            if (Grid.GetRow(info) == infoRow) return;
            mainColumn.Width = new GridLength(sideBySide ? 1.8 : 1, GridUnitType.Star);
            infoColumn.Width = sideBySide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            info.Margin = sideBySide ? new Thickness(28, 0, 0, 0) : new Thickness(0);
            Grid.SetRow(info, infoRow);
            Grid.SetColumn(info, sideBySide ? 1 : 0);
        };

        var image = AddSection(actions, "Image");
        editControls = new StackPanel { IsEnabled = false };
        image.Children.Add(editControls);
        var editButtons = new WrapPanel
        {
            Margin = new Thickness(0,0,0,10)
        };
        editControls.Children.Add(editButtons);
        editStatus = UI.Text("", 12, LocalMediaDisclosure.PanelMutedText);
        editStatus.Margin = new Thickness(0, 0, 0, 8);
        editStatus.TextWrapping = TextWrapping.Wrap;
        editButtons.Children.Add(PhotoAction("Rotate image", "rotate-right", () =>
        {
            if (source == null) return;
            EndCrop();
            rotation = (rotation + 90) % 360;
            crop = crop.RotateClockwise();
            RenderEdits();
        }, "Rotate"));
        cropButton = PhotoAction("Crop photo", "crop", () =>
        {
            if (cropMode) { EndCrop(); return; }
            StartCrop();
        }, "Crop");
        editButtons.Children.Add(cropButton);
        editButtons.Children.Add(PhotoAction("Reset photo edits", "reset", () => { ResetEdits(); RenderEdits(); }, "Reset"));
        saveCopy = PhotoAction("Save edited copy…", "save-file", SaveCopy, "Save a copy");
        editButtons.Children.Add(saveCopy);
        cropCommands.Children.Add(PhotoAction("Apply crop", "settings-taskCheck", ApplyCrop));
        cropCommands.Children.Add(PhotoAction("Cancel crop", "x", EndCrop));
        editControls.Children.Add(cropCommands);
        editControls.Children.Add(editStatus);
        brightness = AddCorrection(editControls, "Photo brightness", "Brightness");
        contrast = AddCorrection(editControls, "Photo contrast", "Contrast");
        var centerCrop = new ComboBox { Margin = new(0, 4, 0, 4), MinHeight = 36, MinWidth = 150, HorizontalAlignment = HorizontalAlignment.Left };
        UI.LocalizedName(centerCrop, "Crop selection");
        System.Windows.Automation.AutomationProperties.SetAutomationId(centerCrop, "PhotoCropAspect");
        foreach (string item in new[] { Localization.Text("Free crop"), "1:1", "4:3", "16:9" }) centerCrop.Items.Add(item);
        centerCrop.SelectedIndex = 0;
        centerCrop.SelectionChanged += (_, _) =>
        {
            int choice = centerCrop.SelectedIndex;
            cropRatio = choice == 1 ? 1 : choice == 2 ? 4d / 3 : choice == 3 ? 16d / 9 : 0;
            if (!HasImage) return;
            if (!cropMode) StartCrop();
            ApplyCenteredCrop(cropRatio);
        };
        centerCrop.MinWidth = 104;
        centerCrop.Margin = new(0, 0, 8, 6);
        cropCommands.Children.Insert(0, centerCrop);

        var viewing = AddSection(actions, "View");
        var viewButtons = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        var actualSize = UI.CaptionButton("100%", () => { fit = false; scale = 1; RefreshScale(); });
        StylePhotoAction(actualSize);
        viewButtons.Children.Add(actualSize);
        viewing.Children.Add(viewButtons);
        filePosition = AddDetail(viewing, "Image");
        zoomValue = AddDetail(viewing, "Zoom level");
        var pin = new CheckBox { Content = Localization.Text("Keep on top"), Foreground = LocalMediaDisclosure.PanelText, Margin = new(0, 8, 0, 0), IsChecked = Topmost };
        pin.Click += (_, _) => Topmost = pin.IsChecked == true;
        viewing.Children.Add(pin);

        var details = AddSection(info, "About the file");
        fileName = AddDetail(details, "Name");
        fileType = AddDetail(details, "Type");
        fileSize = AddDetail(details, "Size");
        fileLocation = AddDetail(details, "Location");
        correctionTimer.Tick += (_, _) => { correctionTimer.Stop(); RenderEdits(); };
        UI.LocalizedName(imageSurface, "Crop selection");
        System.Windows.Automation.AutomationProperties.SetAutomationId(imageSurface, "PhotoCropSurface");
        imageSurface.Children.Add(preview);
        foreach (var shade in cropShade) cropOverlay.Children.Add(shade);
        cropOverlay.Children.Add(cropOutline);
        foreach (var line in cropGrid) cropOverlay.Children.Add(line);
        foreach (var handle in cropHandles) cropOverlay.Children.Add(handle);
        cropOverlay.Visibility = Visibility.Collapsed;
        imageSurface.Children.Add(cropOverlay);
        imageSurface.SizeChanged += (_, _) => UpdateCropVisuals();
        imageSurface.PreviewMouseLeftButtonDown += BeginCrop;
        imageSurface.PreviewMouseMove += (_, e) =>
        {
            if (cropStart is Point start) DragCrop(start, e.GetPosition(imageSurface));
            else if (cropMode) imageSurface.Cursor = CropCursor(HitCrop(e.GetPosition(imageSurface)));
        };
        imageSurface.PreviewMouseLeftButtonUp += CommitCrop;
        imageSurface.LostMouseCapture += (_, _) => { if (cropStart.HasValue) EndCrop(); };
        viewport.Content = imageSurface;
        var stage=new Grid { Background=LocalMediaDisclosure.StageFill,ClipToBounds=true };
        stage.Children.Add(viewport);
        var imageStatus=new Border
        {
            Child=status, Background=LocalMediaDisclosure.PanelFill, Padding=new(10,6,10,6),
            CornerRadius=new(8), VerticalAlignment=VerticalAlignment.Center, HorizontalAlignment=HorizontalAlignment.Center,
            IsHitTestVisible=false
        };
        imageStatus.SetBinding(VisibilityProperty,new System.Windows.Data.Binding(nameof(Visibility)){Source=status});
        stage.Children.Add(imageStatus);
        comparison=new LocalMediaComparison(this,stage);
        root.Children.Add(comparison.View);
        Content = root;
        bool fullscreen=false;
        WindowState lastState=WindowState.Normal;
        LocalVideoChrome? chrome=null;
        var transport=new StackPanel { Orientation=Orientation.Horizontal };
        transport.Children.Add(LocalVideoChrome.Button("Previous image","M15 5L8 12 15 19",()=>Navigate(-1)));
        transport.Children.Add(LocalVideoChrome.Button("Zoom out","M5 12H19",()=>Zoom(1/1.2)));
        transport.Children.Add(LocalVideoChrome.Button("Fit","M9 4H4V9M15 4H20V9M20 15V20H15M4 15V20H9",()=>{fit=true;RefreshScale();}));
        transport.Children.Add(LocalVideoChrome.Button("Zoom in","M5 12H19M12 5V19",()=>Zoom(1.2)));
        transport.Children.Add(LocalVideoChrome.Button("Next image","M9 5L16 12 9 19",()=>Navigate(1)));
        var menu=LocalMediaMenu.Create(preferences);
        menu.Items.Add(LocalMediaMenu.Item("Open media in a new window","folder",()=>LocalMediaRegistration.PickViewerFile(this),"Ctrl+O"));
        menu.Items.Add(LocalMediaMenu.Item("Open a photo or video beside this file","dock-rail",comparison.Pick));
        menu.Items.Add(new Separator());
        menu.Items.Add(LocalMediaMenu.Item("Open in MayBi editor","settings-ocr",disclosure.Toggle,"Ctrl+T"));
        menu.Items.Add(LocalMediaMenu.Item("Crop photo","crop",()=>{disclosure.SetExpanded(true);if(!cropMode)StartCrop();}));
        menu.Items.Add(LocalMediaMenu.Item("Save edited copy…","save-file",SaveCopy,"Ctrl+S"));
        menu.Items.Add(LocalMediaMenu.Item("Media properties","file-text",()=>{disclosure.SetExpanded(true);details.BringIntoView();}));
        menu.Items.Add(new Separator());
        menu.Items.Add(LocalMediaMenu.Item("Fullscreen","screen",ToggleFullscreen,"F"));
        var photoActions=PhotoActions();
        var compactActions=PhotoActions();
        chrome=new LocalVideoChrome(this,stage,chromeName,new Border{Height=2},transport,photoActions,compactActions,
            new Border { Visibility=Visibility.Collapsed },()=>LocalMediaRegistration.LaunchWorkspace(),"MayBiPhotoTransport");
        chrome.SetBackdrop(viewport);

        StackPanel PhotoActions()
        {
            var row=new StackPanel { Orientation=Orientation.Horizontal };
            row.Children.Add(LocalVideoChrome.Button("Open in MayBi editor","M5 5H10M5 5V10M19 5H14M19 5V10M5 19H10M5 19V14M19 19H14M19 19V14M8 13L11 16 16 9",disclosure.Toggle));
            row.Children.Add(LocalVideoChrome.Button("Fullscreen","M9 4H4V9M15 4H20V9M20 15V20H15M4 15V20H9",ToggleFullscreen));
            var button=LocalVideoChrome.Button("More photo actions","M5 12h.1M12 12h.1M19 12h.1",()=>{});
            button.ContextMenu=menu;
            button.Click+=(_,_)=>LocalMediaMenu.Open(button,menu);
            row.Children.Add(button);
            return row;
        }

        void ToggleFullscreen()
        {
            if (!fullscreen) lastState=WindowState;
            WindowState=WindowState.Normal;
            fullscreen=!fullscreen;
            ResizeMode=fullscreen?ResizeMode.NoResize:ResizeMode.CanResize;
            System.Windows.Shell.WindowChrome.SetWindowChrome(this,fullscreen?null:windowChrome);
            WindowState=fullscreen?WindowState.Maximized:lastState;
            chrome?.Show(true,fullscreen);
        }
        viewport.SizeChanged += (_, _) => { if (fit) RefreshScale(); };
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(RefreshScale);
        viewport.PreviewMouseWheel += (_, e) => { if (!cropStart.HasValue) Zoom(e.Delta > 0 ? 1.2 : 1 / 1.2); e.Handled = true; };
        PreviewKeyDown += (_, e) =>
        {
            if (comparison.SecondaryHasKeyboardFocus && e.Key is Key.Left or Key.Right or Key.Space) return;
            if (cropMode && HandleCropKey(e)) return;
            if (e.Key == Key.T && Keyboard.Modifiers == ModifierKeys.Control)
            { disclosure.Toggle(); e.Handled = true; }
            else if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
            { SaveCopy(); e.Handled = true; }
            else if (e.Key == Key.O && Keyboard.Modifiers == ModifierKeys.Control)
            { LocalMediaRegistration.PickViewerFile(this); e.Handled = true; }
            else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.None)
            { ToggleFullscreen(); e.Handled = true; }
            else if (e.Key == Key.Left && !controls.IsKeyboardFocusWithin) { Navigate(-1); e.Handled = true; }
            else if (e.Key == Key.Right && !controls.IsKeyboardFocusWithin) { Navigate(1); e.Handled = true; }
            else if (e.Key == Key.Escape && cropMode) { EndCrop(); e.Handled = true; }
            else if (e.Key == Key.Escape && fullscreen) { ToggleFullscreen(); e.Handled = true; }
            else if (e.Key == Key.Escape) Close();
        };
        Closed += (_, _) => { closed = true; generation++; correctionTimer.Stop(); EndCrop(); source = null; preview.Source = null; viewport.Content = null; Content = null; };
        Loaded += async (_, _) =>
        {
            await LoadImage();
            if (!closed && !comparison.IsOpen && source is { PixelWidth: > 0, PixelHeight: > 0 } photo)
                disclosure.FitInitialMedia((double)photo.PixelWidth / photo.PixelHeight,new Size(980,600));
            if (!closed) await PopulatePhotoFolder(path);
        };
    }

    private async Task PopulatePhotoFolder(string path)
    {
        try
        {
            var neighbors=await Task.Run(()=>Directory.EnumerateFiles(Path.GetDirectoryName(path)!).Take(5000)
                .Where(IsSupportedImage).Append(path).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(file=>file,StringComparer.OrdinalIgnoreCase).ToArray());
            if (closed) return;
            string current=CurrentPath;
            files=neighbors;
            index=Array.FindIndex(files,file=>string.Equals(file,current,StringComparison.OrdinalIgnoreCase));
            filePosition.Text=$"{index+1} / {files.Length}";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }

    private Slider AddCorrection(Panel parent, string automationName, string label)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 2, 0, 10) };
        var value = AddDetail(stack, label);
        value.Text = "0";
        var slider = new Slider { Minimum = -100, Maximum = 100, Margin = new Thickness(0), IsMoveToPointEnabled = true };
        UI.LocalizedName(slider, automationName);
        slider.ValueChanged += (_, e) =>
        {
            value.Text = e.NewValue.ToString("+0;-0;0", Localization.DisplayCulture);
            if (resetting) return;
            correctionTimer.Stop();
            correctionTimer.Start();
        };
        stack.Children.Add(slider);
        parent.Children.Add(stack);
        return slider;
    }

    private static StackPanel AddSection(Panel parent, string caption)
    {
        var content = new StackPanel();
        var heading = UI.Caption(caption, 13, LocalMediaDisclosure.PanelText);
        heading.FontWeight = FontWeights.SemiBold;
        heading.Margin = new Thickness(0, 0, 0, 10);
        content.Children.Add(heading);
        parent.Children.Add(new Border
        {
            BorderBrush = LocalMediaDisclosure.Separator,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 14, 0, 0),
            Margin = new Thickness(0, 0, 0, 18),
            Child = content
        });
        return content;
    }

    private static TextBlock AddDetail(Panel parent, string caption)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
        var label = UI.Caption(caption, 12, LocalMediaDisclosure.PanelMutedText);
        label.Margin = new Thickness(0, 0, 10, 0);
        DockPanel.SetDock(label, Dock.Left);
        row.Children.Add(label);
        var value = UI.Text("—", 12, LocalMediaDisclosure.PanelText);
        value.TextAlignment = TextAlignment.Right;
        value.TextWrapping = TextWrapping.NoWrap;
        value.TextTrimming = TextTrimming.CharacterEllipsis;
        row.Children.Add(value);
        parent.Children.Add(row);
        return value;
    }

    private static Brush PhotoActionFill => Accessibility.HighContrast ? SystemColors.WindowBrush : UI.Brush("#12FFFFFF");

    private static void StylePhotoAction(Button button)
    {
        button.FontSize = 12;
        button.Background = PhotoActionFill;
        button.Foreground = LocalMediaDisclosure.PanelText;
        button.MinHeight = 38;
        button.Padding = new Thickness(10, 5, 10, 5);
        button.Margin = new Thickness(0, 0, 6, 6);
        button.Tag = new CornerRadius(10);
        button.BorderBrush = LocalMediaDisclosure.Separator;
        button.BorderThickness = Accessibility.HighContrast ? new Thickness(1) : new Thickness(0);
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
    }

    private static Button PhotoAction(string caption, string icon, Action action, string? label = null, bool tile = true)
    {
        var button = UI.CaptionButton(caption, action);
        StylePhotoAction(button);
        button.ToolTip = Localization.Text(caption);
        if (caption == "Apply crop" || caption == "Cancel crop")
            System.Windows.Automation.AutomationProperties.SetAutomationId(button, caption == "Apply crop" ? "PhotoCropApply" : "PhotoCropCancel");
        var graphic = Icons.Create(icon, label != null && tile ? 24 : 18, LocalMediaDisclosure.PanelText);
        if (label == null || tile)
        {
            button.Content = graphic;
            button.Width = 42;
            button.Padding = new Thickness(0);
        }
        else
        {
            var text = UI.Caption(label, 12, LocalMediaDisclosure.PanelText);
            text.TextAlignment = TextAlignment.Center;
            if (tile)
            {
                text.Margin = new Thickness(0, 9, 0, 0);
                text.FontWeight = FontWeights.Medium;
                var content = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                graphic.HorizontalAlignment = HorizontalAlignment.Center;
                content.Children.Add(graphic);
                content.Children.Add(text);
                button.Content = content;
                button.MinHeight = 84;
                button.Margin = new Thickness(0, 0, 8, 8);
                button.Padding = new Thickness(8, 12, 8, 12);
                button.VerticalContentAlignment = VerticalAlignment.Center;
            }
            else
            {
                text.Margin = new Thickness(7, 0, 0, 0);
                button.Content = UI.Row(graphic, text);
            }
        }
        return button;
    }

    private void SetCropButtonActive(bool active)
    {
        cropButton.Background = active && !Accessibility.HighContrast ? UI.Brush("#49524B") : PhotoActionFill;
        cropButton.BorderBrush = LocalMediaDisclosure.PanelMutedText;
        cropButton.BorderThickness = active || Accessibility.HighContrast ? new Thickness(1) : new Thickness(0);
    }

    private void ResetEdits()
    {
        EndCrop();
        correctionTimer.Stop();
        resetting = true;
        brightness.Value = contrast.Value = 0;
        resetting = false;
        rotation = 0;
        crop = LocalPhotoRegion.Full;
        editStatus.Text = "";
    }

    private void StartCrop()
    {
        if (!HasImage) return;
        cropMode = true;
        pendingCrop = new Rect(.08, .08, .84, .84);
        cropCommands.Visibility = cropOverlay.Visibility = Visibility.Visible;
        editStatus.Text = Localization.Text("Drag the frame or its handles. Enter applies; Esc cancels. Arrow keys move; Shift moves faster.");
        SetCropButtonActive(true);
        ApplyCenteredCrop(cropRatio);
        imageSurface.Focusable = true;
        imageSurface.Focus();
    }

    private Point Normalized(Point point) => new(Math.Clamp(point.X / Math.Max(1, imageSurface.ActualWidth), 0, 1),
        Math.Clamp(point.Y / Math.Max(1, imageSurface.ActualHeight), 0, 1));

    private int HitCrop(Point point)
    {
        var rect = CropPixels();
        var points = HandlePoints(rect);
        for (int i = 0; i < points.Length; i++)
            if (Math.Abs(point.X - points[i].X) <= 12 && Math.Abs(point.Y - points[i].Y) <= 12) return i;
        return rect.Contains(point) ? -1 : -2;
    }

    private static Cursor CropCursor(int handle) => handle switch
    {
        0 or 4 => Cursors.SizeNWSE, 2 or 6 => Cursors.SizeNESW,
        1 or 5 => Cursors.SizeNS, 3 or 7 => Cursors.SizeWE,
        -1 => Cursors.SizeAll, _ => Cursors.Cross
    };

    private static Point[] HandlePoints(Rect r) => [r.TopLeft, new(r.X + r.Width / 2, r.Top), r.TopRight,
        new(r.Right, r.Y + r.Height / 2), r.BottomRight, new(r.X + r.Width / 2, r.Bottom), r.BottomLeft, new(r.Left, r.Y + r.Height / 2)];

    private Rect CropPixels() => new(pendingCrop.X * imageSurface.ActualWidth, pendingCrop.Y * imageSurface.ActualHeight,
        pendingCrop.Width * imageSurface.ActualWidth, pendingCrop.Height * imageSurface.ActualHeight);

    private void BeginCrop(object sender, MouseButtonEventArgs e)
    {
        if (!cropMode || !HasImage) return;
        cropHandle = HitCrop(e.GetPosition(imageSurface));
        if (cropHandle == -2) return;
        if (!imageSurface.CaptureMouse()) return;
        cropStart = Normalized(e.GetPosition(imageSurface));
        dragCrop = pendingCrop;
        imageSurface.Focus();
        e.Handled = true;
    }

    private void DragCrop(Point start, Point position)
    {
        var end = Normalized(position);
        double dx = end.X - start.X, dy = end.Y - start.Y;
        if (cropHandle == -1)
            pendingCrop = new Rect(Math.Clamp(dragCrop.X + dx, 0, 1 - dragCrop.Width), Math.Clamp(dragCrop.Y + dy, 0, 1 - dragCrop.Height), dragCrop.Width, dragCrop.Height);
        else
        {
            double left = dragCrop.Left, top = dragCrop.Top, right = dragCrop.Right, bottom = dragCrop.Bottom;
            if (cropHandle is 0 or 6 or 7) left = Math.Clamp(left + dx, 0, right - .02);
            if (cropHandle is 2 or 3 or 4) right = Math.Clamp(right + dx, left + .02, 1);
            if (cropHandle is 0 or 1 or 2) top = Math.Clamp(top + dy, 0, bottom - .02);
            if (cropHandle is 4 or 5 or 6) bottom = Math.Clamp(bottom + dy, top + .02, 1);
            double width = right - left, height = bottom - top;
            if (cropRatio > 0)
            {
                double ratio = cropRatio * imageSurface.ActualHeight / Math.Max(1, imageSurface.ActualWidth);
                if (cropHandle is 1 or 5) width = height * ratio;
                else height = width / ratio;
                double shrink = Math.Min(1, Math.Min(1 / width, 1 / height));
                width *= shrink; height *= shrink;
                left = cropHandle is 0 or 6 or 7 ? right - width : left;
                top = cropHandle is 0 or 1 or 2 ? bottom - height : top;
                left = Math.Clamp(left, 0, 1 - width); top = Math.Clamp(top, 0, 1 - height);
            }
            pendingCrop = new Rect(left, top, width, height);
        }
        UpdateCropVisuals();
    }

    private void UpdateCropVisuals()
    {
        if (!cropMode) return;
        var r = CropPixels();
        Place(cropOutline, r);
        Place(cropShade[0], new Rect(0, 0, imageSurface.ActualWidth, r.Top));
        Place(cropShade[1], new Rect(0, r.Bottom, imageSurface.ActualWidth, Math.Max(0, imageSurface.ActualHeight - r.Bottom)));
        Place(cropShade[2], new Rect(0, r.Top, r.Left, r.Height));
        Place(cropShade[3], new Rect(r.Right, r.Top, Math.Max(0, imageSurface.ActualWidth - r.Right), r.Height));
        var points = HandlePoints(r);
        for (int i = 0; i < points.Length; i++) Place(cropHandles[i], new Rect(points[i].X - 5, points[i].Y - 5, 10, 10));
        for (int i = 0; i < 4; i++)
        {
            var line = cropGrid[i]; double fraction = (i % 2 + 1) / 3d;
            line.X1 = i < 2 ? r.Left + r.Width * fraction : r.Left;
            line.X2 = i < 2 ? line.X1 : r.Right;
            line.Y1 = i < 2 ? r.Top : r.Top + r.Height * fraction;
            line.Y2 = i < 2 ? r.Bottom : line.Y1;
        }
        cropOutline.Visibility = Visibility.Visible;
    }

    private static void Place(Rectangle rectangle, Rect bounds)
    {
        Canvas.SetLeft(rectangle, bounds.X); Canvas.SetTop(rectangle, bounds.Y);
        rectangle.Width = bounds.Width; rectangle.Height = bounds.Height;
    }

    private void CommitCrop(object sender, MouseButtonEventArgs e)
    {
        if (!cropStart.HasValue) return;
        DragCrop(cropStart.Value, e.GetPosition(imageSurface));
        cropStart = null;
        imageSurface.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void ApplyCrop()
    {
        if (!cropMode) return;
        crop = crop.Within(new LocalPhotoRegion(pendingCrop.X, pendingCrop.Y, pendingCrop.Width, pendingCrop.Height));
        EndCrop(); fit = true; RenderEdits();
    }

    private bool HandleCropKey(KeyEventArgs e)
    {
        if (e.Key == Key.Enter) ApplyCrop();
        else if (e.Key == Key.Escape) EndCrop();
        else if ((e.Key is Key.Left or Key.Right or Key.Up or Key.Down) && !editControls.IsKeyboardFocusWithin)
        {
            double step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? .05 : .005;
            pendingCrop.X = Math.Clamp(pendingCrop.X + (e.Key == Key.Left ? -step : e.Key == Key.Right ? step : 0), 0, 1 - pendingCrop.Width);
            pendingCrop.Y = Math.Clamp(pendingCrop.Y + (e.Key == Key.Up ? -step : e.Key == Key.Down ? step : 0), 0, 1 - pendingCrop.Height);
            UpdateCropVisuals();
        }
        else return false;
        e.Handled = true; return true;
    }

    private void EndCrop()
    {
        if (cropMode) { editStatus.Text = ""; SetCropButtonActive(false); }
        cropMode = false; cropStart = null;
        cropCommands.Visibility = cropOverlay.Visibility = Visibility.Collapsed;
        imageSurface.Cursor = null;
        if (imageSurface.IsMouseCaptured) imageSurface.ReleaseMouseCapture();
    }

    private void ApplyCenteredCrop(double ratio)
    {
        if (!cropMode) return;
        double aspect = (double)renderedBounds.Width / renderedBounds.Height;
        double width = ratio == 0 ? .84 : Math.Min(.9, .9 * ratio / aspect);
        double height = ratio == 0 ? .84 : width * aspect / ratio;
        pendingCrop = new Rect((1 - width) / 2, (1 - height) / 2, width, height);
        UpdateCropVisuals();
    }

    private async void RenderEdits()
    {
        if (source is not BitmapSource original || closed) return;
        int revision = ++editRevision;
        int angle = rotation;
        var selection = crop;
        double light = brightness.Value, range = contrast.Value;
        bool sideways = angle % 180 != 0;
        var bounds = selection.Bounds(sideways ? originalHeight : originalWidth, sideways ? originalWidth : originalHeight);
        await editGate.WaitAsync();
        try
        {
            if (closed || revision != editRevision) return;
            var result = await Task.Run(() => LocalPhotoEdits.Render(original, angle, selection, light, range));
            if (closed || revision != editRevision) return;
            preview.Source = result;
            renderedBounds = bounds;
            RefreshScale();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException or System.Runtime.InteropServices.COMException)
        {
            if (!closed && revision == editRevision) editStatus.Text = Localization.Text("These edits could not be previewed.");
        }
        finally { editGate.Release(); }
    }

    private async void SaveCopy()
    {
        if (source == null || saving) return;
        if (cropMode) ApplyCrop();
        string path = CurrentPath;
        int angle = rotation, request = generation;
        var selection = crop;
        double light = brightness.Value, range = contrast.Value;
        var kept = LocalPhotoEdits.SourceBounds(selection, angle, originalWidth, originalHeight);
        if (LocalPhotoEdits.SizeLimit(kept.Width, kept.Height) is { } reason) { editStatus.Text = reason; return; }
        var picker = new SaveFileDialog
        {
            Title = Localization.Text("Save edited copy…"),
            FileName = Path.GetFileNameWithoutExtension(path) + "-edited.png",
            Filter = Localization.Text("PNG image|*.png|JPEG image|*.jpg|TIFF image|*.tif"),
            OverwritePrompt = false
        };
        if (picker.ShowDialog(this) != true) return;
        if (File.Exists(picker.FileName))
        {
            editStatus.Text = Localization.Text("Choose a new file name to save a copy.");
            return;
        }
        saving = true;
        saveCopy.IsEnabled = false;
        editStatus.Text = Localization.Text("Saving edited copy…");
        try
        {
            await Task.Run(() => LocalPhotoEdits.WriteCopy(path, picker.FileName, angle, selection, light, range));
            if (!closed && request == generation) editStatus.Text = Localization.Format("Saved copy as {0}.", Path.GetFileName(picker.FileName));
        }
        // The file was replaced by a larger one since it was opened.
        catch (LocalPhotoEdits.SizeLimitException ex) { if (!closed && request == generation) editStatus.Text = ex.Message; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException or System.Runtime.InteropServices.COMException or FormatException or OverflowException or OutOfMemoryException)
        {
            if (!closed && request == generation) editStatus.Text = Localization.Text("The photo copy could not be saved. Check that the source is readable, the name is new, and the folder is writable.");
        }
        finally { saving = false; saveCopy.IsEnabled = !closed; }
    }

    private async void Navigate(int direction)
    {
        if (files.Length <= 1 || closed) return;
        index = (index + direction + files.Length) % files.Length;
        await LoadImage();
    }

    private async Task LoadImage()
    {
        int request = ++generation;
        string path = CurrentPath;
        chromeName.Text = fileName.Text = Path.GetFileName(path);
        chromeName.ToolTip = fileName.ToolTip = fileLocation.ToolTip = path;
        fileLocation.Text = path;
        fileType.Text = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
        fileSize.Text = zoomValue.Text = "—";
        filePosition.Text = $"{index + 1} / {files.Length}";
        Title = Localization.Text("MayBi photo viewer") + " · " + chromeName.Text;
        status.Text = Localization.Text("Opening image…");
        status.Visibility = Visibility.Visible;
        source = null; preview.Source = null; fit = true; editRevision++;
        editControls.IsEnabled = false;
        ResetEdits();
        try
        {
            await decodeGate.WaitAsync();
            (BitmapSource Source, int Width, int Height) loaded;
            try
            {
                if (closed || request != generation) return;
                loaded = await Task.Run(() => Decode(path));
            }
            finally { decodeGate.Release(); }
            if (closed || request != generation) return;
            originalWidth = loaded.Width; originalHeight = loaded.Height;
            fileSize.Text = $"{originalWidth} × {originalHeight}";
            source = loaded.Source; preview.Source = source;
            renderedBounds = new Int32Rect(0, 0, originalWidth, originalHeight);
            editControls.IsEnabled = true;
            status.Visibility = Visibility.Collapsed;
            RefreshScale();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or System.Runtime.InteropServices.COMException or InvalidOperationException or System.Security.SecurityException or FileFormatException or FormatException or OutOfMemoryException or InvalidDataException or OverflowException)
        {
            if (closed || request != generation) return;
            originalWidth = originalHeight = 0; preview.Source = null;
            status.Text = Localization.Text("Image unavailable. The file may be missing, damaged, or unsupported.");
            disclosure.SetExpanded(true);
        }
    }

    internal static (BitmapSource Source, int Width, int Height) Decode(string path,int maximumEdge=MaximumDecodeEdge)
    {
        if (!LocalMiniPlayerWindow.IsLocalFile(path)) throw new IOException();
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length > 128L * 1024 * 1024) throw new NotSupportedException();
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        int width = decoder.Frames[0].PixelWidth, height = decoder.Frames[0].PixelHeight;
        if (width <= 0 || height <= 0 || width > 100000 || height > 100000 || (long)width * height > 1_000_000_000) throw new NotSupportedException();
        stream.Position = 0;
        var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        if (width >= height) bitmap.DecodePixelWidth = Math.Min(width, maximumEdge);
        else bitmap.DecodePixelHeight = Math.Min(height, maximumEdge);
        bitmap.EndInit(); bitmap.Freeze();
        return (bitmap, width, height);
    }

    private void Zoom(double factor)
    {
        if (!HasImage) return;
        fit = false; scale = Math.Clamp(scale * factor, .01, 8); RefreshScale();
    }

    private void RefreshScale()
    {
        if (!HasImage) return;
        viewport.HorizontalScrollBarVisibility = viewport.VerticalScrollBarVisibility =
            fit ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Auto;
        var dpi = VisualTreeHelper.GetDpi(preview);
        if (fit) scale = FitScale(renderedBounds.Width, renderedBounds.Height,
            Math.Max(1, Math.Floor(viewport.ActualWidth * dpi.DpiScaleX)), Math.Max(1, Math.Floor(viewport.ActualHeight * dpi.DpiScaleY)));
        preview.Width = imageSurface.Width = renderedBounds.Width * scale / dpi.DpiScaleX;
        preview.Height = imageSurface.Height = renderedBounds.Height * scale / dpi.DpiScaleY;
        zoomValue.Text = scale.ToString("P0", Localization.DisplayCulture);
        UpdateCropVisuals();
    }
}

