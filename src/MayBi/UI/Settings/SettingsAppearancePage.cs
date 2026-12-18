using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ShapePath=System.Windows.Shapes.Path;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly string[] AppearanceNavStyles = ["Dots","Bars","Icons","IconsLabels"];
    private static readonly string[] AppearanceNavLabels = ["Dots","Dashes","Icons only","Icons + labels"];
    private static readonly string[] GlassPalettes = ["Neutral","Original","Warm","Custom","Wallpaper"];
    private static readonly string[] GlassPaletteLabels = ["Neutral glass","Original cool glass","Warm glass","Custom glass tint","Glass tinted by wallpaper"];
    private static readonly string[] TimerLookIds = ["Auto","Liquid","Spring","Quiet"];
    private static readonly string[] TimerLookLabels = ["Auto","Liquid glass","Soft spring","Quiet appearance"];
    private static readonly Dictionary<string,BitmapImage> AppearanceArt = new(StringComparer.Ordinal);
    private sealed record AppearanceOption(string Id,string Title,string Help,string Icon,bool Detailed=false,string? Art=null);
    private sealed record AppearanceGroup(string Section,string Title,string Help,string Art,AppearanceOption[] Options);
    private sealed record AppearanceEditor(FrameworkElement View,Func<string>? Value=null);
    private sealed record AppearanceSavedPack(string Caption, AppearancePack Pack, bool Custom);
    private static readonly AppearanceGroup[] AppearanceGroups =
    [
        new("Theme","MayBi theme","Theme, glass opacity and tint.","theme",
        [
            new("looks","Ready-made looks","Try a whole look in the preview. Apply saves it.","layers"),
            new("style","Theme","Liquid glass, solid themes or the Windows app mode.","sun"),
            new("wallpaperSample","Preview wallpaper","Check the theme over light and dark wallpaper. Only the preview changes.","image"),
            new("glassOpacity","Glass opacity","Adjust the glass surface independently of text and icons.","layers"),
            new("palette","Glass color palette","Choose a tint for MayBi glass surfaces.","palette"),
            new("tint","Custom glass tint","Picking a color switches to the custom palette.","droplet"),
            new("tintStrength","Glass tint intensity","How strongly the custom color tints the glass.","sliders"),
            new("uiAccent","Interface accent","Color of selections, switches and highlights in Settings and menus.","accent-switch")
        ]),
        new("Glass lens","Glass lens effect","Sharp wallpaper that bends at the edges, as in a thick lens.","glass",
        [
            new("lens","Glass lens effect","The wallpaper behind the glass stays sharp and bends at the edges like a thick lens, with a thin colour fringe and a bright rim.","diamond"),
            new("lensDock","Lens effect on MayDock","Use the lens under the dock.","layers"),
            new("lensIsland","Lens effect on the island","Use the lens on the island at the top of the screen.","island"),
            new("lensCapsules","Lens effect on capsules","Use the lens on the MayFinder capsules and activity capsules.","link"),
            new("lensPanels","Lens effect on panels and widgets","Use the lens on MayFinder panels and desktop widgets.","maximize"),
            new("lensStrength","Lens strength","How far the edges bend the picture behind the glass.","sliders"),
            new("lensTint","Tint over the lens","How much of the usual glass color lies over the lens to keep text easy to read.","droplet")
        ]),
        new("Shape","Island shape","An edge notch or a floating capsule.","shape",
        [
            new("shape","Island shape","The notch meets the top edge. The capsule sits away from the edge.","island")
        ]),
        new("Island style","Island style","Ready-made designs for the island, including a deep black.","glass",
        [
            new("islandStyle","Island design","Classic, black obsidian, graphite, midnight or halo. Music colors and glow work with every style.","diamond")
        ]),
        new("Color & material","Island colors","Surface colors, accent and readability.","colors",
        [
            new("same","Use same color for both states","Turn off to customize the closed island separately.","link"),
            new("islandColor","Island color","Choose the shared or expanded surface color.","paint"),
            new("collapsedColor","Collapsed island color","Choose the separate closed surface color.","minus"),
            new("collapsedOpacity","Collapsed island opacity","Changes the closed surface while keeping text readable.","eye"),
            new("useTheme","Use MayBi theme material","Restore the automatic island material.","reset"),
            new("accent","Accent color","Color of progress and selected details.","sparkles"),
            new("opacity","Opacity","Overall opacity of the island.","brightness"),
            new("blackGlass","Black glass","Adjust the dark glass treatment on the island.","moon"),
            new("album","Color from album artwork","Use the cover to color the music surface.","image"),
            new("contrast","Contrast","Improve readability over light or dark backgrounds.","contrast",true),
            new("manualOpacity","Minimum material opacity","Set the minimum opacity used by Manual contrast.","align-bottom",true)
        ]),
        new("Surface","Island glass","Strength of the island glass reflections.","glass",
        [
            new("glassStrength","Glass intensity","See how the treatment changes the edge and highlights.","diamond")
        ]),
        new("Controls & outlines","Buttons & input fields","Fill, borders and selection colors.","controls",
        [
            new("controlFill","Control background","Fill of buttons and inputs.","square"),
            new("controlBorder","Control outlines","Border color of buttons, inputs and small windows.","maximize"),
            new("selection","Selected controls","Fill of the active tab or chosen item.","check")
        ]),
        new("Context menus","Context menus","Choose the appearance of MayBi right-click menus.","controls",
        [
            new("contextMenuStyle","Right-click menu style","Choose the appearance of MayBi right-click menus.","layers")
        ]),
        new("Typography","Text weight","Choose emphasis for the music title and panel headings.","text",
        [
            new("boldMedia","Bold media titles","Changes the song title independently of other text.","music"),
            new("boldHeadings","Bold panel and tool headings","Changes headings on the island and in tools.","type")
        ]),
        new("Text and navigation","Panel dots","Choose how to switch between open island panels.","dots",
        [
            new("panelDots","Navigation style","The buttons in the live preview switch between sample panels.","grid")
        ]),
        new("Settings material","Settings window","Choose the backdrop for the Settings window.","window",
        [
            new("material","Settings material","Solid, simulated glass, Mica or Windows Acrylic.","window")
        ]),
        new("Appearance packs","Appearance packs","Try built-in and saved sets of materials, icons and text.","packs",
        [
            new("pack","Saved and built-in packs","Choosing an option shows the example. Select moves it into the draft.","layers"),
            new("savePack","Save current appearance pack","A matching name updates an existing pack.","bookmark"),
            new("restorePack","Restore previous appearance","Return to the look before the last pack selection.","history")
        ]),
        new("Pet appearance","MayBi character","Character, reactions and how the timer appears.","pet",
        [
            new("character","Pet character","Each pet keeps its own appearance and reactions.","pet",Art:"pet-editor-character"),
            new("petColor","Pet body color","Choose a color for the character body.","brush",true,"tile-appearance-material"),
            new("hat","Small hat","Adds a hat to the selected character.","hat",true,"tile-pet-appearance"),
            new("mood","Pet mood","Choose the expression your pet shows at rest.","smile",true,"pet-editor-mood"),
            new("sparkPointer","Follow the cursor","Spark turns her head and looks toward the cursor.","mouse",Art:"tile-island-mouse"),
            new("sparkIdle","Idle animation","Spark moves gently while resting in the island.","widget-meter",Art:"motion"),
            new("sparkAccessories","Seasonal accessories","Spark dresses up for holidays, the weather and the season.","hat",Art:"tile-pet-appearance"),
            new("sparkAccessoryMode","How Spark picks an accessory","By the date and the weather, or always the one you choose.","sliders",Art:"tile-automatic-activity"),
            new("sparkAccessory","Spark’s accessory","Spark always wears this one.","star",Art:"pet-editor-character"),
            new("sparkHolidays","Holidays","A New Year hat, a heart on 14 February, a flower on 8 March and a witch hat at Halloween.","star",Art:"tile-quiet-hours"),
            new("sparkWeather","Weather","Snow, rain, frost and hot sun, from MayBi’s weather for your city.","droplet",Art:"tile-weather"),
            new("sparkSeasons","Seasons","A scarf in winter, a flower in spring, a straw hat in summer and a beret in autumn.","brush",Art:"tile-appearance-theme"),
            new("sparkWardrobe","Accessories to use","Turn off any accessory you don’t want Spark to put on by herself.","layers",Art:"tile-pet-appearance"),
            new("petReduced","Reduce pet motion","Limits movement in the character reactions.","minus",true,"pet-editor-motion"),
            new("resetPet","Reset this pet","Restore the selected pet’s default preferences.","reset",true,"tile-app-reset"),
            new("petAnimations","Preview pet animations","Try sample reactions and timer phases.","nav-media",Art:"tile-motion-rendering"),
            new("petLive","Live pet reactions","Short reactions to everyday actions in MayBi.","heart",Art:"tile-activity-capsules"),
            new("petRare","Rare pet scenes","Occasional scenes during eligible events.","star",Art:"tile-automatic-activity"),
            new("petChance","Rare scene chance","Chance at each eligible event after the cooldown.","dice",true,"tile-appearance-controls"),
            new("petPause","Pause between rare scenes","How long before another rare scene can appear.","hourglass",true,"tile-quiet-hours"),
            new("timerLook","Timer appearance","How the countdown capsule reveals beside the character.","nav-focus",Art:"tile-stopwatch")
        ])
    ];
    private static readonly AppearanceOption AppearanceReset = new("resetPage","Reset this category",
        "Stage the default appearance settings for Apply.","reset");

    private AppearanceOption? activeAppearanceOption;
    private AppearancePack? appearancePackExample;
    private string? appearanceSelectedPack;
    private readonly Dictionary<string,Button> appearanceRows = new(StringComparer.Ordinal);
    private Action? layoutAppearanceRows;

    private void AppearancePage(bool pet=false)
    {
        var s=Draft;
        appearanceRows.Clear();
        appearancePackExample=null;
        var visibleGroups=AppearanceGroups.Where(group=>pet
            ?group.Section=="Pet appearance"
            :group.Section is not ("Settings material" or "Pet appearance")&&(ShowAllSettings||EssentialSetting("Appearance",group.Section))).ToArray();
        var editors=new Dictionary<string,AppearanceEditor>(StringComparer.Ordinal);
        void Add(string id,FrameworkElement element,Func<string>? value=null)=>editors[id]=new(element,value);
        void Switch(string id,bool state,Action<bool> stage)
        {
            var input=GeneralSwitch(state,stage);
            Add(id,input,()=>Localization.Text(input.IsChecked==true?"On":"Off"));
        }
        void Range(string id,double value,double min,double max,string unit,Action<double> stage,double step=1)
        {
            var editor=IllustratedSlider(value,min,max,unit,stage,step);
            var slider=SettingTree(editor).OfType<Slider>().Single();
            Add(id,editor,()=>slider.Value.ToString("0",Localization.DisplayCulture)+" "+Localization.Text(unit));
        }
        ComboBox Choice(string id,string current,string[] values,string[] captions,Action<string> stage,bool save=true)
        {
            var combo=new ComboBox
            {
                ItemsSource=captions.Select(Localization.Text).ToArray(),
                SelectedIndex=Math.Max(0,Array.IndexOf(values,current)),
                HorizontalContentAlignment=HorizontalAlignment.Stretch,
                MaxDropDownHeight=320
            };
            AppearanceOptions.Decorate(combo,id,s,values);
            combo.SelectionChanged+=(_,_) =>
            {
                if(combo.SelectedIndex<0)return;
                stage(values[combo.SelectedIndex]);
                if(save)Save();
            };
            Add(id,combo,()=>combo.SelectedIndex<0?"":Localization.Text(captions[combo.SelectedIndex]));
            return combo;
        }
        void ColorChoice(string id,string title,string initial,string[] presets,Action<string> stage)
        {
            ColorPicker? picker=null;
            picker=new ColorPicker(title,initial,presets,s.RecentColors,value=>{stage(value);Save();},value=>
            {
                if(id=="petColor")return;
                s.RecentColors.RemoveAll(c=>c.Equals(value,StringComparison.OrdinalIgnoreCase));
                s.RecentColors.Insert(0,value);
                s.RecentColors=s.RecentColors.Take(8).ToList();
                picker?.SetRecent(title,s.RecentColors);
                Save();
            });
            Add(id,picker,()=>picker.Value);
        }
        void ActionRow(string id,string title,string caption,Action action)=>Add(id,GeneralAction(title,caption,action));

        void AddAppearanceEditors()
        {
            Add("looks",AppearanceLooksEditor(),AppearanceLooksValue);
            Add("wallpaperSample",WallpaperSampleEditor(),WallpaperSampleValue);
            Choice("style",s.MayFinderStyle,AppearanceTheme.Choices,AppearanceTheme.Labels,value=>s.MayFinderStyle=value);
            Range("glassOpacity",s.GlassOpacity*100,20,100,"%",value=>s.GlassOpacity=value/100);
            var palette=Choice("palette",s.GlassPalette,GlassPalettes,GlassPaletteLabels,value=>s.GlassPalette=value);
            ColorChoice("tint","Custom glass tint",s.GlassTintColor,["#909090","#FFFFFF","#1D1D1D","#B6A699","#8195B8"],value=>
            {
                s.GlassTintColor=value;
                s.GlassPalette="Custom";
                // The palette is another row. Updating it must not steal the preview.
                palette.SelectedIndex=3;
                AppearanceOptions.Refresh(palette);
            });
            Range("tintStrength",s.GlassTintStrength*100,0,100,"%",value=>s.GlassTintStrength=value/100);
            void Lens(Action change){change();RequestAppearancePreview();}
            Switch("lens",s.LiquidGlass,value=>Lens(()=>{s.LiquidGlass=value;UpdateAppearanceRowVisibility();}));
            Switch("lensDock",s.LiquidGlassDock,value=>Lens(()=>s.LiquidGlassDock=value));
            Switch("lensIsland",s.LiquidGlassIsland,value=>Lens(()=>s.LiquidGlassIsland=value));
            Switch("lensCapsules",s.LiquidGlassCapsules,value=>Lens(()=>s.LiquidGlassCapsules=value));
            Switch("lensPanels",s.LiquidGlassFinder,value=>Lens(()=>s.LiquidGlassFinder=value));
            Range("lensStrength",s.LiquidGlassStrength,10,100,"%",value=>Lens(()=>s.LiquidGlassStrength=(int)Math.Round(value)),5);
            Range("lensTint",s.LiquidGlassTint,0,60,"%",value=>Lens(()=>s.LiquidGlassTint=(int)Math.Round(value)),2);
            ColorChoice("uiAccent","Interface accent",s.UiAccent,[SettingsTheme.DefaultAccent,"#D9CCFF","#9FD3FF","#FFFFFF","#4F6BFF",SettingsTheme.LegacyDefaultAccent],value=>s.UiAccent=value);
            Choice("shape",s.Preset,["Mac","iPhone"],["Notch cutout","Pill"],value=>
            {
                s.Preset=value;
                s.Top=value=="Mac"?0:Math.Max(8,s.Top);
            });

            Add("islandStyle",IslandStyleEditor(s,Save),()=>Localization.Text(IslandSkins.Caption(s.IslandStyle)));
            Switch("same",IslandPalette.SameColor(s),value=>{s.CollapsedSameColor=value;QueueAppearanceRebuild();});
            bool shared=IslandPalette.SameColor(s);
            ColorChoice("islandColor",shared?"Island color":"Expanded island color",s.Background,
                ["#000000","#FFFFFF","#182028","#25221E"],value=>
                {
                    bool first=s.CollapsedSameColor==null;
                    s.Background=value;
                    s.CollapsedSameColor??=true;
                    if(first)UpdateAppearanceRowVisibility();
                });
            ColorChoice("collapsedColor","Collapsed island color",s.CollapsedBackground,["#000000","#FFFFFF","#2E3036","#3D4350"],value=>s.CollapsedBackground=value);
            Range("collapsedOpacity",s.CollapsedOpacity*100,20,100,"%",value=>s.CollapsedOpacity=value/100);
            ActionRow("useTheme","Use MayBi theme material","Restore",()=>{s.CollapsedSameColor=null;Save();Navigate(current);});
            ColorChoice("accent","Accent color",ThemePalette.Hex(ThemeSurface.Island, s),["#FFFFFF","#E3D2AF","#A8C6F2","#B7D6BC"],value=>ThemePalette.SetLegacyAccent(s, value));
            Range("opacity",s.Opacity*100,65,100,"%",value=>s.Opacity=value/100);
            Switch("blackGlass",s.GlassStyle,value=>s.GlassStyle=value);
            Switch("album",s.AlbumAccent,value=>s.AlbumAccent=value);
            Choice("contrast",s.AdaptiveContrast,["Off","Auto","Strong","Manual"],["Off","Auto","More contrast","Manual"],value=>s.AdaptiveContrast=value);
            Range("manualOpacity",s.ManualContrastOpacity*100,20,100,"%",value=>s.ManualContrastOpacity=value/100);
            Range("glassStrength",s.GlassStrength*100,0,100,"%",value=>s.GlassStrength=value/100);
            ColorChoice("controlFill","Control background",s.ControlFill,["#16171B","#101010","#15202A","#211E1B"],value=>s.ControlFill=value);
            ColorChoice("controlBorder","Control outlines",s.ControlBorder,["#303238","#202125","#4B5664","#645C50"],value=>s.ControlBorder=value);
            ColorChoice("selection","Selected controls",s.SelectionFill,["#34373E","#22252B","#304455","#514A3D"],value=>s.SelectionFill=value);
            Choice("contextMenuStyle",s.ContextMenuStyle,["Classic","Glass"],["Classic menus","Glass menus"],value=>s.ContextMenuStyle=value);
            Switch("boldMedia",s.BoldMediaTitle,value=>s.BoldMediaTitle=value);
            Switch("boldHeadings",s.BoldHeadings,value=>s.BoldHeadings=value);
            Choice("panelDots",s.PanelNavigationStyle,AppearanceNavStyles,AppearanceNavLabels,value=>s.PanelNavigationStyle=value);
            Choice("material",SettingsBackdrop.Requested(s),SettingsBackdrop.Choices,SettingsBackdrop.Choices,value=>s.SettingsMaterial=value);
            AddAppearancePackEditors(editors);
        }
        void AddPetEditors()
        {
            Choice("character",s.PetCharacter,PetCharacters.Ids,PetCharacters.Ids.Select(PetCharacters.Caption).ToArray(),value=>{s.SelectPetCharacter(value);QueueAppearanceRebuild();});
            ColorChoice("petColor","Pet body color",s.PetBodyColor,[],value=>{if(Settings.ValidPetBodyColor(value))s.PetBodyColor=value;});
            Switch("hat",s.PetEditorHat,value=>s.PetEditorHat=value);
            string[] moods=s.PetCharacter=="Spark"?["Calm","Happy","Curious"]:["Calm","Happy"];
            Choice("mood",s.PetEditorMood,moods,moods,value=>s.PetEditorMood=value);
            Switch("sparkPointer",s.PetSparkFollowPointer,value=>s.PetSparkFollowPointer=value);
            Switch("sparkIdle",s.PetSparkIdleMotion,value=>s.PetSparkIdleMotion=value);
            AddSparkAccessoryEditors();
            Switch("petReduced",s.PetEditorReduceMotion,value=>s.PetEditorReduceMotion=value);
            ActionRow("resetPet","Reset this pet","Restore",()=>
            {
                s.ResetCurrentPetPreferences();
                Save();Navigate(current);
            });
            ActionRow("petAnimations","Preview pet animations","Open animation player",OpenIslandPetStudio);
            Switch("petLive",s.PetLiveReactions,value=>s.PetLiveReactions=value);
            Switch("petRare",s.PetRareReactions,value=>s.PetRareReactions=value);
            Range("petChance",s.PetReactionChance,0,100,"%",value=>s.PetReactionChance=(int)value);
            Range("petPause",s.PetReactionCooldownSeconds,10,600,"s",value=>s.PetReactionCooldownSeconds=(int)value,10);
            Choice("timerLook",s.PowerTimerAppearance,TimerLookIds,TimerLookLabels,value=>s.PowerTimerAppearance=value);
        }
        void AddSparkAccessoryEditors()
        {
            Switch("sparkAccessories",s.PetSparkAccessories,value=>{s.PetSparkAccessories=value;UpdateAppearanceRowVisibility();});
            Choice("sparkAccessoryMode",s.PetSparkAccessoryMode,["Auto","Manual"],["Automatically","My choice"],value=>{s.PetSparkAccessoryMode=value;UpdateAppearanceRowVisibility();});
            Choice("sparkAccessory",s.PetSparkAccessory,SparkAccessories.Ids,SparkAccessories.Ids.Select(SparkAccessories.Caption).ToArray(),value=>s.PetSparkAccessory=value);
            Switch("sparkHolidays",s.PetSparkAccessoryHolidays,value=>s.PetSparkAccessoryHolidays=value);
            Switch("sparkWeather",s.PetSparkAccessoryWeather,value=>s.PetSparkAccessoryWeather=value);
            Switch("sparkSeasons",s.PetSparkAccessorySeasons,value=>s.PetSparkAccessorySeasons=value);
            var wardrobe=new StackPanel{Width=236};
            foreach(var id in SparkAccessories.AutoIds)
            {
                var icon=new SparkAccessoryIcon(id){Width=36,Height=26,Margin=new(0,0,8,0)};
                var toggle=GeneralSwitch(SparkAccessories.AutoAllowed(s,id),value=>SparkAccessories.SetAutoAllowed(s,id,value));
                UI.LocalizedName(toggle,SparkAccessories.Caption(id));
                AutomationProperties.SetAutomationId(toggle,"spark-accessory-auto:"+id);
                var label=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children=
                {
                    UI.Caption(SparkAccessories.Caption(id),12,SettingsTheme.Bone),
                    UI.Caption(SparkAccessories.When(id),10.5,SettingsTheme.Quiet)
                }};
                DockPanel.SetDock(icon,Dock.Left);DockPanel.SetDock(toggle,Dock.Right);
                wardrobe.Children.Add(new DockPanel{Margin=new(0,2,0,2),Children={icon,toggle,label}});
            }
            Add("sparkWardrobe",wardrobe,()=>string.Format(Localization.DisplayCulture,Localization.Text("{0} of {1} on"),
                SparkAccessories.AutoIds.Count(id=>SparkAccessories.AutoAllowed(s,id)),SparkAccessories.AutoIds.Length));
        }
        if(pet)AddPetEditors();else AddAppearanceEditors();
        ActionRow("resetPage",AppearanceReset.Title,"Reset preferences",()=>ResetPreferences(current));

        BuildAppearanceRows(visibleGroups,editors);
    }

    private void QueueAppearanceRebuild()
    {
        int revision=navigationRevision;
        _=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>
        {
            if(current is "Appearance" or IslandPetCategory&&revision==navigationRevision)Navigate(current);
        });
    }

    private void AddAppearancePackEditors(Dictionary<string,AppearanceEditor> editors)
    {
        var s=Draft;
        var entries=AppearancePackPolicy.BuiltIn.Select(entry=>new AppearanceSavedPack(Localization.Text(entry.Caption),entry.Pack,false))
            .Concat(s.AppearancePacks.Select(pack=>new AppearanceSavedPack(pack.Name,pack,true))).ToArray();
        int selectedIndex=Math.Max(0,Array.FindIndex(entries,entry=>entry.Pack.Id==appearanceSelectedPack));
        var choice=new ComboBox {ItemsSource=entries.Select(entry=>entry.Pack).ToArray(),SelectedIndex=selectedIndex,MaxDropDownHeight=320,
            HorizontalContentAlignment=HorizontalAlignment.Stretch};
        AppearanceSavedPack? Chosen()=>choice.SelectedIndex>=0?entries[choice.SelectedIndex]:null;
        UI.LocalizedName(choice,"Appearance pack");
        string[] names=["wallpaper","white","black","graphite","clear","warm","matte","light","dark"];
        AppearanceOptions.Decorate(choice,"pack",s,
            entries.Select((entry,index)=>entry.Custom||index>=names.Length?entry.Pack.Id:names[index]).ToArray(),
            item=>entries.First(entry=>ReferenceEquals(entry.Pack,item)).Caption);
        var apply=GeneralAction("Apply appearance pack","Select",()=>
        {
            if(Chosen() is not {} selected)return;
            AppearancePackPolicy.Apply(s,selected.Pack);Save();Navigate(current);
        });
        var remove=GeneralAction("Remove appearance pack","Remove",()=>
        {
            if(Chosen() is not {Custom:true} selected)return;
            s.AppearancePacks.Remove(selected.Pack);appearanceSelectedPack=null;Save();Navigate(current);
        });
        remove.Visibility=Chosen()?.Custom==true?Visibility.Visible:Visibility.Collapsed;
        if(appearanceSelectedPack!=null)appearancePackExample=Chosen()?.Pack;
        var packPanel=new StackPanel();
        packPanel.Children.Add(choice);
        var actions=new WrapPanel{Margin=new(0,5,0,0),Children={apply,remove}};
        remove.Margin=new(5,0,0,0);
        packPanel.Children.Add(actions);
        // Every pack as a thumbnail: a click shows it in the preview, a double click applies it.
        var gallery=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new(-3,10,-3,0)};
        var frames=new List<Border>();
        void Mark(){for(int i=0;i<frames.Count;i++)frames[i].BorderBrush=i==choice.SelectedIndex?SettingsTheme.NeutralAccent:Brushes.Transparent;}
        for(int i=0;i<entries.Length;i++)
        {
            int index=i;var entry=entries[i];
            var label=UI.Caption(entry.Caption,11,SettingsTheme.Bone);label.TextTrimming=TextTrimming.CharacterEllipsis;label.TextWrapping=TextWrapping.NoWrap;label.MaxWidth=114;label.Margin=new(2,4,2,0);label.ToolTip=entry.Caption;
            var frame=new Border{BorderThickness=new(1.5),CornerRadius=new(12),Padding=new(2),Child=PresetThumbnail(entry.Pack,112,64)};
            var thumb=new Button{Content=new StackPanel{Children={frame,label}},Padding=new(3),Margin=new(0,0,0,4),Background=Brushes.Transparent,
                BorderThickness=new(0),Tag=new CornerRadius(12),HorizontalContentAlignment=HorizontalAlignment.Left,Cursor=System.Windows.Input.Cursors.Hand};
            System.Windows.Automation.AutomationProperties.SetName(thumb,entry.Caption);
            System.Windows.Automation.AutomationProperties.SetAutomationId(thumb,"appearance-pack-thumb:"+index);
            thumb.ToolTip=Localization.Text("Double-click to apply");
            thumb.Click+=(_,_)=>choice.SelectedIndex=index;
            thumb.MouseDoubleClick+=(_,e)=>{choice.SelectedIndex=index;AppearancePackPolicy.Apply(s,entry.Pack);Save();Navigate(current);e.Handled=true;};
            frames.Add(frame);gallery.Children.Add(thumb);
        }
        Mark();packPanel.Children.Add(gallery);
        choice.SelectionChanged+=(_,_)=>Mark();
        choice.SelectionChanged+=(_,_) =>
        {
            if(Chosen() is not {} selected)return;
            remove.Visibility=selected.Custom?Visibility.Visible:Visibility.Collapsed;
            appearanceSelectedPack=selected.Pack.Id;
            appearancePackExample=selected.Pack;
            SelectAppearanceRow("pack");
        };
        editors["pack"]=new(packPanel,()=> Chosen()?.Caption??"");

        var name=UI.Input("Appearance pack name","","Appearance pack name");
        name.MaxLength=64;name.Margin=new(0,0,0,5);
        var report=UI.Caption("",11,SettingsTheme.Quiet);
        Accessibility.Live(report);
        var save=GeneralAction("Save current appearance pack","Save",()=>
        {
            string caption=name.Text.Trim();
            if(caption.Length==0){Accessibility.Announce(report,Localization.Text("Enter an appearance pack name."));return;}
            int previous=s.AppearancePacks.FindIndex(pack=>pack.Name.Equals(caption,StringComparison.CurrentCultureIgnoreCase));
            if(previous<0&&s.AppearancePacks.Count>=32){Accessibility.Announce(report,Localization.Text("You can save up to 32 appearance packs."));return;}
            var pack=AppearancePackPolicy.Capture(s,caption);
            if(previous<0)s.AppearancePacks.Add(pack);
            else{pack.Id=s.AppearancePacks[previous].Id;s.AppearancePacks[previous]=pack;}
            Save();Navigate(current);SetSaveFeedback("Appearance pack saved in the draft.");
        });
        editors["savePack"]=new(new StackPanel{Children={name,save,report}});
        var restore=GeneralAction("Restore previous appearance","Restore",()=>
        {
            if(AppearancePackPolicy.Restore(s)){Save();Navigate(current);}
        });
        restore.IsEnabled=s.PreviousAppearance!=null;
        editors["restorePack"]=new(restore);
    }

    private void BuildAppearanceRows(AppearanceGroup[] groups,Dictionary<string,AppearanceEditor> editors)
    {
        var rows=new Dictionary<string,(Border Frame,AppearanceOption Option,AppearanceEditor Editor)>(StringComparer.Ordinal);
        var disclosures=new List<Expander>();
        var initial=illustratedPreviewId;
        bool settingUp=true;
        bool Available(AppearanceOption option) => (ShowAllSettings||!option.Detailed) && (option.Id switch
        {
            "collapsedColor" or "collapsedOpacity"=>Draft.CollapsedSameColor==false,
            "useTheme"=>IslandPalette.CustomColors(Draft),
            "sparkPointer" or "sparkIdle" or "sparkAccessories"=>Draft.PetCharacter=="Spark",
            "sparkAccessoryMode"=>Draft.PetCharacter=="Spark"&&Draft.PetSparkAccessories,
            "sparkAccessory"=>Draft.PetCharacter=="Spark"&&Draft.PetSparkAccessories&&Draft.PetSparkAccessoryMode=="Manual",
            "sparkHolidays" or "sparkWeather" or "sparkSeasons" or "sparkWardrobe"=>Draft.PetCharacter=="Spark"&&Draft.PetSparkAccessories&&Draft.PetSparkAccessoryMode!="Manual",
            "petColor" or "hat"=>Draft.PetCharacter!="Spark",
            "lensDock" or "lensIsland" or "lensCapsules" or "lensPanels" or "lensStrength" or "lensTint"=>Draft.LiquidGlass,
            _=>true
        });
        layoutAppearanceRows=()=>
        {
            foreach(var row in rows.Values)
                row.Frame.Visibility=Available(row.Option)?Visibility.Visible:Visibility.Collapsed;
        };
        void Show(string id,bool reveal)
        {
            if(!rows.TryGetValue(id,out var row)||!Available(row.Option))return;
            if(activeAppearanceOption!=null && rows.TryGetValue(activeAppearanceOption.Id,out var previous))
            {
                previous.Frame.BorderBrush=AppearanceRowRim(previous.Option);
                if(appearanceRows.TryGetValue(previous.Option.Id,out var oldSelector))
                    AutomationProperties.SetItemStatus(oldSelector,"");
            }
            activeAppearanceOption=row.Option;
            activeAppearanceValue=row.Editor.Value;
            illustratedPreviewId=id;
            row.Frame.BorderBrush=row.Option.Art!=null?SettingsTheme.NeutralAccent:
                Accessibility.HighContrast?SystemColors.HighlightBrush:HomeAccentInk();
            AutomationProperties.SetItemStatus(appearanceRows[id],Localization.Text("Selected for live preview"));
            RequestAppearancePreview();
            if(reveal)row.Frame.BringIntoView();
        }
        illustratedPreview=Show;
        foreach(var group in groups)
        {
            var body=new StackPanel{Margin=new(10,3,10,8)};
            if(group.Section=="Pet appearance")SettingsTheme.UseNeutralControls(body.Resources);
            foreach(var option in group.Options)
            {
                var editor=editors[option.Id];
                var frame=CreateAppearanceRow(option,editor.View,()=>Show(option.Id,false));
                rows.Add(option.Id,(frame,option,editor));
                body.Children.Add(frame);
            }
            var card=CreateContextCard(group,body,"appearance-"+group.Art,out var disclosure);
            disclosures.Add(disclosure);
            page.Children.Add(card);
            disclosure.Expanded+=(_,args)=>
            {
                if(settingUp||!ReferenceEquals(args.OriginalSource,disclosure))return;
                if(!restoringAppearanceDisclosures)
                    foreach(var other in disclosures.Where(other=>other!=disclosure&&other.IsExpanded))other.IsExpanded=false;
                var selected=group.Options.FirstOrDefault(option=>option.Id==illustratedPreviewId&&Available(option))??group.Options.FirstOrDefault(Available);
                if(selected!=null)Show(selected.Id,false);
            };
        }
        var reset=editors[AppearanceReset.Id];
        var resetRow=CreateAppearanceRow(AppearanceReset,reset.View,()=>Show(AppearanceReset.Id,false));
        rows.Add(AppearanceReset.Id,(resetRow,AppearanceReset,reset));
        // The page ends with the shared quiet reset line; it runs this page's own reset action.
        page.Children.Add(CompactReset(()=>(reset.View as System.Windows.Controls.Primitives.ButtonBase)?.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)),"appearance-row:resetPage"));
        UpdateAppearanceRowVisibility();
        settingUp=false;
        string defaultOption=groups.SelectMany(group=>group.Options).First().Id;
        restoreWorkspacePreview=()=>Show(defaultOption,false);
        if(initial!=null&&rows.ContainsKey(initial)&&Available(rows[initial].Option))Show(initial,false);
        else Show(defaultOption,false);
    }

    private bool restoringAppearanceDisclosures;
    private void SelectAppearanceRow(string id)=>illustratedPreview?.Invoke(id,false);
    private void UpdateAppearanceRowVisibility()=>layoutAppearanceRows?.Invoke();

    private static Border CreateContextCard(AppearanceGroup group,FrameworkElement body,string image,out Expander disclosure,string? glyph=null)
    {
        const double size=64;
        var mark=new Image {Source=LoadSettingsCardArt(image),Width=size,Height=size,Stretch=Stretch.Uniform};
        RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.HighQuality);
        var art=SettingsIllustrations.Rounded(mark,9);
        art.Width=size;art.Height=size;
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var title=UI.Caption(group.Title,15,SettingsTheme.Bone);
        title.FontWeight=FontWeights.Bold;
        AutomationProperties.SetHeadingLevel(title,AutomationHeadingLevel.Level2);
        var icon=AppearanceGlyph(glyph??SettingsIllustrations.SectionIcon(group.Section),16,HomeAccentInk());
        icon.Margin=new(0,0,7,0);DockPanel.SetDock(icon,Dock.Left);
        labels.Children.Add(new DockPanel{Children={icon,title}});
        labels.Children.Add(UI.Caption(group.Help,12,SettingsTheme.Quiet));
        var header=SettingsSectionHeader(labels,art);
        disclosure=new Expander{Header=header,Content=body,Foreground=SettingsTheme.Bone};
        SizeSettingsSection(disclosure);
        UI.LocalizedName(disclosure,group.Title);
        AutomationProperties.SetAutomationId(disclosure,"section:"+group.Section);
        AutomationProperties.SetHelpText(disclosure,Localization.Text(group.Help));
        var card=new AppearanceContourBorder{Tag=group.Section,Child=disclosure,Background=SettingsTheme.Card,BorderBrush=SettingsTheme.LineSoft,
            BorderThickness=new(1),CornerRadius=new(15),Padding=new(9,0,9,0),Margin=new(0,0,0,9)};
        MayFinderAppearance.Preserve(card);
        return card;
    }

    private Border CreateAppearanceRow(AppearanceOption option,FrameworkElement control,Action select)
    {
        var frame=CreateContextRow(option,control,select,"appearance-row:",IllustratedControlId(option.Id),out var selector);
        appearanceRows.Add(option.Id,selector);
        return frame;
    }

    private Border CreateContextRow(AppearanceOption option,FrameworkElement control,Action select,string rowPrefix,string controlId,out Button selector,
        bool fullWidth=false,bool divided=false)
    {
        bool illustrated=option.Art!=null;
        var layout=new Grid{Margin=divided?new(4,9,4,9):new(8,5,8,5)};
        layout.ColumnDefinitions.Add(new());
        layout.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var heading=UI.Caption(option.Id=="islandColor"&&!IslandPalette.SameColor(Draft)?"Expanded island color":option.Title,13,SettingsTheme.Bone);
        heading.FontWeight=FontWeights.SemiBold;
        var description=UI.Caption(option.Help,11,SettingsTheme.Quiet);
        FrameworkElement labelRow;
        FrameworkElement? petIcon=null;
        Image? illustration=null;
        if(illustrated)
        {
            petIcon=AppearanceGlyph(option.Icon,14,SettingsTheme.Bone);
            petIcon.VerticalAlignment=VerticalAlignment.Top;
            petIcon.Margin=new(0,2,6,0);
            DockPanel.SetDock(petIcon,Dock.Left);
            var titleRow=new DockPanel{Children={petIcon,heading}};
            var labels=new Grid{VerticalAlignment=VerticalAlignment.Center};
            labels.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            labels.ColumnDefinitions.Add(new());
            labels.RowDefinitions.Add(new(){Height=GridLength.Auto});
            labels.RowDefinitions.Add(new(){Height=GridLength.Auto});
            Grid.SetColumn(titleRow,1);
            Grid.SetRow(description,1);
            labels.Children.Add(titleRow);
            labels.Children.Add(description);
            if(!Accessibility.HighContrast)
            {
                illustration=QuickSetupWindow.Art(option.Art!,48,40);
                var artSlot=new Grid{VerticalAlignment=VerticalAlignment.Center,Children={illustration}};
                if(option.Id=="character")
                {
                    artSlot.Background=new RadialGradientBrush(
                        UI.Brush(MayFinderAppearance.Light?"#D5D1CB":"#49474B").Color,Colors.Transparent);
                    illustration.RenderTransformOrigin=new(.5,.5);
                    illustration.RenderTransform=new ScaleTransform(1.20,1.20);
                }
                Grid.SetRowSpan(artSlot,2);
                labels.Children.Add(artSlot);
            }
            labelRow=labels;
        }
        else if(divided)
        {
            var glyph=AppearanceGlyph(option.Icon,14,SettingsTheme.Quiet);
            glyph.Margin=new(0,1,7,0);
            glyph.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(glyph,Dock.Left);
            labelRow=new DockPanel{Children={glyph,heading}};
        }
        else
        {
            var glyph=AppearanceGlyph(option.Icon,16,SettingsTheme.Quiet);
            glyph.VerticalAlignment=VerticalAlignment.Top;
            glyph.Margin=new(0,3,8,0);
            DockPanel.SetDock(glyph,Dock.Left);
            var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={heading,description}};
            labelRow=new DockPanel{Children={glyph,labels}};
        }
        selector=UI.Button(Localization.Text(option.Title),select);
        selector.Background=Brushes.Transparent;selector.BorderThickness=new(0);selector.Padding=new(0,3,4,3);selector.Margin=new(0);
        if(divided)selector.ToolTip=description.Text;
        selector.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        selector.Content=labelRow;
        AutomationProperties.SetAutomationId(selector,rowPrefix+option.Id);
        AutomationProperties.SetHelpText(selector,Localization.Text(option.Help));
        layout.Children.Add(selector);

        var input=control is ColorPicker or DockPositionEditor?control:SettingTree(control).OfType<Slider>().FirstOrDefault()??control;
        if(control is StackPanel && option.Id=="pack")input=SettingTree(control).OfType<ComboBox>().Single();
        UI.LocalizedName(input,option.Id=="pack"?"Appearance pack":heading.Text==Localization.Text("Expanded island color")?"Expanded island color":option.Title);
        AutomationProperties.SetAutomationId(input,controlId);
        AutomationProperties.SetHelpText(input,Localization.Text(option.Help));
        if((illustrated||divided)&&control is CheckBox && !Accessibility.HighContrast)
        {
            control.Resources.Remove("CheckedFill");
            control.Resources.Remove("CheckedText");
        }
        layout.Children.Add(control);
        control.Margin=new(9,0,0,0);
        control.VerticalAlignment=VerticalAlignment.Center;
        if(control is ComboBox || option.Id is "pack" or "savePack")control.Width=205;
        void Arrange()
        {
            bool full=fullWidth || control is ColorPicker || layout.ActualWidth<420*Accessibility.TextScale;
            bool compact=illustration!=null&&layout.ActualWidth>0&&layout.ActualWidth<240*Accessibility.TextScale;
            if(illustration!=null)
            {
                illustration.Width=compact?27:48;
                illustration.Height=compact?26:40;
                petIcon!.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
                var artSlot=(Grid)illustration.Parent;
                Grid.SetRowSpan(artSlot,compact?1:2);
            }
            if(illustrated)
            {
                Grid.SetColumn(description,compact?0:1);
                Grid.SetColumnSpan(description,compact?2:1);
                description.Margin=compact?new(0,3,0,0):new(0);
            }
            double inset=divided?0:illustrated?compact?0:(illustration?.Width??0)+(illustration?.Margin.Right??0):24;
            Grid.SetColumn(control,full?0:1);Grid.SetRow(control,full?1:0);Grid.SetColumnSpan(control,full?2:1);
            control.Margin=full?new(inset,4,0,2):new(8,0,0,0);
            bool themeChoice=control is ComboBox&&option.Id is "style" or "palette";
            control.HorizontalAlignment=fullWidth||control is ColorPicker||(divided||themeChoice)&&full&&control is ComboBox
                ?HorizontalAlignment.Stretch:HorizontalAlignment.Left;
            if((divided||themeChoice)&&control is ComboBox&&full)
            {
                control.Width=double.NaN;
                if(themeChoice)control.MaxWidth=205;
            }
            else if(control is ComboBox || option.Id is "pack" or "savePack")
                control.Width=full?(illustrated&&layout.ActualWidth>0
                    ?Math.Clamp(layout.ActualWidth-inset-6,0,205):Math.Clamp(layout.ActualWidth-44,112,205)):205;
        }
        layout.SizeChanged+=(_,args)=>{if(args.WidthChanged)Arrange();};
        Arrange();
        var frame=new AppearanceContourBorder{Child=layout,Margin=divided?new(0):new(0,3,0,3),CornerRadius=new(divided?0:11),
            BorderThickness=divided?new(0,0,0,1):new(1),BorderBrush=divided?NeutralRowDivider():AppearanceRowRim(option),
            Background=divided?Brushes.Transparent:illustrated?PetEditorSurface():SettingsTheme.Card};
        MayFinderAppearance.Preserve(frame);
        // Clicking unused tile space selects its example. The editor keeps its own input behavior.
        frame.PreviewMouseDown+=(_,args)=>
        {
            if(args.ChangedButton==MouseButton.Left)select();
        };
        control.GotKeyboardFocus+=(_,_)=>select();
        return frame;
    }

    private static Brush AppearanceRowRim(AppearanceOption option)=>option.Art==null||Accessibility.HighContrast?SettingsTheme.LineSoft:
        UI.Brush(MayFinderAppearance.Light?"#D6D1CB":"#403E42");

    private static Brush PetEditorSurface()=>Accessibility.HighContrast?SystemColors.WindowBrush:
        UI.Brush(MayFinderAppearance.Light?"#FAF8F5":"#232326");

    private static Brush NeutralRowDivider()=>Accessibility.HighContrast?SystemColors.WindowTextBrush:
        UI.Brush(MayFinderAppearance.Light?"#D6D1CB":"#3B3A3E");

    private static FrameworkElement AppearanceGlyph(string name,double size,Brush brush)
    {
        string? path=GeometrySettingsArtwork.GlyphPath(name)??(name switch
        {
            "droplet"=>"M12 2 C15 7 19 10 19 15 A7 7 0 1 1 5 15 C5 10 9 7 12 2 Z",
            "island"=>"M2 4 H22 M5 4 V8 Q5 12 9 12 H15 Q19 12 19 8 V4 M5 17 H19 Q22 17 22 19 Q22 21 19 21 H5 Q2 21 2 19 Q2 17 5 17 Z",
            "paint"=>"M3 12 L12 3 20 11 11 20 Z M5 11 H18 M20 15 Q24 20 20 22 Q16 20 20 15 Z",
            "align-bottom"=>"M3 21 H21 M5 16 H19 M7 6 H17 V11 H7 Z",
            "diamond"=>"M3 12 L12 3 21 12 12 21 Z M6 12 H18",
            "maximize"=>"M3 9 V3 H9 M15 3 H21 V9 M21 15 V21 H15 M9 21 H3 V15",
            "bookmark"=>"M6 3 H18 V22 L12 17 6 22 Z",
            "pet"=>"M12 3 A9 9 0 1 1 11.99 3 M10 10 L9 14 M15 10 L14 14",
            "brush"=>"M4 15 L14 5 18 9 8 19 3 21 Z M11 8 L15 12",
            "hat"=>"M3 17 H21 M6 17 L8 8 H16 L18 17 M7 14 H17",
            "smile"=>"M12 3 A9 9 0 1 1 11.99 3 M8 10 H8.1 M16 10 H16.1 M8 14 Q12 19 16 14",
            "dice"=>"M4 4 H20 V20 H4 Z M8 8 H8.1 M16 8 H16.1 M12 12 H12.1 M8 16 H8.1 M16 16 H16.1",
            "hourglass"=>"M6 3 H18 M6 21 H18 M8 3 Q8 9 12 12 Q8 15 8 21 M16 3 Q16 9 12 12 Q16 15 16 21",
            "square"=>"M5 6 H19 Q21 6 21 8 V16 Q21 18 19 18 H5 Q3 18 3 16 V8 Q3 6 5 6 Z M8 12 H16",
            "window"=>"M3 4 H21 V20 H3 Z M3 9 H21 M7 13 H11 M7 16 H15",
            "brightness"=>"M12 3 V5 M12 19 V21 M3 12 H5 M19 12 H21 M6 6 L7 7 M17 17 L18 18 M6 18 L7 17 M17 7 L18 6 M12 8 A4 4 0 1 1 11.99 8",
            "check"=>"M4 12 L9 17 20 6",
            // A switch whose knob carries the accent: the interface accent row, not the island accent.
            "accent-switch"=>"M7 7 H17 A5 5 0 1 1 17 17 H7 A5 5 0 1 1 7 7 Z M17 9.5 A2.5 2.5 0 1 1 16.99 9.5 M3 21 L6 19",
            "heart"=>"M12 20 C6 16 3 13 3 9 C3 5 8 3 12 7 C16 3 21 5 21 9 C21 13 18 16 12 20 Z",
            "star"=>"M12 3 L14.5 9 21 9.4 16 13.6 17.8 20 12 16.3 6.2 20 8 13.6 3 9.4 9.5 9 Z",
            _=>null
        });
        if(path!=null)
            return new ShapePath{Data=Geometry.Parse(path),Width=size,Height=size,Stretch=Stretch.Uniform,
                Stroke=brush,StrokeThickness=1.3,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
        return name switch
        {
            "sliders" or "palette" or "type" or "history" or "contrast"=>GeneralGlyph(name=="history"?"restore":name,size,brush),
            "grid"=>Icons.Create("nav-launch",size,brush),
            "moon"=>Icons.Create("sleep",size,brush),
            _=>Icons.Create(name,size,brush)
        };
    }

    private static BitmapImage LoadSettingsCardArt(string key)
    {
        if(AppearanceArt.TryGetValue(key,out var bitmap))return bitmap;
        bitmap=new BitmapImage(new Uri("pack://application:,,,/Assets/SettingsCards/"+key+".jpg"));
        bitmap.Freeze();
        AppearanceArt.Add(key,bitmap);
        return bitmap;
    }
}

