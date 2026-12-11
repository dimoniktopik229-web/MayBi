using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

public sealed partial class OverlayWindow
{
    private string? selectedClipId;
    private string clipboardQuery="",clipboardFilter="all";
    private ScrollViewer? clipboardScroll;
    private StackPanel? clipboardHeader;
    private double clipboardOffset;
    private double clipboardWheelOffset=double.NaN;
    private void SizeClipboardViewport()
    {
        bool active=activePage=="clips"||activePage=="tools"&&toolsMode=="clips";
        if(!active||clipboardScroll==null||clipboardHeader==null||clipboardScroll.Parent!=clipboardHeader)return;
        double scale=app.Settings.PanelScale;
        double available=PanelHeightLimit;
        double reserved=PanelFramePadding/scale;
        foreach(FrameworkElement child in clipboardHeader.Children)if(child!=clipboardScroll){child.Measure(new Size(bodyWidth,double.PositiveInfinity));reserved+=child.DesiredSize.Height;}
        foreach(FrameworkElement child in body.Children)if(child!=compactPageHost){child.Measure(new Size(bodyWidth,double.PositiveInfinity));reserved+=child.DesiredSize.Height;}
        clipboardScroll.MaxHeight=Math.Max(36,available/scale-reserved-8);
        clipboardScroll.MaxWidth=Math.Max(1,bodyWidth);
        // Measuring the header for its budget must not leave a cached page size
        // from the previous viewport width in the outer ScrollViewer.
        clipboardHeader.InvalidateMeasure();if(clipboardHeader.Parent is UIElement owner)owner.InvalidateMeasure();compactPageHost.InvalidateMeasure();body.InvalidateMeasure();
    }
    private void BuildSmartClipboard(StackPanel panel)
    {
        var p=app.Productivity;
        if(clipboardScroll?.IsVisible==true)clipboardOffset=clipboardScroll.VerticalOffset;
        clipboardScroll=null;clipboardWheelOffset=double.NaN;clipboardHeader=panel;
        if(!p.ClipboardEnabled)
        {
            panel.Children.Add(IslandPages.Header(Localization.Text("Smart clipboard"),null));selectedClipId=null;
            panel.Children.Add(IslandPages.Empty("clipboard",Localization.Text("History is off. Enable it to save the text and images you copy next, only on this device.")));
            var enable=UI.CaptionButton("Enable history",()=>{app.Settings.ClipboardHistory=true;app.ChangeSettings();},true);enable.HorizontalAlignment=HorizontalAlignment.Center;panel.Children.Add(enable);return;
        }
        var pause=IslandPages.Chip(new CheckBox{IsChecked=p.ClipboardPaused},Localization.Text("Pause"));UI.LocalizedName(pause,"Pause capture");pause.ToolTip=Localization.Text("Pause capture");pause.Margin=new(0);
        pause.Click+=(_,_)=>p.ClipboardPaused=pause.IsChecked==true;
        var more=MinimalWidgets.More("Clipboard actions",("Clear history",()=>MutateUtility(p.ClearClips)),("Turn off",()=>{app.Settings.ClipboardHistory=false;app.ChangeSettings();}));
        var header=IslandPages.Header(Localization.Text("Smart clipboard"),p.Clips.Count==0?null:Localization.Format("{0} saved",p.Clips.Count),pause,more);
        header.SizeChanged+=(_,_)=>{if(toolsMode=="clips" && clipboardHeader==panel){SizeClipboardViewport();Dispatcher.BeginInvoke(()=>{if(expanded && toolsMode=="clips")ResizeToolPanel();});}};panel.Children.Add(header);
        var temporaryRow=new WrapPanel{Margin=new(0,0,0,0)};panel.Children.Add(temporaryRow);
        if(p.TemporaryClipboardEndsAt is DateTimeOffset until)
        {
            var lifetime=UI.Text("",11,UI.Muted);lifetime.Margin=new(0,0,8,0);temporaryRow.Children.Add(lifetime);
            void RefreshLifetime()
            {
                var time=TimeSpan.FromSeconds(Math.Max(0,Math.Ceiling((until-DateTimeOffset.UtcNow).TotalSeconds)));
                lifetime.Text=Localization.Format("Temporary clipboard · {0}",time.ToString(@"mm\:ss"));
            }
            var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
            timer.Tick+=(_,_)=>RefreshLifetime();temporaryRow.Loaded+=(_,_)=>{RefreshLifetime();timer.Start();};temporaryRow.Unloaded+=(_,_)=>timer.Stop();RefreshLifetime();
            temporaryRow.Children.Add(UI.CaptionButton("End and clear temporary items",()=>MutateUtility(()=>p.EndTemporaryClipboard(DateTimeOffset.UtcNow))));
        }
        else
        {
            int minutes=ProductivityService.TemporaryMinutes(app.Settings.ClipboardTemporaryMinutes);
            var start=IslandPages.IconAction("clock","Start temporary clipboard",()=>MutateUtility(()=>p.BeginTemporaryClipboard(minutes,app.Settings.ClipboardTemporaryClearOnLock,DateTimeOffset.UtcNow)));
            start.ToolTip=Localization.Format("Temporary clipboard · {0} min",minutes);
            start.IsEnabled=!p.ClipboardPaused;pause.Click+=(_,_)=>start.IsEnabled=!p.ClipboardPaused;
            if(pause.Parent is StackPanel side)side.Children.Insert(0,start);
        }
        Button ActionButton(string text,Action action)
        {
            var button=UI.Button(text,action);button.FontSize=10;button.Padding=new(9,5,9,5);button.MinHeight=27;button.Margin=new(0,3,6,3);return button;
        }
        var filterIds=new[]{"all","pinned","text","link","image","color"};
        var filterNames=new[]{"All","Pinned","Text","Links","Images","Colors"};
        var search=UI.Input("Search clipboard",clipboardQuery,"Search text or categories");search.MaxLength=160;
        var searchField=IslandPages.Field(search,"search",Localization.Text("Search text or categories"));searchField.Margin=new(0,0,0,7);panel.Children.Add(searchField);
        var chips=new WrapPanel{Margin=new(0,0,0,3)};UI.LocalizedName(chips,"Clipboard filter");panel.Children.Add(chips);
        var chipList=new System.Collections.Generic.List<RadioButton>();
        for(int i=0;i<filterIds.Length;i++)
        {
            var chip=IslandPages.Chip(new RadioButton{GroupName="clip-filter-"+panel.GetHashCode(),IsChecked=filterIds[i]==clipboardFilter},Localization.Text(filterNames[i]));
            UI.LocalizedName(chip,"Clipboard filter "+filterIds[i]);chip.Tag=filterIds[i];chipList.Add(chip);chips.Children.Add(chip);
        }
        if(!chipList.Any(chip=>chip.IsChecked==true))chipList[0].IsChecked=true;
        var content=new StackPanel();clipboardScroll=UI.Scroll(content);clipboardScroll.Tag="panel-content-scroll";clipboardScroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;clipboardScroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;clipboardScroll.PanningMode=PanningMode.VerticalOnly;clipboardScroll.Margin=new(0,5,0,0);UI.LocalizedName(clipboardScroll,"Clipboard history");panel.Children.Add(clipboardScroll);clipboardThumbnails=new(clipboardScroll);
        clipboardScroll.PreviewMouseWheel+=(_,e)=>{if((System.Windows.Input.Keyboard.Modifiers&System.Windows.Input.ModifierKeys.Shift)!=0)return;ScrollClipboardWheel(e.Delta);e.Handled=true;};
        var historyViewport=clipboardScroll;double restoreOffset=clipboardOffset;
        historyViewport.ScrollChanged+=(_,e)=>{if(e.VerticalChange!=0 && historyViewport.IsVisible && ReferenceEquals(historyViewport,clipboardScroll))clipboardWheelOffset=clipboardOffset=historyViewport.VerticalOffset;};
        historyViewport.Loaded+=(_,_)=>historyViewport.ScrollToVerticalOffset(restoreOffset);
        var clips=p.Clips.OrderByDescending(c=>c.Pinned).ThenByDescending(c=>c.Timestamp).ToArray();
        if(!clips.Any(c=>c.Id==selectedClipId))selectedClipId=null;
        var tiles=clips.Select(item=>(Item:item,Tile:ClipboardTile(item,clipboardThumbnails))).ToArray();
        foreach(var entry in tiles)content.Children.Add(entry.Tile);
        var noMatches=IslandPages.Empty("search",Localization.Text("No matching clipboard items."));noMatches.Tag="clip-detail";content.Children.Add(noMatches);
        FrameworkElement? filteredDetail=null,filteredActions=null;
        void Filter()
        {
            clipboardQuery=search.Text;clipboardFilter=chipList.FirstOrDefault(chip=>chip.IsChecked==true)?.Tag as string??"all";
            bool any=false;
            foreach(var entry in tiles){bool show=SmartClipboard.Matches(entry.Item,clipboardQuery,clipboardFilter);entry.Tile.Visibility=show?Visibility.Visible:Visibility.Collapsed;any|=show;}
            bool showSelection=tiles.Any(entry=>entry.Item.Id==selectedClipId&&entry.Tile.Visibility==Visibility.Visible);
            if(filteredDetail!=null)filteredDetail.Visibility=showSelection?Visibility.Visible:Visibility.Collapsed;
            if(filteredActions!=null)filteredActions.Visibility=showSelection?Visibility.Visible:Visibility.Collapsed;
            noMatches.Visibility=!any&&clips.Length>0?Visibility.Visible:Visibility.Collapsed;
            content.InvalidateMeasure();Dispatcher.BeginInvoke(()=>{if(ReferenceEquals(clipboardScroll,historyViewport)){clipboardThumbnails?.Refresh();if(expanded&&toolsMode=="clips")ResizeToolPanel();}},System.Windows.Threading.DispatcherPriority.Loaded);
            SizeClipboardViewport();
        }
        search.TextChanged+=(_,_)=>Filter();foreach(var chip in chipList)chip.Checked+=(_,_)=>Filter();Filter();
        SizeClipboardViewport();
        if(clips.Length==0){searchField.Visibility=chips.Visibility=Visibility.Collapsed;content.Children.Add(IslandPages.Empty("clipboard",Localization.Text("Your next copied item will appear here.")));return;}
        var selected=clips.FirstOrDefault(c=>c.Id==selectedClipId);if(selected==null)return;
        var detail=SmartClipboard.Classify(selected);
        var details=new StackPanel();var section=IslandPages.Tile(details);section.Tag="clip-detail";section.Margin=new(0,2,0,8);
        content.Children.Insert(Array.FindIndex(tiles,entry=>entry.Item.Id==selected.Id)+1,section);
        filteredDetail=section;
        details.Children.Add(UI.Text(detail.Kind+Localization.Text(" · ")+selected.Timestamp.ToLocalTime().ToString("g"),10,UI.Muted));
        if(p.IsTemporaryClip(selected))details.Children.Add(UI.Caption("Temporary item · kept in memory",11,UI.Muted));
        var category=UI.Input("Clipboard category",selected.Category,"Clipboard category");category.MaxLength=60;
        var categoryRow=new DockPanel();var assign=ActionButton("Set category",()=>MutateUtility(()=>p.SetClipCategory(selected.Id,category.Text)));DockPanel.SetDock(assign,Dock.Right);categoryRow.Children.Add(assign);categoryRow.Children.Add(category);details.Children.Add(categoryRow);
        var status=UI.Text(Localization.Text(""),10,UI.Muted);var actions=new WrapPanel{Margin=new(0,5,0,0)};
        void Copy(string? variant=null){status.Text=p.TryCopyClip(selected,variant)?Localization.Text("Copied."):Localization.Text("Could not copy. The clipboard may be busy; try again.");ResizeToolPanel();}
        void Preview(string title,string text)
        {
            var preview=UI.Input(title,text);preview.IsReadOnly=true;preview.AcceptsReturn=true;preview.TextWrapping=TextWrapping.Wrap;preview.MaxHeight=100;preview.MinHeight=38;preview.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;preview.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;preview.Margin=new(0,6,0,3);details.Children.Add(preview);
        }
        if(detail.Kind==SmartClipKind.Image)
        {
            if(p.LoadClipImage(selected,(int)Math.Ceiling(Math.Min(bodyWidth,400)*VisualTreeHelper.GetDpi(this).DpiScaleX)) is { } image)details.Children.Add(new Image{Source=image,MaxHeight=112,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(0,7,0,4)});
            actions.Children.Add(ActionButton("Copy image",()=>Copy()));
            actions.Children.Add(ActionButton("Save as PNG…",()=>
            {
                try
                {
                    var dialog=new Microsoft.Win32.SaveFileDialog{Title=Localization.Text("Save clipboard image"),Filter="PNG image (*.png)|*.png",DefaultExt=".png",AddExtension=true,FileName="Clipboard image.png",OverwritePrompt=true};
                    if(dialog.ShowDialog(this)==true)status.Text=p.SaveClipImage(selected,dialog.FileName)?Localization.Text("Image saved."):Localization.Text("Could not save image. Check the location and try again.");
                }
                catch(Exception ex){app.Store.Log(ex);status.Text=Localization.Text("Could not save image. Try another location.");}
                ResizeToolPanel();
            }));
        }
        else
        {
            Preview(detail.Kind==SmartClipKind.Link?"Original link":"Original text",selected.Text);
            actions.Children.Add(ActionButton(detail.Kind==SmartClipKind.Link?"Copy original":"Copy",()=>Copy()));
            if(detail.Kind==SmartClipKind.Text)actions.Children.Add(ActionButton("Copy plain text",()=>Copy(selected.Text)));
            if(detail.Kind==SmartClipKind.Link)
            {
                var hint=UI.Text(Localization.Text("Cleaned preview · review before copying"),10,UI.Muted);hint.Margin=new(0,6,0,0);details.Children.Add(hint);Preview("Cleaned link preview",detail.CleanedLink);
                actions.Children.Add(ActionButton("Copy cleaned link",()=>Copy(detail.CleanedLink)));
            }
            if(detail.Kind==SmartClipKind.Color)
            {
                details.Children.Add(new Border{Height=24,Background=UI.Brush(detail.Hex),CornerRadius=new(4),Margin=new(0,5,0,5)});
                details.Children.Add(UI.Text(detail.Hex+Localization.Text(" · ")+detail.Rgb,11,UI.Muted));
                actions.Children.Add(ActionButton("Copy HEX",()=>Copy(detail.Hex)));actions.Children.Add(ActionButton("Copy RGB",()=>Copy(detail.Rgb)));
            }
        }
        if(!p.IsTemporaryClip(selected))actions.Children.Add(ActionButton(selected.Pinned?"Unpin":"Pin",()=>MutateUtility(()=>p.ToggleClipPin(selected.Id))));
        actions.Children.Add(ActionButton("Remove",()=>MutateUtility(()=>p.RemoveClip(selected.Id))));var selectedTools=new StackPanel();
        var selectedHeader=new DockPanel();var close=Icons.Button("x","Close clipboard selection",()=>{selectedClipId=null;RefreshTools();ResizeToolPanel();},false,24);close.Background=Brushes.Transparent;close.Margin=new(0);DockPanel.SetDock(close,Dock.Right);selectedHeader.Children.Add(close);selectedHeader.Children.Add(UI.Text(Localization.Text("Selected ")+detail.Kind.ToString().ToLowerInvariant(),10,UI.Muted));selectedTools.Children.Add(selectedHeader);
        selectedTools.Children.Add(actions);selectedTools.Children.Add(status);
        var selectedBar=new Border{Child=selectedTools,BorderThickness=new(1),CornerRadius=new(12),Padding=new(9,5,9,5),Margin=new(0,3,0,6)};selectedBar.SetResourceReference(Border.BackgroundProperty,"ControlFill");selectedBar.SetResourceReference(Border.BorderBrushProperty,"ControlBorder");UI.LocalizedName(selectedBar,"Clipboard selection actions");
        filteredActions=selectedBar;panel.Children.Insert(panel.Children.IndexOf(clipboardScroll),selectedBar);Filter();selectedBar.SizeChanged+=(_,_)=>{if(clipboardHeader==panel){SizeClipboardViewport();Dispatcher.BeginInvoke(()=>{if(expanded && toolsMode=="clips")ResizeToolPanel();});}};SizeClipboardViewport();
    }
    internal bool ScrollClipboardWheel(int delta)
    {
        if(clipboardScroll?.IsVisible!=true)return false;
        double distance=SystemParameters.WheelScrollLines<0?clipboardScroll.ViewportHeight:SystemParameters.WheelScrollLines*16;
        // ScrollViewer applies queued offsets during layout. Accumulate deltas so
        // several trackpad events in one frame do not replace each other.
        double from=double.IsFinite(clipboardWheelOffset)?clipboardWheelOffset:clipboardScroll.VerticalOffset;
        clipboardWheelOffset=Math.Clamp(from-delta/120d*distance,0,clipboardScroll.ScrollableHeight);
        clipboardScroll.ScrollToVerticalOffset(clipboardWheelOffset);return true;
    }
}
