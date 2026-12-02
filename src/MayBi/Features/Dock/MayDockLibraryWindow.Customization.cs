using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

internal sealed partial class MayDockLibraryWindow
{
    private readonly Canvas decorationLayer=new(){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,ClipToBounds=true};
    private readonly StackPanel personalGridTools=new();
    private readonly MayDockLibraryLayoutHistory layoutHistory=new();
    private Slider pageColumns=null!,pageRows=null!;
    private CheckBox showPageGrid=null!;
    private Button undoLayout=null!,lockIcon=null!;
    private Slider? layoutGesture;
    private long layoutGestureTime;

    internal bool DiagnosticLockAndUndo(string id)
    {
        if(!coordinator.Fixture||!Editing)throw new InvalidOperationException();
        SelectItem(id);bool wasLocked=MayDockLibraryCustomization.IsLocked(app.Settings,id);
        lockIcon.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));bool changed=MayDockLibraryCustomization.IsLocked(app.Settings,id)!=wasLocked;
        undoLayout.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return changed&&MayDockLibraryCustomization.IsLocked(app.Settings,id)==wasLocked;
    }
    internal bool DiagnosticDensityAndGuides()
    {
        if(!coordinator.Fixture||!Editing||CurrentPageSettings is not {} page)throw new InvalidOperationException();
        int next=(int)pageColumns.Value==5?6:5;next=Math.Clamp(next,(int)pageColumns.Minimum,(int)pageColumns.Maximum);
        pageColumns.Value=next;EndLayoutGesture();
        if(CurrentPageSettings is not {} changed||changed.Columns!=next)return false;
        showPageGrid.IsChecked=false;showPageGrid.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        return !changed.ShowGrid&&gridGuides.Visibility!=Visibility.Visible;
    }
    internal void DiagnosticAddPageElement(string kind,string? identity=null)
    {if(!coordinator.Fixture||!Editing)throw new InvalidOperationException();AddPageDecoration(kind,identity);}
    internal int DiagnosticPageElements=>decorationLayer.Children.Count;
    internal bool DiagnosticPageGroup(string identity)=>CurrentPageSettings?.Decorations.Any(d=>d.Kind=="Group"&&d.GroupIdentity==identity)==true&&
        decorationLayer.Children.OfType<Border>().Any(b=>b.Child is Button);

    private void RememberLayout(Slider? slider=null)
    {
        if(All||Filtering||!app.Settings.MayDockLibraryPagesInitialized)return;
        long now=Environment.TickCount64;
        if(slider==null||!ReferenceEquals(slider,layoutGesture)||Mouse.LeftButton!=MouseButtonState.Pressed&&now-layoutGestureTime>500)
            layoutHistory.Push(app.Settings,CurrentPageSettings?.Id);
        layoutGesture=slider;layoutGestureTime=now;
        if(undoLayout!=null)undoLayout.IsEnabled=layoutHistory.CanUndo;
    }
    private void EndLayoutGesture()=>layoutGesture=null;
    private void UndoLibraryLayout()
    {
        if(!Editing)return;FlushLibraryNote();SavePageName();EndLayoutGesture();
        if(layoutHistory.Undo(app.Settings,out string? page))
        {
            int target=app.Settings.MayDockLibraryPages.FindIndex(p=>p.Id==page);
            if(target>=0)pageIndex=target;
            selectedId=null;widgetSignature="";editorPageId=null;
            coordinator.SaveLibrary();Render(reuseTiles:false);
            editorHint.Text=Localization.Text("Last layout change undone");
        }
        undoLayout.IsEnabled=layoutHistory.CanUndo;
    }
    private Button EditorAction(Panel parent,string caption,Action action,double width=270,bool showExample=false)
    {
        var button=Tool(caption,Localization.Text(caption),action,width);
        button.Height=double.NaN;button.MinHeight=32;button.Margin=new(0,4,6,2);
        if(button.Content is TextBlock label)
        {
            label.FontSize=12;label.TextWrapping=TextWrapping.Wrap;label.TextAlignment=TextAlignment.Center;
            label.MaxWidth=(showExample?Math.Min(width,174):width)-16;label.Margin=new(0,4,0,4);
        }
        if(showExample)AddLibraryActionExample(parent,button,caption);
        else parent.Children.Add(button);
        return button;
    }
    private void BuildPersonalGridEditor(Panel parent,Func<Panel,string,int,int,Action<int>,string?,Slider> scale)
    {
        parent.Children.Add(personalGridTools);
        undoLayout=EditorAction(personalGridTools,"Undo layout change",UndoLibraryLayout,showExample:true);
        undoLayout.IsEnabled=false;undoLayout.ToolTip=Localization.Text("Undo layout change")+" (Ctrl+Z)";
        pageColumns=scale(personalGridTools,"Grid columns",3,10,v=>SetDensity(v,null),null);
        pageRows=scale(personalGridTools,"Grid rows",1,6,v=>SetDensity(null,v),null);
        showPageGrid=new CheckBox{Content=Localization.Text("Show grid guides"),Foreground=Ink,Margin=new(0,0,0,13)};
        UI.LocalizedName(showPageGrid,"Show grid guides");
        showPageGrid.Click+=(_,_)=>{if(!updatingEditor&&Editing&&CurrentPageSettings is {} page){RememberLayout();page.ShowGrid=showPageGrid.IsChecked==true;coordinator.SaveLibrary();RenderGridGuides();RefreshLibrarySettingExamples();}};
        personalGridTools.Children.Add(SettingWithExample(showPageGrid,LibrarySettingExample("Show grid guides",()=>showPageGrid.IsChecked==true?1:0)));
    }
    private void RefreshCustomizationEditor(MayDockLibraryPageSettings page)
    {
        int c=Math.Clamp(page.Columns??columns,3,10),r=Math.Clamp(page.Rows??rows,1,6);
        // Reject reductions that would hide or silently relocate existing apps.
        pageColumns.Minimum=Math.Clamp(Math.Ceiling(page.AppIds.Count/(double)r),3,10);
        pageRows.Minimum=Math.Clamp(Math.Ceiling(page.AppIds.Count/(double)c),1,6);
        pageColumns.Value=c;pageRows.Value=r;showPageGrid.IsChecked=page.ShowGrid;
        undoLayout.IsEnabled=layoutHistory.CanUndo;
        lockIcon.Content=new TextBlock{Text=Localization.Text(selectedId!=null&&MayDockLibraryCustomization.IsLocked(app.Settings,selectedId)?"Unlock icon":"Lock icon"),Foreground=Ink,FontSize=12};
        lockIcon.IsEnabled=selectedId!=null;
    }
    private void SetDensity(int? requestedColumns,int? requestedRows)
    {
        if(!Editing||CurrentPageSettings is not {} page)return;
        int c=Math.Clamp(requestedColumns??page.Columns??columns,3,10),r=Math.Clamp(requestedRows??page.Rows??rows,1,6);
        if(c*r<page.AppIds.Count)
        {
            if(requestedColumns!=null)c=Math.Min(10,(int)Math.Ceiling((double)page.AppIds.Count/r));
            else r=Math.Min(6,(int)Math.Ceiling((double)page.AppIds.Count/c));
            if(c*r<page.AppIds.Count)return;
        }
        if(page.AppIds.Any(id=>app.Settings.MayDockLibraryPositions.Any(p=>p.Id.Equals(id,StringComparison.OrdinalIgnoreCase))))page.PreservePositions=true;
        page.Columns=c;page.Rows=r;
    }
    private void BuildLockEditor(Panel parent)
    {
        lockIcon=EditorAction(parent,"Lock icon",()=>{if(selectedId!=null)ToggleIconLock(selectedId);});
        lockIcon.IsEnabled=false;
    }
    private void ToggleIconLock(string id)
    {
        if(All||Filtering)return;MayDockLibraryPolicy.EnsurePersonalPages(app.Settings,Capacity);
        if(CurrentPageSettings is not {} page||!page.AppIds.Contains(id,StringComparer.OrdinalIgnoreCase))return;
        RememberLayout();
        if(page.LockedIds.RemoveAll(key=>key.Equals(id,StringComparison.OrdinalIgnoreCase))==0)
        {
            // Save actual positions before activating the lock so switching to
            // explicit coordinates cannot move the just-locked application.
            var points=visibleButtons.Where(b=>b.Tag is string).ToDictionary(b=>(string)b.Tag,b=>
            {
                var point=b.TranslatePoint(new(0,0),viewport);
                return (X:(point.X-4)/Math.Max(1,boardWidth-b.Width-8),Y:(point.Y-4)/Math.Max(1,boardHeight-b.Height-8));
            },StringComparer.OrdinalIgnoreCase);
            MayDockLibraryPolicy.SetPagePlacement(app.Settings,page,MayDockLibraryPolicy.Snap(app.Settings,shown[pageIndex],pageIndex),points);
            page.LockedIds.Add(id);
        }
        coordinator.SaveLibrary();Render();
    }
    private void BuildDecorationEditor(Panel parent)
    {
        addWidgetAction=EditorAction(parent,"Add page widget",ShowWidgetChoices,showExample:true);
        System.Windows.Automation.AutomationProperties.SetAutomationId(addWidgetAction,"LibraryOpenWidgetPicker");
        EditorMenuAction(parent,"Add folder or launch set",ShowPageGroupChoices);
        foreach(string kind in MayDockLibraryCustomization.Kinds)
        {
            var caption=kind switch{"Section"=>"Add section","Label"=>"Add label","Separator"=>"Add separator",_=>"Add spacer"};
            EditorAction(parent,caption,()=>AddPageDecoration(kind),showExample:true);
        }
    }
    private void ShowPageGroupChoices(Button anchor)
    {
        if(!Editing)return;
        var choice=ExtrasMenu();
        foreach(var group in app.Settings.MayDockAppGroups)
        {
            string identity=DockAppGroupPolicy.Identity(group);var option=new MenuItem{Header=group.Name+" · "+Localization.Text(group.Kind==MayDockAppGroupKind.Folder?"Application folder":"Launch set"),Foreground=Ink};
            option.Click+=(_,_)=>AddPageDecoration("Group",identity);choice.Items.Add(option);
        }
        if(choice.Items.Count>0)choice.Items.Add(new Separator());
        AddMenu(choice,"New application folder",()=>CreateGroupOnPage(MayDockAppGroupKind.Folder));
        AddMenu(choice,"New launch set",()=>CreateGroupOnPage(MayDockAppGroupKind.LaunchSet));
        PresentMenu(anchor,choice);
    }
    private void CreateGroupOnPage(MayDockAppGroupKind kind)
    {
        var before=app.Settings.MayDockAppGroups.Select(DockAppGroupPolicy.Identity).ToHashSet(StringComparer.OrdinalIgnoreCase);
        EditLibraryGroup(kind);
        if(closed||!Editing)return;
        var created=app.Settings.MayDockAppGroups.FirstOrDefault(g=>!before.Contains(DockAppGroupPolicy.Identity(g)));
        if(created!=null)AddPageDecoration("Group",DockAppGroupPolicy.Identity(created));
    }
    private static string DecorationCaption(string kind)=>kind switch{"Section"=>"Section heading","Label"=>"Page label","Separator"=>"Page separator","Group"=>"Application group on page","Page icon"=>"Page icon",_=>"Page spacer"};
    private string? AskDecorationText(string kind,string initial)
    {
        if(coordinator.Fixture)return initial;
        var input=new TextBox{Text=initial,MaxLength=80,MinHeight=32,FontSize=14};
        UI.LocalizedName(input,kind=="Page icon"?"Page icon":"Page element name");
        var content=new StackPanel{Margin=new(16)};content.Children.Add(UI.Caption(DecorationCaption(kind),16));content.Children.Add(input);
        var dialog=new StableWindow{Title=Localization.Text(DecorationCaption(kind)),Width=340,SizeToContent=SizeToContent.Height,ShowInTaskbar=false,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,WindowStyle=WindowStyle.ToolWindow,Background=MayFinderAppearance.Surface,Content=content};
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,10,0,0)};
        var cancel=new Button{Content=Localization.Text("Cancel"),IsCancel=true,MinWidth=86,Margin=new(0,0,6,0)};var save=new Button{Content=Localization.Text("Save"),IsDefault=true,MinWidth=90};
        cancel.Click+=(_,_)=>dialog.DialogResult=false;save.Click+=(_,_)=>dialog.DialogResult=true;actions.Children.Add(cancel);actions.Children.Add(save);content.Children.Add(actions);
        dialog.Loaded+=(_,_)=>{input.Focus();input.SelectAll();};dialogOpen=true;
        try{return dialog.ShowDialog()==true?MayDockLibraryCustomization.CleanText(input.Text):null;}
        finally{dialogOpen=false;if(!closed)Raise();}
    }
    private Rect[] OccupiedDecorationBounds(MayDockLibraryDecoration? exclude=null)
    {
        return visibleButtons.Select(b=>new Rect(Canvas.GetLeft(b),Canvas.GetTop(b),b.Width,b.Height))
            .Concat(pageWidgets.Select(w=>new Rect(Canvas.GetLeft(w.Shell),Canvas.GetTop(w.Shell),w.Shell.Width,w.Shell.Height)))
            .Concat((CurrentPageSettings?.Decorations??[]).Where(d=>d!=exclude).Select(d=>MayDockLibraryCustomization.DecorationBounds(d,tiles.Width,tiles.Height))).ToArray();
    }
    private void AddPageDecoration(string kind,string? groupIdentity=null)
    {
        if(!Editing||CurrentPageSettings is not {} page||page.Decorations.Count>=MayDockLibraryCustomization.MaximumDecorations)return;
        if(kind=="Group"&&(groupIdentity==null||DockAppGroupPolicy.Find(app.Settings,groupIdentity)==null))return;
        var item=new MayDockLibraryDecoration{Kind=kind,GroupIdentity=groupIdentity,Width=(int)Math.Round(kind switch{"Section"=>Math.Max(100,tileWidth*2),"Label"=>Math.Max(100,tileWidth),"Spacer" or "Group"=>tileWidth,_=>Math.Max(100,tileWidth*2)}),Height=(int)Math.Round(kind is "Spacer" or "Group"?tileHeight:kind=="Separator"?18:32)};
        if(kind is "Section" or "Label")
        {
            string? text=AskDecorationText(kind,Localization.Text(DecorationCaption(kind)));
            if(string.IsNullOrWhiteSpace(text))return;item.Text=text;
        }
        var bounds=MayDockLibraryCustomization.DecorationBounds(item,tiles.Width,tiles.Height);
        var occupied=OccupiedDecorationBounds();
        Rect? available=null;
        for(double y=4;available==null&&y+bounds.Height<=tiles.Height-4+.001;y+=12)
        for(double x=4;x+bounds.Width<=tiles.Width-4+.001;x+=12)
        {
            var candidate=new Rect(x,y,bounds.Width,bounds.Height);
            if(!occupied.Any(r=>r.IntersectsWith(candidate))){available=candidate;break;}
        }
        if(available==null){editorHint.Text=Localization.Text("No free space on this page");return;}
        RememberLayout();MayDockLibraryCustomization.SetDecorationPosition(item,available.Value,tiles.Width,tiles.Height);
        page.Decorations.Add(item);
        coordinator.SaveLibrary();Render();
    }
    private void RenderPageDecorations()
    {
        decorationLayer.Children.Clear();decorationLayer.Width=tiles.Width;decorationLayer.Height=tiles.Height;
        decorationLayer.IsHitTestVisible=true;
        if(All||Filtering||CurrentPageSettings is not {} page)return;
        foreach(var decoration in page.Decorations)
        {
            if(decoration.Kind=="Spacer"&&!Editing)continue;
            var bounds=MayDockLibraryCustomization.DecorationBounds(decoration,tiles.Width,tiles.Height);
            var item=CreateDecorationVisual(app.Settings,decoration,bounds,Editing,
                (group,size)=>DockAppGroupArtwork.Create(app,group,size),id=>WithLibraryDialog(()=>coordinator.OpenAppGroup(this,id)));
            Canvas.SetLeft(item,bounds.X);Canvas.SetTop(item,bounds.Y);decorationLayer.Children.Add(item);
            if(!Editing)continue;
            item.Cursor=Cursors.SizeAll;
            item.ContextMenu=new ContextMenu();item.ContextMenuOpening+=(_,e)=>{e.Handled=true;ShowDecorationMenu(item,decoration);};
            bool moving=false;Point start=new();Rect saved=bounds;
            item.PreviewMouseLeftButtonDown+=(_,e)=>{start=e.GetPosition(decorationLayer);saved=new(Canvas.GetLeft(item),Canvas.GetTop(item),item.Width,item.Height);item.Focus();item.CaptureMouse();e.Handled=true;};
            item.PreviewMouseMove+=(_,e)=>
            {
                if(!item.IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed)return;var delta=e.GetPosition(decorationLayer)-start;
                if(!moving&&Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
                moving=true;var aligned=AlignPageElement(new Rect(Math.Clamp(saved.X+delta.X,4,Math.Max(4,tiles.Width-item.Width-4)),Math.Clamp(saved.Y+delta.Y,4,Math.Max(4,tiles.Height-item.Height-4)),item.Width,item.Height),OccupiedDecorationBounds(decoration),true);Canvas.SetLeft(item,aligned.X);Canvas.SetTop(item,aligned.Y);e.Handled=true;
            };
            item.PreviewMouseLeftButtonUp+=(_,e)=>
            {
                if(!item.IsMouseCaptured)return;item.ReleaseMouseCapture();alignmentGuides.Children.Clear();if(!moving)return;moving=false;
                var next=new Rect(Canvas.GetLeft(item),Canvas.GetTop(item),item.Width,item.Height);
                if(OccupiedDecorationBounds(decoration).Any(r=>r.IntersectsWith(next))){Canvas.SetLeft(item,saved.X);Canvas.SetTop(item,saved.Y);editorHint.Text=Localization.Text("No free space on this page");return;}
                RememberLayout();MayDockLibraryCustomization.SetDecorationPosition(decoration,next,tiles.Width,tiles.Height);coordinator.SaveLibrary();RenderPageDecorations();e.Handled=true;
            };
        }
        if(page.Decorations.Any(d=>d.Kind!="Spacer"||Editing))empty.Visibility=Visibility.Collapsed;
    }
    internal static Border CreateDecorationVisual(Settings settings,MayDockLibraryDecoration decoration,Rect bounds,bool editing,
        Func<MayDockAppGroup,double,FrameworkElement> groupArtwork,Action<string>? open=null)
    {
        var item=new Border{Width=bounds.Width,Height=bounds.Height,Background=editing?Fill:Brushes.Transparent,BorderBrush=editing?Line:Brushes.Transparent,BorderThickness=new(editing?1:0),CornerRadius=new(8),Padding=new(5,2,5,2),Focusable=editing,IsHitTestVisible=editing||decoration.Kind=="Group"};
        UI.LocalizedName(item,DecorationCaption(decoration.Kind));item.ToolTip=editing?Localization.Text("Drag or right-click page element"):null;
        if(decoration.Kind=="Group")
        {
            var group=decoration.GroupIdentity==null?null:DockAppGroupPolicy.Find(settings,decoration.GroupIdentity);
            string title=group?.Name??Localization.Text("Application group unavailable");
            var button=ButtonFrame(title,true);button.IsEnabled=group!=null;button.IsHitTestVisible=!editing;button.Focusable=!editing;
            var content=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            double artworkSize=Math.Clamp(Math.Min(bounds.Width,bounds.Height-24)*.48,16,64);
            FrameworkElement glyph=group==null?Icons.Create("folder",artworkSize,Muted):groupArtwork(group,artworkSize);
            glyph.HorizontalAlignment=HorizontalAlignment.Center;glyph.Margin=new(0,0,0,6);content.Children.Add(glyph);
            content.Children.Add(new TextBlock{Text=title,Foreground=Ink,FontSize=12,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=Math.Max(1,bounds.Width-16),TextAlignment=TextAlignment.Center});
            button.Content=content;button.ToolTip=title;if(open!=null&&decoration.GroupIdentity is {} id)button.Click+=(_,_)=>{if(!editing)open(id);};
            item.Child=button;
        }
        else if(decoration.Kind is "Section" or "Label")
        {
            var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
            grid.Children.Add(new TextBlock{Text=decoration.Text,Foreground=Ink,FontWeight=FontWeights.SemiBold,FontSize=13,MaxWidth=Math.Max(1,bounds.Width-12),TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center});
            if(decoration.Kind=="Section")
            {
                var line=new Border{Background=Line,Height=1,Margin=new(9,0,0,0),VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(line,1);grid.Children.Add(line);
            }
            item.Child=grid;
        }
        else if(decoration.Kind=="Separator")item.Child=new Border{Background=Line,Height=1,VerticalAlignment=VerticalAlignment.Center};
        else item.Child=new TextBlock{Text=Localization.Text("Page spacer"),Foreground=Muted,FontSize=12,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        if(open==null){item.IsHitTestVisible=false;item.Focusable=false;}
        return item;
    }

    private void ShowDecorationMenu(FrameworkElement anchor,MayDockLibraryDecoration item)
    {
        if(anchor is not Border border)return;
        var choice=ExtrasMenu();
        if(item.Kind is "Section" or "Label")AddMenu(choice,"Rename page element",()=>
        {
            string? text=AskDecorationText(item.Kind,item.Text);
            if(string.IsNullOrWhiteSpace(text)||item.Text==text)return;RememberLayout();item.Text=text;coordinator.SaveLibrary();RenderPageDecorations();
        });
        AddMenu(choice,item.Kind=="Group"?"Remove group from this page":"Remove page element",()=>{RememberLayout();CurrentPageSettings?.Decorations.Remove(item);coordinator.SaveLibrary();Render();});
        menu=choice;choice.PlacementTarget=border;choice.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;choice.Closed+=(_,_)=>{if(ReferenceEquals(menu,choice))menu=null;CloseIfExternalFocus();};choice.IsOpen=true;
    }
}
