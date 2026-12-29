using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace MayBi;

// All custom cards consume the same cached measurements as the existing edge
// pins. No card owns a sampler, a timer, a scripting engine or a capture source.
internal sealed class CustomWidgets : IDisposable
{
    private readonly App app;
    private readonly Dictionary<string, CustomWidgetWindow> windows = new(StringComparer.Ordinal);
    private readonly VisibilityCoordinator visibility;
    private bool subscribed, disposed;
    internal IReadOnlyCollection<CustomWidgetWindow> Windows => windows.Values;
    internal CustomWidgets(App app)
    {
        this.app = app; visibility = VisibilityCoordinator.For(app);
        app.SettingsChanged += Reconcile; WallpaperTint.Changed += TintChanged;
        Reconcile();
    }
    internal void Reconcile()
    {
        if (disposed) return;
        var selected = app.Settings.CustomIslandWidgets.Where(c => c.Enabled).ToDictionary(c => c.Id);
        foreach (var id in windows.Keys.Except(selected.Keys).ToArray()) { windows[id].Close(); windows.Remove(id); }
        foreach (var card in selected.Values)
        {
            if (!windows.TryGetValue(card.Id, out var window)){windows[card.Id] = window = new(app, card);window.DemandChanged+=UpdateDemand;}
            window.Configure(card);
        }
        bool wanted = windows.Count > 0;
        if (wanted != subscribed)
        {
            subscribed = wanted;
            if (wanted) { app.Updated += RuntimeUpdated; app.Media.Changed += MediaChanged; visibility.Changed += VisibilityChanged;app.DesktopLibraryVisibilityChanged+=RefreshVisibility;app.Calendar.Changed+=CalendarChanged;if(app.Weather!=null)app.Weather.Changed+=WeatherChanged; if (app.FinderWidgets is {} widgets) widgets.Updated += MetricsChanged; }
            else { app.Updated -= RuntimeUpdated; app.Media.Changed -= MediaChanged; visibility.Changed -= VisibilityChanged;app.DesktopLibraryVisibilityChanged-=RefreshVisibility;app.Calendar.Changed-=CalendarChanged;if(app.Weather!=null)app.Weather.Changed-=WeatherChanged;if (app.FinderWidgets is {} widgets) widgets.Updated -= MetricsChanged; }
        }
        VisibilityChanged(visibility.Current); Update(WidgetFeed.All);
    }
    private void VisibilityChanged(VisibilitySnapshot state)
    {
        foreach (var window in windows.Values) window.Evaluate(state);
        UpdateDemand();
    }
    private void TintChanged(){if(app.Settings.CustomIslandWidgets.Any(card=>card.Enabled&&card.TextColor=="Wallpaper"))Reconcile();}
    private void RefreshVisibility()=>VisibilityChanged(visibility.Current);
    private void UpdateDemand()
    {
        app.FinderWidgets?.RegisterCustomWidgetDemand(CustomWidgetCatalog.Demand(app.Settings.CustomIslandWidgets,
            card => windows.TryGetValue(card.Id, out var window) && window.ContentVisible));
        app.Weather?.SetVisible(this,app.Settings.CustomIslandWidgets.Any(c=>c.Enabled&&c.Blocks.Contains("weather")&&windows.TryGetValue(c.Id,out var w)&&w.ContentVisible));
    }
    // Each source wakes only the cards that show something from it, and only those values are worked out again.
    private void RuntimeUpdated()=>Update(CustomWidgetFeeds.FromRuntime(app.CurrentUpdate));
    private void MediaChanged()=>Update(WidgetFeed.Media);
    private void CalendarChanged()=>Update(WidgetFeed.Calendar);
    private void WeatherChanged()=>Update(WidgetFeed.Weather);
    private void MetricsChanged()=>Update(WidgetFeed.System);
    private void Update(WidgetFeed feed) { if (feed == WidgetFeed.None) return; foreach (var window in windows.Values) if (window.ContentVisible) window.UpdateValues(feed); }
    public void Dispose()
    {
        if (disposed) return; disposed = true;
        app.SettingsChanged -= Reconcile; WallpaperTint.Changed -= TintChanged; app.Updated -= RuntimeUpdated; app.Media.Changed -= MediaChanged; visibility.Changed -= VisibilityChanged;app.DesktopLibraryVisibilityChanged-=RefreshVisibility;app.Calendar.Changed-=CalendarChanged;if(app.Weather!=null){app.Weather.Changed-=WeatherChanged;app.Weather.SetVisible(this,false);}
        if (app.FinderWidgets is {} widgets) { widgets.Updated -= MetricsChanged; widgets.RegisterCustomWidgetDemand(MayFinderEdgeDemand.None); }
        foreach (var window in windows.Values) window.Close(); windows.Clear();
    }
}

internal enum CustomWidgetHiddenReason { None, Disabled, LibraryClosed, LibraryOpen, DesktopOnly, Covered, Game }

internal static class CustomWidgetVisibility
{
    internal static CustomWidgetHiddenReason HiddenReason(CustomWidgetDefinition card, bool library, bool external, bool covered, bool game = false)
    {
        if (!card.Enabled) return CustomWidgetHiddenReason.Disabled;
        if (game) return CustomWidgetHiddenReason.Game;
        if (!WidgetPresentation.DesktopVisible(card.ShowWhen, library, external))
        {
            if (library) return CustomWidgetHiddenReason.LibraryOpen;
            return card.ShowWhen == "Library" ? CustomWidgetHiddenReason.LibraryClosed : CustomWidgetHiddenReason.DesktopOnly;
        }
        return card.AutoHide && covered && !library ? CustomWidgetHiddenReason.Covered : CustomWidgetHiddenReason.None;
    }
}

internal sealed class CustomWidgetWindow : StableWindow
{
    private readonly App app;
    private CustomWidgetDefinition card;
    private readonly SurfaceBorder surface;
    private CustomWidgetCard? view;
    private string signature = "";
    private (string Monitor, double X, double Y)? configuredPosition;
    private bool placed, dragging;
    internal string CardId => card.Id;
    internal bool ContentVisible => IsVisible && view?.Details.Visibility == Visibility.Visible;
    internal event Action? DemandChanged;
    internal CustomWidgetWindow(App app, CustomWidgetDefinition card)
    {
        this.app = app; this.card = card;
        Title = Localization.Text("Custom widget"); WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.Manual; Width = card.Width; SizeToContent = SizeToContent.Height;
        surface = (SurfaceBorder)MayFinderAppearance.Live.Card(new Grid(), 15);
        Content = surface; MayFinderGlass.Attach(this, 15);
        SourceInitialized += (_, _) => { var hwnd = new WindowInteropHelper(this).Handle; Native.SetWindowLong(hwnd, -20, Native.GetWindowLong(hwnd, -20) | 0x80); };
        Loaded += (_, _) => { Place(); MayFinderGlass.Apply(this); MayFinderGlass.Shape(this); };
        MouseEnter+=(_,_)=>UpdateBodyVisibility();MouseLeave+=(_,_)=>UpdateBodyVisibility();IsKeyboardFocusWithinChanged+=(_,_)=>UpdateBodyVisibility();
    }
    internal void Configure(CustomWidgetDefinition definition)
    {
        card = definition;
        var position = (card.Position.Monitor, card.Position.X, card.Position.Y);
        if (configuredPosition != position)
        {
            configuredPosition = position;
            placed = false;
        }
        string next = card.Name + "|" + card.Tint + "|" + card.Width + "|" + string.Join("|", card.Blocks)+$"|{card.HeaderIcon}|{card.MetricFill}|{card.AnimateFill}|{card.ClickAction}|{card.Compact}|{card.Style}|{card.Presentation}|{card.ShowWhen}|{card.ShowLabels}|{card.Background}|{card.TextColor}";
        bool look=card.Background.Length>0;
        if(look)next+=$"|{Accessibility.HighContrast}|{Motion.SimplifyEffects}|{WidgetLook.Ink(card.TextColor)}";
        // Compact tiles preserve their palette subtree. Rebuild that subtree
        // when the effective system/app appearance changes, even if its data did not.
        if(WidgetPresentation.CustomStyle(card.Style)!="Standard")
            next+=$"|{MayFinderAppearance.EffectiveStyle}|{Accessibility.HighContrast}|{Motion.SimplifyEffects}|{app.Settings.GlassOpacity}|{GlassTransparency.PaletteKey(app.Settings)}";
        if (next != signature)
        {
            signature = next; Width = card.Width; Build(); placed = false;
        }
        if (look) WidgetLook.Paint(surface, card.Background, card.Tint);
        else
        {
            WidgetLook.PaintTheme(surface, 15);
            if (view != null) MayFinderAppearance.Apply(view.Body);
        }
        MayFinderGlass.Radius(this, look ? WidgetLook.Radius : 15);
        MayFinderGlass.Style(this, look ? WidgetLook.Backdrop(card.Background) : null);
        MayFinderGlass.Apply(this); UpdateBodyVisibility(); UpdateValues();
        if (IsVisible && !placed && !dragging) Place();
    }
    private void UpdateBodyVisibility()
    {
        if (view == null) return;
        bool shown = WidgetPresentation.BodyVisible(card.ShowWhen, IsMouseOver || IsKeyboardFocusWithin || dragging);
        if ((view.Details.Visibility == Visibility.Visible) == shown) return;
        view.ShowDetails(shown);
        if (shown) UpdateValues();
        DemandChanged?.Invoke();
    }
    private void Build()
    {
        if (surface.ContextMenu is {} previous) previous.IsOpen=false;
        view = new CustomWidgetCard(card, MayFinderAppearance.Live,
            close: () => { card.Enabled = false; app.ChangeSettings(); },
            open: () => app.OpenStartFeature(card.ClickAction),
            quick: () => app.OpenStartFeature(QuickAccessCatalog.PageId),
            drag: (_, e) =>
            {
                if (e.ButtonState != MouseButtonState.Pressed) return;
                dragging = true;
                try { DragMove(); }
                catch (InvalidOperationException) { }
                finally { dragging = false; SavePosition(); }
                e.Handled = true;
            },
            media: () => (app.Media.Artwork, app.Media.Playing),
            command: verb =>
            {
                if(verb=="tasks-open")app.OpenStartFeature("tasks");
                else if(verb.StartsWith("brightness:",StringComparison.Ordinal)){if(!app.DiagnosticMode && int.TryParse(verb[11..],out int percent))DisplayBrightness.Set(percent);}
                else if(verb.StartsWith("task:",StringComparison.Ordinal)){app.Productivity.CompleteTask(verb[5..]);UpdateValues();}
                else _ = app.Media.Command(verb);
            });
        surface.Child = view.Body;
        var menu=new ContextMenu{Background=MayFinderAppearance.Surface,Foreground=MayFinderAppearance.Ink};
        UI.LocalizedName(menu,"Custom widget");
        void choices(string caption,string glyph,string[] ids,string current,Action<string> change,Func<string,string>? display=null)
        {
            string Caption(string id)=>(display??WidgetPresentation.ChoiceCaption)(id);
            var parent=new MenuItem{Header=WidgetMenuVisuals.Header(caption,Localization.Text(Caption(current))),Icon=Icons.Create(glyph,14,MayFinderAppearance.Ink)};
            UI.LocalizedName(parent,caption);
            var examples=new List<(MenuItem Item,string Id,string Label,string? Detail)>();
            foreach(var id in ids)
            {
                var selected=id;string label=Caption(id);
                string? detail=caption=="Widget size"?Localization.Format("{0} DIP",WidgetPresentation.DesktopWidth(id)):null;
                var item=new MenuItem
                {
                    Header=WidgetMenuVisuals.Header(label,detail),
                    Icon=WidgetMenuVisuals.Icon(caption,id),Tag=WidgetMenuVisuals.IllustratedTag,IsCheckable=true,IsChecked=id==current
                };
                UI.LocalizedName(item,label);examples.Add((item,id,label,detail));
                item.Click+=(_,_)=>{change(selected);app.ChangeSettings();};parent.Items.Add(item);
            }
            bool previewsReady=false;
            parent.SubmenuOpened+=(_,_)=>
            {
                if(previewsReady)return;previewsReady=true;
                foreach(var example in examples)
                    example.Item.Header=WidgetMenuVisuals.Header(example.Label,example.Detail,WidgetMenuVisuals.CustomPreview(app.Settings,card,caption,example.Id));
            };
            menu.Items.Add(parent);
        }
        choices("Widget style","widget-builder",WidgetPresentation.CustomStyles,card.Style,id=>card.Style=id,WidgetPresentation.CustomStyleCaption);
        choices("Widget size","screen",WidgetPresentation.Sizes,card.Width<=180?"Mini":card.Width>=300?"Wide":"Standard",id=>{card.Width=WidgetPresentation.DesktopWidth(id);card.Compact=id=="Mini";});
        choices("Meter style","widget-meter",WidgetPresentation.Meters,card.MetricFill?card.Presentation:"Numbers",id=>{card.Presentation=id;card.MetricFill=id!="Numbers";});
        choices("Widget visibility","eye",WidgetPresentation.DesktopModes,card.ShowWhen,id=>card.ShowWhen=id);
        var labels=new MenuItem
        {
            Header=WidgetMenuVisuals.Header("Show widget labels",Localization.Text(card.ShowLabels?"On":"Off")),
            Icon=WidgetMenuVisuals.Icon("Show widget labels",card.ShowLabels?"On":"Off"),Tag=WidgetMenuVisuals.IllustratedTag,IsCheckable=true,IsChecked=card.ShowLabels
        };
        UI.LocalizedName(labels,"Show widget labels");
        labels.Click+=(_,_)=>{card.ShowLabels=labels.IsChecked;app.ChangeSettings();};menu.Items.Add(labels);
        choices("Widget tint","widget-tint",CustomWidgetCatalog.Tints,card.Tint,id=>card.Tint=id,id=>id);
        WidgetMenuDismissal.Attach(app,surface,menu);
        surface.ContextMenu=menu;
    }
    internal void UpdateValues()=>UpdateValues(WidgetFeed.All);
    internal void UpdateValues(WidgetFeed feed)
    {
        if (feed != WidgetFeed.All && (feed & CustomWidgetFeeds.Of(card.Blocks)) == 0) return;
        Func<string,bool>? include = feed == WidgetFeed.All ? null : id => (CustomWidgetFeeds.Of(id) & feed) != 0;
        view?.UpdateValues(id => DisplayValue(app, id), id => MetricValue(app, id), card.AnimateFill && Motion.Enabled && !Motion.SimplifyEffects, include);
    }
    internal static double? MetricValue(App app,string id)
    {
        var sample=app.FinderWidgets?.EdgeMetrics;
        return id switch{"cpu"=>sample?.CpuPercent,"ram"=>sample?.RamPercent,"gpu"=>sample?.GpuPercent,"disk"=>sample?.DiskPercent,"disk-activity"=>app.FinderWidgets?.DiskActivitySummary.Active,"battery"=>Battery(),_=>null};
    }
    internal static string DisplayValue(App app, string id)
    {
        var sample = app.FinderWidgets?.EdgeMetrics;
        return id switch
        {
            "clock" => DateTime.Now.ToString(app.Settings.Clock24Hour ? "HH:mm" : "h:mm tt"),
            "cpu" => Percent(sample?.CpuPercent), "ram" => Percent(sample?.RamPercent), "gpu" => Percent(sample?.GpuPercent),
            "disk" => Percent(sample?.DiskPercent), "disk-activity"=>Percent(app.FinderWidgets?.DiskActivitySummary.Active), "network" => $"↓ {Rate(sample?.Download)}", "upload"=>$"↑ {Rate(sample?.Upload)}",
            "focus" => EventCountdownText.Format(app.Session.Focus.Remaining(DateTimeOffset.UtcNow)),
            "bigdate"=>BigDate(DateTime.Now,app.Settings.Clock24Hour),
            "music"=>app.Media.Title+"\n"+app.Media.Artist,
            "tasks"=>CustomWidgetCard.TaskLines(app.Productivity.Tasks),
            "brightness"=>app.DiagnosticMode?"60":DisplayBrightness.Value(),
            "clock-card"=>ClockCard(DateTime.Now,app.Settings.Clock24Hour),"weather-card"=>WeatherCard(app),
            "date"=>DateTime.Today.ToString("ddd, d MMM"),"battery"=>Percent(Battery()),
            "uptime"=>Uptime(),"event"=>NextEvent(app),"calendar-count"=>app.Calendar.Events.Count(e=>e.End>DateTimeOffset.Now).ToString(),
            "weather"=>app.Weather?.Saved(app.Settings) is {} weather?$"{weather.Temperature:0}°":Localization.Text("No data"),_ => "—"
        };
    }
    internal static double? Battery()
    {
        var power=Forms.SystemInformation.PowerStatus;
        return power.BatteryChargeStatus.HasFlag(Forms.BatteryChargeStatus.NoSystemBattery)||power.BatteryChargeStatus==Forms.BatteryChargeStatus.Unknown?null:Math.Clamp(power.BatteryLifePercent*100d,0,100);
    }
    // Lines for the cards with a background of their own: time and date; temperature, city, weather code and daylight.
    internal static string ClockCard(DateTime now,bool clock24)=>now.ToString(clock24?"HH:mm":"h:mm",Localization.DisplayCulture)+"\n"+now.ToString("dddd, d MMMM",Localization.DisplayCulture);
    private static string WeatherCard(App app)=>app.Weather?.Saved(app.Settings) is {} weather
        ?$"{weather.Temperature:0}°\n{City(app.Settings)}\n{weather.Code}\n{(weather.Day?1:0)}":"—\n"+City(app.Settings)+"\n\n1";
    internal static string City(Settings settings)=>settings.WeatherCity.Split(',')[0].Trim() is {Length:>0} city?city:Localization.Text("Weather");
    internal static string BigDate(DateTime now,bool clock24)=>now.ToString("dddd",Localization.DisplayCulture)+"\n"+
        now.ToString("d MMMM yyyy",Localization.DisplayCulture)+"\n"+now.ToString(clock24?"HH:mm":"h:mm tt",Localization.DisplayCulture);
    private static string Uptime()=>FormatUptime(TimeSpan.FromMilliseconds(Math.Max(0,Environment.TickCount64)));
    internal static string FormatUptime(TimeSpan value)=>Localization.Format("{0} d {1} h {2} min",(int)value.TotalDays,value.Hours,value.Minutes);
    private static string NextEvent(App app)
    {var entry=app.Calendar.Events.Where(e=>e.End>DateTimeOffset.Now).OrderBy(e=>e.Start).FirstOrDefault();return entry==null?Localization.Text("No upcoming events."):FormatEvent(entry.Start.LocalDateTime,entry.Title);}
    internal static string FormatEvent(DateTime date,string title)=>date.ToString("g",Localization.DisplayCulture)+" · "+title;
    internal static string Percent(double? value) => value.HasValue ? $"{value.Value:0}%" : "—";
    internal static string Rate(double? value) => value is not double speed ? "—" : speed >= 1048576 ? $"{speed / 1048576:0.#} {Localization.Text("MB/s")}" : speed >= 1024 ? $"{speed / 1024:0.#} {Localization.Text("KB/s")}" : $"{speed:0} {Localization.Text("B/s")}";
    internal static Forms.Screen Target(Settings settings, CustomWidgetDefinition card)
        => Forms.Screen.AllScreens.FirstOrDefault(screen => screen.DeviceName == card.Position.Monitor) ?? Native.ChooseScreen(settings);
    private void Place()
    {
        if (dragging) return;
        var screen = Target(app.Settings, card); double scale = Native.Scale(screen); var work = screen.WorkingArea;
        var bounds = MayFinderMonitoringPlacement.Restore(new(work.X, work.Y, work.Width, work.Height), scale, new(Width, Math.Max(40, ActualHeight > 0 ? ActualHeight : 40 + card.Blocks.Count * 30)), card.Position);
        if (bounds.IsEmpty) return;
        var hwnd = new WindowInteropHelper(this).EnsureHandle(); Native.SetWindowPos(hwnd, new IntPtr(-1), (int)Math.Round(bounds.X), (int)Math.Round(bounds.Y), (int)Math.Round(bounds.Width), (int)Math.Round(bounds.Height), 0x10); placed = true;
        MayFinderGlass.Shape(this);
    }
    private void SavePosition()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (!Native.GetWindowRect(hwnd, out var p)) return;
        var screen = Forms.Screen.FromHandle(hwnd); double scale = Native.Scale(screen); var work = screen.WorkingArea; Rect area = new(work.X, work.Y, work.Width, work.Height);
        var bounds = MayFinderMonitoringPlacement.ClampAndSnap(area, scale, new(ActualWidth, ActualHeight), new(p.Left, p.Top), app.Settings.MayFinderMonitoringSnapToGrid, app.Settings.MayFinderMonitoringGridSize);
        if (bounds.IsEmpty) return;
        card.Position = MayFinderMonitoringPlacement.Save(screen.DeviceName, area, bounds); placed = false; app.ChangeSettings(); Place();
    }
    internal void Evaluate(VisibilitySnapshot state)
    {
        if (dragging) return;
        var screen = Target(app.Settings, card);
        bool library = app.DesktopLibraryVisible;
        bool external = state.Eligible && state.Monitor == screen.DeviceName;
        bool covered = card.AutoHide && !library && state.Covers(screen, app.Settings.HideFullscreen, app.Settings.HideMaximized);
        bool hide = CustomWidgetVisibility.HiddenReason(card, library, external, covered, state.GameOn(screen)) != CustomWidgetHiddenReason.None;
        if (hide) { if (IsVisible) Hide(); }
        else if (!IsVisible)
        {
            // Nothing is read for a hidden card, so what changed meanwhile is read now, before it is seen.
            if (view?.Details.Visibility == Visibility.Visible) UpdateValues();
            Show(); Place();
        }
    }
}

[Flags]
internal enum WidgetFeed{None=0,Clock=1,System=2,Countdown=4,Media=8,Productivity=16,Calendar=32,Weather=64,All=127}

// Which updates a desktop widget value depends on. An unknown value listens to everything.
internal static class CustomWidgetFeeds
{
    internal static WidgetFeed Of(string id)=>id switch
    {
        "clock" or "bigdate" or "date" or "uptime"=>WidgetFeed.Clock,
        "cpu" or "ram" or "gpu" or "disk" or "disk-activity" or "network" or "upload" or "battery" or "brightness"=>WidgetFeed.System|WidgetFeed.Clock,
        "focus"=>WidgetFeed.Countdown|WidgetFeed.Clock,
        "music"=>WidgetFeed.Media,
        "tasks"=>WidgetFeed.Productivity,
        "event" or "calendar-count"=>WidgetFeed.Calendar|WidgetFeed.Clock,
        "weather"=>WidgetFeed.Weather,
        _=>WidgetFeed.All
    };
    internal static WidgetFeed Of(IEnumerable<string> ids){var feed=WidgetFeed.None;foreach(string id in ids)feed|=Of(id);return feed;}
    internal static WidgetFeed FromRuntime(RuntimeChange change)
    {
        if((change&RuntimeChange.Settings)!=0)return WidgetFeed.All;
        var feed=WidgetFeed.None;
        if((change&RuntimeChange.Clock)!=0)feed|=WidgetFeed.Clock;
        if((change&RuntimeChange.System)!=0)feed|=WidgetFeed.System;
        if((change&RuntimeChange.Countdown)!=0)feed|=WidgetFeed.Countdown;
        if((change&RuntimeChange.Media)!=0)feed|=WidgetFeed.Media;
        if((change&RuntimeChange.Productivity)!=0)feed|=WidgetFeed.Productivity;
        if((change&RuntimeChange.Calendar)!=0)feed|=WidgetFeed.Calendar;
        return feed;
    }
}
