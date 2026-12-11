using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class CompactWidgetStylesDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Compact widget checks require isolated diagnostics.");
        Directory.CreateDirectory(directory);
        CompactWidgetStyleTests.Run((name,run)=>
        {
            try{run();check(name,true);}
            catch(Exception error){check(name+": "+error.Message,false);}
        });
        var settings=app.Settings;
        var savedWidgets=settings.CustomIslandWidgets;
        string savedStyle=settings.MayFinderStyle;
        bool savedMotion=settings.ReduceMotion;
        var widget=new CustomWidgetDefinition
        {
            Name="Synthetic monitoring",Blocks=["cpu","ram","disk","disk-activity"],
            Width=180,Tint="Blue",MetricFill=true,AutoHide=false,AnimateFill=true,
            Position=new(){X=.25,Y=.35}
        };
        try
        {
            settings.ReduceMotion=true;
            settings.CustomIslandWidgets=[widget];
            settings.MayFinderStyle="Dark";
            app.ChangeSettings();await Settle();
            var window=app.Tools.CustomWidgetsService!.Windows.Single(item=>item.CardId==widget.Id);
            check("Existing standard widgets keep their original row layout",
                !Nodes(window).Any(node=>AutomationProperties.GetAutomationId(node).StartsWith("custom-widget-tile:",StringComparison.Ordinal))&&
                Nodes(window).OfType<ProgressBar>().Count()==4);
            foreach(string style in new[]{"Segmented","Minimal"})
            {
                widget.Style=style;app.ChangeSettings();await Settle();
                check(style+" is persisted and displayed by the existing native widget",
                    app.Store.Load<Settings>("settings").CustomIslandWidgets.Single().Style==style&&
                    Nodes(window).Count(node=>AutomationProperties.GetAutomationId(node).StartsWith("custom-widget-icon:",StringComparison.Ordinal))==4);
                var copy=SettingsWindow.CopyWidget(widget,true);
                check(style+" survives builder duplication without sharing identity",copy.Style==style&&copy.Id!=widget.Id&&copy.Blocks.SequenceEqual(widget.Blocks));
                foreach(string theme in new[]{"Dark","Light","Glass"})
                {
                    settings.MayFinderStyle=theme;app.ChangeSettings();await Settle();
                    var tile=Nodes(window).OfType<Border>().First(node=>AutomationProperties.GetAutomationId(node)=="custom-widget-tile:cpu");
                    var palette=MayFinderAppearance.For(settings);
                    check(style+" refreshes its native tile palette in "+theme,SamePaint(tile.Background,palette.Tile)&&SamePaint(tile.BorderBrush,palette.Line));
                    StartVisualDiagnostics.Save(window,Path.Combine(directory,"custom-"+style.ToLowerInvariant()+"-"+theme.ToLowerInvariant()+".png"));
                }
                var gallery=new StackPanel{Background=MayFinderAppearance.Surface,Margin=new(12)};
                foreach(int width in new[]{160,180,220,340})
                {
                    widget.Width=width;
                    var preview=CustomWidgetBuilderPreview.Card(settings,widget);
                    gallery.Children.Add(preview);
                    check(style+" shares native semantic tiles with the "+width+"px draft preview",
                        Nodes(preview).Count(node=>AutomationProperties.GetAutomationId(node).StartsWith("custom-widget-icon:",StringComparison.Ordinal))==4);
                }
                gallery.Measure(new(364,double.PositiveInfinity));gallery.Arrange(new Rect(0,0,364,gallery.DesiredSize.Height));gallery.UpdateLayout();
                foreach(var preview in gallery.Children.OfType<FrameworkElement>())
                {
                    var tiles=Nodes(preview).Where(node=>AutomationProperties.GetAutomationId(node)
                        .StartsWith("custom-widget-tile:",StringComparison.Ordinal)).ToArray();
                    double rowY=tiles[0].TranslatePoint(new Point(),preview).Y;
                    int expectedColumns=preview.Width>=340?4:2;
                    check(style+" uses "+expectedColumns+" columns in the "+preview.Width+"px preview",
                        tiles.Count(tile=>Math.Abs(tile.TranslatePoint(new Point(),preview).Y-rowY)<1)==expectedColumns);
                }
                StartVisualDiagnostics.Save(gallery,Path.Combine(directory,"custom-"+style.ToLowerInvariant()+"-widths.png"));
                widget.Width=180;
            }
            check("Reduced motion is retained while compact meters use static sample drawings",settings.ReduceMotion&& !Motion.Enabled);
        }
        finally
        {
            settings.CustomIslandWidgets=savedWidgets;settings.MayFinderStyle=savedStyle;settings.ReduceMotion=savedMotion;
            app.ChangeSettings();island.UpdateLayout();
        }

        async Task Settle(){await Task.Delay(100);island.UpdateLayout();}
    }

    private static FrameworkElement[] Nodes(DependencyObject root)=>CompactWidgetStyleTests.Descendants(root).OfType<FrameworkElement>().ToArray();
    private static bool SamePaint(Brush? actual,Brush? expected)=>actual?.ToString()==expected?.ToString()&&actual?.Opacity==expected?.Opacity;
}
