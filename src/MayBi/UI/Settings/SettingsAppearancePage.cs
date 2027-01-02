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
    private static readonly string[] CompactColors=["uiAccent","tint","islandColor","collapsedColor","accent","controlFill","controlBorder","selection"];
    private static readonly string[] AppearanceNavLabels = ["Dots","Dashes","Icons only","Icons + labels"];
    // Same order as the tiles' short names (mockup mk64-3): "From wallpaper" fourth, "Own tint" last.
    private static readonly string[] GlassPalettes = ["Neutral","Original","Warm","Wallpaper","Custom"];
    private static readonly string[] GlassPaletteLabels = ["Neutral glass","Original cool glass","Warm glass","Glass tinted by wallpaper","Custom glass tint"];
    private static readonly string[] GlassPaletteShort = ["Neutral¦glass","Cool¦glass","Warm¦glass","From wallpaper¦glass","Own tint¦glass"];
    private static readonly string[] TimerLookIds = ["Auto","Liquid","Spring","Quiet"];
    private static readonly string[] TimerLookLabels = ["Auto","Liquid glass","Soft spring","Quiet appearance"];
    private static readonly Dictionary<string,BitmapImage> AppearanceArt = new(StringComparer.Ordinal);
    private sealed record AppearanceOption(string Id,string Title,string Help,string Icon,bool Detailed=false,string? Art=null);
    private sealed record AppearanceGroup(string Section,string Title,string Help,string Art,AppearanceOption[] Options);
    private sealed record AppearanceEditor(FrameworkElement View,Func<string>? Value=null);
    private sealed record AppearanceSavedPack(string Caption, AppearancePack Pack, bool Custom);
    private static readonly AppearanceGroup[] AppearanceGroups =
    [
        new("Theme","Look¦theme","Ready-made and saved looks, and the theme.","theme",
        [
            new("pack","Ready-made looks","Choosing an option shows the example. Select moves it into the draft.","layers"),
            new("savePack","Save current appearance pack","A matching name updates an existing pack.","bookmark"),
            new("restorePack","Restore previous appearance","Return to the look before the last pack selection.","history"),
            new("style","Theme","Liquid glass, solid themes or the Windows app mode.","sun")
        ]),
        new("Theme colors","Colors","One accent for all of MayBi. Any part can still have its own colour.","colors",
        [
            new("uiAccent","Interface accent","Color of selections, switches and highlights in Settings and menus.","accent-switch"),
            new("surfaces","Each part","With the factory accent the island, capsules and dock stay white.","palette")
        ]),
        new("Glass lens","Glass¦tab","Glass color, density and the lens.","glass",
        [
            new("glassOpacity","Glass opacity","Adjust the glass surface independently of text and icons.","layers"),
            new("tintStrength","Glass tint intensity","How strongly the custom color tints the glass.","sliders"),
            new("palette","Glass color palette","Choose a tint for MayBi glass surfaces.","palette"),
            new("tint","Custom glass tint","Picking a color switches to the custom palette.","droplet"),
            new("lens","Glass lens effect","The wallpaper behind the glass stays sharp and bends at the edges like a thick lens, with a thin colour fringe and a bright rim.","diamond"),
            new("lensPlaces","Where the lens shows","Choose the parts of MayBi that get the lens.","layers"),
            new("lensStrength","Lens strength","How far the edges bend the picture behind the glass.","sliders"),
            new("lensTint","Tint over the lens","How much of the usual glass color lies over the lens to keep text easy to read.","droplet")
        ]),
        new("Color & material","Island","Design, colors and readability of the island.","colors",
        [
            new("islandStyle","Island design","Classic, black obsidian, graphite, midnight or halo. Music colors and glow work with every style.","diamond"),
            new("same","Use same color for both states","Turn off to customize the closed island separately.","link"),
            new("islandColor","Island color","Choose the shared or expanded surface color.","paint"),
            new("collapsedColor","Collapsed island color","Choose the separate closed surface color.","minus"),
            new("accent","Song bar and details¦island","Color of the song progress and of chosen buttons.","sparkles"),
            new("useTheme","Use MayBi theme material","Restore the automatic island material.","reset"),
            new("opacity","Whole island¦opacity","Opacity in every state.¦island","brightness"),
            new("collapsedOpacity","Closed island¦opacity","Changes the closed surface while keeping text readable.","eye"),
            new("glassStrength","Glass glare¦island","Light edge and reflections.¦island","diamond"),
            new("blackGlass","Black glass","Adjust the dark glass treatment on the island.","moon"),
            new("contrast","Contrast¦island","So the text reads on any wallpaper.¦island","contrast",true),
            new("manualOpacity","Minimum material opacity","Set the minimum opacity used by Manual contrast.","align-bottom",true)
        ]),
        new("Colors from music","From music","Colors taken from the song cover.","colors",
        [
            new("trackColors","Colors from music","While a song plays, MayBi takes on the colors of its cover and fades back to your own when the music stops.","music"),
            new("album","Color from album artwork","Use the cover to color the music surface.","image")
        ]),
        new("Controls & outlines","Buttons and text","Buttons, menus, panel dots and text weight.","controls",
        [
            new("controlFill","Control background","Fill of buttons and inputs.","square"),
            new("controlBorder","Control outlines","Border color of buttons, inputs and small windows.","maximize"),
            new("selection","Selected controls","Fill of the active tab or chosen item.","check"),
            new("contextMenuStyle","Right-click menu style","Choose the appearance of MayBi right-click menus.","layers"),
            new("panelDots","Navigation style","The buttons in the live preview switch between sample panels.","grid"),
            new("boldMedia","Bold media titles","Changes the song title independently of other text.","music"),
            new("boldHeadings","Bold panel and tool headings","Changes headings on the island and in tools.","type")
        ]),
        new("Settings material","Settings window","Choose the backdrop for the Settings window.","window",
        [
            new("material","Settings material","Solid, simulated glass, Mica or Windows Acrylic.","window")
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
            new("petEyes","Eyes change color with events","The color tells what happened. When something fails, a warning sign replaces the eyes.","visibility",Art:"pet-editor-mood"),
            new("petCounts","What Spark’s screen shows","An icon of what arrived and how many.","bell",Art:"pet-editor-character"),
            new("petWeather","Weather on Spark’s screen","Now and then the weather takes the place of her eyes for a few seconds.","droplet",Art:"tile-weather"),
            new("petWeatherShow","What to show¦spark weather","The weather now, or also a warning that rain is coming.","clock",Art:"tile-weather"),
            new("petWeatherOften","How often¦spark weather","How often the weather appears on the screen.","hourglass",Art:"tile-weather"),
            new("petRare","Rare pet scenes","Occasional scenes during eligible events.","star",Art:"tile-automatic-activity"),
            new("petChance","Rare scene chance","Chance at each eligible event after the cooldown.","dice",true,"tile-appearance-controls"),
            new("petPause","Pause between rare scenes","How long before another rare scene can appear.","hourglass",true,"tile-quiet-hours"),
            new("petSleep","Sleep at night","Spark closes her eyes and does not follow the cursor.","moon",Art:"tile-quiet-hours"),
            new("petSleepStart","Falls asleep at","Alerts and timers wake her for a second.","clock",Art:"tile-quiet-hours"),
            new("petSleepEnd","Wakes up at","Alerts and timers wake her for a second.","clock",Art:"tile-quiet-hours"),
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
            if(current=="Appearance"&&CompactColors.Contains(id))picker.Compact();
            Add(id,picker,()=>id=="uiAccent"?AccentName(picker.Value):picker.Value);
        }
        void ActionRow(string id,string title,string caption,Action action)=>Add(id,GeneralAction(title,caption,action));

        void AddAppearanceEditors()
        {
            var styleTiles=new StackPanel();
            void PaintStyles()
            {
                styleTiles.Children.Clear();
                styleTiles.Children.Add(LayoutTiles(4,[..AppearanceTheme.Choices.Select((choice,at)=>(choice switch{"Dark"=>"Dark¦theme","Light"=>"Light¦theme","System"=>"Like Windows¦finder",_=>AppearanceTheme.Labels[at]},(string?)null,(FrameworkElement)ThemeSample(s,AppearanceTheme.Choices[at])))],
                    at=>s.MayFinderStyle==AppearanceTheme.Choices[at],at=>{s.MayFinderStyle=AppearanceTheme.Choices[at];Save();RequestAppearancePreview();},"appearance-style"));
                ((FrameworkElement)styleTiles.Children[0]).Margin=new(0,0,-8,0);
            }
            PaintStyles();
            Add("style",styleTiles,()=>Localization.Text(AppearanceTheme.Labels[Math.Max(0,Array.IndexOf(AppearanceTheme.Choices,s.MayFinderStyle))]));
            Range("glassOpacity",s.GlassOpacity*100,20,100,"%",value=>s.GlassOpacity=value/100);
            var paletteTiles=new StackPanel();
            void PaintPalettes()
            {
                paletteTiles.Children.Clear();
                if(current=="Appearance")paletteTiles.Children.Add(TileCaption("Glass color palette"));
                paletteTiles.Children.Add(LayoutTiles(5,[..GlassPaletteShort.Select((label,at)=>(label,(string?)null,(FrameworkElement)PaletteSample(s,GlassPalettes[at])))],
                    at=>GlassTransparency.Listed(s.GlassPalette)==GlassPalettes[at],at=>{s.GlassPalette=GlassPalettes[at];Save();RequestAppearancePreview();},"appearance-palette"));
                if(current=="Appearance")((FrameworkElement)paletteTiles.Children[^1]).Margin=new(0,8,-8,0);
            }
            PaintPalettes();
            Add("palette",paletteTiles,()=>Localization.Text(GlassPaletteLabels[Math.Max(0,Array.IndexOf(GlassPalettes,GlassTransparency.Listed(s.GlassPalette)))]));
            ColorChoice("tint","Custom glass tint",s.GlassTintColor,["#909090","#FFFFFF","#1D1D1D","#B6A699","#8195B8"],value=>
            {
                s.GlassTintColor=value;
                s.GlassPalette="Custom";
                // The palette tiles are another row. Repainting them must not steal the preview.
                PaintPalettes();
            });
            Range("tintStrength",s.GlassTintStrength*100,0,100,"%",value=>s.GlassTintStrength=value/100);
            if(current=="Appearance")
            {
                // Mockup mk64-3: density and saturation as a pair of dials, like the two opacities of the island.
                var density=ArcDialCard("Density¦glass",s.GlassOpacity*100,20,100,value=>{s.GlassOpacity=value/100;RequestAppearancePreview();},"%",1,"A higher number shows less of the wallpaper.¦glass","Glass opacity");
                var saturation=ArcDialCard("Saturation¦glass",s.GlassTintStrength*100,0,100,value=>{s.GlassTintStrength=value/100;RequestAppearancePreview();},"%",1,"How strong the chosen tint is.¦glass","Glass tint intensity");
                editors["glassOpacity"]=new(DialPair(density,saturation),editors["glassOpacity"].Value);
            }
            void Lens(Action change){change();RequestAppearancePreview();}
            Switch("lens",s.LiquidGlass,value=>Lens(()=>{s.LiquidGlass=value;UpdateAppearanceRowVisibility();}));
            (string Name,Func<bool> On,Action<bool> Set)[] lensPlaces=
            [
                ("MayDock",()=>s.LiquidGlassDock,v=>s.LiquidGlassDock=v),("Island",()=>s.LiquidGlassIsland,v=>s.LiquidGlassIsland=v),
                ("Capsules",()=>s.LiquidGlassCapsules,v=>s.LiquidGlassCapsules=v),("Panels and widgets",()=>s.LiquidGlassFinder,v=>s.LiquidGlassFinder=v)
            ];
            var lensTiles=LayoutTiles(4,[..lensPlaces.Select((place,at)=>(place.Name,(string?)null,(FrameworkElement)LensSample(s,at)))],
                at=>lensPlaces[at].On(),at=>Lens(()=>{lensPlaces[at].Set(!lensPlaces[at].On());Save();}),"appearance-lens");
            if(current=="Appearance"){lensTiles.Margin=new(0,8,-8,0);Add("lensPlaces",new StackPanel{Children={TileCaption("Where the lens shows"),lensTiles}});}
            else Add("lensPlaces",lensTiles);
            Range("lensStrength",s.LiquidGlassStrength,10,100,"%",value=>Lens(()=>s.LiquidGlassStrength=(int)Math.Round(value)),5);
            Range("lensTint",s.LiquidGlassTint,0,90,"%",value=>Lens(()=>s.LiquidGlassTint=(int)Math.Round(value)),2);
            var surfaceRows=new StackPanel();
            void PaintSurfaces()
            {
                surfaceRows.Children.Clear();
                surfaceRows.Children.Add(SurfaceTiles(s,()=>{Save();PaintSurfaces();RequestAppearancePreview();}));
            }
            ColorChoice("uiAccent","Interface accent",s.UiAccent,AccentSwatches,value=>{s.UiAccent=value;PaintSurfaces();});
            PaintSurfaces();
            Add("surfaces",surfaceRows);
            Add("trackColors",TrackColorsCard(s));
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
            var whole=ArcDialCard("Whole island¦opacity",s.Opacity*100,65,100,value=>s.Opacity=value/100,"%",1,"Opacity in every state.¦island");
            var shut=ArcDialCard("Closed island¦opacity",s.CollapsedOpacity*100,20,100,value=>s.CollapsedOpacity=value/100,"%",1,"The background changes, the text stays sharp.¦island");
            var back=GeneralAction("Use MayBi theme material","Revert¦button",()=>{s.CollapsedSameColor=null;Save();Navigate(current);});
            back.Background=SettingsTheme.CardRaised;back.Padding=new(16,6,16,6);Add("useTheme",back);
            ColorChoice("accent","Accent color",ThemePalette.Hex(ThemeSurface.Island, s),["#FFFFFF","#E3D2AF","#A8C6F2","#B7D6BC"],value=>ThemePalette.SetLegacyAccent(s, value));
            Range("opacity",s.Opacity*100,65,100,"%",value=>s.Opacity=value/100);
            if(current=="Appearance"){shut.IsEnabled=!IslandPalette.SameColor(s);shut.Opacity=shut.IsEnabled?1:.5;editors["opacity"]=new(DialPair(whole,shut),editors["opacity"].Value);}
            Switch("blackGlass",s.GlassStyle,value=>s.GlassStyle=value);
            Switch("album",s.AlbumAccent,value=>s.AlbumAccent=value);
            Choice("contrast",s.AdaptiveContrast,["Off","Auto","Strong","Manual"],["Off","Auto","More contrast","Manual"],value=>{s.AdaptiveContrast=value;UpdateAppearanceRowVisibility();});
            Range("manualOpacity",s.ManualContrastOpacity*100,20,100,"%",value=>s.ManualContrastOpacity=value/100);
            Range("glassStrength",s.GlassStrength*100,0,100,"%",value=>s.GlassStrength=value/100);
            ColorChoice("controlFill","Control background",s.ControlFill,["#16171B","#101010","#15202A","#211E1B"],value=>s.ControlFill=value);
            ColorChoice("controlBorder","Control outlines",s.ControlBorder,["#303238","#202125","#4B5664","#645C50"],value=>s.ControlBorder=value);
            ColorChoice("selection","Selected controls",s.SelectionFill,["#34373E","#22252B","#304455","#514A3D"],value=>s.SelectionFill=value);
            var menus=Choice("contextMenuStyle",s.ContextMenuStyle,["Classic","Glass"],["Classic menus","Glass menus"],value=>s.ContextMenuStyle=value);
            editors["contextMenuStyle"]=new(MenuStyleTiles(s,menus),editors["contextMenuStyle"].Value);
            Switch("boldMedia",s.BoldMediaTitle,value=>s.BoldMediaTitle=value);
            Switch("boldHeadings",s.BoldHeadings,value=>s.BoldHeadings=value);
            var switching=Choice("panelDots",s.PanelNavigationStyle,AppearanceNavStyles,AppearanceNavLabels,value=>s.PanelNavigationStyle=value);
            editors["panelDots"]=new(PanelDotsTiles(s,switching),editors["panelDots"].Value);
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
            Switch("petEyes",s.PetEyesFollowEvents,value=>s.PetEyesFollowEvents=value);
            Switch("petCounts",s.PetScreenCounts,value=>s.PetScreenCounts=value);
            Switch("petWeather",s.PetScreenWeather,value=>s.PetScreenWeather=value);
            Choice("petWeatherShow",s.PetScreenForecast?"Forecast":"Now",["Now","Forecast"],["Now¦spark weather","Now and forecast"],value=>s.PetScreenForecast=value=="Forecast");
            Choice("petWeatherOften",s.PetScreenWeatherOften,SparkWeathers.Often,["Rare¦spark weather","Sometimes¦spark weather","Often¦spark weather"],value=>s.PetScreenWeatherOften=value);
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
        // The outlined look is the one the settings have now; none, when the person has a look of their own.
        static string Look(Settings value){var pack=AppearancePackPolicy.Capture(value);pack.Id="";return System.Text.Json.JsonSerializer.Serialize(pack);}
        string now=Look(s),saved=System.Text.Json.JsonSerializer.Serialize(s);
        bool Worn(AppearancePack pack)
        {var probe=System.Text.Json.JsonSerializer.Deserialize<Settings>(saved)!;AppearancePackPolicy.Apply(probe,pack,false);return Look(probe)==now;}
        int selectedIndex=Array.FindIndex(entries,entry=>entry.Pack.Id==appearanceSelectedPack&&Worn(entry.Pack));
        if(selectedIndex<0)selectedIndex=Array.FindIndex(entries,entry=>Worn(entry.Pack));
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
        remove.Visibility=Visibility.Collapsed;
        if(appearanceSelectedPack!=null)appearancePackExample=Chosen()?.Pack;
        var packPanel=new StackPanel();
        choice.MaxWidth=320;choice.HorizontalAlignment=HorizontalAlignment.Left;
        packPanel.Children.Add(choice);
        // The thumbnails are the choice; the list and its button stay only as their model.
        choice.Visibility=apply.Visibility=Visibility.Collapsed;
        // Every look as a picture of the desktop in it; a click puts it into the draft.
        var hint=UI.Caption(Localization.Text("Click a look and it appears in the preview at once. “Apply” keeps it."),12,SettingsTheme.Quiet);
        hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new(0,-8,0,10);packPanel.Children.Add(hint);
        var gallery=new UniformGrid{Columns=3,Margin=new(0,0,-10,0)};
        var mine=new UniformGrid{Columns=3,Margin=new(0,0,-10,0)};
        var frames=new List<Border>();
        void Mark(){for(int i=0;i<frames.Count;i++)frames[i].BorderBrush=i==choice.SelectedIndex?SettingsTheme.NeutralAccent:SettingsTheme.LineSoft;}
        for(int i=0;i<entries.Length;i++)
        {
            int index=i;var entry=entries[i];
            var label=UI.Caption(entry.Caption,12.5,SettingsTheme.Bone);label.FontWeight=FontWeights.SemiBold;label.TextWrapping=TextWrapping.Wrap;label.Margin=new(10,8,10,9);
            var frame=new Border{BorderThickness=new(1.5),CornerRadius=new(14),Background=SettingsTheme.CardRaised,Child=new StackPanel{Children={PackScene(entry.Pack),label}}};
            var thumb=new Button{Content=frame,Padding=new(0),Background=Brushes.Transparent,BorderThickness=new(0),Tag=new CornerRadius(14),
                HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Top,Cursor=System.Windows.Input.Cursors.Hand};
            System.Windows.Automation.AutomationProperties.SetName(thumb,entry.Caption);
            System.Windows.Automation.AutomationProperties.SetAutomationId(thumb,"appearance-pack-thumb:"+index);
            thumb.ToolTip=entry.Caption;
            thumb.Click+=(_,_)=>{choice.SelectedIndex=index;AppearancePackPolicy.Apply(s,entry.Pack);Save();Navigate(current);};
            frames.Add(frame);
            var holder=new Grid{Margin=new(0,0,10,10),Children={thumb}};
            if(entry.Custom)
            {
                var cross=UI.Button("\u00D7",()=>{s.AppearancePacks.Remove(entry.Pack);appearanceSelectedPack=null;Save();Navigate(current);});
                cross.Width=cross.Height=24;cross.Padding=new(0);cross.HorizontalAlignment=HorizontalAlignment.Right;cross.VerticalAlignment=VerticalAlignment.Top;cross.Margin=new(0,6,6,0);
                System.Windows.Automation.AutomationProperties.SetName(cross,Localization.Text("Remove appearance pack")+": "+entry.Caption);
                System.Windows.Automation.AutomationProperties.SetAutomationId(cross,"appearance-pack-remove:"+index);
                holder.Children.Add(cross);
                mine.Children.Add(holder);
            }
            else gallery.Children.Add(holder);
        }
        Mark();packPanel.Children.Add(gallery);
        packPanel.Children.Add(new StackPanel{Children={apply,remove}});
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
        Outlined(save);
        // Own looks and the tile that saves the present one.
        var words=UI.Caption(Localization.Text("New look¦pack"),12.5,SettingsTheme.Bone);words.FontWeight=FontWeights.SemiBold;
        var same=UI.Caption(Localization.Text("The same name updates the old one"),11.5,SettingsTheme.Quiet);same.TextWrapping=TextWrapping.Wrap;
        save.Content=Localization.Text("Save the present look");save.Background=SettingsTheme.NeutralAccent;save.Foreground=SettingsTheme.NeutralAccentInk;save.BorderBrush=SettingsTheme.NeutralAccent;save.HorizontalAlignment=HorizontalAlignment.Stretch;
        var make=new Border{BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,CornerRadius=new(14),Background=SettingsTheme.CardRaised,Margin=new(0,0,10,10),VerticalAlignment=VerticalAlignment.Top,
            Padding=new(12),Child=new StackPanel{Children={HintedField(name,"Look name¦pack"),save,report,words,same}}};
        words.Margin=new(0,10,0,0);
        mine.Children.Add(make);
        var heading=new DockPanel{Margin=new(0,0,0,8)};
        var count=UI.Caption(Localization.Format("{0} of 32",s.AppearancePacks.Count),11.5,SettingsTheme.Quiet);DockPanel.SetDock(count,Dock.Right);heading.Children.Add(count);
        heading.Children.Add(UI.Caption(Localization.Text("Your looks"),12.5,SettingsTheme.Quiet));
        editors["savePack"]=new(new StackPanel{Children={heading,mine}});
        var restore=GeneralAction("Restore previous appearance","Bring back¦caps",()=>
        {
            if(AppearancePackPolicy.Restore(s)){Save();Navigate(current);}
        });
        restore.IsEnabled=s.PreviousAppearance!=null;
        Outlined(restore);
        editors["restorePack"]=new(restore);
    }

    // A desktop in the look of a pack: island, what is playing, weather and dock (mockup mk64-1).
    private FrameworkElement PackScene(AppearancePack p)
    {
        var s=PreferenceReset.CloneOf(Draft);AppearancePackPolicy.Apply(s,p);
        bool light=p.Style=="Light",contrast=Accessibility.HighContrast;
        var tone=PresetSurface(p);
        Brush surface=contrast?SystemColors.WindowBrush:new SolidColorBrush(p.Style=="Glass"?Color.FromArgb((byte)(150+Math.Clamp(p.GlassOpacity,0,1)*90),tone.R,tone.G,tone.B):tone);
        Brush ink=contrast?SystemColors.WindowTextBrush:light?UI.Brush("#202331"):Brushes.White,accent=PresetAccent(p);
        double radius=Math.Clamp(p.CornerRadius/2,4,12);
        var scene=new Canvas{Width=224,Height=120};
        TextBlock Words(string text,double size,bool strong=false)=>new(){Text=text,FontSize=size,Foreground=ink,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal};
        void Put(FrameworkElement part,double x,double y){Canvas.SetLeft(part,x);Canvas.SetTop(part,y);scene.Children.Add(part);}
        var progress=new Grid{Height=3,Width=96,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(0,5,0,0),Children=
        {
            new Border{CornerRadius=new(1.5),Background=ink,Opacity=.25},
            new Border{CornerRadius=new(1.5),Background=accent,Width=54,HorizontalAlignment=HorizontalAlignment.Left}
        }};
        var song=new StackPanel{Children={Words(Localization.Text("Quiet wave¦sample"),8.5,true),Words(Localization.Text("Northern shore¦sample"),7.5)}};
        var cover=new Border{Width=22,Height=22,CornerRadius=new(5),Margin=new(0,0,7,0),Background=new ImageBrush(PreviewArtwork.SongCover){Stretch=Stretch.UniformToFill}};
        Put(new Border{Width=114,CornerRadius=new(radius),Background=surface,Padding=new(8,7,8,8),
            Child=new StackPanel{Children={new StackPanel{Orientation=Orientation.Horizontal,Children={cover,song}},progress}}},11,30);
        var weather=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Children={Words("21°",15,true),Words(Localization.Text("Cloudy¦preview"),7.5)}};
        Put(new Border{Width=50,Height=49,CornerRadius=new(radius),Background=surface,Child=weather},163,30);
        var desk=ThemeTileDesk(s,224,120,scene);
        // Glass cards wear the very colour of the island above them.
        if(p.Style=="Glass"&&!contrast&&desk is Grid hung&&hung.Children.OfType<Grid>().SelectMany(part=>part.Children.OfType<IslandSurface>()).FirstOrDefault() is {Fill:{} fill})
            foreach(var card in scene.Children.OfType<Border>())card.Background=fill;
        return new Viewbox{Child=desk,Stretch=Stretch.Uniform};
    }

    // A field that says what goes into it while it is empty.
    private static Grid HintedField(TextBox field,string hint)
    {
        var words=UI.Caption(Localization.Text(hint),12.5,SettingsTheme.Quiet);
        words.IsHitTestVisible=false;words.VerticalAlignment=VerticalAlignment.Center;words.Margin=new(12,0,8,field.Margin.Bottom);
        field.TextChanged+=(_,_)=>words.Visibility=field.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        return new Grid{Children={field,words}};
    }

    private static void Outlined(FrameworkElement action)
    {
        if(action is not Control button)return;
        button.Background=SettingsTheme.ButtonFace;button.BorderBrush=SettingsTheme.ButtonEdge;button.BorderThickness=new(1);
    }

    private void BuildAppearanceRows(AppearanceGroup[] groups,Dictionary<string,AppearanceEditor> editors)
    {
        var rows=new Dictionary<string,(Border Frame,AppearanceOption Option,AppearanceEditor Editor)>(StringComparer.Ordinal);
        var disclosures=new List<Expander>();
        var themeCards=new List<(Border Box,List<UIElement> Rows)>();
        var initial=illustratedPreviewId;
        bool settingUp=true;
        bool Available(AppearanceOption option) => (ShowAllSettings||!option.Detailed) && (option.Id switch
        {
            "collapsedColor" or "collapsedOpacity"=>Draft.CollapsedSameColor==false,
            "useTheme"=>true,
            "sparkPointer" or "sparkIdle" or "sparkAccessories" or "petEyes" or "petCounts" or "petWeather" or "petWeatherShow" or "petWeatherOften"=>Draft.PetCharacter=="Spark",
            "sparkAccessoryMode"=>Draft.PetCharacter=="Spark"&&Draft.PetSparkAccessories,
            "sparkAccessory"=>Draft.PetCharacter=="Spark"&&Draft.PetSparkAccessories&&Draft.PetSparkAccessoryMode=="Manual",
            "sparkHolidays" or "sparkWeather" or "sparkSeasons" or "sparkWardrobe"=>Draft.PetCharacter=="Spark"&&Draft.PetSparkAccessories&&Draft.PetSparkAccessoryMode!="Manual",
            "petColor" or "hat"=>Draft.PetCharacter!="Spark",
            "lensPlaces" or "lensStrength" or "lensTint"=>Draft.LiquidGlass,
            _=>true
        });
        layoutAppearanceRows=()=>
        {
            foreach(var row in rows.Values)
                row.Frame.Visibility=Available(row.Option)?Visibility.Visible:Visibility.Collapsed;
            // Both island opacities stand on the one pair of dials.
            if(rows.TryGetValue("collapsedOpacity",out var second))second.Frame.Visibility=Visibility.Collapsed;
            // So do the density and the saturation of the glass.
            if(current=="Appearance"&&rows.TryGetValue("tintStrength",out var saturationRow))saturationRow.Frame.Visibility=Visibility.Collapsed;
            if(rows.TryGetValue("useTheme",out var restore))restore.Frame.IsEnabled=IslandPalette.CustomColors(Draft);
            if(rows.TryGetValue("manualOpacity",out var manual))
                {
                Depend(manual.Frame,Draft.AdaptiveContrast=="Manual","Manual","Appearance","Color & material","illustrated-control:contrast","Choose “{0}” first¦need");
                // The slider and its number stand beside the heading, so they are greyed here.
                manual.Editor.View.IsEnabled=Draft.AdaptiveContrast=="Manual";manual.Editor.View.Opacity=manual.Editor.View.IsEnabled?1:.45;
            }
            foreach(var (box,members) in themeCards)
                box.Visibility=members.Any(member=>member.Visibility==Visibility.Visible)?Visibility.Visible:Visibility.Collapsed;
        };
        void Show(string id,bool reveal)
        {
            if(!rows.TryGetValue(id,out var row)||!Available(row.Option))return;
            if(activeAppearanceOption!=null && rows.TryGetValue(activeAppearanceOption.Id,out var previous))
            {
                if(appearanceRows.TryGetValue(previous.Option.Id,out var oldSelector))
                    AutomationProperties.SetItemStatus(oldSelector,"");
            }
            activeAppearanceOption=row.Option;
            activeAppearanceValue=row.Editor.Value;
            illustratedPreviewId=id;
            AutomationProperties.SetItemStatus(appearanceRows[id],Localization.Text("Selected for live preview"));
            RequestAppearancePreview();
            if(reveal)row.Frame.BringIntoView();
        }
        illustratedPreview=Show;
        foreach(var group in groups)
        {
            var body=new StackPanel{Margin=new(10,3,10,8)};
            if(group.Section=="Pet appearance")SettingsTheme.UseNeutralControls(body.Resources);
            var runs=new List<(string? Title,List<UIElement> Rows)>();
            foreach(var option in group.Options)
            {
                var editor=editors[option.Id];
                var frame=CreateAppearanceRow(option,editor.View,()=>Show(option.Id,false));
                rows.Add(option.Id,(frame,option,editor));
                // "From music" draws its own cards (mockup mk64-5), with its heading inside them.
                if(option.Id is "trackColors" or "style" or "surfaces" or "pack" or "savePack" or "islandStyle" or "contextMenuStyle" or "panelDots"||option.Id is "opacity" or "glassOpacity" or "palette" or "lensPlaces"&&current=="Appearance")appearanceRows[option.Id].Visibility=Visibility.Collapsed;
                // Mockup mk64-5: the cards of "From music" end without a line under their last row.
                if(option.Id=="album"&&group.Section=="Colors from music"){if(frame.Parent==null){DropLastLine(frame);trackAlbumHost.Content=frame;}continue;}
                if(group.Section=="Colors from music")DropLastLine(frame);
                if(current!="Appearance"||group.Section=="Colors from music"){body.Children.Add(frame);continue;}
                string? title=ThemeCardTitle(option.Id);
                if(title!=null||runs.Count==0)runs.Add((title,[]));
                runs[^1].Rows.Add(frame);
            }
            // Mockup mk64: the rows of each tab stand on cards with a short heading.
            foreach(var (title,members) in runs)
            {
                var box=PageCard(title,[..members]);
                foreach(var row in members)DropLastLine(row);
                if(title=="One by one¦card"&&box.Child is StackPanel parts)
                {
                    var rule=UI.Caption(Localization.Text("“Shared” takes the colour from above. “Own” changes this part alone."),12,SettingsTheme.Quiet);
                    rule.TextWrapping=TextWrapping.Wrap;rule.Margin=new(2,0,0,4);parts.Children.Insert(1,rule);
                }
                if(title=="Own color¦card"&&box.Child is StackPanel inside)
                {
                    var classic=UI.Caption(Localization.Text("Works with the Classic design. The others already have their colors."),12,SettingsTheme.Quiet);
                    classic.TextWrapping=TextWrapping.Wrap;classic.Margin=new(2,0,0,8);inside.Children.Insert(1,classic);
                }
                themeCards.Add((box,members));
                body.Children.Add(box);
            }
            if(current=="Appearance")body.Margin=new(0,3,0,8);
            var card=CreateContextCard(group,body,out var disclosure);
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

    // Mockup mk64-3: a short grey caption over a row of tiles, in place of a row heading.
    private static TextBlock TileCaption(string text)
    {
        var caption=UI.Caption(Localization.Text(text),13,SettingsTheme.Quiet);caption.Margin=new(2,2,0,0);
        return caption;
    }

    // The first row of each card of "Theme & colors".
    private static string? ThemeCardTitle(string id)=>id switch
    {
        "pack"=>"Ready-made looks¦card","style"=>"Theme¦card",
        "uiAccent"=>"Common color¦card","surfaces"=>"One by one¦card",
        "glassOpacity"=>"Color and density¦card","lens"=>"Lens¦card",
        "islandStyle"=>"Design¦card","same"=>"Own color¦card","opacity"=>"Opacity and glare¦card",
        "controlFill"=>"Buttons and fields¦card","contextMenuStyle"=>"Right-click menu¦card",
        "panelDots"=>"Switching panels¦card","boldMedia"=>"Text¦card",
        _=>null
    };

    private bool restoringAppearanceDisclosures;
    private void SelectAppearanceRow(string id)
    {
        if(current==IslandPetCategory)petReveal?.Invoke(id);
        else illustratedPreview?.Invoke(id,false);
    }
    private void UpdateAppearanceRowVisibility()=>layoutAppearanceRows?.Invoke();

    private static Border CreateContextCard(AppearanceGroup group,FrameworkElement body,out Expander disclosure)
        =>SectionFrame(group.Section,group.Section switch
        {
            // Mockups v3-01: one or two words on each tab of "Position and size".
            "Open panel"=>"Open¦tab","Hover preview"=>"Hover¦tab","Display"=>"Screen¦tab","Dock placement"=>"Side¦tab","Move & resize"=>"Move¦tab",_=>group.Title
        },group.Help,body,out disclosure);

    private Border CreateAppearanceRow(AppearanceOption option,FrameworkElement control,Action select)
    {
        var frame=CreateContextRow(option,control,select,"appearance-row:",IllustratedControlId(option.Id),out var selector);
        appearanceRows.Add(option.Id,selector);
        return frame;
    }

    // A v3 row: badge, name and explanation on the left, its control on the right. The left half is a button that
    // shows the row in the preview.
    private Border CreateContextRow(AppearanceOption option,FrameworkElement control,Action select,string rowPrefix,string controlId,out Button selector,
        bool fullWidth=false)
    {
        // A card with rows of its own keeps their names and takes the whole width.
        bool composite=option.Id is "surfaces" or "trackColors" or "style" or "palette" or "lensPlaces";
        string title=option.Id=="islandColor"&&!IslandPalette.SameColor(Draft)?"Expanded island color":option.Title;
        FrameworkElement Glyph()=>AppearanceGlyph(option.Icon,16,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White);
        selector=UI.Button(Localization.Text(option.Title),select);
        selector.Background=Brushes.Transparent;selector.BorderThickness=new(0);selector.Padding=new(0);selector.Margin=new(0);
        selector.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        selector.Content=RowHeading(RowBadge(option.Title,Glyph),RowTitle(title),Localization.Text(option.Help));
        AutomationProperties.SetAutomationId(selector,rowPrefix+option.Id);
        AutomationProperties.SetHelpText(selector,Localization.Text(option.Help));

        var slider=composite?null:SettingTree(control).OfType<Slider>().FirstOrDefault();
        var input=control is ColorPicker or DockPositionEditor?control:slider??control;
        if(slider is ArcDial number){number.Label=option.Title;number.Help=Localization.Text(option.Help);number.Glyph=Glyph;}
        if(control is StackPanel && option.Id is "pack" or "contextMenuStyle" or "panelDots")input=SettingTree(control).OfType<ComboBox>().Single();
        if(!composite)
        {
            UI.LocalizedName(input,option.Id=="pack"?"Appearance pack":title);
            AutomationProperties.SetAutomationId(input,controlId);
            AutomationProperties.SetHelpText(input,Localization.Text(option.Help));
        }
        if(control is CheckBox && !Accessibility.HighContrast)
        {
            control.Resources.Remove("CheckedFill");
            control.Resources.Remove("CheckedText");
        }
                // Rows named by their card heading start at the card's left edge.
        bool headed=option.Id is "trackColors" or "style" or "surfaces" or "pack" or "savePack" or "islandStyle" or "contextMenuStyle" or "panelDots"||option.Id is "opacity" or "glassOpacity" or "palette" or "lensPlaces"&&current=="Appearance";
        var frame=RowFrame(RowLayout(selector,control,fullWidth||composite||control is ColorPicker&&!CompactColors.Contains(option.Id)||option.Id is "pack" or "savePack" or "contextMenuStyle" or "panelDots" or "opacity" or "glassOpacity"&&current=="Appearance",headed?0:RowTextInset));
        // Clicking unused row space selects its example. The editor keeps its own input behavior.
        frame.PreviewMouseDown+=(_,args)=>
        {
            if(args.ChangedButton==MouseButton.Left)select();
        };
        control.GotKeyboardFocus+=(_,_)=>select();
        return frame;
    }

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

