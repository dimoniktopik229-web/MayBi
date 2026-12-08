using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MayBiTools
{
    private CustomWidgets? customWidgets;
    internal CustomWidgets? CustomWidgetsService => customWidgets;
    private void InitializeCustomWidgets() => customWidgets = new(App);
    private void DisposeCustomWidgets() { customWidgets?.Dispose(); customWidgets = null; }
    internal static readonly (string Id, string Title, string Icon)[] CustomWidgetEntries = [("tools-widget-builder", "Widget builder", "nav-launch")];
    private FrameworkElement WidgetBuilderPage(ToolPageNavigation? navigation,bool settingsPresentation=false,Settings? draft=null,Action? stage=null)
    {
        var panel = new StackPanel(); var settings = draft??App.Settings; Action saveSettings=stage??App.ChangeSettings; bool compact=navigation!=null&&!settingsPresentation;
        panel.Children.Add(ToolText("Create a compact desktop widget with up to four built-in blocks. Measurements reuse MayBi monitoring.", 11, true));
        var cards = new StackPanel(); panel.Children.Add(cards);
        string? editing = null; var ordered = new List<string>();
        var name = UI.Input("Widget name", "", "Custom widget"); name.MaxLength = 60; panel.Children.Add(name);
        static int[] Widths(int current) => new[] { 180, 220, 280, 340, Math.Clamp(current, 160, 340) }.Distinct().Order().ToArray();
        var width = new ComboBox { ItemsSource = Widths(220), SelectedItem = 220 }; UI.LocalizedName(width, "Widget width");
        var tint = new ComboBox { ItemsSource = CustomWidgetCatalog.Tints.Select(Localization.Text).ToArray(), SelectedIndex = 0 }; UI.LocalizedName(tint, "Widget tint");
        panel.Children.Add(SecondaryRow(compact,SecondaryField("Widget width",width),SecondaryField("Widget tint",tint)));
        var widgetStyle=new ComboBox{ItemsSource=WidgetPresentation.CustomStyles.Select(id=>Localization.Text(WidgetPresentation.CustomStyleCaption(id))).ToArray(),SelectedIndex=0};UI.LocalizedName(widgetStyle,"Widget style");
        panel.Children.Add(SecondaryField("Widget style",widgetStyle));
        var meter=new ComboBox{ItemsSource=WidgetPresentation.Meters.Select(id=>Localization.Text(WidgetPresentation.ChoiceCaption(id))).ToArray(),SelectedIndex=0};UI.LocalizedName(meter,"Meter style");
        var visibility=new ComboBox{ItemsSource=WidgetPresentation.DesktopModes.Select(id=>Localization.Text(WidgetPresentation.ChoiceCaption(id))).ToArray(),SelectedIndex=0};UI.LocalizedName(visibility,"Widget visibility");
        panel.Children.Add(SecondaryRow(compact,SecondaryField("Meter style",meter),SecondaryField("Widget visibility",visibility)));
        var labels=new CheckBox{Content=Localization.Text("Show widget labels"),IsChecked=true,Margin=new(0,3,0,3)};UI.LocalizedName(labels,"Show widget labels");panel.Children.Add(labels);
        var sizes=new WrapPanel{Margin=new(0,3,0,6)};
        foreach(var id in WidgetPresentation.Sizes){string size=id;var choose=ToolButton(WidgetPresentation.ChoiceCaption(id),()=>{width.SelectedItem=WidgetPresentation.DesktopWidth(size);});choose.Margin=new(0,0,5,0);sizes.Children.Add(choose);}panel.Children.Add(sizes);
        var headerIcon=new ComboBox{ItemsSource=new[]{Localization.Text("Default")}.Concat(FunctionIconCatalog.Icons.Select(x=>Localization.Text(x.Caption))).ToArray(),SelectedIndex=0};UI.LocalizedName(headerIcon,"Widget header icon");
        var action=new ComboBox{ItemsSource=CustomWidgetCatalog.Actions.Select(x=>Localization.Text(x.Caption)).ToArray(),SelectedIndex=0};UI.LocalizedName(action,"Widget click action");
        panel.Children.Add(SecondaryRow(compact,SecondaryField("Widget header icon",headerIcon),SecondaryField("Widget click action",action)));
        var density=new CheckBox{Content=Localization.Text("Compact widget"),Margin=new(0,3,0,3)};var fill=new CheckBox{Content=Localization.Text("Show metric fill"),Margin=new(0,3,0,3)};var animated=new CheckBox{Content=Localization.Text("Animate metric fill"),IsChecked=true,Margin=new(0,3,0,3)};
        UI.LocalizedName(density,"Compact widget");UI.LocalizedName(fill,"Show metric fill");UI.LocalizedName(animated,"Animate metric fill");
        panel.Children.Add(SecondaryRow(compact,density,fill));panel.Children.Add(animated);
        var blocks = new StackPanel(); panel.Children.Add(ToolText("Choose blocks", 13)); panel.Children.Add(blocks);
        var preview = new StackPanel(); panel.Children.Add(ToolText("Preview", 13)); panel.Children.Add(preview);
        var status = ToolText("", 11, true); panel.Children.Add(status);
        Button save = null!; save = ToolButton("Create widget", () =>
        {
            if (ordered.Count == 0) { status.Text = Localization.Text("Choose at least one block."); return; }
            var item = settings.CustomIslandWidgets.FirstOrDefault(c => c.Id == editing);
            if (item == null && settings.CustomIslandWidgets.Count >= 12) { status.Text = Localization.Text("You can create up to 12 widgets."); return; }
            if (item == null) { item = new() { Position = new() { X = .85, Y = Math.Clamp(.18 + settings.CustomIslandWidgets.Count * .12, .1, .85) } }; settings.CustomIslandWidgets.Add(item); }
            item.Name = name.Text.Trim(); item.Blocks = ordered.ToList(); item.Width = width.SelectedItem is int w ? w : item.Width;
            item.Tint = CustomWidgetCatalog.Tints[Math.Max(0, tint.SelectedIndex)];
            item.Style=WidgetPresentation.CustomStyles[Math.Max(0,widgetStyle.SelectedIndex)];
            item.HeaderIcon=headerIcon.SelectedIndex<=0?"":FunctionIconCatalog.Icons[headerIcon.SelectedIndex-1].Id;
            item.ClickAction=CustomWidgetCatalog.Actions[Math.Max(0,action.SelectedIndex)].Id;
            item.Compact=density.IsChecked==true;item.MetricFill=fill.IsChecked==true;item.AnimateFill=animated.IsChecked==true;
            item.Presentation=WidgetPresentation.Meters[Math.Max(0,meter.SelectedIndex)];item.ShowWhen=WidgetPresentation.DesktopModes[Math.Max(0,visibility.SelectedIndex)];item.ShowLabels=labels.IsChecked==true;
            saveSettings(); editing = item.Id; save.Content = Localization.Text("Save widget"); UI.LocalizedName(save, "Save widget");
            RefreshCards(); status.Text = Localization.Text(stage!=null ? "Apply settings to save this widget." :
                item.Enabled ? "Widget saved. Drag its title to move it." : "Widget saved. It stays hidden until you enable it.");
        }); panel.Children.Add(SecondaryRow(compact,save,ToolButton("New widget", () => Edit(null))));
        void Style(FrameworkElement root) { if (navigation == null || settingsPresentation) MayFinderAppearance.Apply(root); else ApplyInlineAppearance(root); }
        void Edit(CustomWidgetDefinition? item)
        {
            editing = item?.Id; name.Text = item?.Name ?? ""; width.ItemsSource = Widths(item?.Width ?? 220); width.SelectedItem = item?.Width ?? 220;
            tint.SelectedIndex = Math.Max(0, Array.IndexOf(CustomWidgetCatalog.Tints, item?.Tint ?? "Neutral"));
            widgetStyle.SelectedIndex=Math.Max(0,Array.IndexOf(WidgetPresentation.CustomStyles,item?.Style??"Standard"));
            headerIcon.SelectedIndex=Array.FindIndex(FunctionIconCatalog.Icons,x=>x.Id==item?.HeaderIcon)+1;
            action.SelectedIndex=Math.Max(0,Array.FindIndex(CustomWidgetCatalog.Actions,x=>x.Id==item?.ClickAction));
            density.IsChecked=item?.Compact==true;fill.IsChecked=item?.MetricFill==true;animated.IsChecked=item?.AnimateFill!=false;
            meter.SelectedIndex=Math.Max(0,Array.IndexOf(WidgetPresentation.Meters,item?.Presentation??"Fill"));visibility.SelectedIndex=Math.Max(0,Array.IndexOf(WidgetPresentation.DesktopModes,item?.ShowWhen??"Always"));labels.IsChecked=item?.ShowLabels!=false;
            ordered = item?.Blocks.ToList() ?? ["clock", "cpu", "ram"]; string caption = item == null ? "Create widget" : "Save widget";
            save.Content = Localization.Text(caption); UI.LocalizedName(save, caption); RefreshBlocks();
        }
        void RefreshCards()
        {
            cards.Children.Clear();
            foreach (var item in settings.CustomIslandWidgets.ToArray())
            {
                var row = new StackPanel(); var label = UI.Text(string.IsNullOrWhiteSpace(item.Name) ? Localization.Text("Custom widget") : item.Name, 12); row.Children.Add(label);
                var enabled = new CheckBox { Content = Localization.Text("Show widget"), IsChecked = item.Enabled, Margin = new(0, 3, 0, 3) }; UI.LocalizedName(enabled, "Show widget"); enabled.Click += (_, _) => { item.Enabled = enabled.IsChecked == true; saveSettings(); };
                var auto = new CheckBox { Content = Localization.Text("Automatically hide widget"), IsChecked = item.AutoHide, Margin = new(0, 3, 0, 3) }; UI.LocalizedName(auto, "Automatically hide widget"); auto.Click += (_, _) => { item.AutoHide = auto.IsChecked == true; saveSettings(); }; row.Children.Add(SecondaryRow(compact,enabled,auto));
                var edit = ToolButton("Edit widget", () => Edit(item)); var delete = ToolButton("Delete widget", () => { settings.CustomIslandWidgets.Remove(item); saveSettings(); if (editing == item.Id) Edit(null); RefreshCards(); });
                if(compact)row.Children.Add(SecondaryRow(true,edit,delete));
                else{var actions=new Grid();actions.ColumnDefinitions.Add(new());actions.ColumnDefinitions.Add(new());actions.Children.Add(edit);Grid.SetColumn(delete,1);delete.Margin=new(6,2,0,3);actions.Children.Add(delete);row.Children.Add(actions);}
                var card = ToolCard(row); cards.Children.Add(card); Style(card);
            }
        }
        void RefreshBlocks()
        {
            blocks.Children.Clear();
            // Selected rows follow the actual saved order; available blocks
            // follow afterward. Moving an item is immediately visible.
            foreach (var entry in ordered.Select(id => CustomWidgetCatalog.Blocks.First(x => x.Id == id))
                .Concat(CustomWidgetCatalog.Blocks.Where(entry => !ordered.Contains(entry.Id))))
            {
                int selectedIndex = ordered.IndexOf(entry.Id);
                var line = new DockPanel { LastChildFill = true };
                var check = new CheckBox { Content = Localization.Text(entry.Caption), IsChecked = selectedIndex >= 0, IsEnabled = selectedIndex >= 0 || ordered.Count < 4 }; UI.LocalizedName(check, entry.Caption);
                if (selectedIndex >= 0)
                {
                    foreach (int delta in new[] { 1, -1 })
                    {
                        int step = delta; var arrow = ToolButton(step < 0 ? "↑" : "↓", () => { int i = ordered.IndexOf(entry.Id), j = i + step; if (i >= 0 && j >= 0 && j < ordered.Count) { (ordered[i], ordered[j]) = (ordered[j], ordered[i]); RefreshBlocks(); } }, false);
                        arrow.Width = 28; arrow.Padding = new(0); arrow.IsEnabled = selectedIndex + step >= 0 && selectedIndex + step < ordered.Count;
                        UI.LocalizedName(arrow, step < 0 ? "Move up" : "Move down");
                        System.Windows.Automation.AutomationProperties.SetAutomationId(arrow, (step < 0 ? "widget-up:" : "widget-down:") + entry.Id);
                        arrow.ToolTip = Localization.Text(step < 0 ? "Move up" : "Move down") + " · " + Localization.Text(entry.Caption);
                        DockPanel.SetDock(arrow, Dock.Right); line.Children.Add(arrow);
                    }
                }
                check.Click += (_, _) => { if (check.IsChecked == true && ordered.Count < 4 && !ordered.Contains(entry.Id)) ordered.Add(entry.Id); else if (check.IsChecked != true) ordered.Remove(entry.Id); RefreshBlocks(); }; line.Children.Add(check); blocks.Children.Add(line); Style(line);
            }
            preview.Children.Clear();
            if(widgetStyle.SelectedIndex>0)
            {
                preview.Children.Add(CustomWidgetBuilderPreview.Card(settings,new CustomWidgetDefinition
                {
                    Style=WidgetPresentation.CustomStyles[widgetStyle.SelectedIndex],Name=name.Text,Blocks=ordered.ToList(),
                    Width=width.SelectedItem is int previewWidth?previewWidth:220,Tint=CustomWidgetCatalog.Tints[Math.Max(0,tint.SelectedIndex)],
                    HeaderIcon=headerIcon.SelectedIndex<=0?"":FunctionIconCatalog.Icons[headerIcon.SelectedIndex-1].Id,
                    Compact=density.IsChecked==true,MetricFill=fill.IsChecked==true,
                    Presentation=WidgetPresentation.Meters[Math.Max(0,meter.SelectedIndex)],ShowLabels=labels.IsChecked==true
                }));
                return;
            }
            if(headerIcon.SelectedIndex>0){var sample=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,4,0,2)};var glyph=Icons.Create(FunctionIconCatalog.Icons[headerIcon.SelectedIndex-1].Id,15,MayFinderAppearance.Ink);glyph.Margin=new(0,0,6,0);sample.Children.Add(glyph);sample.Children.Add(UI.Text(name.Text.Length==0?Localization.Text("Custom widget"):name.Text,12));preview.Children.Add(sample);}
            foreach (string id in ordered)
            {
                var entry = CustomWidgetCatalog.Blocks.First(x => x.Id == id); string caption=Localization.Text(entry.Caption);
                var text = UI.Text(id == "quick" ? caption : (labels.IsChecked==true?caption + "  ·  ":"") + CustomWidgetWindow.DisplayValue(App, id), 12);
                preview.Children.Add(text); Style(text);
                if(fill.IsChecked==true&&meter.SelectedIndex!=2&&CustomWidgetWindow.MetricValue(App,id) is double value){var visual=new WidgetVectorMeter(meter.SelectedIndex==1){Margin=new(0,0,0,3),HorizontalAlignment=meter.SelectedIndex==1?HorizontalAlignment.Left:HorizontalAlignment.Stretch};visual.Update(value,WidgetPresentation.Tint(CustomWidgetCatalog.Tints[Math.Max(0,tint.SelectedIndex)]));preview.Children.Add(visual);}
            }
        }
        RefreshCards(); Edit(null);headerIcon.SelectionChanged+=(_,_)=>RefreshBlocks();fill.Click+=(_,_)=>RefreshBlocks();meter.SelectionChanged+=(_,_)=>RefreshBlocks();labels.Click+=(_,_)=>RefreshBlocks();tint.SelectionChanged+=(_,_)=>RefreshBlocks();name.LostFocus+=(_,_)=>RefreshBlocks();
        widgetStyle.SelectionChanged+=(_,_)=>RefreshBlocks();width.SelectionChanged+=(_,_)=>RefreshBlocks();density.Click+=(_,_)=>RefreshBlocks();return panel;
    }
}
