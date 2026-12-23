using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// Safe data for the real island's WPF presentations. This presenter has no
// application or HWND dependency, and never calls a widget's runtime command.
internal sealed class IslandProfilePreview(Settings settings,bool sampleActivity,bool assistantEnabled=true,bool islandCharacter=true,Brush? sampleArtwork=null)
{
    private static readonly DateTime sampleTime=new(2026,11,30,12,30,0);
    private static readonly FontFamily islandFont=new("Segoe UI Variable Text, Segoe UI");
    private static readonly Action noCommand=()=>{};
    internal bool PlayLyrics {get;init;}
    private readonly WidgetSetting[] widgets=IslandPanelPresentation.Widgets(settings).ToArray();
    internal string[] HoverPages=>HoverPagePolicy.Pages(settings);
    internal string[] PanelPages=>IslandPanelPresentation.Pages(widgets);
    internal FrameworkElement? SelectedClassicCard {get;private set;}
    private bool Enabled(string id)=>widgets.Any(widget=>widget.Id==id);
    private string Clock(bool seconds=false)=>sampleTime.ToString(settings.Clock24Hour?(seconds&&settings.ClockSeconds?"HH:mm:ss":"HH:mm"):(seconds&&settings.ClockSeconds?"h:mm:ss tt":"h:mm tt"),Localization.DisplayCulture);
    private Brush Artwork=>Accessibility.HighContrast?SystemColors.ControlBrush:sampleArtwork??new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill};
    private bool HasSampleMedia=>sampleActivity&&Enabled("media");

    internal static void ApplySurface(IslandSurface surface,Settings s,bool closed,string edge,string? style=null)
    {
        bool simplify=MonitoringPolicy.SimplifyEffects(s);
        surface.GlassStyle=s.GlassStyle&&!simplify;
        surface.Radius=s.Radius;
        surface.Notch=s.Preset=="Mac"&&edge=="Top";
        surface.GlassStrength=s.GlassStrength;
        bool custom=IslandPalette.CustomColors(s);
        Brush paint=Accessibility.HighContrast?SystemColors.WindowBrush:custom?IslandPalette.Fill(s,closed):
            s.MayFinderStyle=="Glass"?SurfaceMaterial.GlassIsland:MayFinderAppearance.For(s).Surface;
        paint=ModeContrastMaterial.Apply(s,paint);
        surface.Fill=custom?paint:GlassTransparency.Apply(paint,s,.35);
        // A style card may ask for another style than the draft's own.
        surface.Skin=Accessibility.HighContrast?IslandSkins.Classic:IslandSkins.Normalize(style??IslandSkins.Of(s));
        surface.SkinAccent=ThemePalette.AccentBrush(ThemeSurface.Island,s);
        if(surface.Skin!=IslandSkins.Classic)surface.Fill=IslandSkins.Base(surface.Skin);
    }

    internal void Scope(FrameworkElement root,bool closed)
    {
        TextElement.SetFontFamily(root,islandFont);
        TextElement.SetFontSize(root,13);
        TextOptions.SetTextFormattingMode(root,TextFormattingMode.Display);
        Tone tone=IslandSkins.Active(settings)?Tone.Dark:IslandPalette.CustomColors(settings)?IslandPalette.ToneFor(closed?IslandPalette.Collapsed(settings):settings.Background):
            MayFinderAppearance.For(settings).Light?Tone.Light:Tone.Dark;
        ThemeInk.SetTone(root,tone);
        Brush Color(string value)=>tone==Tone.Light?ThemeInk.Remap(UI.Brush(value),ThemeInk.Role.Surface):UI.Brush(value);
        if(Accessibility.HighContrast)return;
        foreach(var (key,value) in new[]{("ControlFill",settings.ControlFill),("ControlBorder",settings.ControlBorder),("SelectionFill",settings.SelectionFill)})
            root.Resources[key]=Color(value);
        root.Resources["ControlText"]=UI.ContrastText(((SolidColorBrush)Color(settings.ControlFill)).Color.ToString());
        root.Resources["SelectionText"]=UI.ContrastText(((SolidColorBrush)Color(settings.SelectionFill)).Color.ToString());
        root.Resources["Accent"]=ThemePalette.AccentBrush(ThemeSurface.Island, settings);
    }

    internal FrameworkElement Closed(double width,double height,double expandedWidth,bool notch,Func<double,double,bool,ActivityVisual> newWave)
    {
        const double padding=14;
        bool visibleClock=settings.Widgets.Any(widget=>widget.Id=="clock"&&widget.Enabled),media=HasSampleMedia&&settings.ClosedMediaContent!="None";
        var container=new Grid{Width=width,Height=height,IsHitTestVisible=false};
        Scope(container,true);
        double contentWidth=ClosedClockLayout.ContentWidth(width,expandedWidth,notch);
        var header=new Grid{Width=Math.Max(1,contentWidth-2*padding),
            HorizontalAlignment=HorizontalAlignment.Center};
        header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        header.ColumnDefinitions.Add(new());
        for(int i=0;i<3;i++)header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        container.Children.Add(header);
        double characterSpace=0;
        if(islandCharacter)
        {
            double size=IslandPanelPresentation.CharacterSize(height);
            characterSpace=size+9;
            header.ColumnDefinitions.Add(new(){Width=new(characterSpace)});
            var orb=new AssistantOrb{PreviewSettings=settings,Character=settings.PetCharacter,PreviewMode=true,Width=size,Height=size,TrackPointerLocally=false,ReduceMotion=true,SparkHeadMagnification=AssistantOrb.IslandHeadMagnification};
            var character=IslandPanelPresentation.ClosedCharacter(orb,noCommand);
            character.Width=character.Height=character.MinHeight=size;
            character.Focusable=false;
            AutomationProperties.SetAutomationId(character,"IslandProfileClosedCharacter");
            var characterHost=new Grid{Width=contentWidth,HorizontalAlignment=HorizontalAlignment.Center,Children={character}};
            container.Children.Add(characterHost);
        }
        var clock=UI.Text(Clock(),media?12:11);
        clock.TextWrapping=TextWrapping.NoWrap;
        clock.FontWeight=media?FontWeights.Bold:FontWeights.Medium;
        Typography.SetNumeralAlignment(clock,FontNumeralAlignment.Tabular);
        clock.Visibility=visibleClock?Visibility.Visible:Visibility.Collapsed;
        var slot=ClosedClockLayout.Slot(settings.ClosedClockPosition,!media);
        IslandPanelPresentation.PlaceClosedClock(header,clock,slot);
        header.Children.Add(clock);
        Brush? backing=IslandPalette.ReadingBacking(settings,true,ThemeInk.GetTone(container));
        clock.Background=backing;
        clock.Measure(new(double.PositiveInfinity,height));
        double clockWidth=clock.DesiredSize.Width;
        if(media)
        {
            double inset=ClosedClockLayout.LeadingInset(slot,false,visibleClock,clockWidth);
            if(settings.ClosedMediaIcon=="Artwork")
                header.Children.Add(new Border{Width=18,Height=18,CornerRadius=new(4),Background=Artwork,VerticalAlignment=VerticalAlignment.Center,Margin=new(inset,0,9,0)});
            else if(settings.ClosedMediaIcon=="Waveform"&&settings.LiveActivity&&settings.ClosedMediaContent!="Lyrics")
            {
                var wave=newWave(35,16,true);
                wave.Margin=new(inset,0,9,0);
                header.Children.Add(wave);
            }
            FrameworkElement summary;
            if(settings.ClosedMediaContent=="Waveform"&&settings.LiveActivity)
                summary=newWave(Math.Max(12,Math.Min(112,header.Width-clockWidth-48)),16,true);
            else
            {
                var caption=UI.Caption(settings.ClosedMediaContent=="Lyrics"?"Sample lyric line":"Quiet road",12);
                caption.TextWrapping=TextWrapping.NoWrap;
                caption.TextTrimming=TextTrimming.CharacterEllipsis;
                caption.Background=backing;
                LauncherPresentation.ApplyMediaTypography(caption,null,settings.BoldMediaTitle&&settings.ClosedMediaContent=="Title");
                summary=caption;
            }
            Grid.SetColumn(summary,1);
            header.Children.Add(summary);
        }
        else if(visibleClock&&settings.WeatherOnClosed)
        {
            string degrees=IslandPanelPresentation.ClosedDegrees(WeatherPresentation.FromCelsius(22,settings.WeatherUnits));
            var room=ClosedClockLayout.Weather(slot,header.Width,clockWidth,characterSpace,ClosedClockLayout.WeatherWidth(degrees,Accessibility.TextScale));
            if(room.Visible)
            {
                var caption=UI.Text("",11,UI.Muted);
                caption.Background=backing;
                caption.TextWrapping=TextWrapping.NoWrap;
                caption.ClipToBounds=true;
                IslandPanelPresentation.PlaceClosedWeather(caption,room,characterSpace);
                IslandPanelPresentation.PaintClosedWeather(caption,2,true,degrees,
                    Accessibility.HighContrast?SystemColors.WindowTextBrush:ThemeInk.LightAt(container)?ThemeInk.Remap(UI.Brush("#E5E8ED"),ThemeInk.Role.Ink):UI.Brush("#E5E8ED"));
                Grid.SetColumnSpan(caption,header.ColumnDefinitions.Count);
                header.Children.Add(caption);
            }
        }
        else if(visibleClock&&settings.ShowDate&&ClosedClockLayout.Date(slot,header.Width,clockWidth) is {Visible:true} date)
        {
            var caption=UI.Text("",11,UI.Muted);
            caption.Background=backing;
            caption.MaxWidth=date.MaxWidth;
            caption.HorizontalAlignment=date.Leading?HorizontalAlignment.Left:HorizontalAlignment.Center;
            caption.TextAlignment=date.Leading?TextAlignment.Left:TextAlignment.Center;
            caption.TextWrapping=TextWrapping.NoWrap;
            caption.ClipToBounds=true;
            Brush Ink(string value)=>Accessibility.HighContrast?SystemColors.WindowTextBrush:ThemeInk.LightAt(container)?ThemeInk.Remap(UI.Brush(value),ThemeInk.Role.Ink):UI.Brush(value);
            // The weather takes the date's place, as on the island itself.
            if(settings.WeatherOnClosed)
            {
                caption.Inlines.Add(new System.Windows.Documents.InlineUIContainer(new WeatherArtwork{Width=18,Height=15,Code=2,DecorativeMotion=false}){BaselineAlignment=BaselineAlignment.Center});
                caption.Inlines.Add(new System.Windows.Documents.Run("  "+Math.Round(WeatherPresentation.FromCelsius(22,settings.WeatherUnits)).ToString("0",System.Globalization.CultureInfo.InvariantCulture)+"°")
                    {FontSize=12*Accessibility.TextScale,FontWeight=FontWeights.SemiBold,Foreground=Ink("#E5E8ED")});
            }
            else IslandPanelPresentation.PaintClosedDate(caption,sampleTime,Ink);
            Grid.SetColumnSpan(caption,header.ColumnDefinitions.Count);
            header.Children.Add(caption);
        }
        return container;
    }

    private string? AvailablePanelPage(string? selected)=>selected!=null&&PanelPages.Contains(selected)?selected:PanelPages.FirstOrDefault();

    internal double PanelWidth(string? selected,double available,bool auto)=>
        // The player with the lyrics card has a width of its own, like the real panel.
        auto&&settings.CompactLayout&&Enabled("media")&&AvailablePanelPage(selected)=="media"?Math.Min(available,IslandMockupStyle.PanelWidth*settings.PanelScale):
        auto?AdaptiveIslandLayout.Width(AdaptiveIslandLayout.BodyWidth(!settings.CompactLayout?"classic":AvailablePanelPage(selected)??"media","",
            widgets.Count(widget=>IslandPanelPresentation.PageFor(widget.Id)=="focus")),settings.PanelPadding,settings.PanelScale,available):
            AdaptiveIslandLayout.FitWidth(settings.PanelWidth,available);

    internal StackPanel Panel(double width,string? selected,Action<string>? choose,Func<double,double,bool,ActivityVisual> newWave,string? selectedWidget=null)
    {
        SelectedClassicCard=null;
        double bodyWidth=Math.Max(1,(width-2*settings.PanelPadding)/settings.PanelScale);
        var body=new StackPanel{Width=bodyWidth};
        Scope(body,false);
        var (bell,dot)=IslandPanelPresentation.Bell(settings.CompactLayout?28:32,ThemePalette.AccentBrush(ThemeSurface.Island, settings),noCommand);
        bell.IsHitTestVisible=false;
        dot.Visibility=Visibility.Collapsed;
        var settingsButton=IslandPanelPresentation.SettingsButton(noCommand,settings.CompactLayout);
        settingsButton.IsHitTestVisible=false;
        if(settings.CompactLayout)
        {
            selected=AvailablePanelPage(selected);
            var launcher=AssistantOrb.Launcher("AI companion",noCommand,new AssistantOrb{PreviewSettings=settings,Character=settings.PetCharacter,PreviewMode=true,Width=26,Height=26,ReduceMotion=true});
            launcher.Width=28;
            launcher.MinHeight=28;
            launcher.IsHitTestVisible=false;
            launcher.Visibility=assistantEnabled?Visibility.Visible:Visibility.Collapsed;
            var (navigation,tabs,strip)=IslandPanelPresentation.Navigation(settings.SectionGap,launcher,bell,settingsButton);
            body.Children.Add(navigation);
            string[] pages=PanelPages;
            Button? current=null;
            foreach(string page in pages)
            {
                var tab=UI.Button(IslandPanelPresentation.PageName(page),()=>choose?.Invoke(page));
                bool active=page==selected;
                PanelNavigationPresentation.Apply(tab,page,IslandPanelPresentation.PageName(page),settings.PanelNavigationStyle,active,UI.Brush(settings.SelectionFill));
                AutomationProperties.SetAutomationId(tab,"IslandProfilePanel:"+page);
                AutomationProperties.SetPositionInSet(tab,tabs.Children.Count+1);
                AutomationProperties.SetSizeOfSet(tab,pages.Length);
                tabs.Children.Add(tab);
                if(active)current=tab;
            }
            if(current!=null)strip.Loaded+=(_,_)=>PanelNavigationPresentation.RevealSelection(strip,current);
            strip.PreviewMouseWheel+=(_,args)=>
            {
                if(strip.ScrollableWidth<=0)return;
                strip.ScrollToHorizontalOffset(strip.HorizontalOffset-args.Delta*.5);
                args.Handled=true;
            };
            var contents=selected==null?UI.Caption("Enable widgets in Settings.",12,UI.Muted):PanelPage(selected,bodyWidth,newWave);
            contents.IsHitTestVisible=false;
            IslandPages.ApplyGlass(contents,settings);
            KeyboardNavigation.SetTabNavigation(contents,KeyboardNavigationMode.None);
            body.Children.Add(contents);
        }
        else
        {
            body.Children.Add(IslandPanelPresentation.ClassicHeading(bell,settingsButton));
            var cards=new WrapPanel{Width=bodyWidth+10,IsHitTestVisible=false};
            KeyboardNavigation.SetTabNavigation(cards,KeyboardNavigationMode.None);
            foreach(var widget in widgets)
            {
                var card=ClassicCard(widget.Id,bodyWidth,newWave);
                IslandPanelPresentation.SizeClassicCard(card,widget.Id,bodyWidth);
                if(widget.Id==selectedWidget)
                {
                    card.BorderBrush=Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.NeutralAccent;
                    SelectedClassicCard=card;
                }
                cards.Children.Add(card);
            }
            body.Children.Add(cards);
        }
        LauncherPresentation.ApplyHeadingTypography(body,settings.BoldHeadings);
        return body;
    }

    private FrameworkElement PanelPage(string page,double bodyWidth,Func<double,double,bool,ActivityVisual> newWave)
    {
        if(page=="focus")
        {
            var row=new Grid();
            foreach(var widget in widgets.Where(widget=>IslandPanelPresentation.PageFor(widget.Id)=="focus"))
                row.Children.Add(new Border{Child=new CountdownView(settings,widget.Id=="focus")});
            IslandPanelPresentation.LayoutCountdowns(row,bodyWidth<310);
            return row;
        }
        if(page=="status")
        {
            var panel=new StackPanel{Children={IslandPages.Header(Localization.Text("Status"),Localization.Text("Device overview"))}};
            foreach(var widget in widgets.Where(widget=>IslandPanelPresentation.PageFor(widget.Id)=="status"))
            {
                if(widget.Id=="clock")
                {
                    panel.Children.Add(IslandPages.Tile(new StackPanel{Children={PanelClock(26),PanelDate(new(0,3,0,0))}}));
                }
                else if(widget.Id=="battery"){var battery=IslandPages.Tile(BatterySample());battery.Margin=new(0,8,0,0);panel.Children.Add(battery);}
            }
            return panel;
        }
        if(page=="media")return Enabled("media")?IslandSamplePages.Media(settings,Artwork,HasSampleMedia,bodyWidth,PlayLyrics):Media(bodyWidth,true,newWave);
        if(page=="access")return Shortcuts();
        if(page=="tools")
        {
            var list=new StackPanel();
            foreach(var tool in settings.Tools.Where(tool=>tool.Enabled))list.Children.Add(Tool(tool.Id));
            return list;
        }
        if(page=="quick-access")return QuickAccess();
        // The weather needs the running app for its own view; tests show the short sample.
        if(page=="weather"&&Application.Current is App app)return WeatherView.Sample(app,settings,SettingsWindow.SampleForecast(settings),bodyWidth);
        return IslandSamplePages.Page(page,settings,sampleTime)??Tool(page);
    }

    internal Border ClassicCard(string id,double width,Func<double,double,bool,ActivityVisual> newWave)=>id switch
    {
        "media"=>UI.Card(Localization.Text("Now playing"),Media(width,false,newWave)),
        "volume"=>UI.Card(Localization.Text("Volume"),Volume()),
        "timer" or "focus"=>UI.Card(Localization.Text(id=="timer"?"Timer":"Focus"),new CountdownView(settings,id=="focus",false)),
        "clock"=>UI.Card(Localization.Text("Local time"),PanelClock(32),PanelDate(new(0,6,0,2))),
        "battery"=>UI.Card(Localization.Text("Battery"),BatterySample()),
        "shortcuts"=>UI.Card(Localization.Text("Quick launch"),Shortcuts()),
        "quick-access"=>UI.Card(null,QuickAccess()),
        _=>UI.Card(IslandPanelPresentation.PageName(IslandPanelPresentation.PageFor(id)),Tool(id))
    };

    private TextBlock PanelClock(double size)
    {
        var clock=UI.Text(Clock(true),size);
        clock.FontWeight=FontWeights.Bold;
        Typography.SetNumeralAlignment(clock,FontNumeralAlignment.Tabular);
        return clock;
    }

    private TextBlock PanelDate(Thickness margin)=>new()
    {
        Text=sampleTime.ToString("ddd, dd MMM",Localization.DisplayCulture),
        Foreground=UI.Muted,FontSize=11,Margin=margin,Visibility=settings.ShowDate?Visibility.Visible:Visibility.Collapsed
    };

    private static TextBlock BatterySample()=>UI.Text("78% · "+Localization.Text("Battery"));

    internal FrameworkElement Hover(double width,double height,bool notch,bool detailed,string? selected,Action<string>? choose,Func<double,double,bool,ActivityVisual> newWave)
    {
        var safe=PeekLayout.SafeBounds(width,height,settings.Radius,notch);
        var body=new Grid{Width=safe.Width,Height=safe.Height,HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Top,Margin=new(0,safe.Top,0,0),ClipToBounds=true};
        Scope(body,false);
        if(selected==null)
        {
            body.Children.Add(UI.Caption("Enable widgets in Settings.",12,UI.Muted));
            return body;
        }
        if(detailed&&selected=="media")
        {
            string[] all=HoverPages;
            body.Children.Add(IslandSamplePages.HoverMedia(settings,Artwork,HasSampleMedia,all.Length,Array.IndexOf(all,selected)));
            double side=notch?IslandMockupStyle.Shoulder*Math.Min(1,width/IslandMockupStyle.HoverWidth):0;
            body.Width=Math.Max(1,width-2*side);body.Height=Math.Max(1,height);body.Margin=new(0);
            return body;
        }
        double pageHeight=detailed?124:Math.Min(64,safe.Height);
        body.RowDefinitions.Add(new(){Height=new(pageHeight)});
        body.RowDefinitions.Add(new(){Height=new(detailed?24:0)});
        var page=new Border{ClipToBounds=true,Child=HoverPage(selected,safe.Width,detailed,newWave),IsHitTestVisible=false};
        KeyboardNavigation.SetTabNavigation(page,KeyboardNavigationMode.None);
        body.Children.Add(page);
        if(detailed)
        {
            string[] pages=HoverPages;
            int current=Array.IndexOf(pages,selected);
            bool name=safe.Width>=270,detach=settings.DetachablePreviews&&(selected is "media" or "timer" or "focus" or "stopwatch" or "calendar" or "notes" or "files" or "system");
            var footer=new Grid{Margin=new(0,2,0,0)};
            footer.ColumnDefinitions.Add(new(){Width=new(name?50:0)});
            footer.ColumnDefinitions.Add(new());
            footer.ColumnDefinitions.Add(new(){Width=new(48)});
            footer.ColumnDefinitions.Add(new(){Width=new(detach?74:0)});
            if(name)footer.Children.Add(UI.Text(Localization.Text(IslandPanelPresentation.HoverName(selected)),10,UI.Muted));
            var dots=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
            Grid.SetColumn(dots,1);
            footer.Children.Add(dots);
            foreach(string id in pages)
            {
                var dot=IslandPanelPresentation.HoverButton("Show "+IslandPanelPresentation.HoverName(id)+" preview",()=>choose?.Invoke(id));
                dot.Width=Math.Min(14,Math.Max(7,(safe.Width-48-(detach?74:0)-(name?50:0))/Math.Max(1,pages.Length)));
                dot.Height=22;
                dot.Content=new Border{Width=id==selected?13:4,Height=4,CornerRadius=new(2),Background=Brushes.White,Opacity=id==selected?.9:.25};
                AutomationProperties.SetAutomationId(dot,"IslandProfileHover:"+id);
                dots.Children.Add(dot);
            }
            var back=IslandPanelPresentation.HoverArrow(false,()=>choose?.Invoke(pages[current-1]));
            var next=IslandPanelPresentation.HoverArrow(true,()=>choose?.Invoke(pages[current+1]));
            back.IsEnabled=current>0;
            next.IsEnabled=current>=0&&current<pages.Length-1;
            back.Opacity=back.IsEnabled?1:.25;
            next.Opacity=next.IsEnabled?1:.25;
            var arrows=UI.Row(back,next);
            Grid.SetColumn(arrows,2);
            footer.Children.Add(arrows);
            if(detach)
            {
                var detachButton=IslandPanelPresentation.HoverButton("Detach preview",noCommand);
                detachButton.Content=Localization.Text("Detach");
                detachButton.Width=74;
                detachButton.FontSize=10;
                detachButton.IsHitTestVisible=false;
                detachButton.HorizontalAlignment=HorizontalAlignment.Right;
                Grid.SetColumn(detachButton,3);
                footer.Children.Add(detachButton);
            }
            Grid.SetRow(footer,1);
            body.Children.Add(footer);
        }
        LauncherPresentation.ApplyHeadingTypography(body,settings.BoldHeadings);
        return body;
    }

    private FrameworkElement HoverPage(string id,double width,bool detailed,Func<double,double,bool,ActivityVisual> newWave)
    {
        if(id is "timer" or "focus")
        {
            var (page,time,detail,bar)=IslandPanelPresentation.HoverCountdown(id,detailed);
            time.Text=Countdown.FormatSeconds((id=="timer"?5:settings.FocusMinutes)*60);
            detail.Text=IslandCountdownPolicy.PreviewLabel(new Countdown(),id=="focus",DateTimeOffset.UtcNow);
            if(detailed)
            {
                var actions=new DockPanel{Margin=new(0,4,0,0)};
                var edit=IslandPanelPresentation.HoverButton("Edit",noCommand);
                edit.FontSize=11;
                edit.Foreground=UI.Muted;
                DockPanel.SetDock(edit,Dock.Right);
                actions.Children.Add(edit);
                actions.Children.Add(Icons.Button("play","Start",noCommand,false,28));
                var extend=IslandPanelPresentation.HoverButton("+5 min",noCommand);
                extend.FontSize=11;
                extend.Margin=new(8,0,0,0);
                actions.Children.Add(extend);
                var reset=IslandPanelPresentation.HoverButton("Reset",noCommand);
                reset.FontSize=11;
                reset.Foreground=UI.Muted;
                reset.Margin=new(10,0,0,0);
                actions.Children.Add(reset);
                Grid.SetRow(actions,3);
                page.Children.Add(actions);
            }
            else bar.Visibility=Visibility.Hidden;
            return page;
        }
        if(id=="media")
        {
            var title=UI.Caption(HasSampleMedia?"Quiet road":Clock(),13);
            var subtitle=UI.Caption(HasSampleMedia?"North wind":sampleTime.ToString("dddd, d MMMM",Localization.DisplayCulture),11,UI.Muted);
            var art=new Border{Width=56,Height=56,CornerRadius=new(9),Background=HasSampleMedia?Artwork:UI.Brush("#2B2E34"),
                Margin=new(0,0,12,0),Child=HasSampleMedia?null:Icons.Create("nav-media",20,UI.Muted)};
            var page=new StackPanel{Children={IslandMediaPresentation.Track(art,title,subtitle)}};
            if(detailed)
            {
                if(HasSampleMedia)page.Children.Add(Progress(42));
                page.Children.Add(UI.Row(UI.Caption(HasSampleMedia?"1:18":"No active session",11,UI.Muted),UI.Caption(HasSampleMedia?"   3:04":"   "+Localization.Text("Open →"),11,UI.Muted)));
                page.Children.Add(Volume());
            }
            LauncherPresentation.ApplyMediaTypography(title,null,settings.BoldMediaTitle&&HasSampleMedia);
            return page;
        }
        var (heading,detailText)=IslandPanelPresentation.HoverHeading(id);
        detailText.Text=id switch
        {
            "clock"=>Clock(),"calendar"=>Localization.Text("Team call")+" · 15:30","notes"=>Localization.Text("Call the dentist before Friday"), "files"=>Localization.Text("Trip plan.pdf")+" · 2.4 MB",
            "battery"=>Localization.Text("Connected to power"),"volume"=>"56% · "+Localization.Text("Output volume"),
            "stopwatch"=>"12:48","shortcuts"=>Localization.Text("Your favorite apps, one click away"),_=>""
        };
        if(detailed)
        {
            if(id=="volume")heading.Children.Add(Volume());
            else if(id=="shortcuts")heading.Children.Add(Shortcuts());
            else if(id=="notes")heading.Children.Add(UI.Input("Preview note draft",""));
            var open=IslandPanelPresentation.HoverButton("Open "+IslandPanelPresentation.HoverName(id),noCommand);
            open.Content=Localization.Text("Open ")+Localization.Text(IslandPanelPresentation.HoverName(id));
            open.FontSize=10;
            open.Foreground=UI.Muted;
            open.HorizontalAlignment=HorizontalAlignment.Left;
            heading.Children.Add(open);
        }
        return heading;
    }

    private FrameworkElement Media(double width,bool compact,Func<double,double,bool,ActivityVisual> newWave)
    {
        var panel=new StackPanel();
        if(Enabled("media"))
        {
            double size=compact&&width>=310?88:64;
            var cover=new Border{Width=size,Height=size,CornerRadius=new(size==88?15:11),
                Margin=new(0,0,size==88?20:14,0),Background=HasSampleMedia?Artwork:Brushes.Transparent};
            var title=UI.Caption(HasSampleMedia?"Quiet road":"Nothing playing",compact?(width<310?15:18):20);
            var artist=UI.Caption(HasSampleMedia?"North wind":"",12,UI.Muted);
            artist.Margin=new(0,4,0,0);
            title.TextWrapping=artist.TextWrapping=TextWrapping.NoWrap;
            title.TextTrimming=artist.TextTrimming=TextTrimming.CharacterEllipsis;
            LauncherPresentation.ApplyMediaTypography(title,null,settings.BoldMediaTitle);
            var track=IslandMediaPresentation.Track(cover,title,artist);
            track.Margin=new(0,0,0,6);
            panel.Children.Add(track);
            var (back,play,next)=IslandMediaPresentation.Transport(HasSampleMedia?"pause":"play",compact,noCommand,noCommand,noCommand);
            back.IsEnabled=play.IsEnabled=next.IsEnabled=HasSampleMedia;
            back.Margin=new(0,0,8,0);
            next.Margin=new(8,0,0,0);
            var transport=UI.Row(back,play,next);
            transport.HorizontalAlignment=HorizontalAlignment.Center;
            panel.Children.Add(transport);
            if(settings.LiveActivity&&compact)
            {
                var wave=newWave(width<310?112:164,22,false);
                wave.Margin=new(0,3,0,8);
                panel.Children.Add(wave);
            }
            if(HasSampleMedia)
            {
                var timeline=UI.Row(UI.Text("1:18",10,UI.Muted),UI.Text("   3:04",10,UI.Muted));
                panel.Children.Add(timeline);
                panel.Children.Add(new Slider{Minimum=0,Maximum=1,Value=.42,Height=24});
            }
        }
        if(!compact)return panel;
        var footer=new MediaControls(panel,Enabled("media"),Enabled("volume"),()=>[],()=>null,Volume);
        footer.Refresh(56,false,true);
        return footer;
    }

    private static ProgressBar Progress(double value)=>new(){Maximum=100,Value=value,Height=3,BorderThickness=new(0),Background=UI.Brush("#35FFFFFF")};
    private static FrameworkElement Volume()
    {
        var row=new DockPanel{Margin=new(0,5,0,0)};
        var icon=Icons.Button("volume","Volume",noCommand,false,28);
        icon.Background=Brushes.Transparent;
        var label=UI.Text("56%",11,UI.Muted);
        DockPanel.SetDock(label,Dock.Right);
        row.Children.Add(label);
        row.Children.Add(icon);
        row.Children.Add(new Slider{Minimum=0,Maximum=100,Value=56,Height=24,Margin=new(8,0,8,0)});
        return row;
    }

    private FrameworkElement Shortcuts()
    {
        var body=new StackPanel{Margin=new(0,2,0,8)};
        var search=UI.CaptionButton("Search commands  ·  Ctrl+K",noCommand);
        search.Background=UI.Brush("#14161A");
        search.BorderThickness=new(1);
        search.BorderBrush=UI.Brush("#30343C");
        search.Padding=new(12,8,12,8);
        search.Margin=new(0,0,0,16);
        search.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        body.Children.Add(search);
        var shortcuts=new WrapPanel();
        foreach(var shortcut in settings.Shortcuts)
            shortcuts.Children.Add(LauncherPresentation.Shortcut(settings,shortcut,noCommand,showTarget:false));
        if(shortcuts.Children.Count==0)shortcuts.Children.Add(UI.Caption("Add shortcuts in Settings.",12,UI.Muted));
        body.Children.Add(shortcuts);
        return body;
    }

    private FrameworkElement QuickAccess()=>new QuickAccessView(settings.QuickAccessTiles,(_,_)=>{},noCommand,
        glass:IslandCaptionInk.Glass(settings),draft:settings);

    private FrameworkElement Tool(string id)
    {
        var title=UI.Heading(IslandPanelPresentation.PageName(id),18);
        var panel=new StackPanel{Children={title}};
        switch(id)
        {
            // Every tool shows a few sample items, so the page reads like it does in use.
            case "notes":
                panel.Children.Add(SampleNote("Shopping: milk, bread, coffee beans"));
                panel.Children.Add(SampleNote("Call the dentist before Friday"));
                break;
            case "tasks":
                panel.Children.Add(SampleTask("Send the report",true));
                panel.Children.Add(SampleTask("Book train tickets",false));
                panel.Children.Add(SampleTask("Water the plants",false));
                break;
            case "clips":
                panel.Children.Add(SampleItem("copy","Meeting moved to 15:30","2 min"));
                panel.Children.Add(SampleItem("link","maybi.app/download","10 min"));
                panel.Children.Add(SampleItem("image","Screenshot 1280×720","1 h"));
                break;
            case "files":
                panel.Children.Add(SampleItem("file-text","Trip plan.pdf","2.4 MB"));
                panel.Children.Add(SampleItem("image","Sunset.jpg","3.1 MB"));
                panel.Children.Add(SampleItem("folder","Project","12 items"));
                break;
            case "calendar":
                panel.Children.Add(SampleItem("calendar","Team call","Today, 15:30"));
                panel.Children.Add(SampleItem("calendar","Dinner with Alex","Tomorrow, 19:00"));
                break;
            case "links":
                panel.Children.Add(SampleItem("link","shop.example/item?utm_source=mail","Cleaned: shop.example/item"));
                break;
            case "power":
                panel.Children.Add(SampleItem("power","Balanced","Current plan"));
                panel.Children.Add(SampleItem("settings-powerMode","Best performance","One click away"));
                break;
            case "weather":
                panel.Children.Add(SampleItem("weather","+18° · Partly cloudy","Today 21° / 12°"));
                break;
            case "stopwatch":panel.Children.Add(UI.Text("12:48",29));panel.Children.Add(UI.Row(UI.CaptionButton("Pause",noCommand),UI.CaptionButton("Reset",noCommand)));break;
            case "awake":
            {
                panel.Children.Add(UI.Caption("Temporarily prevent automatic sleep. Your normal power settings return when this stops or MayBi quits.",12,UI.Muted));
                var duration=new ComboBox
                {
                    ItemsSource=new[]{"30 minutes","1 hour","2 hours","Until MayBi quits"},
                    ItemTemplate=Localization.OptionTemplate,SelectedIndex=0,Margin=new(0,8,0,0),
                    IsHitTestVisible=false,Focusable=false
                };
                UI.LocalizedName(duration,"Keep awake duration");
                panel.Children.Add(duration);
                panel.Children.Add(new CheckBox{Content=Localization.Text("Keep the display on too"),Margin=new(0,6,0,0),IsHitTestVisible=false,Focusable=false});
                var start=UI.CaptionButton("Start keep awake",noCommand,true);
                start.IsHitTestVisible=false;start.Focusable=false;
                panel.Children.Add(start);
                break;
            }
        }
        return panel;
    }
    private static FrameworkElement SampleItem(string glyph,string title,string detail)
    {
        var icon=new Border{Width=30,Height=30,CornerRadius=new(8),Margin=new(0,0,10,0),Background=UI.Brush("#1AFFFFFF"),
            Child=Icons.Create(glyph,15,MayFinderAppearance.Ink)};
        ((FrameworkElement)icon.Child).HorizontalAlignment=HorizontalAlignment.Center;((FrameworkElement)icon.Child).VerticalAlignment=VerticalAlignment.Center;
        var head=UI.Caption(title,12,MayFinderAppearance.Ink);head.TextTrimming=TextTrimming.CharacterEllipsis;
        var sub=UI.Caption(detail,10.5,UI.Muted);sub.TextTrimming=TextTrimming.CharacterEllipsis;
        var row=new DockPanel{Margin=new(0,6,0,0),Children={icon,new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={head,sub}}}};
        DockPanel.SetDock(icon,Dock.Left);
        return row;
    }

    private static FrameworkElement SampleNote(string text)
    {
        var body=UI.Caption(text,12,MayFinderAppearance.Ink);body.TextWrapping=TextWrapping.Wrap;
        return new Border{Margin=new(0,6,0,0),Padding=new(10,8,10,8),CornerRadius=new(8),Background=UI.Brush("#14FFFFFF"),Child=body};
    }

    private static FrameworkElement SampleTask(string text,bool done)
    {
        var box=new Border{Width=14,Height=14,CornerRadius=new(4),BorderThickness=new(1.2),BorderBrush=MayFinderAppearance.Ink,Margin=new(0,0,9,0),
            Background=done?MayFinderAppearance.Ink:Brushes.Transparent,VerticalAlignment=VerticalAlignment.Center};
        var label=UI.Caption(text,12,done?UI.Muted:MayFinderAppearance.Ink);
        if(done)label.TextDecorations=TextDecorations.Strikethrough;
        return new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,7,0,0),Children={box,label}};
    }
}
