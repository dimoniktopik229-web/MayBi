using System;
using System.Linq;
using System.Text.Json;
using System.Windows.Controls;

namespace MayBi;

internal static class CustomWidgetTests
{
    internal static void Run(Action<string, Action> test)
    {
        CompactWidgetStyleTests.Run(test);
        static void Assert(bool value) { if (!value) throw new Exception("Custom widget invariant failed."); }
        test("Desktop widgets wake only for the sources their values show",()=>
        {
            Assert(CustomWidgetFeeds.FromRuntime(RuntimeChange.Clock)==WidgetFeed.Clock);
            Assert(CustomWidgetFeeds.FromRuntime(RuntimeChange.Audio)==WidgetFeed.None);
            Assert(CustomWidgetFeeds.FromRuntime(RuntimeChange.Settings|RuntimeChange.Clock)==WidgetFeed.All);
            Assert((CustomWidgetFeeds.Of(new[]{"music"})&WidgetFeed.Clock)==0&&(CustomWidgetFeeds.Of(new[]{"music"})&WidgetFeed.Media)!=0);
            Assert((CustomWidgetFeeds.Of(new[]{"clock","cpu"})&WidgetFeed.System)!=0&&(CustomWidgetFeeds.Of(new[]{"tasks"})&WidgetFeed.System)==0);
            Assert(CustomWidgetFeeds.Of("something-new")==WidgetFeed.All);
        });
        test("Desktop widget starters create independent valid draft definitions",()=>
        {
            var before=new Settings();string unchanged=JsonSerializer.Serialize(before);
            var first=SettingsWindow.CreateDesktopStarter("system");var second=SettingsWindow.CreateDesktopStarter("system");
            Assert(first.Id==second.Id&&first.Blocks.SequenceEqual(new[]{"cpu","ram","gpu"})&&first.Enabled&&first.ShowWhen=="Always");
            first.Blocks.Clear();Assert(second.Blocks.Count==3&&JsonSerializer.Serialize(before)==unchanged);
            before.CustomIslandWidgets.Add(new(){Blocks=["cpu","ram","gpu"]});
            Assert(SettingsWindow.FindDesktopStarter(before,"system")==null);
            before.CustomIslandWidgets.Add(first);
            Assert(SettingsWindow.FindDesktopStarter(before,"system")==first);
            foreach(string id in new[]{"day","focus","network","power"})
            {
                var widget=SettingsWindow.CreateDesktopStarter(id);
                Assert(widget.Id!=first.Id&&widget.Blocks.Count>0&&widget.Blocks.All(block=>CustomWidgetCatalog.Blocks.Any(option=>option.Id==block)));
            }
        });
        test("Temporary floating notes expire only on schedule and distinguish hide from delete",()=>
        {
            var now=DateTimeOffset.UtcNow;var note=new FloatingNoteData{ExpiresAt=now.AddMinutes(1),Text="Synthetic"};
            Assert(FloatingNoteExpiry.Apply(note,now)==NoteExpiryResult.None&&!note.ExpiredHidden);
            var restored=JsonSerializer.Deserialize<FloatingNoteData>(JsonSerializer.Serialize(note))!;
            Assert(FloatingNoteExpiry.Apply(restored,now.AddMinutes(1))==NoteExpiryResult.Hide&&restored.Text=="Synthetic"&&restored.ExpiredHidden&&restored.ExpiresAt==null);
            Assert(FloatingNoteExpiry.Apply(restored,now.AddMinutes(2))==NoteExpiryResult.None);
            var delete=new FloatingNoteData{ExpiresAt=now,DeleteOnExpiry=true};
            Assert(FloatingNoteExpiry.Apply(delete,now)==NoteExpiryResult.Delete);
        });
        test("Custom widgets validate typed blocks, width, tint and placement without hidden scripts", () =>
        {
            var settings = new Settings { CustomIslandWidgets = [new() { Id = "bad", Name = new string('a', 100), Blocks = ["cpu", "cpu", "script", "clock", "gpu", "ram", "network"], Width = 9999, Tint = "unknown", Position = new() { X = double.NaN, Y = -3 } }] };
            settings.Normalize(); var card = settings.CustomIslandWidgets.Single();
            Assert(Guid.TryParseExact(card.Id, "N", out _) && card.Name.Length == 60 && card.Width == 340 && card.Tint == "Neutral" && card.Position.X == .85 && card.Position.Y == 0);
            Assert(card.Blocks.SequenceEqual(new[] { "cpu", "clock", "gpu", "ram" }));
            Assert(CustomWidgetCatalog.Demand(settings.CustomIslandWidgets) == (MayFinderEdgeDemand.Cpu | MayFinderEdgeDemand.Gpu | MayFinderEdgeDemand.Ram));
            card.Enabled = false; Assert(CustomWidgetCatalog.Demand(settings.CustomIslandWidgets) == MayFinderEdgeDemand.None);
        });
        test("Custom widget actions, icon, and new cached metric settings persist",()=>
        {
            var s=new Settings{CustomIslandWidgets=[new(){Blocks=["disk-activity","upload"],HeaderIcon="image",ClickAction="tools-note",Compact=true,MetricFill=true,AnimateFill=false}]};
            s.Normalize();var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();var card=restored.CustomIslandWidgets.Single();
            Assert(card.HeaderIcon=="image"&&card.ClickAction=="tools-note"&&card.Compact&&card.MetricFill&&!card.AnimateFill);
            Assert(CustomWidgetCatalog.Demand(restored.CustomIslandWidgets)==(MayFinderEdgeDemand.DiskActivity|MayFinderEdgeDemand.Network));
        });
        test("Custom widgets persist independently and default to empty", () =>
        {
            var settings = new Settings(); Assert(settings.CustomIslandWidgets.Count == 0);
            var card = new CustomWidgetDefinition { Name = "My widget", Blocks = ["disk", "quick"], Width = 280, Tint = "Green", Enabled = true, AutoHide = false };
            settings.CustomIslandWidgets.Add(card); settings.Normalize(); var restored = JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!; restored.Normalize(); var actual = restored.CustomIslandWidgets.Single();
            Assert(actual.Id == card.Id && actual.Name == card.Name && actual.Blocks.SequenceEqual(card.Blocks) && actual.Width == 280 && !actual.AutoHide);
        });
        test("Hidden custom widgets stop sampling without disabling their saved cards", () =>
        {
            var cpu = new CustomWidgetDefinition { Blocks = ["cpu", "network"] };
            var ram = new CustomWidgetDefinition { Blocks = ["ram", "network"] };
            CustomWidgetDefinition[] cards = [cpu, ram];
            Assert(CustomWidgetCatalog.Demand(cards, c => c == cpu) == (MayFinderEdgeDemand.Cpu | MayFinderEdgeDemand.Network));
            Assert(CustomWidgetCatalog.Demand(cards, c => false) == MayFinderEdgeDemand.None && cpu.Enabled && ram.Enabled);
            Assert(CustomWidgetCatalog.Demand(cards, c => c == ram) == (MayFinderEdgeDemand.Ram | MayFinderEdgeDemand.Network));
        });
        test("The widget preview reports the same visibility reasons as the desktop window", () =>
        {
            var widget = new CustomWidgetDefinition { ShowWhen = "Library", AutoHide = true };
            Assert(CustomWidgetVisibility.HiddenReason(widget, library: true, external: true, covered: true) == CustomWidgetHiddenReason.None);
            Assert(CustomWidgetVisibility.HiddenReason(widget, library: false, external: false, covered: false) == CustomWidgetHiddenReason.LibraryClosed);

            widget.ShowWhen = "Desktop";
            Assert(CustomWidgetVisibility.HiddenReason(widget, library: false, external: true, covered: false) == CustomWidgetHiddenReason.DesktopOnly);
            Assert(CustomWidgetVisibility.HiddenReason(widget, library: true, external: false, covered: false) == CustomWidgetHiddenReason.LibraryOpen);

            widget.ShowWhen = "Hover";
            Assert(CustomWidgetVisibility.HiddenReason(widget, library: false, external: true, covered: true) == CustomWidgetHiddenReason.Covered);
            widget.AutoHide = false;
            Assert(CustomWidgetVisibility.HiddenReason(widget, library: false, external: true, covered: true) == CustomWidgetHiddenReason.None);
            Assert(CustomWidgetVisibility.HiddenReason(widget, library: false, external: true, covered: true, game: true) == CustomWidgetHiddenReason.Game);

            widget.Enabled = false;
            Assert(CustomWidgetVisibility.HiddenReason(widget, library: false, external: false, covered: false) == CustomWidgetHiddenReason.Disabled);
        });
        test("Widget sample cards use the draft clock format, appearance and block order", () =>
        {
            var draft = new Settings { Clock24Hour = true, MayFinderStyle = "Dark" };
            var widget = new CustomWidgetDefinition { Blocks = ["cpu", "clock"], Tint = "Blue", Width = 180 };
            var first = (Border)CustomWidgetBuilderPreview.Card(draft, widget);
            draft.Clock24Hour = false;
            draft.MayFinderStyle = "Light";
            widget.Blocks.Reverse();
            widget.Width = 340;
            var second = (Border)CustomWidgetBuilderPreview.Card(draft, widget);

            static TextBlock[] Readouts(Border card)
            {
                var body = (StackPanel)card.Child;
                var details = (StackPanel)body.Children[1];
                return details.Children.OfType<Grid>().Select(row => row.Children.OfType<TextBlock>().Last()).ToArray();
            }
            var before = Readouts(first);
            var after = Readouts(second);
            Assert(first.Width == 180 && second.Width == 340 &&
                before[0].Text == "23%" && before[1].Text == "10:24" &&
                after[0].Text == new DateTime(2026, 11, 30, 10, 24, 0).ToString("h:mm tt", Localization.DisplayCulture) &&
                after[1].Text == "23%");
            if (!Accessibility.HighContrast) Assert(!Equals(before[0].Foreground, after[1].Foreground));
        });
        test("Widget size, ring and visibility choices normalize and survive profile persistence",()=>
        {
            var s=new Settings{CustomIslandWidgets=[new(){Blocks=["battery","event","weather","uptime"],Presentation="Ring",ShowWhen="Hover",ShowLabels=false,Width=WidgetPresentation.DesktopWidth("Mini"),Tint="Rose"}]};
            s.Normalize();var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();var widget=restored.CustomIslandWidgets.Single();
            Assert(widget.Width==180&&widget.Presentation=="Ring"&&widget.ShowWhen=="Hover"&&!widget.ShowLabels&&widget.Blocks.Count==4&&widget.Tint=="Rose");
            Assert(!WidgetPresentation.BodyVisible("Hover",false)&&WidgetPresentation.BodyVisible("Hover",true)&&WidgetPresentation.BodyVisible("Hover",false,true));
            Assert(WidgetPresentation.DesktopVisible("Library",true,true)&&!WidgetPresentation.DesktopVisible("Library",false,false)&&!WidgetPresentation.DesktopVisible("Desktop",false,true));
        });
        test("Monitoring pin visual options are independent for drives and invalid values are rejected",()=>
        {
            var s=new Settings();var cpu=MonitoringWidgetAppearance.Edit(s,"cpu");cpu.Meter="Ring";cpu.ShowWhen="Hover";cpu.Tint="Blue";
            s.MayFinderMonitoringAppearance["bad"]=new();var drive=MonitoringWidgetAppearance.Edit(s,"disk:D:");drive.Meter="Numbers";drive.Tint="invalid";
            s.Normalize();Assert(!s.MayFinderMonitoringAppearance.ContainsKey("bad")&&MonitoringWidgetAppearance.Get(s,"cpu").Meter=="Ring"&&MonitoringWidgetAppearance.Get(s,"disk:D:").Meter=="Numbers"&&MonitoringWidgetAppearance.Get(s,"disk:D:").Tint=="Default"&&MonitoringWidgetAppearance.Get(s,"ram").Meter=="Fill");
        });
        test("Library mini and wide widgets persist theme and visibility and only demand relevant cached metrics",()=>
        {
            var (w,h)=WidgetPresentation.PageSize("Mini");var widget=new MayDockLibraryWidget{Kind="Storage",Width=w,Height=h,Presentation="Ring",ShowWhen="Hover",Tint="Amber",ShowLabels=false};
            var normalized=MayDockLibraryExtras.NormalizeWidgets([widget]).Single();Assert(normalized.Width==160&&normalized.Height==112&&normalized.Presentation=="Ring"&&!normalized.ShowLabels&&normalized.ShowWhen=="Hover");
            Assert(LibraryWidgetMetrics.Demand("Storage")== (MayFinderEdgeDemand.Disk|MayFinderEdgeDemand.DiskActivity)&&LibraryWidgetMetrics.Demand("Battery")==MayFinderEdgeDemand.None);
        });
        test("Appearance packs apply only visual choices and preserve existing dock, widget and library positions",()=>
        {
            var s=new Settings{MayDockOffsetX=120,MayDockOffsetY=-20,MayDockLibraryAllFieldWidth=65,Horizontal=32,GlassOpacity=.77,MayFinderStyle="Dark",CustomIslandWidgets=[new(){Width=280,Position=new(){X=.25,Y=.4}}]};
            var prior=AppearancePackPolicy.Capture(s,"Personal");s.AppearancePacks.Add(prior);AppearancePackPolicy.Apply(s,AppearancePackPolicy.BuiltIn.First(entry=>entry.Caption=="Clear neutral glass").Pack);
            Assert(s.MayFinderStyle=="Glass"&&s.GlassOpacity==.35&&s.MayDockOffsetX==120&&s.MayDockOffsetY==-20&&s.MayDockLibraryAllFieldWidth==65&&s.Horizontal==32&&s.CustomIslandWidgets.Single().Position.X==.25);
            Assert(AppearancePackPolicy.Restore(s)&&s.GlassOpacity==.77&&s.MayFinderStyle=="Dark");
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();Assert(restored.AppearancePacks.Single().Name=="Personal"&&restored.GlassOpacity==.77);
        });
        test("Profiles saved with the removed recent files addon load and drop it on save",()=>
        {
            var s=JsonSerializer.Deserialize<Settings>("""
                {
                  "MayDockEdge": "Bottom",
                  "MayDockRecentAddonEdge": "Top",
                  "MayDockRecentDockSide": "End",
                  "MayDockRecentFilesEnabled": true,
                  "MayDockDisplayProfiles": [
                    { "MonitorId": "fixture-left", "MayDockEdge": "Left", "MayDockRecentDockSide": "Corner", "MayDockRecentFilesEnabled": true }
                  ]
                }
                """)!;
            s.Normalize();
            Assert(s.MayDockEdge=="Bottom"&&s.MayDockDisplayProfiles.Single().MayDockEdge=="Left");
            Assert(!JsonSerializer.Serialize(s).Contains("MayDockRecent",StringComparison.Ordinal));
        });
    }
}
