using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace MayBi;

// "Share your setup by link": a sheet over All presets that turns a preset into a link and
// a QR code, and a second sheet that shows a link someone sent before anything is changed.
public sealed partial class SettingsWindow
{
    private Grid? presetsSheetHost;

    private Grid PresetsSheetHost()
    {
        presetsSheetHost??=new Grid{Visibility=Visibility.Collapsed};
        Panel.SetZIndex(presetsSheetHost,10);
        return presetsSheetHost;
    }

    private bool PresetSheetOpen=>presetsSheetHost?.Visibility==Visibility.Visible;

    private void ClosePresetSheet()
    {
        if(presetsSheetHost is not {Visibility:Visibility.Visible} host)return;
        Motion.Fade(host,0,140,completed:()=>{host.Visibility=Visibility.Collapsed;host.Children.Clear();host.Opacity=1;});
    }

    // A dimmed backdrop and one raised card, entering like the rest of Settings.
    private void ShowPresetSheet(UIElement content,string name,FrameworkElement? focus=null)
    {
        var host=PresetsSheetHost();
        host.Children.Clear();
        var backdrop=new Border{Background=SettingsTheme.Void,Opacity=Accessibility.HighContrast?1:.76};
        backdrop.MouseLeftButtonDown+=(_,e)=>{ClosePresetSheet();e.Handled=true;};
        // The card fits the window; a long card scrolls inside itself.
        var scroller=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        var card=new Border{Child=scroller,MaxWidth=780,Margin=new(20),Padding=new(18,14,18,12),CornerRadius=new(18),BorderThickness=new(1),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Background=SettingsTheme.FloatingSurface,BorderBrush=SettingsTheme.Line};
        card.Resources.MergedDictionaries.Add(SettingsTheme.ChromeResources());
        TextElement.SetFontFamily(card,SettingsTheme.Body);
        TextElement.SetForeground(card,SettingsTheme.Bone);
        if(!Accessibility.HighContrast&&!Motion.SimplifyEffects&&SettingsTheme.Void is SolidColorBrush shadow)
            card.Effect=new DropShadowEffect{BlurRadius=32,ShadowDepth=8,Direction=270,Opacity=.42,Color=shadow.Color};
        AutomationProperties.SetName(card,Localization.Text(name));AutomationProperties.SetAutomationId(card,"preset-sheet");
        host.Children.Add(backdrop);host.Children.Add(card);
        host.Visibility=Visibility.Visible;
        host.Opacity=0;Motion.Fade(host,1,180);
        // The card rises a little and settles, with the same easing as the rest of Settings.
        if(Motion.Enabled)
        {
            var scale=new ScaleTransform(.965,.965);var move=new TranslateTransform(0,16);
            card.RenderTransformOrigin=new(.5,.5);card.RenderTransform=new TransformGroup{Children={scale,move}};
            Motion.To(scale,ScaleTransform.ScaleXProperty,1,320);Motion.To(scale,ScaleTransform.ScaleYProperty,1,320);Motion.To(move,TranslateTransform.YProperty,0,320);
        }
        Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{FrameworkElement target=focus??card;target.Focusable=true;target.Focus();Keyboard.Focus(target);}));
    }

    private static FrameworkElement SheetHeader(string icon,string title,string subtitle,Action close)
    {
        var badge=new Border{Width=38,Height=38,CornerRadius=new(10),Margin=new(0,0,12,0),VerticalAlignment=VerticalAlignment.Top,
            Background=SettingsTheme.NeutralAccent,Child=Icons.Create(icon,19,SettingsTheme.NeutralAccentInk)};
        ((FrameworkElement)badge.Child).HorizontalAlignment=HorizontalAlignment.Center;((FrameworkElement)badge.Child).VerticalAlignment=VerticalAlignment.Center;
        var heading=SettingsDialogChrome.Title(title);
        var caption=UI.Text(subtitle,12,SettingsTheme.Quiet);caption.Margin=new(0,3,0,0);
        var closeButton=Icons.Button("x",Localization.Text("Close"),close,false,30);closeButton.VerticalAlignment=VerticalAlignment.Top;
        closeButton.Content=Icons.Create("x",16,SettingsTheme.Bone);
        closeButton.Tag=new CornerRadius(10);
        DockPanel.SetDock(badge,Dock.Left);DockPanel.SetDock(closeButton,Dock.Right);
        return new DockPanel{Margin=new(0,0,0,20),LastChildFill=true,Children={badge,closeButton,new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={heading,caption}}}};
    }

    // A preset on the same little desktop the preset cards use, only larger.
    private FrameworkElement SetupPicture(Settings stored,double width,double height)
    {
        if(Accessibility.HighContrast)
            return new Border{Width=width,Height=height,CornerRadius=new(16),BorderThickness=new(1),BorderBrush=SettingsTheme.Line,
                Child=new TextBlock{Text=Localization.Text("Preview"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
        var desk=new StudioDesktop(false,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter,new Size(width,height));
        desk.Paint(stored);
        var frame=new Border{Width=width,Height=height,CornerRadius=new(16),ClipToBounds=true,Child=desk,BorderThickness=new(1),BorderBrush=SettingsTheme.Line};
        frame.SizeChanged+=(_,_)=>frame.Clip=new RectangleGeometry(new Rect(frame.RenderSize),16,16);
        return frame;
    }

    private static Border Chip(string text,string? icon=null,bool quiet=false)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        var ink=quiet?SettingsTheme.Quiet:SettingsTheme.Bone;
        if(icon!=null){var glyph=Icons.Create(icon,11,quiet?SettingsTheme.Quiet:SettingsTheme.NeutralAccent);glyph.Margin=new(0,0,6,0);glyph.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(glyph);}
        var label=UI.Text(text,11,ink);label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;label.MaxWidth=300;row.Children.Add(label);
        return new Border{CornerRadius=new(10),Padding=new(9,4,10,5),Margin=new(0,0,6,6),Child=row,
            Background=quiet?SettingsTheme.Card:SettingsTheme.CardRaised,BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft};
    }

    // What a friend gets, in the same words as the preset cards.
    private static IEnumerable<Border> SharedParts(Settings settings)
    {
        yield return Chip(Localization.Text("Look & colors"),"check");
        yield return Chip(Localization.Text("Island"),"check");
        yield return Chip(Localization.Text("MayDock"),"check");
        if(settings.DesktopEffect is {Length:>0} effect && effect!="None")yield return Chip(Localization.Text("Effects"),"check");
        if(SettingsPresetFile.CurrentWallpaper(settings) is {} wallpaper)
            yield return Chip(Localization.Format("Wallpaper from Workshop: {0}",wallpaper.Name.Length>0?wallpaper.Name:"#"+wallpaper.WorkshopId),"image");
        else if(settings.WallpaperEnabled)yield return Chip(Localization.Text("Your wallpaper file stays with you"),"lock",true);
    }

    private void ShowShareSheet(SettingsPreset preset)
    {
        if(SettingsPresetPolicy.Read(SettingsPresetPolicy.Snapshot(preset,Draft)) is not {} stored)return;
        string link=SetupShareLink.Create(preset.Name,stored);
        var body=new StackPanel();
        body.Children.Add(SheetHeader("share",Localization.Text("Share your setup"),Localization.Format("\"{0}\" by link, QR code or file",preset.Name),ClosePresetSheet));

        var parts=new WrapPanel{Margin=new(0,14,0,0),MaxWidth=380};
        foreach(var chip in SharedParts(stored))parts.Children.Add(chip);
        var left=new StackPanel{Children={SetupPicture(stored,380,214),parts}};

        // The QR code stays black on white whatever the theme, so any camera reads it.
        FrameworkElement qr;
        try
        {
            var image=new Image{Source=CaptureQr.Create(link,6),Width=172,Height=172};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
            AutomationProperties.SetName(image,Localization.Text("QR code with the setup link"));
            var tile=new Border{Background=SettingsTheme.CardRaised,CornerRadius=new(16),Padding=new(12),Child=image,HorizontalAlignment=HorizontalAlignment.Left};
            var hint=UI.Caption("A friend can scan it with MayBi: take a screenshot, then Read QR.",11,SettingsTheme.Quiet);
            hint.Width=196;hint.Margin=new(2,10,0,0);
            qr=new StackPanel{Children={tile,hint}};
        }
        catch(ArgumentException)
        {
            var note=UI.Caption("This setup is too detailed for a QR code. The link and the file still work.",11.5,SettingsTheme.Quiet);
            note.Width=196;qr=new Border{Width=196,Height=196,CornerRadius=new(18),BorderThickness=new(1),BorderBrush=SettingsTheme.Line,Padding=new(16),Child=note};
        }
        qr.Margin=new(24,0,0,0);
        var columns=new WrapPanel{Children={left,qr}};
        body.Children.Add(columns);

        // The link, with one clear action.
        var linkText=UI.Text(link,12,SettingsTheme.Quiet);linkText.FontFamily=SettingsTheme.Mono;linkText.TextWrapping=TextWrapping.NoWrap;linkText.TextTrimming=TextTrimming.CharacterEllipsis;
        linkText.VerticalAlignment=VerticalAlignment.Center;AutomationProperties.SetName(linkText,Localization.Text("Setup link"));
        var glyph=Icons.Create("link",15,SettingsTheme.NeutralAccent);glyph.Margin=new(2,0,10,0);glyph.VerticalAlignment=VerticalAlignment.Center;
        Button? copy=null;
        DispatcherTimer? revert=null;
        copy=SettingsDialogChrome.ActionButton("Copy link",()=>
        {
            if(app.DiagnosticMode)return;
            try{Clipboard.SetText(link);}
            catch(Exception ex) when(ex is System.Runtime.InteropServices.ExternalException){app.Store.Log(ex);return;}
            copy!.Content=CopyContent("check","Copied");
            revert?.Stop();revert=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2.2)};
            revert.Tick+=(_,_)=>{revert!.Stop();copy!.Content=CopyContent("copy","Copy link");};revert.Start();
        },true);
        copy.Content=CopyContent("copy","Copy link");copy.MinWidth=150;
        DockPanel.SetDock(glyph,Dock.Left);DockPanel.SetDock(copy,Dock.Right);
        var linkField=new Border{Margin=new(0,16,0,0),Padding=new(12,4,4,4),CornerRadius=new(14),BorderThickness=new(1),BorderBrush=SettingsTheme.Line,
            Background=SettingsTheme.Card,
            Child=new DockPanel{Children={glyph,copy,linkText}}};
        body.Children.Add(linkField);

        var privacy=UI.Caption("Only the look travels: colours, island, MayDock and effects. Your files, dock apps, folders and accounts stay on this PC.",11.5,SettingsTheme.Quiet);
        privacy.TextWrapping=TextWrapping.Wrap;privacy.VerticalAlignment=VerticalAlignment.Center;
        var file=SettingsDialogChrome.ActionButton("Save as file",()=>{ClosePresetSheet();SavePresetFile(preset);});
        file.Margin=new(16,0,0,0);file.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(file,Dock.Right);
        body.Children.Add(SheetFooter(new DockPanel{Children={file,privacy}}));
        ShowPresetSheet(body,"Share your setup",copy);
    }

    private static Border SheetFooter(UIElement content)
    {
        var footer=SettingsDialogChrome.Footer(content);
        footer.Margin=new(0,16,0,0);
        footer.Padding=new(0,10,0,0);
        return footer;
    }

    private static FrameworkElement CopyContent(string icon,string english)
    {
        var glyph=Icons.Create(icon,14,SettingsTheme.NeutralAccentInk);glyph.Margin=new(0,0,8,0);glyph.VerticalAlignment=VerticalAlignment.Center;
        var label=new TextBlock{Text=Localization.Text(english),FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
        var row=new StackPanel{Orientation=Orientation.Horizontal,Children={glyph,label}};
        Motion.Enter(row,4);
        return row;
    }

    // A link someone sent: decoded and checked like a preset file, then shown. Nothing changes
    // until the person chooses Try it (into the draft, where Apply or Cancel still decide).
    internal void OpenIncomingSetup(string text)
    {
        OpenPresets();
        if(!SetupShareLink.TryDecode(text,out var json)||!SettingsPresetFile.TryRead(json,Draft,out var setup)||SettingsPresetPolicy.Read(setup.Snapshot) is not {} stored)
        {
            var failed=new StackPanel{MaxWidth=520};
            failed.Children.Add(SheetHeader("link",Localization.Text("This link didn't open"),Localization.Text("Nothing was changed."),ClosePresetSheet));
            var why=UI.Caption("It may be cut off or not made in MayBi. Ask for the link again, or for the preset file.",13,SettingsTheme.Bone);
            why.TextWrapping=TextWrapping.Wrap;failed.Children.Add(why);
            var ok=SettingsDialogChrome.ActionButton("Close",ClosePresetSheet,true);
            ok.HorizontalAlignment=HorizontalAlignment.Right;
            failed.Children.Add(SheetFooter(ok));
            ShowPresetSheet(failed,"This link didn't open",ok);
            return;
        }
        var incoming=new SettingsPreset{Name=setup.Name,Saved=DateTime.UtcNow,Snapshot=setup.Snapshot,Shared=json};
        var body=new StackPanel();
        body.Children.Add(SheetHeader("sparkles",setup.Name,Localization.Text("Someone shared a MayBi setup with you"),ClosePresetSheet));

        var changes=SettingsPresetPolicy.Changes(stored,Draft);
        var details=new StackPanel{Width=290,Margin=new(24,0,0,0)};
        var title=UI.Caption("What changes",14,SettingsTheme.Bone);title.FontWeight=FontWeights.Bold;details.Children.Add(title);
        var count=changes.Count==0?UI.Caption("Same as your current settings",11.5,SettingsTheme.Quiet)
            :UI.Text(Localization.Format("Changes: {0}",SettingsPresetPolicy.ChangeCount(stored,Draft)),11.5,SettingsTheme.Quiet);
        count.Margin=new(0,4,0,10);details.Children.Add(count);
        var areas=new WrapPanel();
        foreach(var area in changes)areas.Children.Add(Chip(Localization.Text(area)));
        details.Children.Add(areas);

        if(setup.Wallpaper is {} wallpaper)
        {
            string label=wallpaper.Name.Length>0?wallpaper.Name:"#"+wallpaper.WorkshopId;
            var row=new StackPanel{Margin=new(0,14,0,0)};
            var head=UI.Caption("Wallpaper",14,SettingsTheme.Bone);head.FontWeight=FontWeights.Bold;row.Children.Add(head);
            var line=UI.Text(setup.WallpaperApplied?Localization.Format("\"{0}\" from your library goes on your screens.",label)
                :setup.WallpaperFound?Localization.Format("\"{0}\" is in your library. Choose it in Wallpapers.",label)
                :Localization.Format("\"{0}\" from Steam Workshop. Subscribe to it, then open this link again.",label),11.5,SettingsTheme.Quiet);
            line.Margin=new(0,4,0,8);row.Children.Add(line);
            if(!setup.WallpaperFound)
            {
                var open=SettingsDialogChrome.ActionButton("Open in Steam Workshop",()=>
                {
                    if(app.DiagnosticMode)return;
                    try{Process.Start(new ProcessStartInfo(SteamWorkshopAcquisition.ItemWebUri(wallpaper.WorkshopId).AbsoluteUri){UseShellExecute=true});}
                    catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or ArgumentException or InvalidOperationException){app.Store.Log(ex);}
                });
                open.HorizontalAlignment=HorizontalAlignment.Left;row.Children.Add(open);
            }
            details.Children.Add(row);
        }

        var safe=new DockPanel{Margin=new(0,16,0,0)};
        var shield=Icons.Create("lock",12,SettingsTheme.Quiet);shield.Margin=new(0,2,8,0);shield.VerticalAlignment=VerticalAlignment.Top;DockPanel.SetDock(shield,Dock.Left);
        var safeText=UI.Caption("A link only changes how MayBi looks. It runs nothing, downloads nothing, and Cancel or Back to before returns your settings.",11,SettingsTheme.Quiet);
        safeText.TextWrapping=TextWrapping.Wrap;safe.Children.Add(shield);safe.Children.Add(safeText);
        details.Children.Add(safe);

        body.Children.Add(new WrapPanel{Children={SetupPicture(stored,380,214),details}});

        var notice=UI.Caption("",11.5,SettingsTheme.Quiet);notice.VerticalAlignment=VerticalAlignment.Center;
        var tryIt=SettingsDialogChrome.ActionButton("Try it",()=>{ClosePresetSheet();ClosePresets();ApplySettingsPreset(incoming);},true);
        AutomationProperties.SetHelpText(tryIt,Localization.Text("Puts the setup into your settings draft. Apply keeps it, Cancel returns your settings."));
        var keep=SettingsDialogChrome.ActionButton("Save to presets",()=>
        {
            var fresh=LoadPresets();
            if(fresh.Presets.Count>=SettingsPresetPolicy.Limit){notice.Text=Localization.Text("You can save up to 24 presets.");return;}
            string unique=UniquePresetName(fresh,setup.Name);
            fresh.Presets.Insert(0,new SettingsPreset{Name=unique,Saved=DateTime.UtcNow,Snapshot=setup.Snapshot,Shared=json});
            StorePresets(fresh);ClosePresetSheet();OpenPresets(notice:Localization.Format("Added \"{0}\". Click it to try it.",unique));
        });
        var later=SettingsDialogChrome.ActionButton("Not now",ClosePresetSheet);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Children={later,keep,tryIt}};
        body.Children.Add(SheetFooter(new StackPanel{Children={notice,actions}}));
        ShowPresetSheet(body,"Shared setup",tryIt);
    }

    private static string UniquePresetName(SettingsPresetLibrary library,string name)
    {
        string unique=name;
        for(int n=2;library.Presets.Any(p=>p.Name.Equals(unique,StringComparison.CurrentCultureIgnoreCase));n++)
            unique=name[..Math.Min(name.Length,43)]+" ("+n+")";
        return unique;
    }

    // The clipboard or a dropped message may hold a link among other words.
    private void PasteSetupLink(TextBlock status)
    {
        string? text=null;
        try{if(Clipboard.ContainsText())text=Clipboard.GetText();}
        catch(Exception ex) when(ex is System.Runtime.InteropServices.ExternalException){app.Store.Log(ex);}
        if(SetupShareLink.TryExtract(text,out var link))OpenIncomingSetup(link);
        else status.Text=Localization.Text("Copy a MayBi setup link first, then press Paste link again.");
    }
}
