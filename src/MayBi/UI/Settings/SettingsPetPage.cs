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

        var orb=PetOrb(s,210);
        var caption=UI.Text("",13,SettingsTheme.Bone);
        void Describe()
        {
            orb.ReduceMotion=s.ReduceMotion||s.PetEditorReduceMotion;
            orb.ApplyPetSettings();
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
            var tile=PetTile(PetOrb(copy,76),PetCharacters.Caption(id),null,id==s.PetCharacter,()=>
            {
                if(id==Draft.PetCharacter)return;
                Draft.SelectPetCharacter(id);Save();QueueAppearanceRebuild();
            });
            if(id==s.PetCharacter)Identify(tile,"character","character");
            who.Children.Add(tile);
        }
        var color=new ColorPicker("Pet body color",s.PetBodyColor,[],s.RecentColors,
            value=>{if(Settings.ValidPetBodyColor(value)){s.PetBodyColor=value;Changed();}},_=>Save());
        Identify(color,"character","petColor");
        string[] moods=spark?["Calm","Happy","Curious"]:["Calm","Happy"];
        var character=new StackPanel();
        character.Children.Add(PageCard("Character¦pet tab",
            CardBlock("Who lives in the island","",who),
            Row("Pet mood","Choose the expression your pet shows at rest.",Segments("character","mood","Pet mood",moods,moods,s.PetEditorMood,v=>s.PetEditorMood=v)),
            Row("Follow the cursor","Spark turns her head and looks toward the cursor.",Toggle("character","sparkPointer","Follow the cursor",s.PetSparkFollowPointer,v=>s.PetSparkFollowPointer=v),spark),
            Row("Idle animation","Spark moves gently while resting in the island.",Toggle("character","sparkIdle","Idle animation",s.PetSparkIdleMotion,v=>s.PetSparkIdleMotion=v),spark),
            Row("Pet body color","Choose a color for the character body.",color,!spark),
            Row("Small hat","Adds a hat to the selected character.",Toggle("character","hat","Small hat",s.PetEditorHat,v=>s.PetEditorHat=v),!spark),
            Row("Reduce pet motion","Limits movement in the character reactions.",Toggle("character","petReduced","Reduce pet motion",s.PetEditorReduceMotion,v=>s.PetEditorReduceMotion=v)),
            Row("Reset this pet","Restore the selected pet’s default preferences.",Action("character","resetPet","Reset this pet","Restore",()=>
            {
                Draft.ResetCurrentPetPreferences();Save();QueueAppearanceRebuild();
            }))));
        groups["character"]=character;

        // ---- Accessories
        bool manual=s.PetSparkAccessoryMode=="Manual";
        var wear=new UniformGrid{Columns=4};
        foreach(var id in manual?SparkAccessories.Ids:SparkAccessories.AutoIds)
        {
            var copy=s.CopyForPetPreview();
            copy.PetSparkAccessories=true;copy.PetSparkAccessoryMode="Manual";copy.PetSparkAccessory=id;
            bool on=manual?s.PetSparkAccessory==id:SparkAccessories.AutoAllowed(s,id);
            var tile=PetTile(PetOrb(copy,76),SparkAccessories.Caption(id),manual?null:SparkAccessories.When(id),on,()=>
            {
                if(manual)Draft.PetSparkAccessory=id;
                else SparkAccessories.SetAutoAllowed(Draft,id,!SparkAccessories.AutoAllowed(Draft,id));
                Save();QueueAppearanceRebuild();
            });
            AutomationProperties.SetItemStatus(tile,Localization.Text(on?"On":"Off"));
            if(!rowGroup.ContainsKey(manual?"sparkAccessory":"sparkWardrobe"))Identify(tile,"accessories",manual?"sparkAccessory":"sparkWardrobe");
            wear.Children.Add(tile);
        }
        var accessories=new StackPanel();
        if(!spark)accessories.Children.Add(PageCard("Accessories¦pet tab",CardNote("Accessories are made for Spark. Choose Spark to dress her up.")));
        else
        {
            bool dressed=s.PetSparkAccessories;
            var master=Toggle("accessories","sparkAccessories","Seasonal accessories",dressed,v=>{s.PetSparkAccessories=v;QueueAppearanceRebuild();});
            accessories.Children.Add(PageCard("Accessories¦pet tab",
                Row("Seasonal accessories","Spark dresses up for holidays, the weather and the season.",master),
                Row("How Spark picks an accessory","By the date and the weather, or always the one you choose.",
                    Segments("accessories","sparkAccessoryMode","How Spark picks an accessory",["Auto","Manual"],["Automatically","My choice"],s.PetSparkAccessoryMode,
                        v=>{s.PetSparkAccessoryMode=v;QueueAppearanceRebuild();}),dressed),
                Row("Holidays","A New Year hat, a heart on 14 February, a flower on 8 March and a witch hat at Halloween.",
                    Toggle("accessories","sparkHolidays","Holidays",s.PetSparkAccessoryHolidays,v=>s.PetSparkAccessoryHolidays=v),dressed&&!manual),
                Row("Weather","Snow, rain, frost and hot sun, from MayBi’s weather for your city.",
                    Toggle("accessories","sparkWeather","Weather",s.PetSparkAccessoryWeather,v=>s.PetSparkAccessoryWeather=v),dressed&&!manual),
                Row("Seasons","A scarf in winter, a flower in spring, a straw hat in summer and a beret in autumn.",
                    Toggle("accessories","sparkSeasons","Seasons",s.PetSparkAccessorySeasons,v=>s.PetSparkAccessorySeasons=v),dressed&&!manual)));
            if(dressed)accessories.Children.Add(PageCard(null,CardBlock(manual?"Spark’s accessory":"Accessories to use",
                manual?"Spark always wears this one.":"Turn off any accessory you don’t want Spark to put on by herself.",wear)));
        }
        groups["accessories"]=accessories;

        // ---- Reactions
        var reactions=new StackPanel();
        reactions.Children.Add(PageCard("Reactions¦pet tab",
            Row("Live pet reactions","Short reactions to everyday actions in MayBi.",Toggle("reactions","petLive","Live pet reactions",s.PetLiveReactions,v=>s.PetLiveReactions=v)),
            Row("Timer appearance","How the countdown capsule reveals beside the character.",
                Segments("reactions","timerLook","Timer appearance",TimerLookIds,TimerLookLabels,s.PowerTimerAppearance,v=>s.PowerTimerAppearance=v))));
        groups["reactions"]=reactions;

        // ---- Scenes
        var timing=new StackPanel();
        Slide(timing,"scenes","petChance","Rare scene chance",s.PetReactionChance,0,100,v=>s.PetReactionChance=(int)v,"%");
        Slide(timing,"scenes","petPause","Pause between rare scenes",s.PetReactionCooldownSeconds,10,600,v=>s.PetReactionCooldownSeconds=(int)v,"s",10);
        var scenes=new StackPanel();
        scenes.Children.Add(PageCard("Scenes¦pet tab",
            Row("Rare pet scenes","Occasional scenes during eligible events.",Toggle("scenes","petRare","Rare pet scenes",s.PetRareReactions,v=>s.PetRareReactions=v)),
            CardRow(timing),
            Row("Preview pet animations","Try sample reactions and timer phases.",Action("scenes","petAnimations","Preview pet animations","Open animation player",OpenIslandPetStudio))));
        groups["scenes"]=scenes;

        // ---- Fitting room
        void Show(string group)
        {
            petTab=group;
            foreach(var pair in groups)pair.Value.Visibility=pair.Key==group?Visibility.Visible:Visibility.Collapsed;
            foreach(var pair in navs)MarkTile(pair.Value,pair.Key==group);
        }
        Button Nav(string group,string title,double size)
        {
            var art=PetOrb(s,size);
            art.ReduceMotion=true;
            var tile=PetTile(art,title,null,false,()=>Show(group));
            AutomationProperties.SetAutomationId(tile,"pet-tab:"+group);
            tile.Margin=new(0,0,0,12);
            navs[group]=tile;
            return tile;
        }
        var left=new StackPanel();
        left.Children.Add(Nav("character","Character¦pet tab",64));
        left.Children.Add(Nav("accessories","Accessories¦pet tab",64));
        var right=new StackPanel();
        right.Children.Add(Nav("reactions","Reactions¦pet tab",64));
        right.Children.Add(Nav("scenes","Scenes¦pet tab",64));

        var podium=new Ellipse{Width=300,Height=44,Fill=SettingsTheme.CardRaised,Stroke=SettingsTheme.NeutralAccent,StrokeThickness=1,
            VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,0,0,62),IsHitTestVisible=false};
        orb.VerticalAlignment=VerticalAlignment.Bottom;orb.HorizontalAlignment=HorizontalAlignment.Center;orb.Margin=new(0,0,0,76);
        var chip=new Border{Child=caption,Background=SettingsTheme.FloatingSurface,CornerRadius=new(10),Padding=new(12,6,12,7),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new(14)};
        var stroke=PagePill("Pet¦button",()=>orb.PlayPetCue(PetCue.Menu));
        stroke.HorizontalAlignment=HorizontalAlignment.Center;stroke.VerticalAlignment=VerticalAlignment.Bottom;stroke.Margin=new(0,0,0,14);
        AutomationProperties.SetAutomationId(stroke,"pet-stroke");
        var stage=new Border{Height=360,CornerRadius=new(24),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=PetStudio.EmbeddedStageSurface(),
            ClipToBounds=true,Child=new Grid{Children={podium,orb,chip,stroke}}};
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

    private static AssistantOrb PetOrb(Settings source,double size)=>new()
    {
        PreviewSettings=source,Character=source.PetCharacter,PreviewMode=true,Presentation=PetPresentation.FullCharacter,
        Width=size,Height=size,TrackPointerLocally=false,IsHitTestVisible=false,
        ReduceMotion=source.ReduceMotion||source.PetEditorReduceMotion
    };

    // A picture with its name under it. Only the chosen tiles carry the accent outline.
    private static Button PetTile(FrameworkElement art,string title,string? note,bool chosen,Action action)
    {
        var body=new StackPanel();
        art.HorizontalAlignment=HorizontalAlignment.Center;art.Margin=new(0,8,0,6);
        body.Children.Add(art);
        var name=UI.Caption(title,13,SettingsTheme.Bone);
        name.FontWeight=FontWeights.SemiBold;name.TextAlignment=TextAlignment.Center;name.TextWrapping=TextWrapping.Wrap;name.Margin=new(6,0,6,note==null?8:0);
        body.Children.Add(name);
        if(note!=null)
        {
            var hint=UI.Caption(note,11,SettingsTheme.Quiet);
            hint.TextAlignment=TextAlignment.Center;hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new(6,2,6,8);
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

    private static void MarkTile(Button tile,bool chosen)
    {
        tile.BorderThickness=new(chosen?2:1);
        tile.BorderBrush=chosen?SettingsTheme.NeutralAccent:SettingsTheme.LineSoft;
    }
}
