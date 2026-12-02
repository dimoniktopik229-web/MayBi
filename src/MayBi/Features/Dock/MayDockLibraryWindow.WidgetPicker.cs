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

namespace MayBi;

internal sealed partial class MayDockLibraryWindow
{
    private Button? addWidgetAction;
    private Grid? widgetPicker;
    private Panel? widgetPickerHost;
    private string? widgetPickerPageId;
    private TextBox? widgetPickerSearch;
    private Action? refreshWidgetPicker;

    private void ShowWidgetChoices()
    {
        if(!Editing||CurrentPageSettings is not {} page)return;
        if(widgetPicker!=null){widgetPickerSearch?.Focus();return;}
        if(menu!=null)menu.IsOpen=false;
        widgetPickerPageId=page.Id;
        var draft=new MayDockLibraryWidget{Kind=MayDockLibraryExtras.WidgetKinds[0]};
        var backdrop=new Grid
        {
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#38141B20")
        };
        KeyboardNavigation.SetTabNavigation(backdrop,KeyboardNavigationMode.Cycle);
        AutomationProperties.SetAutomationId(backdrop,"LibraryWidgetPicker");
        UI.LocalizedName(backdrop,"Choose a page widget");
        var frame=new Border
        {
            CornerRadius=new(16),Background=Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(UI.Brush("#FC202829"),app.Settings,minimumAlpha:.98),
            BorderBrush=Line,BorderThickness=new(1),Padding=new(18),Margin=new(8),MaxWidth=1100,MaxHeight=860,
            VerticalAlignment=VerticalAlignment.Center,SnapsToDevicePixels=true
        };
        backdrop.Children.Add(frame);
        var shell=new Grid();
        shell.RowDefinitions.Add(new(){Height=GridLength.Auto});
        shell.RowDefinitions.Add(new(){Height=new(1,GridUnitType.Star)});
        shell.RowDefinitions.Add(new(){Height=GridLength.Auto});
        frame.Child=shell;
        var heading=new DockPanel{Margin=new(0,0,0,12),LastChildFill=true};
        var cancel=PickerButton("Close widget catalog","LibraryWidgetPickerClose",CloseWidgetPicker);
        cancel.Width=34;cancel.Margin=new(8,0,0,0);
        cancel.Content=new TextBlock{Text="×",Foreground=Ink,FontSize=20};
        DockPanel.SetDock(cancel,Dock.Right);heading.Children.Add(cancel);
        var headingText=new StackPanel();
        headingText.Children.Add(new TextBlock{Text=Localization.Text("Choose a page widget"),Foreground=Ink,FontSize=20,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
        headingText.Children.Add(new TextBlock{Text=Localization.Text("Synthetic examples · no personal data or live sampling"),Foreground=Muted,FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new(0,3,0,0)});
        heading.Children.Add(headingText);shell.Children.Add(heading);

        var body=new Grid();
        body.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
        body.ColumnDefinitions.Add(new(){Width=new(338)});
        body.RowDefinitions.Add(new(){Height=GridLength.Auto});
        body.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var outerScroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,IsTabStop=false};
        Grid.SetRow(outerScroll,1);shell.Children.Add(outerScroll);

        var catalog=new StackPanel{Margin=new(0,0,16,0),VerticalAlignment=VerticalAlignment.Top};
        body.Children.Add(catalog);
        var searchLabel=new TextBlock{Text=Localization.Text("Search widgets"),Foreground=Muted,FontSize=12,Margin=new(0,0,0,4)};
        var query=new TextBox{Background=Fill,Foreground=Ink,CaretBrush=Ink,BorderBrush=Line,Padding=new(9,6,9,6),FontSize=14,Margin=new(0,0,0,10),MaxLength=80};
        UI.LocalizedName(query,"Search widgets");AutomationProperties.SetAutomationId(query,"LibraryWidgetSearch");
        catalog.Children.Add(searchLabel);catalog.Children.Add(query);widgetPickerSearch=query;
        var noResults=new TextBlock{Text=Localization.Text("No matching widgets"),Foreground=Muted,TextWrapping=TextWrapping.Wrap,Visibility=Visibility.Collapsed};
        catalog.Children.Add(noResults);
        var gallery=new UniformGrid{Columns=2,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Top};
        AutomationProperties.SetAutomationId(gallery,"LibraryWidgetGallery");
        var thumbScroll=new ScrollViewer{Content=gallery,MaxHeight=560,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,IsTabStop=false};
        catalog.Children.Add(thumbScroll);
        var cards=new Dictionary<string,RadioButton>(StringComparer.Ordinal);
        var detail=new Border{BorderBrush=Line,BorderThickness=new(1,0,0,0),Padding=new(14,0,0,0)};
        Grid.SetColumn(detail,1);body.Children.Add(detail);
        var properties=new StackPanel();detail.Child=properties;
        var title=new TextBlock{Foreground=Ink,FontSize=17,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap};
        var description=new TextBlock{Foreground=Muted,FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new(0,4,0,9)};
        properties.Children.Add(title);properties.Children.Add(description);
        var bigger=new Border{Background=Fill,CornerRadius=new(14),Height=212,Padding=new(6),Margin=new(0,0,0,10)};
        UI.LocalizedName(bigger,"Widget preview");AutomationProperties.SetAutomationId(bigger,"LibraryWidgetPreview");
        properties.Children.Add(bigger);
        void DetailLabel(string caption)=>properties.Children.Add(new TextBlock{Text=Localization.Text(caption),Foreground=Muted,FontSize=12,Margin=new(0,2,0,4)});
        DetailLabel("Widget size");
        var sizeStrip=new WrapPanel();properties.Children.Add(sizeStrip);
        var dimensions=new TextBlock{Foreground=Muted,FontSize=12,Margin=new(0,3,0,8),TextWrapping=TextWrapping.Wrap};
        AutomationProperties.SetAutomationId(dimensions,"LibraryWidgetDimensions");properties.Children.Add(dimensions);
        var metricOptions=new StackPanel();
        properties.Children.Add(metricOptions);
        var meterPanel=new StackPanel();
        var meterChoices=new WrapPanel();
        meterPanel.Children.Add(new TextBlock{Text=Localization.Text("Meter style"),Foreground=Muted,FontSize=12,Margin=new(0,3,0,4)});
        meterPanel.Children.Add(meterChoices);metricOptions.Children.Add(meterPanel);
        var tint=PickerCombo(metricOptions,"Widget tint","LibraryWidgetTint",CustomWidgetCatalog.Tints,id=>Localization.Text(id),"Neutral");
        var labels=PickerCheck(metricOptions,"Show widget labels","LibraryWidgetLabels",true);
        var visibility=PickerCombo(properties,"Widget visibility","LibraryWidgetVisibility",WidgetPresentation.LibraryModes,id=>Localization.Text(WidgetPresentation.ChoiceCaption(id)),"Always");
        var missing=PickerCheck(properties,"Preview unavailable data","LibraryWidgetMissing",false);
        var browsing=PickerCheck(properties,"Preview outside edit mode","LibraryWidgetBrowsing",false);
        var status=new TextBlock{Foreground=Muted,FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new(0,5,0,9)};
        AutomationProperties.SetAutomationId(status,"LibraryWidgetStatus");
        AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
        var footer=new DockPanel{Margin=new(0,10,0,0),LastChildFill=true};Grid.SetRow(footer,2);shell.Children.Add(footer);
        Button? apply=null;
        void DrawPreview()
        {
            title.Text=Localization.Text(WidgetCaption(draft.Kind));description.Text=Localization.Text(WidgetDescription(draft.Kind));
            bool hasMetrics=LibraryWidgetMetrics.Blocks(draft.Kind).Length>0;
            metricOptions.Visibility=hasMetrics?Visibility.Visible:Visibility.Collapsed;
            meterPanel.Visibility=LibraryWidgetMetrics.Blocks(draft.Kind).Any(WidgetPresentation.IsMeter)?Visibility.Visible:Visibility.Collapsed;
            missing.Visibility=draft.Kind=="Clock"?Visibility.Collapsed:Visibility.Visible;
            var plan=PlanPageWidget(draft);
            dimensions.Text=Localization.Format("{0} × {1} DIP",draft.Width,draft.Height);
            if(plan.CanAdd&&(plan.DisplaySize.Width!=draft.Width||plan.DisplaySize.Height!=draft.Height))
                dimensions.Text+=" · "+Localization.Format("Fits as {0} × {1}",(int)plan.DisplaySize.Width,(int)plan.DisplaySize.Height);
            bool outside=browsing.IsChecked==true;
            bigger.Child=outside&&draft.ShowWhen=="Editing"
                ? new TextBlock{Text=Localization.Text("Hidden outside edit mode"),Foreground=Muted,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,TextWrapping=TextWrapping.Wrap}
                : WidgetPickerSample(draft,missing.Visibility==Visibility.Visible&&missing.IsChecked==true,
                    WidgetPresentation.BodyVisible(draft.ShowWhen,bigger.IsMouseOver,!outside));
            string message=plan.Destination switch
            {
                MayDockWidgetDestination.NewPage=>"No room here. A new page will be created.",
                MayDockWidgetDestination.WidgetLimit=>"This page already has the maximum number of widgets.",
                MayDockWidgetDestination.PageLimit=>"No room here and the page limit has been reached.",
                MayDockWidgetDestination.Unavailable=>"This page is not ready.",
                _=>"Fits on this page."
            };
            status.Text=Localization.Format("{0} of {1} widgets on this page",CurrentPageSettings?.Widgets.Count??0,MayDockLibraryWidgetPlacement.MaximumPerPage)
                +"\n"+Localization.Text(message);
            if(apply!=null)apply.IsEnabled=plan.CanAdd&&cards.TryGetValue(draft.Kind,out var current)&&current.Visibility==Visibility.Visible;
        }
        void ChooseKind(string id){draft.Kind=id;DrawPreview();}
        var (sampleWidth,sampleHeight)=WidgetPresentation.PageSize("Standard");
        foreach(string kind in MayDockLibraryExtras.WidgetKinds)
        {
            var sampleWidget=new MayDockLibraryWidget{Kind=kind,Width=sampleWidth,Height=sampleHeight};
            if(LibraryWidgetMetrics.Blocks(kind).Any(WidgetPresentation.IsMeter))sampleWidget.Presentation="Fill";
            var content=WidgetPickerSample(sampleWidget,false,true);
            AutomationProperties.SetAutomationId(content,"LibraryWidgetCard"+kind);
            var option=PickerRadio(WidgetCaption(kind),"LibraryWidgetKind"+kind,"library-widget-kind",content,widgetCard:true);
            option.Margin=new(0,0,8,8);
            option.ToolTip=Localization.Text(WidgetDescription(kind));
            option.Checked+=(_,_)=>ChooseKind(kind);
            cards.Add(kind,option);gallery.Children.Add(option);
        }
        foreach(string size in WidgetPresentation.Sizes)
        {
            var option=PickerRadio(WidgetPresentation.ChoiceCaption(size),"LibraryWidgetSize"+size,"library-widget-size");
            option.Checked+=(_,_)=>{(draft.Width,draft.Height)=WidgetPresentation.PageSize(size);DrawPreview();};
            sizeStrip.Children.Add(option);
            if(size=="Standard")option.IsChecked=true;
        }
        foreach(string meter in WidgetPresentation.Meters)
        {
            var option=PickerRadio(WidgetPresentation.ChoiceCaption(meter),"LibraryWidgetMeter"+meter,"library-widget-meter");
            option.Checked+=(_,_)=>{draft.Presentation=meter;DrawPreview();};
            meterChoices.Children.Add(option);
            if(meter==draft.Presentation)option.IsChecked=true;
        }
        tint.SelectionChanged+=(_,_)=>{draft.Tint=(tint.SelectedItem as ComboBoxItem)?.Tag as string??"Neutral";DrawPreview();};
        visibility.SelectionChanged+=(_,_)=>{draft.ShowWhen=(visibility.SelectedItem as ComboBoxItem)?.Tag as string??"Always";DrawPreview();};
        void UpdateLabels(object sender,RoutedEventArgs args){draft.ShowLabels=labels.IsChecked==true;DrawPreview();}
        void UpdatePreviewState(object sender,RoutedEventArgs args)=>DrawPreview();
        labels.Checked+=UpdateLabels;labels.Unchecked+=UpdateLabels;
        missing.Checked+=UpdatePreviewState;missing.Unchecked+=UpdatePreviewState;
        browsing.Checked+=UpdatePreviewState;browsing.Unchecked+=UpdatePreviewState;
        bigger.MouseEnter+=(_,_)=>{if(browsing.IsChecked==true&&draft.ShowWhen=="Hover")DrawPreview();};
        bigger.MouseLeave+=(_,_)=>{if(browsing.IsChecked==true&&draft.ShowWhen=="Hover")DrawPreview();};
        apply=PickerButton("Add widget to page","LibraryWidgetAdd",()=>
        {
            if(!AddPageWidget(draft)){DrawPreview();return;}
            CloseWidgetPicker();
            addWidgetAction?.Focus();
            editorHint.Text=Localization.Text("Widget added. Use Undo layout change to remove it.");
        });
        apply.Background=Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(UI.Brush("#5057757D"),minimumAlpha:.4);
        apply.MinWidth=132;apply.Margin=new(9,0,0,0);apply.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(apply,Dock.Right);footer.Children.Add(apply);footer.Children.Add(status);
        query.TextChanged+=(_,_)=>
        {
            var compare=CultureInfo.CurrentCulture.CompareInfo;
            string term=query.Text.Trim();
            foreach(var (kind,card) in cards)
            {
                bool match=term.Length==0||compare.IndexOf(Localization.Text(WidgetCaption(kind)),term,CompareOptions.IgnoreCase)>=0
                    ||compare.IndexOf(Localization.Text(WidgetDescription(kind)),term,CompareOptions.IgnoreCase)>=0;
                card.Visibility=match?Visibility.Visible:Visibility.Collapsed;
            }
            var first=cards.Values.FirstOrDefault(card=>card.Visibility==Visibility.Visible);
            noResults.Visibility=first==null?Visibility.Visible:Visibility.Collapsed;
            detail.Visibility=first==null?Visibility.Collapsed:Visibility.Visible;
            if(first!=null&&cards[draft.Kind].Visibility!=Visibility.Visible)first.IsChecked=true;
            thumbScroll.ScrollToTop();DrawPreview();
        };
        query.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key is not (Key.Down or Key.Enter))return;
            (cards.Values.FirstOrDefault(card=>card.IsChecked==true&&card.Visibility==Visibility.Visible)
                ??cards.Values.FirstOrDefault(card=>card.Visibility==Visibility.Visible))?.Focus();e.Handled=true;
        };
        void Adapt()
        {
            if(shell.ActualWidth<=0)return;
            bool compact=shell.ActualWidth<680;
            body.ColumnDefinitions[1].Width=new(compact?0:338);
            Grid.SetRow(detail,compact?1:0);Grid.SetColumn(detail,compact?0:1);
            catalog.Margin=compact?new(0,0,0,9):new(0,0,16,0);
            detail.BorderThickness=compact?new(0,1,0,0):new(1,0,0,0);
            detail.Padding=compact?new(0,10,0,0):new(14,0,0,0);
            bigger.Height=compact?180:212;
            double available=shell.ActualWidth-(compact?0:354)-SystemParameters.VerticalScrollBarWidth-4;
            gallery.Columns=available>=620?3:available>=310?2:1;
            thumbScroll.MaxHeight=compact?Math.Clamp(shell.ActualHeight*.43,150,320):Math.Clamp(shell.ActualHeight-140,230,675);
        }
        shell.SizeChanged+=(_,_)=>Adapt();
        backdrop.MouseDown+=(_,e)=>{if(ReferenceEquals(e.OriginalSource,backdrop))CloseWidgetPicker();};
        Panel.SetZIndex(backdrop,20);
        widgetPicker=backdrop;refreshWidgetPicker=DrawPreview;PlaceWidgetPicker();
        cards[draft.Kind].IsChecked=true;
        DrawPreview();query.Focus();
    }

    private static string WidgetDescription(string kind)=>kind switch
    {
        "Clock"=>"Current time and date in your chosen clock format.",
        "Notes"=>"Read and edit the shared MayBi note.",
        "Calendar"=>"See upcoming calendar entries.",
        "Monitoring"=>"Processor and memory usage.",
        "Network"=>"Current download and upload rates.",
        "Storage"=>"Disk usage and activity.",
        "Battery"=>"Battery charge when Windows reports a battery.",
        "Uptime"=>"Time since Windows was started.",
        "Focus"=>"Time remaining in your focus session.",
        "Weather"=>"Temperature from the saved weather location.",
        _=>"The next calendar event and the number of upcoming events."
    };

    private FrameworkElement WidgetPickerSample(MayDockLibraryWidget widget,bool unavailable,bool bodyVisible)
    {
        var body=CreatePageWidgetBody(widget,sample:true,unavailable:unavailable);body.Visibility=bodyVisible?Visibility.Visible:Visibility.Collapsed;
        var title=PageWidgetTitle(widget);title.Margin=new(0,0,0,8);title.HorizontalAlignment=HorizontalAlignment.Center;
        var visual=PageWidgetShell(title,body);
        visual.Width=widget.Width;visual.Height=widget.Height;
        return new Viewbox{Child=visual,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,IsHitTestVisible=false,Focusable=false};
    }

    private static Button PickerButton(string caption,string id,Action action)
    {
        var button=ButtonFrame(caption,false);
        AutomationProperties.SetAutomationId(button,id);
        button.MinHeight=34;button.BorderBrush=Line;button.Background=Fill;
        button.Content=new TextBlock{Text=Localization.Text(caption),FontSize=13,Foreground=Ink,FontWeight=FontWeights.SemiBold,Margin=new(8,5,8,5),TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center};
        button.Click+=(_,_)=>action();return button;
    }

    private static RadioButton PickerRadio(string caption,string id,string group,FrameworkElement? content=null,bool widgetCard=false)
    {
        var radio=new RadioButton{GroupName=group,Background=widgetCard?Brushes.Transparent:Fill,BorderBrush=widgetCard?Brushes.Transparent:Line,BorderThickness=new(1.5),Padding=new(0),MinHeight=30,Foreground=Ink,Cursor=Cursors.Hand,Margin=new(0,0,5,4),HorizontalContentAlignment=HorizontalAlignment.Stretch};
        UI.LocalizedName(radio,caption);AutomationProperties.SetAutomationId(radio,id);
        radio.Content=content??new TextBlock{Text=Localization.Text(caption),Foreground=Ink,FontSize=12,Margin=new(7,4,7,4),TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Center};
        var frame=new FrameworkElementFactory(typeof(Border),"PickerBorder");frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(widgetCard?12:9));
        foreach(var pair in new[]{(Border.BackgroundProperty,"Background"),(Border.BorderBrushProperty,"BorderBrush"),(Border.BorderThicknessProperty,"BorderThickness")})
            frame.SetBinding(pair.Item1,new System.Windows.Data.Binding(pair.Item2){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        frame.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var template=new ControlTemplate(typeof(RadioButton)){VisualTree=frame};
        void Trigger(DependencyProperty property,Brush brush,double thickness)
        {
            var state=new Trigger{Property=property,Value=true};
            state.Setters.Add(new Setter(Border.BorderBrushProperty,brush,"PickerBorder"));
            state.Setters.Add(new Setter(Border.BorderThicknessProperty,new Thickness(thickness),"PickerBorder"));
            template.Triggers.Add(state);
        }
        Trigger(IsMouseOverProperty,Muted,1.5);
        Trigger(ToggleButton.IsCheckedProperty,Accessibility.HighContrast?SystemColors.HighlightBrush:Ink,1.5);
        Trigger(IsKeyboardFocusedProperty,Accessibility.HighContrast?SystemColors.HighlightBrush:Ink,1.5);
        radio.Template=template;return radio;
    }

    private static ComboBox PickerCombo(Panel panel,string caption,string id,IEnumerable<string> choices,Func<string,string> name,string current)
    {
        panel.Children.Add(new TextBlock{Text=Localization.Text(caption),Foreground=Muted,FontSize=12,Margin=new(0,3,0,4)});
        var combo=new ComboBox{MinHeight=28,Margin=new(0,0,0,5)};
        UI.LocalizedName(combo,caption);AutomationProperties.SetAutomationId(combo,id);
        foreach(string choice in choices)
        {
            var entry=new ComboBoxItem{Content=name(choice),Tag=choice};combo.Items.Add(entry);
            if(choice==current)combo.SelectedItem=entry;
        }
        panel.Children.Add(combo);return combo;
    }

    private static CheckBox PickerCheck(Panel panel,string caption,string id,bool current)
    {
        var check=new CheckBox{Content=new TextBlock{Text=Localization.Text(caption),TextWrapping=TextWrapping.Wrap},Foreground=Ink,IsChecked=current,Margin=new(0,4,0,4)};
        UI.LocalizedName(check,caption);AutomationProperties.SetAutomationId(check,id);panel.Children.Add(check);return check;
    }

    private void CloseWidgetPicker()=>CloseWidgetPicker(true);
    private void CloseWidgetPicker(bool returnFocus)
    {
        if(widgetPicker==null)return;
        widgetPickerHost?.Children.Remove(widgetPicker);
        widgetPicker=null;widgetPickerHost=null;widgetPickerSearch=null;widgetPickerPageId=null;refreshWidgetPicker=null;
        if(returnFocus&&addWidgetAction?.IsVisible==true)addWidgetAction.Focus();
    }

    private void PlaceWidgetPicker()
    {
        if(widgetPicker==null)return;
        // On a compact monitor, use the full library as a temporary page,
        // without changing the target board size or saved placement.
        Panel host=viewport.ActualWidth<420?root:viewport;
        if(ReferenceEquals(widgetPickerHost,host))return;
        bool hadFocus=widgetPicker.IsKeyboardFocusWithin;
        widgetPickerHost?.Children.Remove(widgetPicker);
        Grid.SetRowSpan(widgetPicker,ReferenceEquals(host,root)?3:1);
        widgetPickerHost=host;host.Children.Add(widgetPicker);
        if(hadFocus)widgetPickerSearch?.Focus();
    }

    private void RefreshOpenWidgetPicker()
    {
        if(widgetPicker==null)return;
        if(!Editing||CurrentPageSettings?.Id!=widgetPickerPageId)CloseWidgetPicker(false);
        else{PlaceWidgetPicker();refreshWidgetPicker?.Invoke();}
    }

    private bool WidgetPickerKey(KeyEventArgs e)
    {
        if(widgetPicker==null)return false;
        // Let a native ComboBox close its own drop-down before the catalog.
        if(e.Key==Key.Escape&&Keyboard.FocusedElement is ComboBox {IsDropDownOpen:true})return true;
        if(e.Key==Key.Escape){CloseWidgetPicker();e.Handled=true;return true;}
        if(e.Key==Key.F&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control)){widgetPickerSearch?.Focus();widgetPickerSearch?.SelectAll();e.Handled=true;}
        return true;
    }

    internal void DiagnosticOpenWidgetPicker()
    {
        if(!coordinator.Fixture||!app.DiagnosticMode)throw new InvalidOperationException();
        DiagnosticMode(false);DiagnosticEditing(true);ShowWidgetChoices();
    }
}
