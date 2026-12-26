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
    private int builderStep;
    private Action<string>? revealWidgetBuilderTarget;

    internal static CustomWidgetDefinition CopyWidget(CustomWidgetDefinition original,bool newIdentity=false)=>new()
    {
        Id=newIdentity?Guid.NewGuid().ToString("N"):original.Id,Name=original.Name,Blocks=original.Blocks.ToList(),
        Tint=original.Tint,Width=original.Width,HeaderIcon=original.HeaderIcon,MetricFill=original.MetricFill,
        AnimateFill=original.AnimateFill,ClickAction=original.ClickAction,Compact=original.Compact,Enabled=original.Enabled,
        AutoHide=original.AutoHide,Style=original.Style,Background=original.Background,TextColor=original.TextColor,Presentation=original.Presentation,ShowWhen=original.ShowWhen,ShowLabels=original.ShowLabels,
        Position=new(){Monitor=original.Position.Monitor,X=original.Position.X,Y=original.Position.Y}
    };

    private static string BuilderWidgetName(CustomWidgetDefinition widget)=>
        string.IsNullOrWhiteSpace(widget.Name)?Localization.Text("Custom widget"):widget.Name;

    // The Widgets page of mockup mk23-19: small squares, large widgets, notes, the three-step builder and the grid.
    private void WidgetsPage()
    {
        var settings=Draft;
        var selected=settings.CustomIslandWidgets.FirstOrDefault(item=>item.Id==builderSelection);
        var minis=new UniformGrid{Columns=8};
        var library=new UniformGrid{Columns=4};
        var editor=new ContentControl{Focusable=false};
        var rows=new ContentControl{Focusable=false};
        // True after “New widget” was pressed; otherwise a widget of the list is always the one in view.
        bool making=false;
        CustomWidgetDefinition? InView()=>making?null:selected!=null?(settings.CustomIslandWidgets.Contains(selected)?selected:null):settings.CustomIslandWidgets.FirstOrDefault();
        WidgetDesk desk=null!;
        desk=new WidgetDesk(()=>{Save();Repaint();},widget=>Open(widget,builderStep));
        desk.Scene.Height=CardSceneHeight;
        PublishEffectsScene(desk.Scene,"Widgets");

        void Repaint()=>desk.Paint(settings,selected);
        void Stage()
        {
            // A widget joins the draft with its first block.
            if(selected is {Blocks.Count:>0}&&!settings.CustomIslandWidgets.Contains(selected))
            {
                if(settings.CustomIslandWidgets.Count>=12)return;
                settings.CustomIslandWidgets.Add(selected);builderSelection=selected.Id;
            }
            Save();PaintLibrary();Repaint();
        }
        void Open(CustomWidgetDefinition? widget,int step)
        {
            if(widget!=null)making=false;selected=widget;builderSelection=widget?.Id;builderStep=widget==null?0:step;
            PaintLibrary();PaintEditor();Repaint();
        }

        // ---- Small squares
        void PaintMinis()
        {
            minis.Children.Clear();
            foreach(var (id,title,percent) in WidgetDesk.Minis(settings))
            {
                string pin=id;bool on=WidgetDesk.Enabled(settings,id);
                var square=WidgetDesk.Mini(settings,id,percent);square.LayoutTransform=new ScaleTransform(1.2,1.2);
                var art=new Viewbox{Child=square,Height=76,StretchDirection=StretchDirection.DownOnly,Opacity=on?1:.65};
                var tile=PetTile(art,title,null,on,()=>{WidgetDesk.Enable(settings,pin,!WidgetDesk.Enabled(settings,pin));Save();PaintMinis();Repaint();});
                ((TextBlock)((StackPanel)tile.Content).Children[1]).FontSize=11;
                AutomationProperties.SetAutomationId(tile,"desktop-monitor:"+id);
                AutomationProperties.SetItemStatus(tile,Localization.Text(on?"Selected":""));
                minis.Children.Add(tile);
            }
        }
        void Squares(){PaintMinis();Repaint();}
        page.Children.Add(TaggedCard("Desktop monitoring widgets",PageCard("Mini widgets",
            CardBlock("Small squares on the desktop","Press to put one on the desktop or take it away. Drag them right on the picture above.",minis),
            CardRow("Numbers under the squares","Percent, speed and time. Without them only the level and the icon stay.",GestureSwitch("Numbers under the squares",settings.MiniWidgetValuesBelow,on=>{settings.MiniWidgetValuesBelow=on;Squares();})),
            CardRow("Size of a square","",StartChoice("Size of a square",["Small¦size","Medium¦size","Large¦size"],Math.Max(0,Array.IndexOf(MiniWidgets.Sizes,settings.MiniWidgetSize)),index=>{MiniWidgets.SetSize(settings,MiniWidgets.Sizes[index]);Squares();})),
            CardRow("Hide them when they are in the way","",GestureSwitch("Automatically hide monitoring pins",settings.MayFinderMonitoringAutoHide,on=>settings.MayFinderMonitoringAutoHide=on)))));
        page.Children.Add(RareSettings("Rare settings of the squares","3 rare settings: look and moving by hand",PageCard(null,
            CardRow("Look of the squares","",StartChoice("Look of the squares",["Colored¦squares","Like the panel¦squares"],settings.MiniWidgetLook=="Tile"?0:1,index=>{settings.MiniWidgetLook=index==0?"Tile":"Classic";Squares();})),
            CardRow("Drag the squares on the desktop","",GestureSwitch("Move monitoring pins",settings.MayFinderMonitoringMoveEnabled,on=>settings.MayFinderMonitoringMoveEnabled=on)),
            CardRow("Sensors, colors and how often they update","",Identified(StartPill("Monitoring appearance and intervals","Open",()=>Navigate("MayFinder")),"desktop-monitor-settings")))));

        // ---- Large widgets
        void PaintRows()
        {
            var shown=InView();
            rows.Visibility=shown==null?Visibility.Collapsed:Visibility.Visible;
            rows.Content=shown==null?null:WidgetRows(settings,shown,focus=>
            {
                Save();PaintLibrary();PaintEditor();Repaint();
                SettingTree(rows).OfType<Button>().FirstOrDefault(button=>AutomationProperties.GetAutomationId(button)==focus)?.Focus();
            });
        }
        void PaintLibrary()
        {
            PaintRows();
            library.Children.Clear();
            foreach(var item in settings.CustomIslandWidgets)
            {
                var widget=item;
                var tile=PetTile(WidgetPicture(settings,widget,104,widget.Enabled?1:.45),BuilderWidgetName(widget)," ",ReferenceEquals(widget,InView()),()=>{making=false;Open(widget,1);},captionLeft:true);
                ((TextBlock)((StackPanel)tile.Content).Children[2]).Text=widget.Enabled?Localization.Format("On screen {0}",ScreenNumber(settings,widget)):Localization.Text("Hidden¦widget");
                AutomationProperties.SetAutomationId(tile,"widget-builder-select:"+widget.Id);
                library.Children.Add(tile);
            }
            var plus=new TextBlock{Text="+",FontSize=34,FontWeight=FontWeights.Light,Foreground=SettingsTheme.NeutralAccent};
            var create=PetTile(PetScene(Color.FromRgb(40,48,60),104,(plus,0,-4)),"New widget",settings.CustomIslandWidgets.Count<12?"3 steps¦widgets":"12 widgets is the most",InView()==null,()=>{making=true;Open(null,0);},captionLeft:true);
            create.IsEnabled=settings.CustomIslandWidgets.Count<12;
            AutomationProperties.SetAutomationId(create,"widget-builder-create");
            library.Children.Add(create);
        }
        page.Children.Add(TaggedCard("Desktop widget starters",PageCard("Large widgets",CardBlock("On the desktop¦widgets","Press a widget here or on the picture to change it.",library),rows)));

        page.Children.Add(TaggedCard("Floating notes",new Border{Child=NotesCards()}));
        page.Children.Add(TaggedCard("Widget editor",new Border{Child=editor}));

        // ---- The grid
        var screens=System.Windows.Forms.Screen.AllScreens;
        page.Children.Add(TaggedCard("Arrange on screens",PageCard("Arrangement¦widgets",
            CardRow("Screen¦widgets","Which screen the picture above shows.",StartChoice("Screen¦widgets",screens.Select(WidgetDesk.ScreenName).ToArray(),Math.Max(0,Array.FindIndex(screens,screen=>screen.Primary)),index=>{desk.Screen=screens[index].DeviceName;Repaint();})),
            CardRow("Snap to the grid¦widgets","",GestureSwitch("Snap monitoring pins to grid",settings.MayFinderMonitoringSnapToGrid,on=>{settings.MayFinderMonitoringSnapToGrid=on;Repaint();})),
            CardRow("Reset my widgets","",StartPill("Reset custom widgets","Reset¦pill",()=>{settings.CustomIslandWidgets.Clear();Save();making=false;Open(null,0);})))));
        page.Children.Add(CompactReset(()=>ResetPreferences(current),"category-reset"));

        revealWidgetBuilderTarget=target=>
        {
            if(target.StartsWith("desktop-widget-starter:",StringComparison.Ordinal)){Open(null,0);return;}
            if(!target.StartsWith("widget-builder-field:",StringComparison.Ordinal)&&!target.StartsWith("widget-builder-placement-",StringComparison.Ordinal))return;
            if((selected??settings.CustomIslandWidgets.FirstOrDefault()) is not {} widget)return;
            Open(widget,target switch
            {
                "widget-builder-field:Widget name"=>0,
                "widget-builder-field:Show widget" or "widget-builder-field:Automatically hide widget" or "widget-builder-field:Widget visibility" or "widget-builder-field:Widget click action"=>2,
                _=>target.StartsWith("widget-builder-placement-",StringComparison.Ordinal)?2:1
            });
        };

        PaintMinis();PaintLibrary();PaintEditor();
        // The card learns its own width before the first drawing.
        Repaint();

        // ---- Three steps
        void PaintEditor()
        {
            var item=selected;
            int step=item==null?0:Math.Clamp(builderStep,0,2);
            void Go(int next){builderStep=next;PaintEditor();}
            var body=new StackPanel();
            body.Children.Add(WidgetSteps(step,index=>{if(selected is {Blocks.Count:>0}||index==0)Go(index);}));
            if(item==null)Templates();
            else if(step==0)What(item);
            else if(step==1)Look(item);
            else Where(item);

            var foot=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,12,0,2)};
            void Foot(string name,Action action,bool main=false)
            {
                var button=PagePill(name,action);button.Margin=new(8,4,0,0);
                if(main&&!Accessibility.HighContrast){button.Background=SettingsTheme.NeutralAccent;button.BorderBrush=SettingsTheme.NeutralAccent;button.Foreground=SettingsTheme.NeutralAccentInk;}
                AutomationProperties.SetAutomationId(button,"widget-step:"+name.Split('¦')[0]);
                foot.Children.Add(button);
            }
            if(item!=null)
            {
                bool saved=settings.CustomIslandWidgets.Contains(item);
                if(step>0)Foot("Back¦widgets",()=>Go(step-1));
                if(step==0&&item.Blocks.Count>0)Foot("Next: the look¦widgets",()=>Go(1),true);
                if(step==1)Foot("Next: where to put it¦widgets",()=>Go(2),true);
                if(step==2)
                {
                    Foot("Duplicate widget",()=>
                    {
                        var copy=CopyWidget(item,true);copy.Name=Localization.Format("Copy of {0}",BuilderWidgetName(item));
                        if(copy.Name.Length>60)copy.Name=copy.Name[..60];
                        copy.Position.X=Math.Clamp(copy.Position.X+.06,0,1);copy.Position.Y=Math.Clamp(copy.Position.Y+.08,0,1);
                        selected=copy;Stage();Open(copy,0);
                    });
                    ((Button)foot.Children[^1]).IsEnabled=saved&&settings.CustomIslandWidgets.Count<12;
                    Foot("Done¦widgets",()=>{making=false;Open(null,0);},true);
                }
                // The draft can always be undone, so nothing asks twice.
                if(saved)Foot("Delete widget",()=>{settings.CustomIslandWidgets.Remove(item);selected=null;making=false;Save();Open(null,0);});
            }
            body.Children.Add(foot);
            bool known=item!=null&&settings.CustomIslandWidgets.Contains(item);
            var card=PageCard(known?"Change the widget":"New widget",CardRow(new StackPanel{Children={RowHeading(RowBadge("Build it in three steps"),
                known?UI.Text(BuilderWidgetName(item!),14,SettingsTheme.Bone):RowTitle("Build it in three steps"),""),body}}));
            body.Margin=new(RowTextInset,10,0,0);
            if(((StackPanel)card.Child).Children[0] is TextBlock heading)
            {
                var beta=new Border{Child=UI.Text(Localization.Text("Beta¦widgets"),10,SettingsTheme.NeutralAccentInk),Background=SettingsTheme.NeutralAccent,CornerRadius=new(8),Padding=new(8,1,8,2),Margin=new(8+heading.Text.Length*.7,0,0,4),VerticalAlignment=VerticalAlignment.Center};
                MayFinderAppearance.Preserve(beta);
                var panel=(StackPanel)card.Child;panel.Children.RemoveAt(0);
                panel.Children.Insert(0,new StackPanel{Orientation=Orientation.Horizontal,Children={heading,beta}});
            }
            editor.Content=card;
            MayFinderAppearance.Apply(card);

            void Templates()
            {
                var grid=new UniformGrid{Columns=4,Margin=new(0,12,0,0)};
                foreach(var template in WidgetTemplates)
                {
                    string id=template.Id;bool blank=template.Blocks.Length==0;
                    var art=blank?PetScene(Color.FromRgb(40,48,60),104,(new TextBlock{Text="+",FontSize=34,FontWeight=FontWeights.Light,Foreground=SettingsTheme.NeutralAccent},0,-4)):WidgetPicture(settings,Fresh(id),104);
                    var tile=PetTile(art,template.Name,null,false,()=>Open(Fresh(id),blank?0:1),captionLeft:true);
                    if(!blank)tile.Click+=(_,_)=>Stage();
                    tile.ToolTip=Localization.Text(template.Description);
                    tile.IsEnabled=settings.CustomIslandWidgets.Count<12;
                    AutomationProperties.SetAutomationId(tile,"desktop-widget-starter:"+id);
                    grid.Children.Add(tile);
                }
                body.Children.Add(grid);
            }
            CustomWidgetDefinition Fresh(string id)
            {
                if(id=="blank")return new(){Name="",Blocks=[],Background="Dark",Width=220};
                var made=CreateDesktopStarter(id);made.Background="Dark";
                if(FindDesktopStarter(settings,id)!=null)made.Id=Guid.NewGuid().ToString("N");
                return made;
            }

            void What(CustomWidgetDefinition widget)
            {
                var name=UI.Input("Widget name",widget.Name,"Custom widget");name.MaxLength=60;name.Width=240;
                name.TextChanged+=(_,_)=>{widget.Name=name.Text;Stage();};
                Field("Widget name","",name);
                var blocks=new StackPanel{Margin=new(0,8,0,0)};body.Children.Add(blocks);
                PaintBlocks();
                void Changed(){Stage();PaintEditor();}
                void PaintBlocks()
                {
                    var count=UI.Text(Localization.Format("{0} of {1} blocks",widget.Blocks.Count,4),12,SettingsTheme.Quiet);blocks.Children.Add(count);
                    foreach(string id in widget.Blocks.ToArray())
                    {
                        var block=CustomWidgetCatalog.Blocks.First(entry=>entry.Id==id);
                        int index=widget.Blocks.IndexOf(id);
                        var line=new DockPanel{LastChildFill=true,AllowDrop=true,Margin=new(0,5,0,0)};
                        Act("x","Remove",()=>{if(widget.Blocks.Count>1){widget.Blocks.Remove(id);Changed();}}).IsEnabled=widget.Blocks.Count>1;
                        Act("widget-down","Move down",()=>Move(id,index+1)).IsEnabled=index<widget.Blocks.Count-1;
                        Act("widget-up","Move up",()=>Move(id,index-1)).IsEnabled=index>0;
                        var grip=BuilderIconButton("widget-grip",block.Caption,()=>{});
                        grip.Cursor=Cursors.SizeNS;grip.ToolTip=Localization.Text("Drag to reorder blocks.");
                        Point? start=null;
                        grip.PreviewMouseLeftButtonDown+=(_,e)=>start=e.GetPosition(grip);
                        grip.PreviewMouseMove+=(_,e)=>
                        {
                            if(start is not Point point||e.LeftButton!=MouseButtonState.Pressed||(point-e.GetPosition(grip)).Length<SystemParameters.MinimumVerticalDragDistance)return;
                            start=null;DragDrop.DoDragDrop(grip,new DataObject("MayBi.WidgetBlock",id),DragDropEffects.Move);
                        };
                        DockPanel.SetDock(grip,Dock.Left);line.Children.Add(grip);
                        var face=BuilderCardButton(Localization.Text(block.Caption),"",block.Icon,()=>{});face.Margin=new(5,0,0,0);line.Children.Add(face);
                        line.DragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent("MayBi.WidgetBlock")?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;};
                        line.Drop+=(_,e)=>{if(e.Data.GetData("MayBi.WidgetBlock") is string from)Move(from,index);e.Handled=true;};
                        blocks.Children.Add(line);

                        Button Act(string icon,string title,Action invoke)
                        {
                            var button=BuilderIconButton(icon,title,invoke);button.Margin=new(5,0,0,0);
                            AutomationProperties.SetAutomationId(button,"widget-builder-"+(title=="Remove"?"remove:":title=="Move up"?"up:":"down:")+id);
                            DockPanel.SetDock(button,Dock.Right);line.Children.Add(button);
                            return button;
                        }
                    }
                    var caption=UI.Caption(widget.Blocks.Count==0?"Choose at least one block.":"Add a block",12,SettingsTheme.Quiet);caption.Margin=new(0,12,0,6);blocks.Children.Add(caption);
                    var options=new WrapPanel();
                    foreach(var block in CustomWidgetCatalog.Blocks.Where(block=>!widget.Blocks.Contains(block.Id)))
                    {
                        var add=BuilderCardButton(Localization.Text(block.Caption),"",block.Icon,()=>{if(widget.Blocks.Count>=4)return;widget.Blocks.Add(block.Id);Changed();});
                        AutomationProperties.SetAutomationId(add,"widget-builder-add-block:"+block.Id);
                        add.IsEnabled=widget.Blocks.Count<4;add.Margin=new(0,0,6,6);options.Children.Add(add);
                    }
                    blocks.Children.Add(options);
                }
                void Move(string id,int target)
                {
                    int from=widget.Blocks.IndexOf(id);
                    if(from<0||target<0||target>=widget.Blocks.Count||from==target)return;
                    widget.Blocks.RemoveAt(from);widget.Blocks.Insert(target,id);Changed();
                    SettingTree(editor).OfType<Button>().FirstOrDefault(button=>AutomationProperties.GetAutomationId(button)=="widget-builder-up:"+id)?.Focus();
                }
            }

            void Look(CustomWidgetDefinition widget)
            {
                var looks=new UniformGrid{Columns=4,Margin=new(0,12,0,4)};
                foreach(var (id,title) in new[]{("Dark","Dark¦widget"),("Glass","Glass¦widget"),("None","No background¦widget"),("Color","Colored¦widget")})
                {
                    var sample=CopyWidget(widget);sample.Background=id;
                    var tile=PetTile(WidgetPicture(settings,sample,104),title,null,widget.Background==id,()=>{widget.Background=id;Stage();PaintEditor();},captionLeft:true);
                    AutomationProperties.SetAutomationId(tile,"widget-look:"+id);looks.Children.Add(tile);
                }
                body.Children.Add(looks);
                int[] widths=[180,220,280];
                int near=Enumerable.Range(0,3).MinBy(index=>Math.Abs(widths[index]-widget.Width));
                Field("Widget size¦builder","",StartChoice("Widget size¦builder",["Small¦size","Medium¦size","Large¦size"],near,index=>{widget.Width=widths[index];Stage();}));
                bool themed=widget.Background.Length==0;
                var ink=StartChoice("Text color¦widget",["White¦ink","From the wallpaper¦ink","Accent¦ink"],Math.Max(0,Array.IndexOf(WidgetLook.TextColors,widget.TextColor)),index=>{widget.TextColor=WidgetLook.TextColors[index];Stage();PaintEditor();});
                ink.IsEnabled=!themed;Field("Text color¦widget",themed?"The panel look has its own colors.":"",ink);
                var rows=new List<UIElement>();
                void Rare(string title,FrameworkElement control){Name(title,control);rows.Add(CardRow(title,"",control));}
                Rare("Take the look of the MayBi panel",GestureSwitch("Take the look of the MayBi panel",themed,on=>{widget.Background=on?"":"Dark";Stage();PaintEditor();}));
                Rare("Widget style",BuilderChoice(WidgetPresentation.CustomStyles,widget.Style,id=>Localization.Text(WidgetPresentation.CustomStyleCaption(id)),id=>widget.Style=id));
                Rare("Widget width",TrackNumber("Widget width","widget-builder-field:Widget width",widget.Width,160,340,220,"px",value=>{widget.Width=(int)value;Stage();},5));
                Rare("Widget tint",BuilderChoice(CustomWidgetCatalog.Tints,widget.Tint,Localization.Text,value=>widget.Tint=value,id=>WidgetPresentation.Tint(id)));
                Rare("Widget header icon",BuilderChoice(FunctionIconCatalog.Icons.Select(icon=>icon.Id).Prepend(""),widget.HeaderIcon,
                    id=>Localization.Text(id==""?"Default":FunctionIconCatalog.Icons.First(icon=>icon.Id==id).Caption),id=>widget.HeaderIcon=id,id=>Icons.Create(id==""?"nav-launch":id,15,HomeAccentInk())));
                Rare("Meter style",BuilderChoice(WidgetPresentation.Meters,widget.Presentation,id=>Localization.Text(WidgetPresentation.ChoiceCaption(id)),id=>widget.Presentation=id));
                Rare("Compact widget",Toggle("Compact widget",widget.Compact,on=>widget.Compact=on));
                Rare("Show widget labels",Toggle("Show widget labels",widget.ShowLabels,on=>widget.ShowLabels=on));
                Rare("Show metric fill",Toggle("Show metric fill",widget.MetricFill,on=>widget.MetricFill=on));
                Rare("Animate metric fill",Toggle("Animate metric fill",widget.AnimateFill,on=>widget.AnimateFill=on));
                body.Children.Add(RareSettings("Rare settings of the widget","10 rare settings: exact width, icon, meters",PageCard(null,rows.ToArray())));
            }

            void Where(CustomWidgetDefinition widget)
            {
                var place=CustomWidgetBuilderPlacement.Create(settings,widget,Stage);place.Margin=new(0,12,0,6);body.Children.Add(place);
                Field("Show widget","",Toggle("Show widget",widget.Enabled,on=>widget.Enabled=on));
                Field("Automatically hide widget","",Toggle("Automatically hide widget",widget.AutoHide,on=>widget.AutoHide=on));
                Field("Widget visibility","",BuilderChoice(WidgetPresentation.DesktopModes,widget.ShowWhen,id=>Localization.Text(WidgetPresentation.ChoiceCaption(id)),id=>widget.ShowWhen=id));
                Field("Widget click action","",BuilderChoice(CustomWidgetCatalog.Actions.Select(action=>action.Id),widget.ClickAction,
                    id=>Localization.Text(CustomWidgetCatalog.Actions.First(action=>action.Id==id).Caption),id=>widget.ClickAction=id));
            }

            CheckBox Toggle(string title,bool value,Action<bool> change)=>GestureSwitch(title,value,on=>{change(on);Stage();});
            void Name(string title,FrameworkElement control)
            {
                if(control is Slider or ComboBox or CheckBox or TextBox)AutomationProperties.SetAutomationId(control,"widget-builder-field:"+title);
                if(control is ComboBox)UI.LocalizedName(control,title);
            }
            void Field(string title,string help,FrameworkElement control){Name(title,control);body.Children.Add(CardRow(title,help,control));}
            ComboBox BuilderChoice<T>(IEnumerable<T> values,T now,Func<T,string> caption,Action<T> change,Func<T,object>? art=null)
            {
                var choice=new ComboBox{MinWidth=170,MinHeight=34,HorizontalContentAlignment=HorizontalAlignment.Stretch};
                foreach(var value in values)
                {
                    object display=caption(value);
                    if(art!=null)
                    {
                        object image=art(value);
                        FrameworkElement icon=image is Brush paint?new Border{Width=13,Height=13,CornerRadius=new(4),Background=paint}:(FrameworkElement)image;
                        icon.Margin=new(0,0,7,0);
                        display=new StackPanel{Orientation=Orientation.Horizontal,Children={icon,UI.Text(caption(value),12)}};
                    }
                    var option=new ComboBoxItem{Content=display,Tag=value};AutomationProperties.SetName(option,caption(value));
                    choice.Items.Add(option);
                    if(EqualityComparer<T>.Default.Equals(value,now))choice.SelectedItem=option;
                }
                choice.SelectionChanged+=(_,_)=>{if(choice.SelectedItem is not ComboBoxItem {Tag:T value})return;change(value);Stage();};
                return choice;
            }
        }
    }

    private static T Identified<T>(T control,string id) where T:FrameworkElement{AutomationProperties.SetAutomationId(control,id);return control;}

    private static int ScreenNumber(Settings settings,CustomWidgetDefinition widget)
    {
        string name=CustomWidgetWindow.Target(settings,widget).DeviceName;
        return Math.Max(1,Array.FindIndex(System.Windows.Forms.Screen.AllScreens,screen=>screen.DeviceName==name)+1);
    }

    // The real widget, made smaller, on the person's own wallpaper.
    private static Border WidgetPicture(Settings settings,CustomWidgetDefinition widget,double height,double opacity=1)=>new()
    {
        Height=height,CornerRadius=new(14),ClipToBounds=true,Background=PreviewCardWallpaper,IsHitTestVisible=false,
        Child=new Viewbox{Child=CustomWidgetBuilderPreview.Card(settings,widget),StretchDirection=StretchDirection.DownOnly,Margin=new(14,10,14,10),Opacity=opacity}
    };

    private static FrameworkElement WidgetSteps(int step,Action<int> go)
    {
        string[] titles=["What it shows¦widgets","How it looks¦widgets","Where to put it¦widgets"];
        var line=new Grid();
        for(int index=0;index<titles.Length;index++)
        {
            int target=index;bool now=index==step,done=index<step;
            if(index>0)
            {
                line.ColumnDefinitions.Add(new());
                var link=new Border{Height=1,Background=SettingsTheme.Line,Margin=new(8,0,8,0),VerticalAlignment=VerticalAlignment.Center};
                Grid.SetColumn(link,line.ColumnDefinitions.Count-1);line.Children.Add(link);
            }
            line.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            var mark=UI.Text(done?"✓":(index+1).ToString(),11,now?SettingsTheme.NeutralAccentInk:SettingsTheme.Bone);
            mark.FontWeight=FontWeights.Bold;mark.HorizontalAlignment=HorizontalAlignment.Center;mark.VerticalAlignment=VerticalAlignment.Center;
            var dot=new Border{Width=22,Height=22,CornerRadius=new(11),Child=mark,Background=now?SettingsTheme.NeutralAccent:done?UI.Brush("#4DF2A07C"):SettingsTheme.CardRaised,Margin=new(0,0,8,0)};
            var name=UI.Caption(titles[index],12.5,now||done?SettingsTheme.Bone:SettingsTheme.Quiet);name.FontWeight=FontWeights.SemiBold;name.VerticalAlignment=VerticalAlignment.Center;
            var button=UI.CaptionButton(titles[index],()=>go(target));
            button.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={dot,name}};
            button.Background=Brushes.Transparent;button.BorderThickness=new(0);button.Padding=new(0,2,0,2);button.Cursor=Cursors.Hand;
            AutomationProperties.SetAutomationId(button,"widget-step-"+index);AutomationProperties.SetItemStatus(button,Localization.Text(now?"Selected":""));
            MayFinderAppearance.Preserve(button);
            Grid.SetColumn(button,line.ColumnDefinitions.Count-1);line.Children.Add(button);
        }
        return line;
    }

    // Notes stand on the same grid as the widgets.
    private FrameworkElement NotesCards()
    {
        var s=Draft;
        var looks=new UniformGrid{Columns=4};
        var tiles=new List<(Button Tile,string Id)>();
        foreach(var (id,title) in new[]{("Widget","Like a widget¦note"),("Glass","Glass¦widget"),("Sheet","Colored sheet¦note"),("Classic","Like the panel¦squares")})
        {
            var note=WidgetLook.NotePreview(id,Localization.Text("Shopping")+"\n"+Localization.Text("Milk, bread, coffee"),190,104);
            var art=new Border{Height=104,CornerRadius=new(14),ClipToBounds=true,Background=PreviewCardWallpaper,IsHitTestVisible=false,Child=new Viewbox{Child=note,StretchDirection=StretchDirection.DownOnly,Margin=new(14,12,14,12)}};
            var tile=PetTile(art,title,null,s.NoteLook==id,()=>{s.NoteLook=id;Save();foreach(var item in tiles)MarkTile(item.Tile,item.Id==id);},captionLeft:true);
            AutomationProperties.SetAutomationId(tile,"note-look:"+id);tiles.Add((tile,id));looks.Children.Add(tile);
        }
        var look=CardBlock("Look of a note","The choice works when the notes are on.",looks);
        var need=SettingTree(look).OfType<TextBlock>().First(part=>part.Text==Localization.Text("The choice works when the notes are on."));
        void Available(){look.IsEnabled=s.FloatingNoteEnabled;look.Opacity=s.FloatingNoteEnabled?1:.45;need.Visibility=s.FloatingNoteEnabled?Visibility.Collapsed:Visibility.Visible;}
        Available();
        return new StackPanel{Children=
        {
            PageCard("Notes¦widgets",CardRow("Notes on the desktop¦tools","Off by default. They stand on the same grid as the widgets.",GestureSwitch("Show floating notes",s.FloatingNoteEnabled,on=>{s.FloatingNoteEnabled=on;Available();})),look),
            RareSettings("Rare note settings","4 rare settings of the notes",PageCard(null,
                CardRow("Hide them by themselves¦tools","A pinned note and the one you write in stay.",GestureSwitch("Auto-hide floating notes",s.FloatingNoteAutoHide,on=>s.FloatingNoteAutoHide=on)),
                CardRow("Snap them to the grid¦tools","The same step as the widgets have.",GestureSwitch("Align notes to widget grid",s.FloatingNoteSnapToGrid,on=>s.FloatingNoteSnapToGrid=on)),
                CardRow("Your notes¦tools","",StartPill("Open floating notes","Open¦tools",()=>app.Tools?.OpenPage("tools-note"))),
                CardBlock("Where the notes stand¦tools","",FloatingNoteZoneEditor.Build(app,()=>app.Tools?.DesktopNotes,Draft,Save))))
        }};
    }

    private static string WidgetSymbol(CustomWidgetDefinition item)=>item.HeaderIcon.Length>0?item.HeaderIcon:
        CustomWidgetCatalog.Blocks.FirstOrDefault(block=>item.Blocks.Contains(block.Id)).Icon??"nav-launch";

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
