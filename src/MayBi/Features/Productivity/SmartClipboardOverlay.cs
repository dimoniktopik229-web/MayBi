using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class OverlayWindow
{
    private string? selectedClipId;
    private string clipboardQuery="",clipboardFilter="all";
    private ScrollViewer? clipboardScroll;
    private StackPanel? clipboardHeader;
    private double clipboardOffset;
    private double clipboardWheelOffset=double.NaN;
    private readonly List<ClipRow> clipboardRows=new();
    private TextBox? clipboardSearch;
    // Where keyboard focus goes after the next rebuild: an item id, or "" for the search field.
    private string? clipboardFocusOverride;
    private bool clipboardConfirmClear;
    private Border? clipboardNoticeBar;
    private string? clipboardNoticeText,clipboardNoticeAction;
    private Action? clipboardNoticeRun;
    private DispatcherTimer? clipboardNoticeTimer;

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
    private void ClipboardLayoutChanged()
    {
        SizeClipboardViewport();
        Dispatcher.BeginInvoke(()=>{if(expanded && toolsMode=="clips")ResizeToolPanel();});
    }

    // A rounded button with an optional icon, in the island's glass. Primary uses the accent.
    private static Button ClipPill(string icon,string english,Action action,bool primary=false,Brush? tint=null,string? shown=null)
    {
        var button=UI.Button(Localization.Text(english),action,primary);UI.LocalizedName(button,english);
        var ink=primary?(Accessibility.HighContrast?SystemColors.HighlightTextBrush:Brushes.Black):tint;
        var content=new StackPanel{Orientation=Orientation.Horizontal};
        if(icon.Length>0){var glyph=Icons.Create(icon,13,ink??UI.Muted);glyph.Margin=new(0,0,6,0);glyph.VerticalAlignment=VerticalAlignment.Center;content.Children.Add(glyph);}
        var label=UI.Text(shown??Localization.Text(english),11,ink);label.TextWrapping=TextWrapping.NoWrap;content.Children.Add(label);
        button.Content=content;button.Padding=new(icon.Length>0?10:12,5,12,5);button.MinHeight=30;button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(15);
        if(!primary){button.SetResourceReference(Control.BackgroundProperty,"ControlFill");button.SetResourceReference(Control.BorderBrushProperty,"ControlBorder");button.BorderThickness=new(1);}
        return button;
    }
    private static Border ClipBar(UIElement child)
    {
        var bar=new Border{Child=child,CornerRadius=new(12),BorderThickness=new(1),Padding=new(11,5,6,5),Margin=new(0,0,0,7)};
        bar.SetResourceReference(Border.BackgroundProperty,"ControlFill");bar.SetResourceReference(Border.BorderBrushProperty,"ControlBorder");
        return bar;
    }

    // A short line above the history: what just happened, with an optional action such as Undo.
    private void ShowClipboardNotice(string text)=>ShowClipboardNotice(text,null,null);
    private void ShowClipboardNotice(string text,string? actionEnglish,Action? run,double seconds=3.5)
    {
        clipboardNoticeText=text;clipboardNoticeAction=actionEnglish;clipboardNoticeRun=run;
        if(clipboardNoticeTimer==null){clipboardNoticeTimer=new DispatcherTimer();clipboardNoticeTimer.Tick+=(_,_)=>HideClipboardNotice();}
        clipboardNoticeTimer.Stop();clipboardNoticeTimer.Interval=TimeSpan.FromSeconds(seconds);clipboardNoticeTimer.Start();
        RenderClipboardNotice(true);
    }
    private void HideClipboardNotice()
    {
        clipboardNoticeTimer?.Stop();
        if(clipboardNoticeText==null)return;
        clipboardNoticeText=clipboardNoticeAction=null;clipboardNoticeRun=null;RenderClipboardNotice(true);
    }
    private void RenderClipboardNotice(bool relayout)
    {
        var bar=clipboardNoticeBar;if(bar==null)return;
        if(clipboardNoticeText==null){bool was=bar.Visibility==Visibility.Visible;bar.Visibility=Visibility.Collapsed;bar.Child=null;if(relayout&&was)ClipboardLayoutChanged();return;}
        var row=new DockPanel{LastChildFill=true};
        if(clipboardNoticeAction!=null && clipboardNoticeRun!=null)
        {
            var run=clipboardNoticeRun;
            var act=ClipPill("",clipboardNoticeAction,()=>{HideClipboardNotice();run();});act.Margin=new(8,0,0,0);act.MinHeight=26;act.Padding=new(11,3,11,3);
            DockPanel.SetDock(act,Dock.Right);row.Children.Add(act);
        }
        var text=UI.Text(clipboardNoticeText,11.5);text.TextWrapping=TextWrapping.Wrap;text.Margin=new(0,3,0,3);row.Children.Add(text);
        bar.Child=row;bar.Visibility=Visibility.Visible;
        if(relayout)ClipboardLayoutChanged();
    }

    private void FocusClipboardSearch()
    {
        var box=clipboardSearch;if(box==null || !box.IsVisible)return;
        box.Focus();Keyboard.Focus(box);box.CaretIndex=box.Text.Length;
    }
    private List<ClipRow> VisibleClipRows()=>clipboardRows.Where(r=>r.Tile.Visibility==Visibility.Visible).ToList();
    // Arrow keys walk the rows the current search shows; above the first row is the search field.
    private void MoveClipboardFocus(string? fromId,int step)
    {
        var rows=VisibleClipRows();if(rows.Count==0){FocusClipboardSearch();return;}
        int index=fromId==null?(step>0?0:rows.Count-1):rows.FindIndex(r=>r.Item.Id==fromId)+step;
        if(fromId!=null && rows.All(r=>r.Item.Id!=fromId))index=0;
        if(index<0){FocusClipboardSearch();return;}
        var target=rows[Math.Min(index,rows.Count-1)];target.View.Focus();target.Tile.BringIntoView();
    }
    private string NeighbourClipId(string id)
    {
        var rows=VisibleClipRows();int index=rows.FindIndex(r=>r.Item.Id==id);
        if(index<0)return "";
        if(index+1<rows.Count)return rows[index+1].Item.Id;
        return index>0?rows[index-1].Item.Id:"";
    }

    private void CopyClipVariant(ClipItem item,string value)
    {
        bool copied=app.Productivity.TryCopyClip(item,value);
        ShowClipboardNotice(copied?Localization.Text("Copied."):Localization.Text("Could not copy. The clipboard may be busy; try again."));
    }
    private void SaveClipImageAs(ClipItem item,Action<string> report)
    {
        try
        {
            var dialog=new Microsoft.Win32.SaveFileDialog{Title=Localization.Text("Save clipboard image"),Filter="PNG image (*.png)|*.png",DefaultExt=".png",AddExtension=true,FileName="Clipboard image.png",OverwritePrompt=true};
            if(dialog.ShowDialog(this)==true)report(app.Productivity.SaveClipImage(item,dialog.FileName)?Localization.Text("Image saved."):Localization.Text("Could not save image. Check the location and try again."));
        }
        catch(Exception ex){app.Store.Log(ex);report(Localization.Text("Could not save image. Try another location."));}
    }
    private void ToggleClipPinFromList(ClipItem item,bool keyboard)
    {
        var p=app.Productivity;
        if(!item.Pinned && p.Clips.Count(c=>c.Pinned)>=20){ShowClipboardNotice(Localization.Text("You can pin up to 20 items. Unpin one first."));return;}
        if(keyboard)clipboardFocusOverride=item.Id;
        MutateUtility(()=>p.ToggleClipPin(item.Id));
    }
    // Text can come back for a few seconds; pictures and temporary items are gone at once.
    private void RemoveClipWithUndo(ClipItem item,bool keyboard)
    {
        var p=app.Productivity;int index=p.Clips.FindIndex(c=>c.Id==item.Id);if(index<0)return;
        if(keyboard)clipboardFocusOverride=NeighbourClipId(item.Id);
        if(selectedClipId==item.Id)selectedClipId=null;
        if(item.Kind=="text" && !p.IsTemporaryClip(item))
        {
            var copy=new ClipItem{Id=item.Id,Kind=item.Kind,Text=item.Text,Pinned=item.Pinned,Category=item.Category,Timestamp=item.Timestamp};
            ShowClipboardNotice(Localization.Text("Removed from history"),"Undo",()=>
            {
                clipboardFocusOverride=keyboard?copy.Id:null;
                bool back=false;MutateUtility(()=>back=p.RestoreClip(copy,index));
                if(!back)ShowClipboardNotice(Localization.Text("This item can no longer be restored."));
            },6);
        }
        else ShowClipboardNotice(Localization.Text("Removed from history"));
        MutateUtility(()=>p.RemoveClip(item.Id));
    }

    private void BuildSmartClipboard(StackPanel panel)
    {
        var p=app.Productivity;
        // A rebuild replaces every control; keep keyboard focus where the person left it.
        var focused=Keyboard.FocusedElement as FrameworkElement;
        bool restoreSearch=focused is TextBox focusedBox && UI.Identity(focusedBox)=="Search clipboard";
        string? restoreRow=focused!=null && focused.Uid.StartsWith("clip:",StringComparison.Ordinal)?focused.Uid[5..]:null;
        if(clipboardFocusOverride!=null){restoreSearch=clipboardFocusOverride.Length==0;restoreRow=restoreSearch?null:clipboardFocusOverride;clipboardFocusOverride=null;}
        if(clipboardScroll?.IsVisible==true)clipboardOffset=clipboardScroll.VerticalOffset;
        clipboardScroll=null;clipboardWheelOffset=double.NaN;clipboardHeader=panel;clipboardRows.Clear();clipboardSearch=null;clipboardNoticeBar=null;
        if(!p.ClipboardEnabled)
        {
            panel.Children.Add(IslandPages.Header(Localization.Text("Smart clipboard"),null));selectedClipId=null;clipboardConfirmClear=false;
            panel.Children.Add(IslandPages.Empty("clipboard",Localization.Text("History is off. Enable it to save the text and images you copy next, only on this device.")));
            var enable=UI.CaptionButton("Enable history",()=>{app.Settings.ClipboardHistory=true;app.ChangeSettings();},true);enable.HorizontalAlignment=HorizontalAlignment.Center;panel.Children.Add(enable);return;
        }
        var pause=IslandPages.Chip(new CheckBox{IsChecked=p.ClipboardPaused},Localization.Text("Pause"));UI.LocalizedName(pause,"Pause capture");pause.ToolTip=Localization.Text("Pause capture");pause.Margin=new(0);
        pause.Click+=(_,_)=>p.ClipboardPaused=pause.IsChecked==true;
        int pinnedCount=p.Clips.Count(c=>c.Pinned&&!p.IsTemporaryClip(c)),looseCount=p.Clips.Count-pinnedCount;
        var menuActions=new List<(string Label,Action Run)>();
        if(pinnedCount>0 && looseCount>0)menuActions.Add((Localization.Text("Clear all but pinned"),()=>
        {
            selectedClipId=null;clipboardConfirmClear=false;int gone=0;
            MutateUtility(()=>gone=p.ClearUnpinnedClips());ShowClipboardNotice(Localization.Format("Removed: {0}",gone));
        }));
        if(p.Clips.Count>0)menuActions.Add((Localization.Text("Clear history"),()=>{clipboardConfirmClear=true;RefreshTools();ResizeToolPanel();}));
        menuActions.Add((Localization.Text("Turn off"),()=>{app.Settings.ClipboardHistory=false;app.ChangeSettings();}));
        var more=MinimalWidgets.More("Clipboard actions",menuActions.ToArray());
        string? summary=p.Clips.Count==0?null:Localization.Format("{0} saved",p.Clips.Count)+(pinnedCount>0?" · "+Localization.Format("Pinned: {0}",pinnedCount):"");
        var header=IslandPages.Header(Localization.Text("Smart clipboard"),summary,pause,more);
        header.SizeChanged+=(_,_)=>{if(toolsMode=="clips" && clipboardHeader==panel)ClipboardLayoutChanged();};panel.Children.Add(header);
        var temporaryRow=new WrapPanel{Margin=new(0,0,0,0)};panel.Children.Add(temporaryRow);
        if(p.TemporaryClipboardEndsAt is DateTimeOffset until)
        {
            var lifetime=UI.Text("",11,UI.Muted);lifetime.Margin=new(0,0,8,0);temporaryRow.Children.Add(lifetime);
            void RefreshLifetime()
            {
                var time=TimeSpan.FromSeconds(Math.Max(0,Math.Ceiling((until-DateTimeOffset.UtcNow).TotalSeconds)));
                lifetime.Text=Localization.Format("Temporary clipboard · {0}",time.ToString(@"mm\:ss"));
            }
            var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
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
        // Clearing everything, pinned items included, asks once in place.
        if(clipboardConfirmClear && p.Clips.Count>0)
        {
            var ask=new StackPanel();
            var question=UI.Text(Localization.Format("Delete all {0} items, pinned ones too? This cannot be undone.",p.Clips.Count),11.5);question.Margin=new(0,3,0,7);ask.Children.Add(question);
            var choices=new WrapPanel();ask.Children.Add(choices);
            choices.Children.Add(ClipPill("trash","Delete all",()=>
            {
                clipboardConfirmClear=false;selectedClipId=null;int gone=p.Clips.Count;
                MutateUtility(p.ClearClips);ShowClipboardNotice(Localization.Format("Removed: {0}",gone));
            },false,ClipDanger));
            choices.Children.Add(ClipPill("","Cancel",()=>{clipboardConfirmClear=false;RefreshTools();ResizeToolPanel();}));
            var confirm=ClipBar(ask);confirm.Padding=new(12,7,8,1);UI.LocalizedName(confirm,"Confirm clearing clipboard history");panel.Children.Add(confirm);
        }
        else clipboardConfirmClear=false;

        var clips=p.Clips.OrderByDescending(c=>c.Pinned).ThenByDescending(c=>c.Timestamp).ToArray();
        if(!clips.Any(c=>c.Id==selectedClipId))selectedClipId=null;
        var filterIds=new[]{"all","pinned","text","link","image","color"};
        var filterNames=new[]{"All","Pinned","Text","Links","Images","Colors"};
        var counts=filterIds.Select(id=>id=="all"?clips.Length:SmartClipboard.Count(clips,id)).ToArray();
        // A filter with nothing in it is hidden; a filter that emptied falls back to All.
        if(Array.IndexOf(filterIds,clipboardFilter) is var chosen && (chosen<0 || counts[chosen]==0))clipboardFilter="all";
        var search=UI.Input("Search clipboard",clipboardQuery,"Search text or categories");search.MaxLength=160;clipboardSearch=search;
        search.ToolTip=Localization.Text("Search text or categories")+"\n"+Localization.Text("↓ to the list · Enter copies the first match · Esc clears");
        var searchField=IslandPages.Field(search,"search",Localization.Text("Search text or categories"));searchField.Margin=new(0);search.Padding=new(0,6,26,6);
        var searchHost=new Grid{Margin=new(0,0,0,7)};searchHost.Children.Add(searchField);panel.Children.Add(searchHost);
        var clearSearch=IslandPages.IconAction("x","Clear search",()=>{search.Text="";FocusClipboardSearch();},24);clearSearch.HorizontalAlignment=HorizontalAlignment.Right;clearSearch.VerticalAlignment=VerticalAlignment.Center;clearSearch.Margin=new(0,0,5,0);clearSearch.ToolTip=Localization.Text("Clear search");searchHost.Children.Add(clearSearch);
        void SearchButton()=>clearSearch.Visibility=search.Text.Length>0?Visibility.Visible:Visibility.Collapsed;SearchButton();
        var chips=new WrapPanel{Margin=new(0,0,0,3)};UI.LocalizedName(chips,"Clipboard filter");panel.Children.Add(chips);
        var chipList=new List<RadioButton>();
        for(int i=0;i<filterIds.Length;i++)
        {
            var chip=IslandPages.Chip(new RadioButton{GroupName="clip-filter-"+panel.GetHashCode(),IsChecked=filterIds[i]==clipboardFilter},Localization.Text(filterNames[i])+"  "+counts[i].ToString(Localization.DisplayCulture));
            UI.LocalizedName(chip,"Clipboard filter "+filterIds[i]);chip.Tag=filterIds[i];chipList.Add(chip);chips.Children.Add(chip);
            if(i>0 && counts[i]==0)chip.Visibility=Visibility.Collapsed;
        }
        if(!chipList.Any(chip=>chip.IsChecked==true))chipList[0].IsChecked=true;
        // One chip alone filters nothing.
        if(chipList.Count(chip=>chip.Visibility==Visibility.Visible)<2)chips.Visibility=Visibility.Collapsed;
        var notice=ClipBar(new Grid());notice.Visibility=Visibility.Collapsed;UI.LocalizedName(notice,"Clipboard notice");AutomationProperties.SetLiveSetting(notice,AutomationLiveSetting.Polite);
        clipboardNoticeBar=notice;panel.Children.Add(notice);RenderClipboardNotice(false);
        var content=new StackPanel();clipboardScroll=UI.Scroll(content);clipboardScroll.Tag="panel-content-scroll";clipboardScroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;clipboardScroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;clipboardScroll.PanningMode=PanningMode.VerticalOnly;clipboardScroll.Margin=new(0,5,0,0);UI.LocalizedName(clipboardScroll,"Clipboard history");panel.Children.Add(clipboardScroll);clipboardThumbnails=new(clipboardScroll);
        clipboardScroll.PreviewMouseWheel+=(_,e)=>{if((Keyboard.Modifiers&ModifierKeys.Shift)!=0)return;ScrollClipboardWheel(e.Delta);e.Handled=true;};
        var historyViewport=clipboardScroll;double restoreOffset=clipboardOffset;
        historyViewport.ScrollChanged+=(_,e)=>{if(e.VerticalChange!=0 && historyViewport.IsVisible && ReferenceEquals(historyViewport,clipboardScroll))clipboardWheelOffset=clipboardOffset=historyViewport.VerticalOffset;};
        historyViewport.Loaded+=(_,_)=>historyViewport.ScrollToVerticalOffset(restoreOffset);
        // Pinned first, then by day, each under a quiet heading.
        var today=DateTime.Today;var sections=new List<(TextBlock Heading,List<ClipRow> Rows)>();
        foreach(var id in SmartClipboard.Sections)
        {
            var members=clips.Where(c=>SmartClipboard.Section(c,today)==id).ToArray();if(members.Length==0)continue;
            var heading=UI.Text(Localization.Text(SmartClipboard.SectionTitle(id)),10.5,UI.Muted);heading.FontWeight=FontWeights.SemiBold;heading.Tag="clip-section";heading.Margin=new(7,sections.Count==0?0:9,0,4);
            content.Children.Add(heading);var rows=new List<ClipRow>();
            foreach(var item in members){var row=ClipboardTile(item,clipboardThumbnails);rows.Add(row);clipboardRows.Add(row);content.Children.Add(row.Tile);}
            sections.Add((heading,rows));
        }
        var noMatches=IslandPages.Empty("search",Localization.Text("No matching clipboard items."));noMatches.Tag="clip-detail";content.Children.Add(noMatches);
        FrameworkElement? filteredDetail=null;
        void Filter()
        {
            clipboardQuery=search.Text;clipboardFilter=chipList.FirstOrDefault(chip=>chip.IsChecked==true)?.Tag as string??"all";
            bool any=false;
            foreach(var row in clipboardRows){bool show=SmartClipboard.Matches(row.Item,clipboardQuery,clipboardFilter);row.Tile.Visibility=show?Visibility.Visible:Visibility.Collapsed;if(show)row.Highlight(clipboardQuery);any|=show;}
            foreach(var (heading,rows) in sections)heading.Visibility=rows.Any(r=>r.Tile.Visibility==Visibility.Visible)?Visibility.Visible:Visibility.Collapsed;
            bool showSelection=clipboardRows.Any(row=>row.Item.Id==selectedClipId&&row.Tile.Visibility==Visibility.Visible);
            if(filteredDetail!=null)filteredDetail.Visibility=showSelection?Visibility.Visible:Visibility.Collapsed;
            noMatches.Visibility=!any&&clips.Length>0?Visibility.Visible:Visibility.Collapsed;
            SearchButton();
            content.InvalidateMeasure();Dispatcher.BeginInvoke(()=>{if(ReferenceEquals(clipboardScroll,historyViewport)){clipboardThumbnails?.Refresh();if(expanded&&toolsMode=="clips")ResizeToolPanel();}},DispatcherPriority.Loaded);
            SizeClipboardViewport();
        }
        search.TextChanged+=(_,_)=>Filter();foreach(var chip in chipList)chip.Checked+=(_,_)=>Filter();
        search.PreviewKeyDown+=(_,e)=>
        {
            switch(e.Key)
            {
                case Key.Down:MoveClipboardFocus(null,1);break;
                case Key.Enter when VisibleClipRows().FirstOrDefault() is { } first:first.Copy();break;
                case Key.Escape when search.Text.Length>0:search.Text="";break;
                default:return;
            }
            e.Handled=true;
        };
        Filter();
        SizeClipboardViewport();
        if(restoreRow!=null || restoreSearch)
        {
            var target=restoreRow;
            Dispatcher.BeginInvoke(()=>
            {
                if(!ReferenceEquals(clipboardSearch,search))return;
                var row=clipboardRows.FirstOrDefault(r=>r.Item.Id==target && r.Tile.Visibility==Visibility.Visible);
                if(row!=null){row.View.Focus();row.Tile.BringIntoView();}else FocusClipboardSearch();
            },DispatcherPriority.Loaded);
        }
        if(clips.Length==0){searchHost.Visibility=chips.Visibility=Visibility.Collapsed;content.Children.Add(IslandPages.Empty("clipboard",Localization.Text("Your next copied item will appear here.")));return;}
        var selectedRow=clipboardRows.FirstOrDefault(r=>r.Item.Id==selectedClipId);if(selectedRow==null)return;
        var selected=selectedRow.Item;
        var section=BuildClipDetail(selected,selectedRow);
        content.Children.Insert(content.Children.IndexOf(selectedRow.Tile)+1,section);
        filteredDetail=section;Filter();
        section.SizeChanged+=(_,_)=>{if(clipboardHeader==panel)ClipboardLayoutChanged();};SizeClipboardViewport();
    }

    // The opened item: a larger look at it, other ways to copy it, its category and what can be done with it.
    private FrameworkElement BuildClipDetail(ClipItem selected,ClipRow row)
    {
        var p=app.Productivity;var detail=SmartClipboard.Classify(selected);bool temporary=p.IsTemporaryClip(selected);
        var details=new StackPanel();var section=IslandPages.Tile(details);section.Tag="clip-detail";section.Margin=new(0,2,0,8);UI.LocalizedName(section,"Clipboard selection actions");
        var head=new DockPanel{Margin=new(0,0,0,2)};
        var close=Icons.Button("x","Close clipboard selection",()=>{clipboardFocusOverride=selected.Id;selectedClipId=null;RefreshTools();ResizeToolPanel();},false,24);close.Background=Brushes.Transparent;close.Margin=new(0);close.Padding=new(4);close.Content=Icons.Create("x",12,UI.Muted);DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);
        head.Children.Add(UI.Text(Localization.Text(detail.Kind.ToString())+" · "+selected.Timestamp.ToLocalTime().ToString("g",Localization.DisplayCulture),10,UI.Muted));
        details.Children.Add(head);
        if(temporary)details.Children.Add(UI.Caption("Temporary item · kept in memory",11,UI.Muted));
        void Preview(string title,string text)
        {
            var preview=UI.Input(title,text);preview.IsReadOnly=true;preview.AcceptsReturn=true;preview.TextWrapping=TextWrapping.Wrap;preview.MaxHeight=110;preview.MinHeight=38;preview.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;preview.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;preview.Margin=new(0,6,0,3);preview.FontSize=12;details.Children.Add(preview);
        }
        void Note(string text){var line=UI.Text(text,10.5,UI.Muted);line.Margin=new(1,3,0,0);details.Children.Add(line);}
        switch(detail.Kind)
        {
            case SmartClipKind.Image:
                if(p.GetClipImageInfo(selected) is { } info)Note(SmartClipboard.DescribeImage(info));
                break;
            case SmartClipKind.Link:
                if(SmartClipboard.LinkParts(selected.Text).Host is {Length:>0} host)Note(Localization.Format("Site: {0}",host));
                Preview("Original link",selected.Text);
                Note(Localization.Text("Cleaned preview · review before copying"));Preview("Cleaned link preview",detail.CleanedLink);
                break;
            case SmartClipKind.Color:
                details.Children.Add(new Border{Height=34,Background=UI.Brush(detail.Hex),CornerRadius=new(9),BorderThickness=new(1),BorderBrush=UI.Brush("#26FFFFFF"),Margin=new(0,7,0,5)});
                details.Children.Add(UI.Text(detail.Hex+Localization.Text(" · ")+detail.Rgb,11,UI.Muted));
                break;
            default:
                Preview("Original text",selected.Text);
                var stats=SmartClipboard.Stats(selected.Text);
                Note(Localization.Format("Characters: {0} · Words: {1} · Lines: {2}",stats.Characters,stats.Words,stats.Lines));
                break;
        }
        // Other forms of the same text, one press each.
        var variants=SmartClipboard.Variants(selected);
        if(variants.Count>0)
        {
            var label=UI.Text(Localization.Text("Copy as"),10.5,UI.Muted);label.Margin=new(1,9,0,5);details.Children.Add(label);
            var forms=new WrapPanel();details.Children.Add(forms);
            foreach(var variant in variants)
            {
                var value=variant.Value;
                string shortName=variant.Id switch{"clean"=>"Cleaned link","hex"=>"HEX","rgb"=>"RGB","trim"=>"No extra spaces","line"=>"One line","upper"=>"UPPERCASE","lower"=>"lowercase",_=>variant.Label};
                var chip=ClipPill("",variant.Label,()=>CopyClipVariant(selected,value),false,null,Localization.Text(shortName));chip.MinHeight=26;chip.Padding=new(11,3,11,3);chip.ToolTip=value.Length>200?value[..200]+"…":value;
                forms.Children.Add(chip);
            }
        }
        var actions=new WrapPanel{Margin=new(0,9,0,0)};details.Children.Add(actions);
        string copyName=detail.Kind switch{SmartClipKind.Image=>"Copy image",SmartClipKind.Link=>"Copy original",SmartClipKind.Text=>"Copy plain text",_=>"Copy"};
        actions.Children.Add(ClipPill("copy",copyName,()=>
        {
            bool copied=p.TryCopyClip(selected);
            ShowClipboardNotice(copied?Localization.Text("Copied."):Localization.Text("Could not copy. The clipboard may be busy; try again."));
        },true));
        if(detail.Kind==SmartClipKind.Link && Uri.TryCreate(selected.Text.Trim(),UriKind.Absolute,out var address) && (address.Scheme==Uri.UriSchemeHttp||address.Scheme==Uri.UriSchemeHttps))
            actions.Children.Add(ClipPill("external-link","Open link",()=>ShortcutService.Open(new(){Target=address.AbsoluteUri})));
        if(detail.Kind==SmartClipKind.Image)actions.Children.Add(ClipPill("save-file","Save as PNG…",()=>SaveClipImageAs(selected,ShowClipboardNotice)));
        if(!temporary)actions.Children.Add(ClipPill("settings-pin",selected.Pinned?"Unpin":"Pin",()=>ToggleClipPinFromList(selected,false)));
        actions.Children.Add(ClipPill("trash","Remove",()=>RemoveClipWithUndo(selected,false),false,ClipDanger));
        // Category: type one, or reuse one already given to other items.
        var category=UI.Input("Clipboard category",selected.Category,"Clipboard category");category.MaxLength=60;
        void Assign(string value){clipboardFocusOverride=null;MutateUtility(()=>p.SetClipCategory(selected.Id,value));}
        category.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter){Assign(category.Text);e.Handled=true;}};
        var categoryRow=new DockPanel{Margin=new(0,4,0,0)};var assign=ClipPill("","Set category",()=>Assign(category.Text));assign.Margin=new(6,0,0,0);DockPanel.SetDock(assign,Dock.Right);categoryRow.Children.Add(assign);
        var categoryField=IslandPages.Field(category,"folder",Localization.Text("Clipboard category"));categoryRow.Children.Add(categoryField);details.Children.Add(categoryRow);
        var known=p.Clips.Select(c=>c.Category).Where(c=>c.Length>0 && !string.Equals(c,selected.Category,StringComparison.CurrentCultureIgnoreCase)).Distinct(StringComparer.CurrentCultureIgnoreCase).Take(6).ToArray();
        if(known.Length>0)
        {
            var reuse=new WrapPanel{Margin=new(0,6,0,0)};details.Children.Add(reuse);
            foreach(var name in known){var chip=ClipPill("folder","Set category",()=>Assign(name),false,null,name);UI.Named(chip,name);chip.MinHeight=24;chip.Padding=new(9,2,11,2);reuse.Children.Add(chip);}
        }
        if(selected.Category.Length>0){var clear=ClipPill("x","Clear category",()=>Assign(""));clear.MinHeight=24;clear.Padding=new(9,2,11,2);clear.Margin=new(0,6,0,0);clear.HorizontalAlignment=HorizontalAlignment.Left;details.Children.Add(clear);}
        return section;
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
