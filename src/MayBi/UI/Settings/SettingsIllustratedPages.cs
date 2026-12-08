using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private string? illustratedPreviewId;
    private Action<string,bool>? illustratedPreview;
    private static bool UsesIllustratedSettings(string category)=>category is "Application" or WindowsIntegrationCategory or StartMenuAppearanceCategory or SettingsWindowAppearanceCategory or "Notifications" or "Performance" or "Appearance" or IslandPetCategory or "Ambience" or "WidgetBuilder" || UsesGeometryPage(category);
    private static string GeneralControlId(string id)=>"general-control:"+id;
    private static string IllustratedControlId(string id)=>"illustrated-control:"+id;
    private void ShowIllustratedPreview(string id)=>illustratedPreview?.Invoke(id,true);

    private void BuildIllustratedSettings(GeneralGroup[] groups,IReadOnlyDictionary<string,FrameworkElement> controls,
        Func<string,FrameworkElement> createSample,IReadOnlyDictionary<string,FrameworkElement>? supplements=null,
        Func<FrameworkElement>? createOverview=null)
    {
        string category=current;
        bool general=category is "Application" or WindowsIntegrationCategory;
        bool neutral=category==WindowsIntegrationCategory;
        bool rail=UsesDesktopPreviewRail(category);
        var sections=new List<GeneralSectionCard>();
        var rows=new Dictionary<string,GeneralRow>(StringComparer.Ordinal);
        var overviewGroup=groups.First(group=>ShowAllSettings||EssentialSetting(category,group.Section));
        var overview=overviewGroup.Options[0];
        FrameworkElement? overviewContent=null;
        string? open=null;
        void PublishOverview()
        {
            bool desk=rail&&CardDesktopPages.Contains(category);
            appearancePreviewName.Text=desk?CategoryTitle(category):Localization.Text(neutral?"Windows integration":createOverview==null?overview.Title:overviewGroup.Title);
            appearancePreviewValue.Text="";
            // Pages drawn on the card desktop open on the person's own desktop; a row still shows its own scene.
            appearancePreviewBody.Child=overviewContent??=desk?CardDesktop(category):StageForCard(createOverview?.Invoke()??createSample(overview.Id));
        }
        void ShowOverview(){Show(null);PublishOverview();}
        void Show(string? id,bool reveal=false)
        {
            if(rail&&open!=id)appearanceRailScroll?.ScrollToTop();
            if(open!=null && open!=id)
            {
                var previous=rows[open];
                previous.Scene.Child=null;
                previous.Scene.Visibility=Visibility.Collapsed;
                if(previous.Report!=null)previous.Report.Visibility=Visibility.Collapsed;
                previous.Frame.BorderBrush=NeutralRowDivider();
                if(!neutral)
                {
                    previous.Frame.BorderThickness=new(0,0,0,1);
                    previous.Frame.CornerRadius=new(0);
                    previous.Frame.Background=Brushes.Transparent;
                }
                previous.Preview.Background=Brushes.Transparent;
                AutomationProperties.SetItemStatus(previous.Preview,Localization.Text("Not selected"));
            }
            bool wasComparingDesktopMenus=ComparingDesktopMenus;
            open=illustratedPreviewId=id;
            if(wasComparingDesktopMenus!=ComparingDesktopMenus)refreshSettingsLayout?.Invoke();
            if(id==null)return;
            var row=rows[id];
            // Notification rows open on the person's own desktop, the alert coming out of their island.
            var desktopScene=rail&&category=="Notifications"?NotificationCardScene(id):null;
            if(rail)
            {
                appearancePreviewBody.Child=desktopScene??StageForCard(id=="resetPage"?IllustratedResetSample(category):createSample(id));
                // Over a desktop the caption stays short, so it does not cover the island.
                appearancePreviewName.Text=desktopScene!=null&&groups.SelectMany(g=>g.Options).FirstOrDefault(o=>o.Id==id) is {} named
                    ?Localization.Text(named.Title):AutomationProperties.GetName(row.Preview);
                appearancePreviewValue.Text="";
                row.Scene.Visibility=Visibility.Collapsed;
            }
            else
            {
                row.Scene.Child=id=="resetPage"?IllustratedResetSample(category):createSample(id);
                row.Scene.Visibility=Visibility.Visible;
            }
            if(row.Report!=null)row.Report.Visibility=Visibility.Visible;
            row.Frame.BorderBrush=SettingsTheme.NeutralAccent;
            if(!neutral)
            {
                row.Frame.BorderThickness=new(2,0,0,1);
                row.Frame.CornerRadius=new(0);
                row.Frame.Background=Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.SelectionSurface;
            }
            row.Preview.Background=Brushes.Transparent;
            AutomationProperties.SetItemStatus(row.Preview,Localization.Text("Selected"));
            if(reveal&&!rail)
            {
                _=Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>
                {
                    if(row.Scene.IsVisible && illustratedPreviewId==id)row.Scene.BringIntoView();
                });
            }
        }
        illustratedPreview=(id,reveal)=> { if(rows.ContainsKey(id))Show(id,reveal); };

        void Arrange()
        {
            foreach(var (frame,_) in sections)
                frame.Visibility=ShowAllSettings||EssentialSetting(category,(string)frame.Tag)?Visibility.Visible:Visibility.Collapsed;
        }

        foreach(var group in groups)
        {
            var body=new StackPanel { Margin=new(12,10,12,6) };
            foreach(var option in group.Options)
            {
                controls.TryGetValue(option.Id,out var control);
                var row=CreateGeneralRow(option,control,()=>Show(rail?option.Id:open==option.Id?null:option.Id,true),general,
                    supplements?.GetValueOrDefault(option.Id),neutral);
                if(rail)
                {
                    row.Preview.Content=Icons.Create("eye",14,SettingsTheme.Quiet);
                    row.Frame.PreviewMouseLeftButtonDown+=(_,_)=>Show(option.Id);
                    row.Frame.GotKeyboardFocus+=(_,_)=>Show(option.Id);
                }
                rows.Add(option.Id,row);
                bool hasSupplement=supplements?.GetValueOrDefault(option.Id)!=null;
                row.Frame.SetValue(CompatibleEditorRowProperty,hasSupplement?0:control is CheckBox?1:control is ComboBox?2:0);
                body.Children.Add(row.Frame);
                void Update()
                {
                    if(option.Id=="all")Arrange();
                    overviewContent=null;
                    Show(option.Id);
                }
                // Bind to the editor, which may host the number field and slider or regenerated app switches.
                if(control!=null)
                {
                    control.AddHandler(Selector.SelectionChangedEvent,new SelectionChangedEventHandler((_,_)=>Update()));
                    control.AddHandler(ToggleButton.CheckedEvent,new RoutedEventHandler((_,_)=>Update()));
                    control.AddHandler(ToggleButton.UncheckedEvent,new RoutedEventHandler((_,_)=>Update()));
                    control.AddHandler(RangeBase.ValueChangedEvent,new RoutedPropertyChangedEventHandler<double>((_,_)=>Update()));
                    control.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler((_,_)=>Update()));
                }
            }
            var card=CreateGeneralTile(group,body,general);
            if(rail)PairCompatibleEditorRows(card.Frame);
            sections.Add(card);
            page.Children.Add(card.Frame);
            card.Disclosure.Expanded+=(_,args)=>
            {
                if(!ReferenceEquals(args.Source,card.Disclosure))return;
                foreach(var section in sections)
                    if(section!=card&&section.Disclosure.IsExpanded)section.Disclosure.IsExpanded=false;
                Arrange();
                if(illustratedPreviewId is string id&&group.Options.Any(option=>option.Id==id))Show(id);
                else if(rail&&group.Options.Length>0)Show(group.Options[0].Id);
            };
            card.Disclosure.Collapsed+=(_,args)=>
            {
                if(!ReferenceEquals(args.Source,card.Disclosure))return;
                if(open!=null&&group.Options.Any(option=>option.Id==open))Show(null);
                Arrange();
            };
        }

        if(!general)
        {
            var option=new GeneralOption("resetPage","Reset this category","Stages the standard values for this page.","reset");
            var button=GeneralAction(option.Title,"Reset preferences",()=>ResetPreferences(category));
            var row=CreateGeneralRow(option,button,()=>Show(open==option.Id?null:option.Id,true),false);
            rows.Add(option.Id,row);
            row.Frame.Margin=new(0,1,0,12);
            page.Children.Add(row.Frame);
            if(illustratedPreviewId==option.Id)Show(option.Id);
        }

        Arrange();
        restoreWorkspacePreview=ShowOverview;
        if(illustratedPreviewId==null)ShowOverview();
    }

    private static FrameworkElement IllustratedScene(string id,string glyph,string title,FrameworkElement content,string note="")
    {
        var stack=new StackPanel();
        var mark=IllustratedGlyph(glyph,18,HomeAccentInk());
        mark.Margin=new(0,0,9,0);
        var label=UI.Caption(title,13,HomeAccentInk());
        label.FontWeight=FontWeights.SemiBold;
        var heading=new DockPanel { Children={mark,label} };
        heading.Margin=new(0,0,0,10);
        stack.Children.Add(heading);
        stack.Children.Add(content);
        if(note.Length>0)
        {
            var detail=UI.Caption(note,11,SettingsTheme.Quiet);
            detail.Margin=new(0,8,0,0);
            stack.Children.Add(detail);
        }
        var scene=new GeneralPreviewSurface
        {
            Background=GeneralSceneBackground(),BorderBrush=SettingsTheme.Line,BorderThickness=new(1),
            CornerRadius=new(12),Padding=new(12),Child=stack
        };
        AutomationProperties.SetAutomationId(scene,"illustrated-scene:"+id);
        AutomationProperties.SetName(scene,Localization.Text(title));
        return scene;
    }

    private static FrameworkElement IllustratedResetSample(string category)
    {
        bool notifications=category=="Notifications";
        return IllustratedScene("resetPage","reset","Category reset",
            GeneralTiles(3,
                GeneralTile(notifications?"bell":"chip",notifications?"Notification preferences":"Two performance settings",
                    notifications?"Delivery, quiet hours, sounds, filters and downloads":"Economy mode and WPF rendering"),
                GeneralTile("sliders","Draft","Standard values are staged"),
                GeneralTile("backup","Apply changes","MayBi saves a backup before applying")));
    }

    private ComboBox IllustratedChoice<T>(IEnumerable<(T Key,string Label)> values,T selected,Action<T> stage)
    {
        var choice=new ComboBox { SelectedValuePath="Tag",HorizontalContentAlignment=HorizontalAlignment.Stretch };
        foreach(var (key,label) in values)choice.Items.Add(new ComboBoxItem { Tag=key,Content=Localization.Text(label) });
        choice.SelectedValue=selected;
        choice.SelectionChanged+=(_,_) =>
        {
            if(choice.SelectedValue is T value){stage(value);Save();}
        };
        return choice;
    }

    private FrameworkElement IllustratedSlider(double value,double min,double max,string unit,Action<double> stage,double step=1,
        Func<bool>? canStage=null,bool adaptive=false)
    {
        string Format(double n)=>n.ToString("0",CultureInfo.InvariantCulture);
        var slider=new Slider { Minimum=min,Maximum=max,Value=value,TickFrequency=step,IsSnapToTickEnabled=true };
        var input=UI.Input("Enter exact value",Format(value));
        input.Width=46;
        input.Margin=new(8,0,0,0);
        input.Padding=new(5,4,5,4);
        input.HorizontalContentAlignment=HorizontalAlignment.Right;
        var suffix=UI.Caption(unit,11,SettingsTheme.Quiet);
        suffix.Margin=new(4,0,0,0);
        var row=new DockPanel
        {
            Width=adaptive?double.NaN:203,MaxWidth=203,
            HorizontalAlignment=adaptive?HorizontalAlignment.Stretch:HorizontalAlignment.Left
        };
        if(adaptive)slider.MinWidth=24;
        DockPanel.SetDock(suffix,Dock.Right);
        DockPanel.SetDock(input,Dock.Right);
        row.Children.Add(suffix);
        row.Children.Add(input);
        row.Children.Add(slider);
        slider.ValueChanged+=(_,_) =>
        {
            if(!input.IsKeyboardFocusWithin)input.Text=Format(slider.Value);
            if(canStage?.Invoke()==false)return;
            stage(slider.Value);
            Save();
        };
        void Commit()
        {
            if(double.TryParse(input.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out double candidate) && double.IsFinite(candidate))
                slider.Value=Math.Clamp(Math.Round(candidate/step)*step,min,max);
            input.Text=Format(slider.Value);
        }
        input.LostKeyboardFocus+=(_,_)=>Commit();
        input.KeyDown+=(_,e)=> { if(e.Key==Key.Enter){Commit();e.Handled=true;} };
        return row;
    }
}
