using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class FloatingNoteZoneEditor
{
    internal static string Status(FloatingNoteZoneStatus status)=>Localization.Text(status switch
    {
        FloatingNoteZoneStatus.Disabled=>"Enable and save the floating note zone first.",
        FloatingNoteZoneStatus.Disconnected=>"The selected note display is disconnected. Select another display or disable the zone.",
        FloatingNoteZoneStatus.Full=>"The note zone has no room. Enlarge it, reduce the gap, or move a note. No positions were changed.",
        FloatingNoteZoneStatus.Empty=>"There are no visible floating notes on the selected display.",
        FloatingNoteZoneStatus.Changed=>"Notes or display geometry changed. Preview the arrangement again.",
        FloatingNoteZoneStatus.LimitReached=>"You have reached the limit of 100 floating notes. Delete a note before adding another.",
        FloatingNoteZoneStatus.SaveFailed=>"Could not save floating note positions. No positions were changed.",
        _=>"Floating notes arranged."
    });

    internal static FrameworkElement Build(App app,Func<FloatingNotesService?> service,Settings? draftSettings=null,Action? stage=null)
    {
        var settings=draftSettings??app.Settings;
        var draft=FloatingNoteZonePlacement.Normalize(settings.FloatingNoteZone);
        var controls=new StackPanel{Margin=new(0,4,0,4)};
        controls.Children.Add(UI.Caption("New notes use the selected zone. Moving existing notes takes a separate confirmation.",11,MayFinderAppearance.Muted));
        var toggle=new CheckBox{Content=Localization.Text("Use floating note zone"),IsChecked=draft.Enabled,Margin=new(0,6,0,4)};
        UI.LocalizedName(toggle,"Use floating note zone");controls.Children.Add(toggle);

        var displays=WorkspaceService.Screens();
        var options=new[]{(Id:"",Label:Localization.Text("Primary display"))}.Concat(displays.Select((display,index)=>(Id:display.Id,Label:Localization.Format("Display {0}",index+1)+" · "+display.Device))).ToList();
        if(!options.Any(option=>option.Id==draft.Monitor))options.Add((draft.Monitor,Localization.Text("Disconnected display")));
        var monitor=new ComboBox{ItemsSource=options.Select(option=>option.Label),SelectedIndex=options.FindIndex(option=>option.Id==draft.Monitor),Margin=new(0,0,0,5)};
        UI.LocalizedName(monitor,"Note zone display");controls.Children.Add(UI.Caption("Note zone display",11,MayFinderAppearance.Muted));controls.Children.Add(monitor);

        var preview=new Preview(settings){Height=132,Margin=new(0,6,0,3)};
        UI.LocalizedName(preview,"Note placement preview");
        var legend=UI.Caption("Example note positions",11,MayFinderAppearance.Muted);
        var status=UI.Text("",11,MayFinderAppearance.Muted);status.TextWrapping=TextWrapping.Wrap;
        var actions=new WrapPanel{Margin=new(0,5,0,3)};
        FloatingNoteZonePlan? pending=null;
        bool syncing=false;
        var inputs=new List<Action>();
        var confirm=new Button{Content=Localization.Text("Confirm note arrangement"),Visibility=Visibility.Collapsed};
        var cancel=new Button{Content=Localization.Text("Cancel"),Visibility=Visibility.Collapsed};
        UI.LocalizedName(confirm,"Confirm note arrangement");UI.LocalizedName(cancel,"Cancel");
        Motion.Button(confirm);Motion.Button(cancel);
        confirm.Click+=(_,_)=>Apply();cancel.Click+=(_,_)=>Edit(draft);

        void Refresh()
        {
            syncing=true;foreach(var input in inputs)input();syncing=false;
            bool showPlan=pending?.Status==FloatingNoteZoneStatus.Ready;
            confirm.Visibility=cancel.Visibility=showPlan?Visibility.Visible:Visibility.Collapsed;
            legend.Text=Localization.Text(showPlan?"Outline: current positions · filled: planned positions":"Example note positions");
            preview.Update(FloatingNoteZonePlacement.Display(draft,displays),draft,showPlan?pending:null);
        }
        void Edit(FloatingNoteZonePreferences update)
        {
            draft=FloatingNoteZonePlacement.Normalize(update);
            pending=null;status.Text="";Refresh();
            if(stage!=null && settings.FloatingNoteZone!=draft){settings.FloatingNoteZone=draft;stage();}
        }
        void SliderRow(string label,int min,int max,string unit,Func<FloatingNoteZonePreferences,int> read,Func<FloatingNoteZonePreferences,int,FloatingNoteZonePreferences> write)
        {
            var row=new DockPanel{Margin=new(0,4,0,0)};
            var value=UI.Text("",11,MayFinderAppearance.Muted);DockPanel.SetDock(value,Dock.Right);row.Children.Add(value);row.Children.Add(UI.Caption(label,11,MayFinderAppearance.Muted));controls.Children.Add(row);
            var slider=new Slider{Minimum=min,Maximum=max,TickFrequency=1,IsSnapToTickEnabled=true,Value=read(draft),SmallChange=1,LargeChange=5};
            UI.LocalizedName(slider,label);controls.Children.Add(slider);
            inputs.Add(()=>{slider.Value=read(draft);value.Text=read(draft)+unit;});
            slider.ValueChanged+=(_,_)=>{if(!syncing)Edit(write(draft,(int)Math.Round(slider.Value)));};
        }
        toggle.Click+=(_,_)=>Edit(draft with{Enabled=toggle.IsChecked==true});
        monitor.SelectionChanged+=(_,_)=>{if(monitor.SelectedIndex>=0)Edit(draft with{Monitor=options[monitor.SelectedIndex].Id});};
        SliderRow("Note zone left",0,95,"%",z=>z.Left,(z,v)=>z with{Left=v});
        SliderRow("Note zone top",0,95,"%",z=>z.Top,(z,v)=>z with{Top=v});
        SliderRow("Note zone width",5,100,"%",z=>z.Width,(z,v)=>z with{Width=v});
        SliderRow("Note zone height",5,100,"%",z=>z.Height,(z,v)=>z with{Height=v});
        SliderRow("Gap between notes",0,64," "+Localization.Text("px"),z=>z.Gap,(z,v)=>z with{Gap=v});
        controls.Children.Add(legend);controls.Children.Add(preview);controls.Children.Add(actions);controls.Children.Add(status);

        if(stage==null)actions.Children.Add(UI.CaptionButton("Save note zone",()=>
        {
            pending=null;
            var previous=app.Settings.FloatingNoteZone;
            app.Settings.FloatingNoteZone=draft;app.ChangeSettingsNow();
            if(!app.SettingsSaveSucceeded)app.Settings.FloatingNoteZone=previous;
            status.Text=Localization.Text(app.SettingsSaveSucceeded?"Note zone saved. Existing notes stayed in place.":"Could not save the floating note zone.");
            Refresh();
        }));
        actions.Children.Add(UI.CaptionButton("Preview existing notes arrangement",()=>
        {
            pending=null;
            if(draft!=app.Settings.FloatingNoteZone)status.Text=Localization.Text(stage==null?"Save the zone before previewing existing notes.":"Apply settings before previewing the arrangement of existing notes.");
            else if(service()?.PlanZoneArrangement() is {} plan)
            {
                pending=plan;
                status.Text=plan.Status==FloatingNoteZoneStatus.Ready?Localization.Format("Notes in the arrangement: {0}",plan.Items.Length):Status(plan.Status);
            }
            else status.Text=Localization.Text("Floating notes are unavailable.");
            Refresh();
        }));
        actions.Children.Add(confirm);actions.Children.Add(cancel);Refresh();
        return new Expander{Header=Localization.Text("Note placement zone"),Content=controls,Margin=new(0,5,0,6)};

        void Apply()
        {
            if(pending is not {Status:FloatingNoteZoneStatus.Ready} plan)return;
            status.Text=Status(service()?.ApplyZoneArrangement(plan)??FloatingNoteZoneStatus.Changed);
            pending=null;Refresh();
        }
    }

    private sealed class Preview(Settings settings):FrameworkElement
    {
        private DesktopScreen? display;
        private FloatingNoteZonePreferences? zone;
        private FloatingNoteZonePlan? arrangement;
        internal void Update(DesktopScreen? screen,FloatingNoteZonePreferences preferences,FloatingNoteZonePlan? plan)
        {display=screen;zone=preferences;arrangement=plan;InvalidateVisual();}
        protected override void OnRender(DrawingContext drawing)
        {
            base.OnRender(drawing);
            if(display is not {} screen||zone is not {} preferences||screen.Work.IsEmpty||ActualWidth<8||ActualHeight<8)return;
            var work=screen.Work;
            double scale=Math.Min((ActualWidth-6)/work.Width,(ActualHeight-6)/work.Height);
            var canvas=new Rect((ActualWidth-work.Width*scale)/2,(ActualHeight-work.Height*scale)/2,work.Width*scale,work.Height*scale);
            Rect Map(Rect bounds)=>new(canvas.X+(bounds.X-work.X)*scale,canvas.Y+(bounds.Y-work.Y)*scale,bounds.Width*scale,bounds.Height*scale);
            var line=new Pen(MayFinderAppearance.Line,1);
            var accent=Accessibility.HighContrast?SystemColors.HighlightBrush:ThemePalette.AccentBrush(ThemeSurface.Island, settings);
            drawing.DrawRoundedRectangle(MayFinderAppearance.Surface,line,canvas,6,6);
            var zoneBounds=FloatingNoteZonePlacement.Bounds(screen,preferences);
            if(zoneBounds.IsEmpty)return;
            drawing.DrawRectangle(null,new Pen(preferences.Enabled?accent:MayFinderAppearance.Muted,1){DashStyle=DashStyles.Dash},Map(zoneBounds));
            if(!preferences.Enabled)return;
            drawing.PushClip(new RectangleGeometry(canvas));
            if(arrangement is {} plan)
            {
                var outline=new Pen(MayFinderAppearance.Muted,1){DashStyle=DashStyles.Dot};
                foreach(var note in plan.Items)
                {
                    var origin=FloatingNoteZonePlacement.Position(screen,note.Note);
                    if(!origin.IsEmpty&&double.IsFinite(origin.X)&&double.IsFinite(origin.Y))drawing.DrawRoundedRectangle(null,outline,Map(origin),2,2);
                }
                foreach(var note in plan.Items)drawing.DrawRoundedRectangle(accent,line,Map(note.Bounds),2,2);
            }
            else
            {
                var first=FloatingNoteZonePlacement.FindSlot(zoneBounds,screen.Scale,preferences.Gap,[]);
                if(!first.IsEmpty)
                {
                    drawing.DrawRoundedRectangle(accent,line,Map(first),2,2);
                    var second=FloatingNoteZonePlacement.FindSlot(zoneBounds,screen.Scale,preferences.Gap,[first]);
                    if(!second.IsEmpty)drawing.DrawRoundedRectangle(accent,line,Map(second),2,2);
                }
            }
            drawing.Pop();
        }
    }
}
