using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private sealed record WidgetTemplate(string Id,string Name,string Description,string Icon,string[] Blocks,
        string Tint="Neutral",string Meter="Fill",bool Fill=false,int Width=220,string Action="");

    private static readonly WidgetTemplate[] WidgetTemplates =
    [
        new("system","System monitor","Processor, memory and graphics.","settings",["cpu","ram","gpu"],"Green",Fill:true),
        new("day","Today at a glance","Time, weather and your next event.","calendar",["clock","weather","event"],Width:280),
        new("focus","Focus session","Countdown and a shortcut to quick access.","nav-focus",["focus","quick"],"Violet",Action:"quick-access"),
        new("network","Network and disks","Download, upload and disk space.","folder",["network","upload","disk"],"Blue","Ring",true),
        new("power","Power and uptime","Charge, time and system uptime.","screen",["battery","clock","uptime"],"Amber",Fill:true),
        new("clock-glass","Glass clock","Large day, date and time.","clock",["bigdate"],Width:340),
        new("now-playing","Now playing","Cover, track and playback buttons.","play",["music"],Width:300),
        new("todo","To-do","Your open tasks; tick them off on the desktop.","notes",["tasks"],Width:280),
        new("brightness","Brightness","Screen brightness within reach on the desktop.","sun",["brightness"],Width:300),
        new("blank","Start from scratch","Choose the blocks yourself.","nav-launch",[])
    ];

    private string? builderSelection;
    private string builderEditorTab="blocks";
    private Action<string>? revealWidgetBuilderTarget;

    internal static CustomWidgetDefinition CopyWidget(CustomWidgetDefinition original,bool newIdentity=false)=>new()
    {
        Id=newIdentity?Guid.NewGuid().ToString("N"):original.Id,Name=original.Name,Blocks=original.Blocks.ToList(),
        Tint=original.Tint,Width=original.Width,HeaderIcon=original.HeaderIcon,MetricFill=original.MetricFill,
        AnimateFill=original.AnimateFill,ClickAction=original.ClickAction,Compact=original.Compact,Enabled=original.Enabled,
        AutoHide=original.AutoHide,Style=original.Style,Presentation=original.Presentation,ShowWhen=original.ShowWhen,ShowLabels=original.ShowLabels,
        Position=new(){Monitor=original.Position.Monitor,X=original.Position.X,Y=original.Position.Y}
    };

    private static string BuilderWidgetName(CustomWidgetDefinition widget)=>
        string.IsNullOrWhiteSpace(widget.Name)?Localization.Text("Custom widget"):widget.Name;

    private void WidgetBuilderSettings()
    {
        var settings=Draft;
        var selected=settings.CustomIslandWidgets.FirstOrDefault(item=>item.Id==builderSelection)
            ??settings.CustomIslandWidgets.FirstOrDefault();
        CustomWidgetDefinition? incomplete=null;
        var preview=new CustomWidgetBuilderPreview(settings,()=>
        {
            var desk=CardDesktopScene(CardDesktopHeight);
            desk.Paint(settings);
            return desk;
        },()=>appearanceRailScroll?.ActualHeight??0);
        if(appearanceRailScroll is {} railScroll)
        {
            SizeChangedEventHandler refit=(_,e)=>{if(e.HeightChanged)preview.Refit();};
            railScroll.SizeChanged+=refit;
            preview.Unloaded+=(_,_)=>railScroll.SizeChanged-=refit;
        }
        var previewExample=CreateDesktopStarter("system");
        var library=new StackPanel{Margin=new(12,0,12,10)};
        var editor=new StackPanel{Margin=new(12,0,12,10)};
        var placement=new StackPanel{Margin=new(12,0,12,10)};
        var message=UI.Caption("",11,SettingsTheme.Quiet);
        var add=GeneralAction("Create widget","Create widget",()=>{});
        AutomationProperties.SetAutomationId(add,"widget-builder-create");
        add.HorizontalAlignment=HorizontalAlignment.Right;
        StyleBuilderPrimary(add);
        add.Margin=new(0,0,0,12);
        // The ready widgets and monitoring pins belong to the My widgets tab only, as plain row groups (mockup v3-1).
        var myWidgets=new StackPanel{Margin=library.Margin};library.Margin=new(0);
        var listTile=CreateGeneralTile(new("My widgets","My widgets","Select a widget to see it on the right.","nav-launch","widget-collection",[]),myWidgets);
        var editorTile=CreateGeneralTile(new("Widget editor","Widget editor","Choose blocks, appearance and when the widget is visible.","settings","widget-editor",[]),editor);
        var placementTile=CreateGeneralTile(new("Arrange on screens","Arrange on screens","Choose a monitor and position your widget.","screen","widget-placement",[]),placement);
        Action refreshStarters=()=>{};
        static Border Plain(Border group)
        {
            group.Background=System.Windows.Media.Brushes.Transparent;group.BorderThickness=new(0);group.Padding=new(0);group.Margin=new(0,4,0,18);
            return group;
        }
        myWidgets.Children.Add(Plain(DesktopWidgetStarters(settings,widget=>
        {
            Select(widget,"editor");Stage();
        },out refreshStarters)));
        myWidgets.Children.Add(Plain(DesktopMonitoringWidgets(settings)));
        myWidgets.Children.Add(library);
        page.Children.Add(add);
        add.Click+=(_,_)=>OpenCatalog();
        revealWidgetBuilderTarget=target=>
        {
            if(target=="widget-builder-create")return;
            if(target.StartsWith("widget-builder-placement-",StringComparison.Ordinal))
            {
                placementTile.Disclosure.IsExpanded=true;
                return;
            }
            editorTile.Disclosure.IsExpanded=true;
            if(selected==null)return;
            builderEditorTab=target switch
            {
                "widget-builder-field:Show widget" or "widget-builder-field:Automatically hide widget" or
                "widget-builder-field:Widget visibility" or "widget-builder-field:Widget click action"=>"behavior",
                "widget-builder-field:Widget name"=>builderEditorTab,
                var key when key.StartsWith("widget-builder-add-block:",StringComparison.Ordinal)=>"blocks",
                _=>"look"
            };
            PaintEditor();
        };
        page.Children.Add(listTile.Frame);
        page.Children.Add(editorTile.Frame);
        page.Children.Add(placementTile.Frame);
        message.Margin=new(1,4,0,9);
        page.Children.Add(message);
        var reset=UI.CaptionButton("Reset custom widgets",()=>ResetPreferences("WidgetBuilder"));
        reset.HorizontalAlignment=HorizontalAlignment.Center;
        page.Children.Add(reset);

        if(selected!=null)builderSelection=selected.Id;
        PaintList();
        PaintEditor();
        PaintPlacement();
        PublishPreview();
        placementTile.Disclosure.Expanded+=(_,e)=>
        {
            if(ReferenceEquals(e.OriginalSource,placementTile.Disclosure))PaintPlacement();
        };

        void PublishPreview()
        {
            var visible=selected??previewExample;
            appearancePreviewName.Text=BuilderWidgetName(visible);
            appearancePreviewValue.Text=selected==null?Localization.Text("Sample data"):Localization.Format("{0} px",visible.Width);
            if(!ReferenceEquals(appearancePreviewBody.Child,preview))appearancePreviewBody.Child=preview;
            preview.ShowWidget(visible);
        }

        void Stage()
        {
            if(incomplete is {} candidate&&ReferenceEquals(candidate,selected))
            {
                if(candidate.Blocks.Count==0)
                {
                    PublishPreview();
                    return;
                }
                settings.CustomIslandWidgets.Add(candidate);
                incomplete=null;
                PaintList();
            }
            Save();
            PublishPreview();
        }

        void Select(CustomWidgetDefinition? item,string? open=null)
        {
            if(!ReferenceEquals(incomplete,item))incomplete=null;
            selected=item;
            builderSelection=item?.Id;
            PaintList();
            PaintEditor();
            PaintPlacement();
            PublishPreview();
            if(open=="editor")editorTile.Disclosure.IsExpanded=true;
            if(open=="placement")placementTile.Disclosure.IsExpanded=true;
        }

        void PaintList()
        {
            refreshStarters();
            library.Children.Clear();
            int count=settings.CustomIslandWidgets.Count;
            add.IsEnabled=count<12;
            library.Children.Add(UI.Text(Localization.Format("{0} of {1} widgets",count,12),11,SettingsTheme.Quiet));
            if(count==0)library.Children.Add(UI.Caption("Create a widget to start arranging your desktop.",12,SettingsTheme.Quiet));
            foreach(var item in settings.CustomIslandWidgets)
            {
                var row=new DockPanel{Margin=new(0,5,0,0),LastChildFill=true};
                var more=BuilderIconButton("widget-more","Widget options",()=>{});
                var actions=new ContextMenu{Placement=PlacementMode.Bottom,PlacementTarget=more};
                actions.Resources.MergedDictionaries.Add(SettingsTheme.ChromeResources());
                AddMenu(item.Enabled?"Hide custom widget":"Show widget",item.Enabled?"widget-eye-off":"eye",()=>
                {
                    item.Enabled=!item.Enabled; Select(item); Stage();
                });
                AddMenu("Edit widget","settings",()=>Select(item,"editor"));
                AddMenu("Arrange on screens","screen",()=>Select(item,"placement"));
                AddMenu("Duplicate widget","layers",()=>
                {
                    var copy=CopyWidget(item,true);
                    copy.Name=Localization.Format("Copy of {0}",BuilderWidgetName(item));
                    if(copy.Name.Length>60)copy.Name=copy.Name[..60];
                    copy.Position.X=Math.Clamp(copy.Position.X+.06,0,1);
                    copy.Position.Y=Math.Clamp(copy.Position.Y+.08,0,1);
                    settings.CustomIslandWidgets.Add(copy);
                    Select(copy,"editor"); Stage();
                },count<12);
                AddMenu("Delete widget","trash",()=>
                {
                    if(MessageBox.Show(this,Localization.Format("Remove “{0}” from the widget draft?",BuilderWidgetName(item)),
                        Localization.Text("Delete widget"),MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
                    settings.CustomIslandWidgets.Remove(item);
                    Select(ReferenceEquals(item,selected)?settings.CustomIslandWidgets.FirstOrDefault():selected);
                    Stage();
                });
                more.ContextMenu=actions;
                more.Click+=(_,_)=>actions.IsOpen=true;
                AutomationProperties.SetAutomationId(more,"widget-builder-options:"+item.Id);
                more.Margin=new(5,0,0,0);
                DockPanel.SetDock(more,Dock.Right);
                row.Children.Add(more);
                var edit=BuilderIconButton("notes","Edit widget",()=>Select(item,"editor"));
                edit.Margin=new(5,0,0,0);
                AutomationProperties.SetAutomationId(edit,"widget-builder-edit:"+item.Id);
                DockPanel.SetDock(edit,Dock.Right);
                row.Children.Add(edit);
                var detail=Localization.Format("{0} · {1} of {2} blocks",Localization.Text(item.Enabled?"Shown":"Hidden"),item.Blocks.Count,4);
                var pick=BuilderCardButton(BuilderWidgetName(item),detail,WidgetSymbol(item),()=>Select(item));
                AutomationProperties.SetAutomationId(pick,"widget-builder-select:"+item.Id);
                AutomationProperties.SetItemStatus(pick,Localization.Text(ReferenceEquals(item,selected)?"Selected":""));
                if(ReferenceEquals(item,selected))pick.BorderBrush=HomeAccentInk();
                row.Children.Add(pick);
                library.Children.Add(row);

                void AddMenu(string title,string icon,Action invoke,bool enabled=true)
                {
                    var entry=new MenuItem{Header=Localization.Text(title),Icon=Icons.Create(icon,14,HomeAccentInk()),IsEnabled=enabled};
                    UI.LocalizedName(entry,title);
                    entry.Click+=(_,_)=>invoke();
                    actions.Items.Add(entry);
                }
            }
        }

        void PaintPlacement()
        {
            placement.Children.Clear();
            if(selected==null||ReferenceEquals(incomplete,selected))
            {
                placement.Children.Add(UI.Caption("Choose a widget with at least one block to place it.",12,SettingsTheme.Quiet));
                return;
            }
            placement.Children.Add(CustomWidgetBuilderPlacement.Create(settings,selected,Stage));
        }

        void PaintEditor()
        {
            editor.Children.Clear();
            var item=selected;
            if(item==null)
            {
                editor.Children.Add(UI.Caption("Select or create a widget to edit it.",12,SettingsTheme.Quiet));
                return;
            }

            var name=UI.Input("Widget name",item.Name,"Custom widget");
            name.MaxLength=60;
            name.TextChanged+=(_,_)=>{item.Name=name.Text;Stage();};
            name.LostKeyboardFocus+=(_,_)=>PaintList();
            editor.Children.Add(BuilderField("Widget name","notes",name));
            var tabs=new UniformGrid{Columns=3,Margin=new(0,5,0,10)};
            editor.Children.Add(tabs);
            var body=new StackPanel();
            editor.Children.Add(body);
            var tabItems=new List<(string Id,Button Button)>();
            foreach(var (id,title) in new[]{("blocks","Blocks"),("look","Appearance"),("behavior","Behavior")})
            {
                var tab=GeneralAction(title,title,()=>ShowTab(id));
                tab.HorizontalAlignment=HorizontalAlignment.Stretch;
                tab.Margin=new(0,0,4,0);
                AutomationProperties.SetAutomationId(tab,"widget-builder-tab:"+id);
                tabItems.Add((id,tab));
                tabs.Children.Add(tab);
            }
            ShowTab(builderEditorTab);

            void ShowTab(string id)
            {
                builderEditorTab=id;
                foreach(var tab in tabItems)
                {
                    tab.Button.BorderBrush=tab.Id==id?HomeAccentInk():SettingsTheme.LineSoft;
                    tab.Button.BorderThickness=new(1);
                    tab.Button.Background=tab.Id==id?SettingsTheme.IconSurface:SettingsTheme.Card;
                    AutomationProperties.SetItemStatus(tab.Button,Localization.Text(tab.Id==id?"Selected":""));
                }
                body.Children.Clear();
                if(id=="blocks")BuildBlocks();
                else if(id=="look")
                {
                    body.Children.Add(BuilderField("Widget style","layers",BuilderChoice(WidgetPresentation.CustomStyles,item.Style,
                        id=>Localization.Text(WidgetPresentation.CustomStyleCaption(id)),id=>item.Style=id)));
                    body.Children.Add(BuilderField("Widget width","screen",BuilderChoice(
                        new[]{180,220,280,340,item.Width}.Distinct().Order(),item.Width,w=>Localization.Format("{0} px",w),w=>item.Width=w)));
                    body.Children.Add(BuilderField("Widget tint","widget-tint",BuilderChoice(CustomWidgetCatalog.Tints,item.Tint,Localization.Text,v=>item.Tint=v,
                        id=>WidgetPresentation.Tint(id))));
                    body.Children.Add(BuilderField("Widget header icon","image",BuilderChoice(FunctionIconCatalog.Icons.Select(icon=>icon.Id).Prepend(""),
                        item.HeaderIcon,id=>Localization.Text(id==""?"Default":FunctionIconCatalog.Icons.First(icon=>icon.Id==id).Caption),
                        id=>item.HeaderIcon=id,id=>Icons.Create(id==""?"nav-launch":id,15,HomeAccentInk()))));
                    body.Children.Add(BuilderField("Meter style","widget-meter",BuilderChoice(WidgetPresentation.Meters,item.Presentation,
                        id=>Localization.Text(WidgetPresentation.ChoiceCaption(id)),id=>item.Presentation=id)));
                    AddToggle("Compact widget","layers",item.Compact,v=>item.Compact=v);
                    AddToggle("Show widget labels","file-text",item.ShowLabels,v=>item.ShowLabels=v);
                    AddToggle("Show metric fill","widget-meter",item.MetricFill,v=>item.MetricFill=v);
                    AddToggle("Animate metric fill","activity",item.AnimateFill,v=>item.AnimateFill=v);
                }
                else
                {
                    AddToggle("Show widget","eye",item.Enabled,v=>{item.Enabled=v;PaintList();});
                    AddToggle("Automatically hide widget","widget-eye-off",item.AutoHide,v=>item.AutoHide=v);
                    body.Children.Add(BuilderField("Widget visibility","screen",BuilderChoice(WidgetPresentation.DesktopModes,item.ShowWhen,
                        id=>Localization.Text(WidgetPresentation.ChoiceCaption(id)),id=>item.ShowWhen=id)));
                    body.Children.Add(BuilderField("Widget click action","arrow",BuilderChoice(CustomWidgetCatalog.Actions.Select(action=>action.Id),
                        item.ClickAction,id=>Localization.Text(CustomWidgetCatalog.Actions.First(action=>action.Id==id).Caption),id=>item.ClickAction=id)));
                }
                MayFinderAppearance.Apply(body);
            }

            void AddToggle(string title,string icon,bool value,Action<bool> changed)
            {
                var toggle=new CheckBox{IsChecked=value,VerticalAlignment=VerticalAlignment.Center};
                if(TryFindResource("TaskToggle") is Style style)toggle.Style=style;
                void Change(object sender,RoutedEventArgs args)
                {
                    changed(toggle.IsChecked==true);
                    Stage();
                    if(placementTile.Disclosure.IsExpanded)PaintPlacement();
                }
                toggle.Checked+=Change;
                toggle.Unchecked+=Change;
                body.Children.Add(BuilderField(title,icon,toggle));
            }

            ComboBox BuilderChoice<T>(IEnumerable<T> values,T currentValue,Func<T,string> caption,Action<T> changed,
                Func<T,object>? art=null)
            {
                var choice=new ComboBox{MinWidth=90,MinHeight=34,HorizontalContentAlignment=HorizontalAlignment.Stretch};
                foreach(var value in values)
                {
                    object display=caption(value);
                    if(art!=null)
                    {
                        object image=art(value);
                        FrameworkElement icon=image is Brush paint?new Border{Width=13,Height=13,CornerRadius=new(4),Background=paint}: (FrameworkElement)image;
                        icon.Margin=new(0,0,7,0);
                        display=new StackPanel{Orientation=Orientation.Horizontal,Children={icon,UI.Text(caption(value),12)}};
                    }
                    var option=new ComboBoxItem{Content=display,Tag=value};
                    AutomationProperties.SetName(option,caption(value));
                    choice.Items.Add(option);
                    if(EqualityComparer<T>.Default.Equals(value,currentValue))choice.SelectedItem=option;
                }
                choice.SelectionChanged+=(_,_)=>
                {
                    if(choice.SelectedItem is not ComboBoxItem {Tag:T value})return;
                    changed(value);
                    Stage();
                    if(placementTile.Disclosure.IsExpanded)PaintPlacement();
                };
                return choice;
            }

            void BuildBlocks()
            {
                body.Children.Clear();
                body.Children.Add(UI.Text(Localization.Format("{0} of {1} blocks",item.Blocks.Count,4),11,SettingsTheme.Quiet));
                if(item.Blocks.Count==0)body.Children.Add(UI.Caption("Choose at least one block.",12,SettingsTheme.Quiet));
                foreach(string id in item.Blocks.ToArray())
                {
                    var block=CustomWidgetCatalog.Blocks.First(entry=>entry.Id==id);
                    var line=new DockPanel{LastChildFill=true,AllowDrop=true,Margin=new(0,5,0,0)};
                    int index=item.Blocks.IndexOf(id);
                    AddBlockAction("x","Remove",()=>{if(item.Blocks.Count>1){item.Blocks.Remove(id);ChangeBlocks();}}).IsEnabled=item.Blocks.Count>1;
                    AddBlockAction("widget-down","Move down",()=>Move(id,index+1)).IsEnabled=index<item.Blocks.Count-1;
                    AddBlockAction("widget-up","Move up",()=>Move(id,index-1)).IsEnabled=index>0;
                    var grip=BuilderIconButton("widget-grip",block.Caption,()=>{});
                    grip.Cursor=Cursors.SizeNS;
                    grip.ToolTip=Localization.Text("Drag to reorder blocks.");
                    Point? start=null;
                    grip.PreviewMouseLeftButtonDown+=(_,e)=>start=e.GetPosition(grip);
                    grip.PreviewMouseMove+=(_,e)=>
                    {
                        if(start is not Point point||e.LeftButton!=MouseButtonState.Pressed||
                            (point-e.GetPosition(grip)).Length<SystemParameters.MinimumVerticalDragDistance)return;
                        start=null;
                        DragDrop.DoDragDrop(grip,new DataObject("MayBi.WidgetBlock",id),DragDropEffects.Move);
                    };
                    DockPanel.SetDock(grip,Dock.Left);
                    line.Children.Add(grip);
                    var face=BuilderCardButton(Localization.Text(block.Caption),"",block.Icon,PublishPreview);
                    line.Children.Add(face);
                    line.DragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent("MayBi.WidgetBlock")?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;};
                    line.Drop+=(_,e)=>{if(e.Data.GetData("MayBi.WidgetBlock") is string from)Move(from,index);e.Handled=true;};
                    body.Children.Add(line);

                    Button AddBlockAction(string icon,string title,Action invoke)
                    {
                        var button=BuilderIconButton(icon,title,invoke);
                        AutomationProperties.SetAutomationId(button,"widget-builder-"+(title=="Remove"?"remove:":title=="Move up"?"up:":"down:")+id);
                        DockPanel.SetDock(button,Dock.Right);
                        line.Children.Add(button);
                        return button;
                    }
                }
                var options=new WrapPanel{Margin=new(0,8,0,0)};
                foreach(var block in CustomWidgetCatalog.Blocks.Where(block=>!item.Blocks.Contains(block.Id)))
                {
                    var addBlock=BuilderCardButton(Localization.Text(block.Caption),"",block.Icon,()=>
                    {
                        if(item.Blocks.Count>=4)return;
                        item.Blocks.Add(block.Id);
                        ChangeBlocks();
                    });
                    AutomationProperties.SetAutomationId(addBlock,"widget-builder-add-block:"+block.Id);
                    addBlock.IsEnabled=item.Blocks.Count<4;
                    addBlock.Margin=new(0,0,5,5);
                    options.Children.Add(addBlock);
                }
                body.Children.Add(UI.Caption("Add a block",12,SettingsTheme.Quiet));
                body.Children.Add(options);
                MayFinderAppearance.Apply(body);

                void Move(string id,int target)
                {
                    int from=item.Blocks.IndexOf(id);
                    if(from<0||target<0||target>=item.Blocks.Count||from==target)return;
                    item.Blocks.RemoveAt(from);
                    item.Blocks.Insert(target,id);
                    ChangeBlocks();
                    body.Children.OfType<DockPanel>().ElementAt(target).Children.OfType<Button>().FirstOrDefault(b=>b.Cursor==Cursors.SizeNS)?.Focus();
                }
                void ChangeBlocks()
                {
                    Stage();
                    PaintList();
                    PaintPlacement();
                    BuildBlocks();
                }
            }
        }

        Border BuilderField(string title,string icon,Control control)
        {
            UI.LocalizedName(control,title);
            AutomationProperties.SetAutomationId(control,"widget-builder-field:"+title);
            var grid=new Grid();
            grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            grid.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
            grid.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
            var mark=Icons.Create(icon,16,HomeAccentInk());
            mark.Margin=new(0,0,8,0);
            grid.Children.Add(mark);
            var label=UI.Caption(title,12);
            label.Margin=new(0,0,5,0);
            label.VerticalAlignment=VerticalAlignment.Center;
            Grid.SetColumn(label,1);grid.Children.Add(label);
            Grid.SetColumn(control,2);grid.Children.Add(control);
            return new Border{Child=grid,Padding=new(8,5,6,5),Margin=new(0,0,0,5),
                CornerRadius=new(9),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft};
        }

        void OpenCatalog()
        {
            if(settings.CustomIslandWidgets.Count>=12)return;
            var catalog=new CustomWidgetCreationWindow(this,settings);
            if(catalog.ShowDialog()!=true||catalog.Created==null)return;
            var widget=catalog.Created;
            builderEditorTab="blocks";
            if(widget.Blocks.Count==0)incomplete=widget;
            else settings.CustomIslandWidgets.Add(widget);
            Select(widget,"editor");
            Stage();
            if(incomplete!=null)Accessibility.Announce(message,Localization.Text("Choose at least one block."));
            else Accessibility.Announce(message,Localization.Text("Apply settings to save this widget."));
        }
    }

    private static string WidgetSymbol(CustomWidgetDefinition item)=>item.HeaderIcon.Length>0?item.HeaderIcon:
        CustomWidgetCatalog.Blocks.FirstOrDefault(block=>item.Blocks.Contains(block.Id)).Icon??"nav-launch";

    private static void StyleBuilderPrimary(Button button)
    {
        button.Background=Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.NeutralAccent;
        MayFinderAppearance.Preserve(button);
        if(button.Content is TextBlock caption)
        {
            caption.Foreground=Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.NeutralAccentInk;
            MayFinderAppearance.Preserve(caption);
            caption.FontWeight=FontWeights.SemiBold;
        }
    }

    private static Button BuilderIconButton(string icon,string title,Action invoke)
    {
        var button=GeneralAction(title,title,invoke);
        button.Content=Icons.Create(icon,15,HomeAccentInk());
        button.ToolTip=Localization.Text(title);
        button.Padding=new(6,0,6,0);
        button.Width=34;
        return button;
    }

    private static Button BuilderCardButton(string title,string detail,string icon,Action invoke)
    {
        var copy=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        copy.Children.Add(UI.Text(title,12,SettingsTheme.Bone));
        if(detail.Length>0)copy.Children.Add(UI.Text(detail,11,SettingsTheme.Quiet));
        var mark=Icons.Create(icon,15,HomeAccentInk());
        var badge=new Border{Width=30,Height=30,CornerRadius=new(8),Background=SettingsTheme.IconSurface,
            Child=mark,Margin=new(0,0,8,0),VerticalAlignment=VerticalAlignment.Center};
        var content=new DockPanel{Children={badge,copy}};
        var button=UI.Button(title,invoke);
        button.Content=content;
        button.HorizontalContentAlignment=HorizontalAlignment.Left;
        button.Padding=new(7,4,7,4);
        button.Margin=new(0);
        button.Tag=new CornerRadius(10);
        return button;
    }
}
