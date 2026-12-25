using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// The island pet page of mockup v3-04: a fitting room with the pet on a podium, big tiles around it that switch
// between the groups, and the cards of the chosen group under it.
public sealed partial class SettingsWindow
{
    private string petTab="character";
    private Action<string>? petReveal;

    private void PetPage()
    {
        var s=Draft;
        bool spark=s.PetCharacter=="Spark";
        var groups=new Dictionary<string,StackPanel>(StringComparer.Ordinal);
        var rowGroup=new Dictionary<string,string>(StringComparer.Ordinal);
        var navs=new Dictionary<string,Button>(StringComparer.Ordinal);

        var orb=PetOrb(s,236);
        var caption=UI.Text("",13,SettingsTheme.Bone);
        void Describe()
        {
            orb.ReduceMotion=s.ReduceMotion||s.PetEditorReduceMotion;
            orb.ApplyPetSettings();
            if(petTab=="sleep"){caption.Text=Localization.Text(spark?"Spark is asleep":"The pet is asleep");return;}
            if(petTab=="scenes"&&spark){caption.Text=Localization.Text("Scene: playing with a ball");return;}
            if(petTab=="reactions"&&spark){caption.Text=Localization.Text("Reaction: glad to see you");return;}
            string name=Localization.Text(PetCharacters.Caption(s.PetCharacter));
            caption.Text=spark&&s.PetSparkAccessories&&orb.SparkAccessory is {Length:>0} worn&&worn!="None"
                ?name+" · "+Localization.Text(SparkAccessories.Caption(worn)):name;
        }
        void Changed(){Save();Describe();}
        Describe();

        T Identify<T>(T control,string group,string id) where T:FrameworkElement
        {
            AutomationProperties.SetAutomationId(control,"appearance-row:"+id);
            rowGroup[id]=group;
            return control;
        }
        CheckBox Toggle(string group,string id,string name,bool value,Action<bool> change)
        {
            var toggle=GeneralSwitch(value,v=>{change(v);Describe();});
            UI.LocalizedName(toggle,name);
            return Identify(toggle,group,id);
        }
        Border Row(string name,string help,FrameworkElement control,bool available=true)
        {
            var row=CardRow(name,help,control);
            row.Visibility=available?Visibility.Visible:Visibility.Collapsed;
            return row;
        }
        ComboBox Segments(string group,string id,string name,string[] values,string[] captions,string current,Action<string> change)
        {
            var choice=new ComboBox{ItemTemplate=Localization.OptionTemplate,ItemsSource=captions,SelectedIndex=Math.Max(0,Array.IndexOf(values,current)),MinWidth=180};
            UI.LocalizedName(choice,name);
            choice.SelectionChanged+=(_,_)=>{if(choice.SelectedIndex>=0){change(values[choice.SelectedIndex]);Changed();}};
            return Identify(choice,group,id);
        }
        Button Action(string group,string id,string name,string label,Action run)
        {
            var button=PagePill(label,run);
            UI.LocalizedName(button,name);
            return Identify(button,group,id);
        }
        void Slide(StackPanel target,string group,string id,string label,double value,double min,double max,Action<double> change,string unit,double step=1)
        {
            AddSlider(target,label,value,min,max,v=>{change(v);},unit,step);
            Identify(SettingTree(target).OfType<Slider>().Last(),group,id);
        }

        // ---- Character
        var who=new UniformGrid{Columns=4};
        foreach(var id in PetCharacters.Ids)
        {
            var copy=s.CopyForPetPreview();
            copy.SelectPetCharacter(id);
            var tile=PetTile(PetScene(CharacterTint(id),104,(PetOrb(copy,82),0,4)),PetCharacters.Caption(id),null,id==s.PetCharacter,()=>
            {
                if(id==Draft.PetCharacter)return;
                Draft.SelectPetCharacter(id);Save();QueueAppearanceRebuild();
            },captionLeft:true);
            if(id==s.PetCharacter)Identify(tile,"character","character");
            who.Children.Add(tile);
        }
        var color=new ColorPicker("Pet body color",s.PetBodyColor,[],s.RecentColors,
            value=>{if(Settings.ValidPetBodyColor(value)){s.PetBodyColor=value;Changed();}},_=>Save());
        Identify(color,"character","petColor");
        string[] moods=spark?["Calm","Happy","Curious"]:["Calm","Happy"];
        var character=new StackPanel();
        character.Children.Add(PageCard("Character¦pet tab",
            CardBlock("Who lives in the island","Point at one and the character comes alive.",who),
            Row("Pet mood","Choose the expression your pet shows at rest.",Segments("character","mood","Pet mood",moods,moods.Select(mood=>mood+"¦mood").ToArray(),s.PetEditorMood,v=>s.PetEditorMood=v)),
            Row("Follow the cursor","Spark turns her head and looks toward the cursor.",Toggle("character","sparkPointer","Follow the cursor",s.PetSparkFollowPointer,v=>s.PetSparkFollowPointer=v),spark),
            Row("Idle animation","Spark moves gently while resting in the island.",Toggle("character","sparkIdle","Idle animation",s.PetSparkIdleMotion,v=>s.PetSparkIdleMotion=v),spark),
            Row("Pet body color","Choose a color for the character body.",color,!spark),
            Row("Small hat","Adds a hat to the selected character.",Toggle("character","hat","Small hat",s.PetEditorHat,v=>s.PetEditorHat=v),!spark)));
        groups["character"]=character;

        // ---- Accessories
        bool manual=s.PetSparkAccessoryMode=="Manual";
        var wear=new StackPanel();
        var offered=manual?SparkAccessories.Ids:SparkAccessories.AutoIds;
        (string Title,string[] Ids)[] occasions=
        [
            ("Holidays",["NewYear","Heart","Witch","Party","Crown"]),
            ("Weather",["Snow","Rain","Winter","Sunglasses"]),
            ("Seasons",["Flower","Straw","Autumn"])
        ];
        foreach(var occasion in occasions)
        {
            var label=UI.Caption(occasion.Title,12,SettingsTheme.Quiet);
            label.FontWeight=FontWeights.SemiBold;label.Margin=new(0,8,0,8);
            var line=new UniformGrid{Columns=4};
            foreach(var id in occasion.Ids.Where(offered.Contains))
            {
                var copy=Wearing(s,id);
                bool on=manual?s.PetSparkAccessory==id:SparkAccessories.AutoAllowed(s,id);
                var tile=PetTile(PetScene(AccessoryTint(id),100,(PetOrb(copy,84),0,4)),SparkAccessories.Caption(id),manual?null:SparkAccessories.When(id),on,()=>
                {
                    if(manual)Draft.PetSparkAccessory=id;
                    else SparkAccessories.SetAutoAllowed(Draft,id,!SparkAccessories.AutoAllowed(Draft,id));
                    Save();QueueAppearanceRebuild();
                },captionLeft:true);
                // Pointing at a tile lets Spark on the podium try it on.
                tile.MouseEnter+=(_,_)=>{orb.PreviewSettings=copy;orb.ApplyPetSettings();caption.Text=Localization.Text("Spark")+" · "+Localization.Text(SparkAccessories.Caption(id));};
                tile.MouseLeave+=(_,_)=>{orb.PreviewSettings=s;Describe();};
                if(!on)((FrameworkElement)tile.Content).Opacity=.45;
                AutomationProperties.SetItemStatus(tile,Localization.Text(on?"On":"Off"));
                if(!rowGroup.ContainsKey(manual?"sparkAccessory":"sparkWardrobe"))Identify(tile,"accessories",manual?"sparkAccessory":"sparkWardrobe");
                line.Children.Add(tile);
            }
            wear.Children.Add(label);wear.Children.Add(line);
        }
        var accessories=new StackPanel();
        if(!spark)accessories.Children.Add(PageCard("Accessories¦pet tab",CardNote("Accessories are made for Spark. Choose Spark to dress her up.")));
        else
        {
            bool dressed=s.PetSparkAccessories;
            var master=Toggle("accessories","sparkAccessories","Seasonal accessories",dressed,v=>{s.PetSparkAccessories=v;QueueAppearanceRebuild();});
            Border Master()=>Row("Seasonal accessories","Spark dresses up for holidays, the weather and the season.",master);
            if(!dressed)accessories.Children.Add(PageCard("Accessories¦pet tab",Master()));
            else accessories.Children.Add(PageCard("Accessories¦pet tab",
                Row("How Spark picks an accessory","By the date and the weather, or always the one you choose.",
                    Segments("accessories","sparkAccessoryMode","How Spark picks an accessory",["Auto","Manual"],["Automatically","My choice"],s.PetSparkAccessoryMode,
                        v=>{s.PetSparkAccessoryMode=v;QueueAppearanceRebuild();})),
                CardBlock(manual?"Spark’s accessory":"Accessories to use",
                    manual?"Point at one and Spark tries it on. A click keeps it.":"Point at one and Spark tries it on. A click turns it on or off.",wear)));
            if(dressed)accessories.Children.Add(RareSettings("Rare accessory settings",manual?"1 rare setting: turn the accessories off":"4 rare settings: whole groups at once and all accessories",PageCard(null,
                Master(),
                Row("Holidays","A New Year hat, a heart on 14 February, a flower on 8 March and a witch hat at Halloween.",
                    Toggle("accessories","sparkHolidays","Holidays",s.PetSparkAccessoryHolidays,v=>s.PetSparkAccessoryHolidays=v),dressed&&!manual),
                Row("Weather","Snow, rain, frost and hot sun, from MayBi’s weather for your city.",
                    Toggle("accessories","sparkWeather","Weather",s.PetSparkAccessoryWeather,v=>s.PetSparkAccessoryWeather=v),dressed&&!manual),
                Row("Seasons","A scarf in winter, a flower in spring, a straw hat in summer and a beret in autumn.",
                    Toggle("accessories","sparkSeasons","Seasons",s.PetSparkAccessorySeasons,v=>s.PetSparkAccessorySeasons=v),dressed&&!manual))));
        }
        groups["accessories"]=accessories;

        // ---- Reactions
        // Pictures of the small screen under their own switch: they fade while the switch is off.
        Border Screens(string id,string name,string help,bool on,Action<bool> change,double height,double size,(string Id,Color Tint,string Title,string? Note)[] shown)
        {
            var line=new UniformGrid{Columns=shown.Length,Margin=new(RowTextInset,12,-8,-6),Opacity=on?1:.45};
            var bare=s.CopyForPetPreview();bare.PetSparkAccessories=false;
            foreach(var example in shown)
            {
                var screen=SparkScreens.Examples.First(item=>item.Id==example.Id).Screen;
                var tile=PetPicture(PetScene(example.Tint,height,(SparkScreens.Picture(example.Id,size,bare),0,6)),example.Title,example.Note);
                // Pointing at a picture shows the same screen on the podium.
                tile.MouseEnter+=(_,_)=>orb.Screen=screen;
                tile.MouseLeave+=(_,_)=>orb.Screen=default;
                line.Children.Add(tile);
            }
            var toggle=Toggle("reactions",id,name,on,v=>{change(v);line.Opacity=v?1:.45;});
            var row=CardRow(new StackPanel{Children={RowLayout(RowHeading(RowBadge(name),RowTitle(name),help),toggle),line}});
            row.Visibility=spark?Visibility.Visible:Visibility.Collapsed;
            return row;
        }
        var reactions=new StackPanel();
        reactions.Children.Add(PageCard("Reactions¦pet tab",
            Screens("petEyes","Eyes change color with events","The color tells what happened. When something fails, a warning sign replaces the eyes.",s.PetEyesFollowEvents,v=>s.PetEyesFollowEvents=v,86,84,
            [
                ("Calm",Color.FromRgb(92,66,44),"Calm¦spark screen",null),("Notice",Color.FromRgb(46,74,122),"Notification¦spark screen",null),
                ("Ready",Color.FromRgb(38,92,62),"Download ready¦spark screen",null),("Alarm",Color.FromRgb(122,48,48),"Something is wrong¦spark screen",null)
            ]),
            Screens("petCounts","What Spark’s screen shows","An icon of what arrived and how many.",s.PetScreenCounts,v=>s.PetScreenCounts=v,110,112,
            [
                ("Counts",Color.FromRgb(84,66,126),"Three notifications¦spark screen",null),("CountsAndSystem",Color.FromRgb(116,68,62),"Notifications and a system alert¦spark screen","Two icons side by side")
            ]),
            Row("Live pet reactions","Short reactions to everyday actions in MayBi.",Toggle("reactions","petLive","Live pet reactions",s.PetLiveReactions,v=>s.PetLiveReactions=v)),
            Row("Reduce pet motion",spark?"Spark reacts more calmly.":"Limits movement in the character reactions.",Toggle("reactions","petReduced","Reduce pet motion",s.PetEditorReduceMotion,v=>s.PetEditorReduceMotion=v))));
        if(spark)reactions.Children.Add(PageCard(null,SparkWeatherRows(s,orb,caption,Describe,Toggle,Segments,Row)));
        reactions.Children.Add(RareSettings("Rare pet settings","2 rare settings: the timer capsule and a reset of this pet",PageCard(null,
            Row("Timer appearance","How the countdown capsule reveals beside the character.",
                Segments("reactions","timerLook","Timer appearance",TimerLookIds,TimerLookLabels,s.PowerTimerAppearance,v=>s.PowerTimerAppearance=v)),
            Row("Reset this pet","Restore the selected pet’s default preferences.",Action("reactions","resetPet","Reset this pet","Restore",()=>
            {
                Draft.ResetCurrentPetPreferences();Save();QueueAppearanceRebuild();
            })))));
        groups["reactions"]=reactions;

        // ---- Scenes
        var often=ArcDialCard("Rare scene chance",s.PetReactionChance,0,100,v=>s.PetReactionChance=(int)v,"%",1);
        var pause=ArcDialCard("Pause between rare scenes",s.PetReactionCooldownSeconds,10,600,v=>s.PetReactionCooldownSeconds=(int)v,"s",10);
        Identify(SettingTree(often).OfType<ArcDial>().Single(),"scenes","petChance");Identify(SettingTree(pause).OfType<ArcDial>().Single(),"scenes","petPause");
        var scenes=new StackPanel();
        scenes.Children.Add(PageCard("Scenes¦pet tab",
            Row("Rare pet scenes","Occasional scenes during eligible events.",Toggle("scenes","petRare","Rare pet scenes",s.PetRareReactions,v=>s.PetRareReactions=v)),
            CardRow(DialPair(often,pause)),
            Row("Preview pet animations","Every reaction and timer phase in turn.",Action("scenes","petAnimations","Preview pet animations","Watch¦pet",OpenIslandPetStudio))));
        groups["scenes"]=scenes;

        // ---- Sleep
        TextBox Hour(string id,string name,string value,Action<string> change)
        {
            var field=UI.Input(name,value);
            field.Width=84;field.MinHeight=34;field.HorizontalContentAlignment=HorizontalAlignment.Center;field.VerticalContentAlignment=VerticalAlignment.Center;field.FontWeight=FontWeights.SemiBold;
            UI.LocalizedName(field,name);
            void Commit()
            {
                if(LocalRulePolicy.Time(field.Text.Trim(),out var time)){value=time.ToString(@"hh\:mm",System.Globalization.CultureInfo.InvariantCulture);change(value);Save();}
                field.Text=value;
            }
            field.LostKeyboardFocus+=(_,_)=>Commit();
            field.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Commit();e.Handled=true;}};
            return Identify(field,"sleep",id);
        }
        TextBlock Between(string word){var text=UI.Caption(word,13,SettingsTheme.Quiet);text.VerticalAlignment=VerticalAlignment.Center;text.Margin=new(10,0,10,0);return text;}
        var hours=new StackPanel{Orientation=Orientation.Horizontal,Children={Between("from¦hours"),
            Hour("petSleepStart","Falls asleep at",s.PetSleepStart,v=>s.PetSleepStart=v),Between("to¦hours"),Hour("petSleepEnd","Wakes up at",s.PetSleepEnd,v=>s.PetSleepEnd=v)}};
        var hoursRow=Row("Sleeping hours",spark?"Alerts and timers wake her for a second.":"Alerts and timers wake the pet for a second.",hours);
        void HoursAvailable()=>Depend(hoursRow,s.PetSleepEnabled,"Sleep at night",IslandPetCategory,"Pet appearance","appearance-row:petSleep");
        HoursAvailable();
        var sleep=new StackPanel();
        sleep.Children.Add(PageCard("Sleep¦pet tab",
            Row("Sleep at night",spark?"Spark closes her eyes and does not follow the cursor.":"The pet closes its eyes and does not follow the cursor.",
                Toggle("sleep","petSleep","Sleep at night",s.PetSleepEnabled,v=>{s.PetSleepEnabled=v;HoursAvailable();})),
            hoursRow));
        groups["sleep"]=sleep;

        // ---- Fitting room
        var dark=new Border{IsHitTestVisible=false,CornerRadius=new(18),Background=new RadialGradientBrush(Color.FromRgb(38,60,128),Color.FromRgb(10,16,36)){GradientOrigin=new(.5,.3),Center=new(.5,.3),RadiusX=.8,RadiusY=.9}};
        TextBlock Snore(double size,double x,double y)=>new(){Text="z",FontSize=size,FontWeight=FontWeights.Bold,Foreground=new SolidColorBrush(Color.FromRgb(196,212,255)),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,RenderTransform=new TranslateTransform(x,y),IsHitTestVisible=false};
        var snore=new Grid{IsHitTestVisible=false,Children={Snore(34,100,-112),Snore(26,122,-132),Snore(18,140,-148)}};
        var glow=new GradientStop(Color.FromArgb(110,255,214,170),0);var glowEnd=new GradientStop(Color.FromArgb(14,255,214,170),1);
        void Show(string group)
        {
            petTab=group;
            bool night=group=="sleep";
            orb.Asleep=night;dark.Visibility=snore.Visibility=night?Visibility.Visible:Visibility.Collapsed;
            glow.Color=night?Color.FromArgb(120,120,160,255):Color.FromArgb(110,255,214,170);glowEnd.Color=night?Color.FromArgb(10,120,160,255):Color.FromArgb(14,255,214,170);
            Describe();
            if(group=="reactions")orb.PlayPetCue(PetCue.Menu);else if(group=="scenes")orb.PlayPetCue(PetCue.IdlePlay);
            foreach(var pair in groups)pair.Value.Visibility=pair.Key==group?Visibility.Visible:Visibility.Collapsed;
            foreach(var pair in navs)MarkTile(pair.Value,pair.Key==group);
        }
        Button Nav(string group,string title,Border scene)
        {
            var tile=PetTile(scene,title,null,false,()=>Show(group));
            AutomationProperties.SetAutomationId(tile,"pet-tab:"+group);
            tile.Margin=new(0,0,0,12);
            navs[group]=tile;
            return tile;
        }
        AssistantOrb Still(Settings source,double size){var still=PetOrb(source,size);still.ReduceMotion=true;return still;}
        Settings Other(string id){var copy=s.CopyForPetPreview();copy.SelectPetCharacter(id);return copy;}
        TextBlock Heart(double size){var mark=new TextBlock{Text="\u2665",FontSize=size,Foreground=new SolidColorBrush(Color.FromRgb(255,214,224))};return mark;}
        var ball=new Ellipse{Width=20,Height=20,Fill=new RadialGradientBrush(Color.FromRgb(255,150,130),Color.FromRgb(214,64,58)){GradientOrigin=new(.35,.3)}};
        var left=new StackPanel();
        left.Children.Add(Nav("character","Character¦pet tab",PetScene(Color.FromRgb(122,92,170),94,
            (Still(Other("Cat"),38),-34,-16),(Still(Other("Ghost"),38),34,-16),(Still(Other("Spark"),72),0,10))));
        left.Children.Add(Nav("accessories","Accessories¦pet tab",PetScene(Color.FromRgb(196,116,58),94,(Still(Wearing(s,"Witch"),82),0,4))));
        left.Children.Add(Nav("reactions","Reactions¦pet tab",PetScene(Color.FromRgb(176,72,104),94,
            (Still(s,72),0,10),(Heart(20),-34,-24),(Heart(16),32,-28),(Heart(12),38,-8))));
        var right=new StackPanel();
        var dozing=Still(s,72);dozing.Asleep=true;
        TextBlock Zed(double size){var z=Snore(size,0,0);return z;}
        var moon=new Path{Data=Geometry.Parse("M9,0 A9,9 0 1 0 18,11 A7,7 0 0 1 9,0 Z"),Fill=new SolidColorBrush(Color.FromRgb(255,224,150))};
        right.Children.Add(Nav("sleep","Sleep¦pet tab",PetScene(Color.FromRgb(58,84,168),94,(dozing,0,10),(moon,-36,-26),(Zed(15),30,-20),(Zed(11),39,-29))));
        right.Children.Add(Nav("scenes","Scenes¦pet tab",PetScene(Color.FromRgb(38,128,122),94,(Still(s,70),-10,10),(ball,32,-20))));
        var random=PetTile(PetScene(Color.FromRgb(104,102,96),94,(Die(),0,0)),"Random¦pet",null,false,()=>
        {
            Draft.RandomizePetLook(Random.Shared);petTab=Draft.PetCharacter=="Spark"?"accessories":"character";Save();QueueAppearanceRebuild();
        });
        UI.LocalizedName(random,"Random look");random.ToolTip=Localization.Text("Another look by chance");random.Margin=new(0,0,0,12);
        AutomationProperties.SetAutomationId(random,"pet-random");
        right.Children.Add(random);

        var (light,side,rim,top)=Podium(glow,glowEnd);
        orb.VerticalAlignment=VerticalAlignment.Bottom;orb.HorizontalAlignment=HorizontalAlignment.Center;orb.Margin=new(0,0,0,80);
        var spot=new Ellipse{Width=6,Height=6,Fill=SettingsTheme.NeutralAccent,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,8,0)};
        var chip=new Border{Child=new StackPanel{Orientation=Orientation.Horizontal,Children={spot,caption}},Background=SettingsTheme.FloatingSurface,CornerRadius=new(10),Padding=new(12,6,12,7),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new(14)};
        var stroke=PagePill("Pet¦button",()=>orb.PlayPetCue(PetCue.Menu));
        stroke.HorizontalAlignment=HorizontalAlignment.Center;stroke.VerticalAlignment=VerticalAlignment.Bottom;stroke.Margin=new(0,0,0,14);
        AutomationProperties.SetAutomationId(stroke,"pet-stroke");
        if(!Accessibility.HighContrast)
        {
            var ink=new SolidColorBrush(Color.FromRgb(58,32,22));
            var words=new StackPanel{Orientation=Orientation.Horizontal};
            words.Children.Add(new TextBlock{Text="\u2665",FontSize=13,Foreground=ink,Margin=new(0,0,8,0),VerticalAlignment=VerticalAlignment.Center});
            words.Children.Add(UI.Text(Localization.Text("Pet¦button"),13,ink));
            stroke.Content=words;stroke.Background=SettingsTheme.NeutralAccent;stroke.Padding=new(18,8,18,8);
            MayFinderAppearance.Preserve(stroke);
        }
        var stage=new Border{Height=417,CornerRadius=new(24),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=PetStudio.EmbeddedStageSurface(),
            ClipToBounds=true,Child=new Grid{Children={dark,light,side,rim,top,orb,snore,chip,stroke}}};
        ((Grid)stage.Child).Children.Add(PetStageTools(stage,orb,s));
        AutomationProperties.SetAutomationId(stage,"pet-stage");
        MayFinderAppearance.Preserve(stage);

        var room=new Grid{Margin=new(0,4,0,4)};
        room.ColumnDefinitions.Add(new(){Width=new GridLength(124)});
        room.ColumnDefinitions.Add(new());
        room.ColumnDefinitions.Add(new(){Width=new GridLength(124)});
        Grid.SetColumn(stage,1);stage.Margin=new(12,0,12,0);
        Grid.SetColumn(right,2);
        room.Children.Add(left);room.Children.Add(stage);room.Children.Add(right);
        page.Children.Add(room);
        foreach(var group in groups.Values)page.Children.Add(group);
        page.Children.Add(CompactReset(()=>ResetPreferences(current),"category-reset"));

        petReveal=id=>{if(rowGroup.TryGetValue(id,out var group))Show(group);};
        Show(groups.ContainsKey(petTab)?petTab:"character");
    }

    // Mockup v3-4 (weather): the switch with six pictures of the screen under it, then what and how often.
    private UIElement[] SparkWeatherRows(Settings s,AssistantOrb orb,TextBlock caption,Action describe,
        Func<string,string,string,bool,Action<bool>,CheckBox> toggle,Func<string,string,string,string[],string[],string,Action<string>,ComboBox> segments,Func<string,string,FrameworkElement,bool,Border> row)
    {
        var line=new UniformGrid{Columns=3,Margin=new(RowTextInset,12,-8,-6),Opacity=s.PetScreenWeather?1:.45};
        var bare=s.CopyForPetPreview();bare.PetSparkAccessories=false;
        (SparkWeather Weather,Color Tint,string Title,string Note)[] shown=
        [
            (SparkWeather.Sun,Color.FromRgb(62,110,170),"Sun¦spark weather","Clear sky¦spark weather"),
            (SparkWeather.Cloud,Color.FromRgb(88,100,118),"Cloudy¦spark weather","Sun behind a cloud"),
            (SparkWeather.Rain,Color.FromRgb(45,68,98),"Rain¦spark weather","Drops fall"),
            (SparkWeather.Snow,Color.FromRgb(104,120,146),"Snow¦spark weather","Snowflakes fly"),
            (SparkWeather.Storm,Color.FromRgb(68,58,98),"Thunderstorm¦spark weather","Lightning blinks"),
            (SparkWeather.RainSoon,Color.FromRgb(96,68,54),"Rain soon¦spark weather","The arrow means a forecast")
        ];
        foreach(var example in shown)
        {
            var tile=PetPicture(PetScene(example.Tint,110,(SparkWeathers.Picture(example.Weather,112,bare),0,6)),example.Title,example.Note);
            tile.Margin=new(0,0,8,8);
            tile.MouseEnter+=(_,_)=>{orb.Screen=new(SparkFace.Calm,Weather:example.Weather);caption.Text=Localization.Text("Spark")+" · "+Localization.Text(example.Title);};
            tile.MouseLeave+=(_,_)=>{orb.Screen=default;describe();};
            line.Children.Add(tile);
        }
        Border? what=null,often=null;
        // Without a city there is no weather to draw: the line leads to where the city is chosen.
        void Available(Border target,bool on)=>Depend(target,s.WeatherCity.Length>0&&on,
            s.WeatherCity.Length>0?"Weather on Spark’s screen":"Weather city",s.WeatherCity.Length>0?IslandPetCategory:"Weather",
            s.WeatherCity.Length>0?"Pet appearance":"",s.WeatherCity.Length>0?"appearance-row:petWeather":"Weather city search",
            s.WeatherCity.Length>0?"Turn on “{0}” first¦need":"Choose your city first¦need");
        const string name="Weather on Spark’s screen";
        var master=toggle("reactions","petWeather",name,s.PetScreenWeather,v=>{s.PetScreenWeather=v;line.Opacity=v?1:.45;Available(what!,v);Available(often!,v);});
        var first=CardRow(new StackPanel{Children={RowLayout(RowHeading(RowBadge(name),RowTitle(name),"Now and then the weather takes the place of her eyes for a few seconds."),master),line}});
        what=row("What to show¦spark weather","",segments("reactions","petWeatherShow","What to show¦spark weather",["Now","Forecast"],["Now¦spark weather","Now and forecast"],
            s.PetScreenForecast?"Forecast":"Now",v=>s.PetScreenForecast=v=="Forecast"),true);
        often=row("How often¦spark weather","",segments("reactions","petWeatherOften","How often¦spark weather",SparkWeathers.Often,["Rare¦spark weather","Sometimes¦spark weather","Often¦spark weather"],
            s.PetScreenWeatherOften,v=>s.PetScreenWeatherOften=v),true);
        if(s.WeatherCity.Length==0)Depend(first,false,"Weather city","Weather","","Weather city search","Choose your city first¦need");
        Available(what,s.PetScreenWeather);Available(often,s.PetScreenWeather);
        return [first,what,often];
    }

    // Mockup v3-4: the same three preview buttons as on the other pages, in the corner of the pet's own stage.
    private Border PetStageTools(Border stage,AssistantOrb orb,Settings draft)
    {
        Button Tool(string label,string glyph,string id,Action action,string? filled=null)
        {
            var button=UI.CaptionButton(label,action);button.Content=PreviewToolGlyph(glyph,filled);button.ToolTip=Localization.Text(label);
            button.Background=UI.Brush("#14FFFFFF");button.BorderThickness=new(0);button.Padding=new(7,3,7,3);button.MinHeight=28;button.Tag=new CornerRadius(9);button.Margin=new(2,0,2,0);
            AutomationProperties.SetAutomationId(button,id);
            return button;
        }
        void Compare(bool saved){orb.PreviewSettings=saved?app.Settings:draft;orb.Character=(saved?app.Settings:draft).PetCharacter;orb.ApplyPetSettings();}
        var compare=Tool("Hold to compare with saved settings","M10,3.4 H14.2 A2.4,2.4 0 0 1 16.6,5.8 V14.2 A2.4,2.4 0 0 1 14.2,16.6 H10 M10,1.4 V18.6","pet-compare",()=>{},
            "M10,3.4 H5.8 A2.4,2.4 0 0 0 3.4,5.8 V14.2 A2.4,2.4 0 0 0 5.8,16.6 H10 Z");
        compare.PreviewMouseLeftButtonDown+=(_,_)=>Compare(true);
        compare.PreviewMouseLeftButtonUp+=(_,_)=>Compare(false);
        compare.LostMouseCapture+=(_,_)=>Compare(false);
        compare.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Space)Compare(true);};
        compare.PreviewKeyUp+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Space)Compare(false);};
        compare.LostKeyboardFocus+=(_,_)=>Compare(false);
        double full=stage.Height;
        var collapse=Tool("Collapse preview","M3.4,3.4 H16.6 M10,17 V7.6 M5.8,11.6 L10,7.4 14.2,11.6","pet-collapse",()=>{});
        collapse.Click+=(_,_)=>
        {
            bool small=stage.Height<full;stage.Height=small?full:150;
            string label=small?"Collapse preview":"Show preview";
            UI.LocalizedName(collapse,label);collapse.ToolTip=Localization.Text(label);
        };
        var studio=Tool("Open full-screen preview","M11.8,3.2 H16.8 V8.2 M16.6,3.4 L11.2,8.8 M8.2,16.8 H3.2 V11.8 M3.4,16.6 L8.8,11.2","pet-full-screen",OpenDesktopStudio);
        var tools=new Border{CornerRadius=new(13),Padding=new(3,4,3,4),Background=UI.Brush("#D815181D"),BorderThickness=new(.8),
            BorderBrush=new SolidColorBrush(Color.FromArgb(46,255,255,255)),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new(10),
            Child=new StackPanel{Orientation=Orientation.Horizontal,Children={compare,collapse,studio}}};
        MayFinderAppearance.Preserve(tools);
        return tools;
    }

    // The podium under a beam of light, shared by the fitting rooms.
    private static (Polygon Light,Ellipse Side,Rectangle Rim,Ellipse Top) Podium(GradientStop glow,GradientStop glowEnd)
    {
        var light=new Polygon
        {
            Points=[new(96,0),new(204,0),new(300,310),new(0,310)],IsHitTestVisible=false,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,
            Fill=new LinearGradientBrush(new GradientStopCollection{glow,glowEnd},90),
            Effect=new System.Windows.Media.Effects.BlurEffect{Radius=28}
        };
        Ellipse Disc(double bottom,Brush fill,Brush? edge)=>new()
        {
            Width=300,Height=42,Fill=fill,Stroke=edge,StrokeThickness=edge==null?0:1,IsHitTestVisible=false,
            VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,0,0,bottom)
        };
        // Mockup v3-4: a thick disc that throws its own shadow on the floor.
        var side=Disc(44,new SolidColorBrush(Color.FromRgb(46,39,37)),null);
        side.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=34,ShadowDepth=10,Direction=270,Opacity=.75,Color=Colors.Black};
        var rim=new Rectangle{Width=300,Height=22,Fill=side.Fill,IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,0,0,65)};
        var top=Disc(66,new LinearGradientBrush(Color.FromRgb(142,122,110),Color.FromRgb(82,72,68),90),new SolidColorBrush(Color.FromArgb(190,242,176,140)));
        if(Accessibility.HighContrast)light.Visibility=Visibility.Collapsed;
        return (light,side,rim,top);
    }

    private static AssistantOrb PetOrb(Settings source,double size)=>new()
    {
        PreviewSettings=source,Character=source.PetCharacter,PreviewMode=true,Presentation=PetPresentation.FullCharacter,
        Width=size,Height=size,TrackPointerLocally=false,IsHitTestVisible=false,
        ReduceMotion=source.ReduceMotion||source.PetEditorReduceMotion
    };

    private static Settings Wearing(Settings source,string accessory)
    {
        var copy=source.CopyForPetPreview();
        copy.SelectPetCharacter("Spark");
        copy.PetSparkAccessories=true;copy.PetSparkAccessoryMode="Manual";copy.PetSparkAccessory=accessory;
        return copy;
    }

    private static Color CharacterTint(string id)=>id switch
    {
        "Spark"=>Color.FromRgb(126,82,60),"Cat"=>Color.FromRgb(140,104,60),"Ghost"=>Color.FromRgb(100,80,156),_=>Color.FromRgb(62,96,148)
    };

    // A die with three visible sides, for the button that picks a look by chance.
    private static FrameworkElement Die()
    {
        var sheet=new Canvas{Width=52,Height=58};
        void Side(string path,string color)=>sheet.Children.Add(new Path{Data=Geometry.Parse(path),Fill=UI.Brush(color),Stroke=UI.Brush(color),StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round});
        void Pip(double x,double y,double skew,double w=6.4,double h=6.4)
        {
            var pip=new Ellipse{Width=w,Height=h,Fill=UI.Brush("#2A2724"),RenderTransformOrigin=new(.5,.5),RenderTransform=new SkewTransform(0,skew)};
            Canvas.SetLeft(pip,x-w/2);Canvas.SetTop(pip,y-h/2);sheet.Children.Add(pip);
        }
        Side("M26,2 L50,14 L26,27 L2,14 Z","#FAF8F4");Side("M2,15 L25.6,28 L25.6,56 L2,43 Z","#D8D3CB");Side("M50,15 L26.4,28 L26.4,56 L50,43 Z","#B9B3AA");
        Pip(26,14.4,0,8.5,4.8);
        foreach(var (x,y) in new[]{(8d,24.5),(19.5,47.5)})Pip(x,y,28,5,6.4);
        foreach(var (x,y) in new[]{(32.5,32.5),(38.2,35.6),(44,38.8)})Pip(x,y,-28,5,6.4);
        return sheet;
    }

    private static Color AccessoryTint(string id)=>id switch
    {
        "NewYear"=>Color.FromRgb(150,58,62),"Heart"=>Color.FromRgb(166,70,112),"Witch"=>Color.FromRgb(92,70,148),
        "Snow"=>Color.FromRgb(70,116,168),"Rain"=>Color.FromRgb(146,116,46),"Winter"=>Color.FromRgb(48,112,128),
        "Sunglasses"=>Color.FromRgb(174,112,46),"Flower"=>Color.FromRgb(166,82,122),"Straw"=>Color.FromRgb(128,106,54),
        "Autumn"=>Color.FromRgb(150,76,50),_=>Color.FromRgb(96,88,140)
    };

    // A coloured backdrop with a few things placed around its middle (x, y are offsets from the centre).
    private static Border PetScene(Color tint,double height,params (FrameworkElement Art,double X,double Y)[] pieces)
    {
        var stage=new Grid{Height=height,ClipToBounds=true};
        foreach(var piece in pieces)
        {
            piece.Art.HorizontalAlignment=HorizontalAlignment.Center;piece.Art.VerticalAlignment=VerticalAlignment.Center;
            piece.Art.RenderTransform=new TranslateTransform(piece.X,piece.Y);
            stage.Children.Add(piece.Art);
        }
        var shade=Color.FromRgb((byte)(tint.R*.32),(byte)(tint.G*.32),(byte)(tint.B*.32));
        var scene=new Border{Child=stage,CornerRadius=new(14),Background=new RadialGradientBrush(tint,shade){GradientOrigin=new(.5,.35),Center=new(.5,.35),RadiusX=.85,RadiusY=.85}};
        if(Accessibility.HighContrast)scene.Background=SystemColors.WindowBrush;
        return scene;
    }

    // A picture with its name under it. Only the chosen tiles carry the accent outline.
    private static Button PetTile(FrameworkElement art,string title,string? note,bool chosen,Action action,bool captionLeft=false)
    {
        if(note?.Length==0)note=null;
        var body=new StackPanel();
        if(art is Border){art.HorizontalAlignment=HorizontalAlignment.Stretch;art.Margin=new(0,0,0,8);}
        else{art.HorizontalAlignment=HorizontalAlignment.Center;art.Margin=new(0,8,0,6);}
        body.Children.Add(art);
        var name=UI.Caption(title,13,SettingsTheme.Bone);
        name.FontWeight=FontWeights.SemiBold;name.TextAlignment=captionLeft?TextAlignment.Left:TextAlignment.Center;name.TextWrapping=TextWrapping.Wrap;name.Margin=new(captionLeft?10:6,0,6,note==null?8:0);
        body.Children.Add(name);
        if(note!=null)
        {
            var hint=UI.Caption(note,11,SettingsTheme.Quiet);
            hint.TextAlignment=captionLeft?TextAlignment.Left:TextAlignment.Center;hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new(captionLeft?10:6,2,6,8);
            body.Children.Add(hint);
        }
        var button=UI.CaptionButton(title,action);
        button.Content=body;button.Padding=new(2);button.Margin=new(0,0,8,8);button.Tag=new CornerRadius(18);
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.VerticalContentAlignment=VerticalAlignment.Top;
        button.Background=SettingsTheme.CardRaised;button.Cursor=Cursors.Hand;
        UI.LocalizedName(button,title);
        MarkTile(button,chosen);
        MayFinderAppearance.Preserve(button);
        return button;
    }

    // The same tile without an action: it only shows what the setting does.
    private static Border PetPicture(FrameworkElement art,string title,string? note)
    {
        var name=UI.Caption(title,13,SettingsTheme.Bone);
        name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.Wrap;name.Margin=new(10,8,6,note==null?9:0);
        var body=new StackPanel{Children={art,name}};
        if(note!=null)
        {
            var hint=UI.Caption(note,11,SettingsTheme.Quiet);
            hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new(10,2,6,9);body.Children.Add(hint);
        }
        var tile=new Border{Child=body,CornerRadius=new(16),Padding=new(2),Margin=new(0,0,8,8),Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1)};
        AutomationProperties.SetName(tile,Localization.Text(title));
        MayFinderAppearance.Preserve(tile);
        return tile;
    }

    private static void MarkTile(Button tile,bool chosen)
    {
        tile.BorderThickness=new(chosen?2:1);
        tile.BorderBrush=chosen?SettingsTheme.NeutralAccent:SettingsTheme.LineSoft;
    }
}
