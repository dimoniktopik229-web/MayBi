using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Pictures of the dark squares, the desktop widgets and the notes on a clear background, first from the preview
// methods used by Settings and then from the real desktop windows:
// --diagnostics <dir> --isolated-diagnostics --widget-look-preview-only
internal static class WidgetLookPreviewDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Widget look previews require isolated diagnostics.");
        Directory.CreateDirectory(directory);
        var s=app.Settings;s.UiLanguage="ru";Localization.Configure(s);s.ReduceMotion=true;s.Clock24Hour=true;s.WeatherCity="Душанбе";s.MayFinderStyle="Glass";
        s.MiniWidgetLook="Tile";s.MiniWidgetValuesBelow=true;s.MayFinderMonitoringMoveEnabled=false;app.ChangeSettings();
        var now=new DateTime(2026,12,22,12,30,0);
        (string Id,double Percent)[] pins=[("cpu",34),("ram",61),("gpu",18),("network",0),("disk-activity",8),("disk",72),("disk:D:",45),("battery",80),("clock",100)];
        StackPanel Row(Settings settings)
        {
            var row=new StackPanel{Orientation=Orientation.Horizontal};
            foreach(var (id,percent) in pins)
            {
                var pin=MayFinderEdgeMonitoring.PinPreview(settings,id,id,percent,204800,1048576,now:now);pin.Margin=new(6);pin.VerticalAlignment=VerticalAlignment.Top;row.Children.Add(pin);
            }
            return row;
        }
        foreach(var (name,size,below,look) in new[]{("small","Small",true,"Tile"),("medium","Medium",true,"Tile"),("large","Large",true,"Tile"),("no-numbers","Medium",false,"Tile"),("classic-below","Medium",true,"Classic"),("classic","Medium",false,"Classic")})
            Save(Row(new Settings{MiniWidgetLook=look,MiniWidgetSize=size,MiniWidgetValuesBelow=below,MayFinderStyle="Dark",Clock24Hour=true}),directory,"pins-"+name);

        CustomWidgetDefinition Card(string name,string background,string text,params string[] blocks)=>new(){Name=name,Background=background,TextColor=text,MetricFill=true,Blocks=[..blocks]};
        foreach(string background in WidgetLook.Backgrounds.Where(id=>id.Length>0))
        {
            var row=new StackPanel{Orientation=Orientation.Horizontal};
            foreach(var spec in new[]{Card("Часы",background,"White","clock"),Card("Компьютер",background,"White","cpu","ram","gpu"),Card("Погода",background,"White","weather"),Card("Сеть",background,"White","network","upload","uptime")})
            {
                var card=CustomWidgetBuilderPreview.Card(s,spec);card.Margin=new(10);card.VerticalAlignment=VerticalAlignment.Top;row.Children.Add(card);
            }
            Save(row,directory,"cards-"+background.ToLowerInvariant());
        }
        var variants=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var (width,text) in new[]{(180,"White"),(220,"Wallpaper"),(340,"Accent")})
        {
            var spec=Card("Часы","Dark",text,"clock");spec.Width=width;var card=CustomWidgetBuilderPreview.Card(s,spec);card.Margin=new(10);card.VerticalAlignment=VerticalAlignment.Top;variants.Children.Add(card);
        }
        Save(variants,directory,"cards-sizes-and-text");
        var notes=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(string look in WidgetLook.Notes){var note=WidgetLook.NotePreview(look,"Покупки\nМолоко, хлеб,\nкофе");note.Margin=new(10);notes.Children.Add(note);}
        Save(notes,directory,"notes");

        // The same things as they stand on the desktop.
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
        s.MayFinderMonitoringDirection="Horizontal";s.MayFinderMonitoringAutoHide=false;s.HideFullscreen=s.HideMaximized=false;
        s.CustomIslandWidgets=[Card("Часы","Dark","White","clock"),Card("Компьютер","Glass","White","cpu","ram","gpu"),Card("Погода","Color","White","weather"),Card("Обычный","","White","cpu","ram")];
        for(int index=0;index<s.CustomIslandWidgets.Count;index++){s.CustomIslandWidgets[index].AutoHide=false;s.CustomIslandWidgets[index].Position=new(){Monitor=screen.DeviceName,X=.1+index*.25,Y=.3};}
        app.ChangeSettings();await Task.Delay(500);
        var rail=app.MayFinder!.EdgeMonitoring!;double scale=Native.Scale(screen);
        var work=new Rect(screen.WorkingArea.X,screen.WorkingArea.Y,screen.WorkingArea.Width,screen.WorkingArea.Height);
        rail.DiagnosticShow(work,scale,"BottomLeft",["C:"],(MayFinderEdgeDemand)255,true);await Task.Delay(400);rail.UpdateLayout();
        StartVisualDiagnostics.Save(rail,Path.Combine(directory,"live-rail.png"),2);
        check("The live rail shows eight dark squares",Diagnostics.Descendants(rail).OfType<Button>().Count()==8);
        s.MayFinderMonitoringPositions["clock"]=new(){Monitor=screen.DeviceName,X=.5,Y=.5};app.ChangeSettings();await Task.Delay(400);
        var free=rail.FloatingWindows.SingleOrDefault();
        check("A moved clock is a window as tall as the square and its number",free is {Width:<=37}&&Math.Abs(free.Height-52)<1.5);
        if(free!=null)StartVisualDiagnostics.Save(free,Path.Combine(directory,"live-clock.png"),2);
        int live=0;
        foreach(var window in app.Tools.CustomWidgetsService!.Windows){window.UpdateLayout();StartVisualDiagnostics.Save(window,Path.Combine(directory,"live-card-"+live+++".png"),2);}
        check("Four live widgets were drawn",live==4);
        foreach(string look in WidgetLook.Notes)
        {
            s.NoteLook=look;app.ChangeSettings();var service=app.Tools.DesktopNotes;
            if(service.Document.Items.Count==0){var made=service.Create();service.Update(made,"Покупки\nМолоко, хлеб,\nкофе");}
            await Task.Delay(300);var note=service.Windows.First();note.UpdateLayout();
            check("The live note took the look "+look,note.Look==look&&note.IsVisible);
            StartVisualDiagnostics.Save(note,Path.Combine(directory,"live-note-"+look.ToLowerInvariant()+".png"),2);
            note.Activate();note.FocusEditor();await Task.Delay(200);note.UpdateLayout();
            StartVisualDiagnostics.Save(note,Path.Combine(directory,"live-note-"+look.ToLowerInvariant()+"-editing.png"),2);
            System.Windows.Input.Keyboard.ClearFocus();await Task.Delay(100);
        }
        rail.Hide();
    }

    private static void Save(FrameworkElement element,string directory,string name)
    {
        element.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));element.Arrange(new Rect(element.DesiredSize));element.UpdateLayout();
        StartVisualDiagnostics.Save(element,Path.Combine(directory,name+".png"),2);
    }
}
