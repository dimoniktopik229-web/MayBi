using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

// Who sits in the Start corner (mockup v3-07): Spark dressed as on the island, Spark in her own outfit,
// or a plain icon. The outfit and the icon colours show only for the choice they belong to.
public sealed partial class SettingsWindow
{
    private void StartPetSettings()
    {
        var who=new Border{Tag="Start mascot",Background=Brushes.Transparent};
        MayFinderAppearance.Preserve(who);
        page.Children.Add(who);
        page.Children.Add(PageCard("Behaviour¦start pet",
            CardRow("Little surprises¦row","A tap on the character sometimes shows a playful message.",
                GestureSwitch("Little surprises",Draft.StartMenuPlayful,v=>Draft.StartMenuPlayful=v)),
            CardRow("Start animations¦row","Opening, dragging and shutting down.",
                StartPill("Preview Start animations","Watch¦start pet",()=>new StartPetPreviewWindow(Draft){Owner=this}.ShowDialog()))));
        Show(null);

        void Show(string? focus)
        {
            var s=Draft;
            string style=CornerStartIcon.Normalize(s.StartMenuIconStyle);
            bool spark=style==CornerStartIcon.SparkStyle,island=s.StartPetOutfit=="Island",windows=style.StartsWith("Windows",StringComparison.Ordinal);
            Button? focused=null;
            Button Tile(string id,Border scene,string title,string? note,bool chosen,Action pick)
            {
                var tile=PetTile(scene,title,note,chosen,()=>{pick();Save();Show(id);},captionLeft:note!=null);
                AutomationProperties.SetAutomationId(tile,id);
                AutomationProperties.SetItemStatus(tile,chosen?Localization.Text("Selected"):"");
                if(id==focus)focused=tile;
                return tile;
            }
            void Dress(string outfit){s.StartMenuIconStyle=CornerStartIcon.SparkStyle;s.StartPetOutfit=outfit;}

            // On the island Spark may be another character; in Start it is always Spark.
            var same=s.CopyForPetPreview();same.SelectPetCharacter("Spark");
            var characters=new UniformGrid{Columns=4,Margin=new(0,0,-8,0)};
            UI.LocalizedName(characters,"Start icon");
            characters.Children.Add(Tile("StartCharacter.Island",PetScene(Color.FromRgb(92,70,148),118,(PetOrb(same,96),0,4)),
                "As on the island","Spark in the same hat",spark&&island,()=>Dress("Island")));
            characters.Children.Add(Tile("StartCharacter.Own",PetScene(Color.FromRgb(150,92,48),118,(PetOrb(spark&&!island?StartDressed(s):StartSample(s),96),0,4)),
                "Spark in her own way","Her own outfit for Start",spark&&!island,()=>Dress("Own")));
            characters.Children.Add(Tile("StartIconOption.Concept10",PetScene(Color.FromRgb(78,82,98),118,(StartIconArt("Concept10",58),0,0)),
                "MayBi icon","Without a character",style=="Concept10",()=>s.StartMenuIconStyle="Concept10"));
            characters.Children.Add(Tile("StartCharacter.Windows",PetScene(Color.FromRgb(44,82,132),118,(StartIconArt(windows?style:"WindowsBlue",50),0,0)),
                "Windows icon","Blue, gray, glass or white",windows,()=>{if(!windows)s.StartMenuIconStyle="WindowsBlue";}));

            var cards=new StackPanel{Children={PageCard("Who sits in Start",CardBlock("Character in the corner","",characters))}};
            if(spark&&!island)
            {
                var outfits=new UniformGrid{Columns=6,Margin=new(0,0,-8,0)};
                UI.LocalizedName(outfits,"Start outfit");
                foreach(string id in SparkAccessories.Ids)
                {
                    bool worn=s.StartPetOutfit=="Own"&&s.StartPetAccessory==id;
                    outfits.Children.Add(Tile("StartOutfit."+id,PetScene(AccessoryTint(id),76,(PetOrb(Wearing(s,id),98),0,19)),SparkAccessories.Caption(id)+"¦outfit",null,worn,()=>
                    {
                        s.StartPetOutfit=worn?"None":"Own";
                        if(!worn)s.StartPetAccessory=id;
                    }));
                }
                cards.Children.Add(PageCard("Outfit for Start",CardBlock("What to wear","A second click takes it off. Spark on the island keeps her own.",outfits)));
            }
            if(windows)
            {
                var colors=new UniformGrid{Columns=4,Margin=new(0,0,-8,0)};
                UI.LocalizedName(colors,"Windows icon color");
                foreach(var (id,title,tint) in new[]{("WindowsBlue","Blue¦icon",Color.FromRgb(44,82,132)),("WindowsGray","Gray¦icon",Color.FromRgb(74,78,86)),("WindowsGlass","Glass¦icon",Color.FromRgb(62,104,116)),("WindowsWhite","White¦icon",Color.FromRgb(74,78,86))})
                    colors.Children.Add(Tile("StartIconOption."+id,PetScene(tint,76,(StartIconArt(id,40),0,0)),title,null,style==id,()=>{if(id=="WindowsWhite"&&s.StartMenuIconStyle!=id)s.StartMenuIconBefore=s.StartMenuIconStyle;s.StartMenuIconStyle=id;}));
                cards.Children.Add(PageCard("Windows icon",CardBlock("Icon color¦start","",colors)));
            }
            who.Child=cards;
            if(focused is {} back)back.Loaded+=(_,_)=>back.Focus();
        }
    }

    private static Settings StartDressed(Settings source)
    {
        if(source.StartPetOutfit!="None")return Wearing(source,SparkAccessories.Normalize(source.StartPetAccessory));
        var plain=source.CopyForPetPreview();
        plain.SelectPetCharacter("Spark");plain.PetSparkAccessories=false;
        return plain;
    }

    // While "her own" is not chosen, its tile shows what a different hat looks like (mockup 12-07).
    private static Settings StartSample(Settings source)
        =>Wearing(source,source.StartPetOutfit=="Own"&&source.StartPetAccessory.Length>0?SparkAccessories.Normalize(source.StartPetAccessory):"Witch");

    private static FrameworkElement StartIconArt(string style,double size)
    {
        var art=CornerStartIcon.Create(new Settings{StartMenuIconStyle=style},size,SettingsTheme.Bone);
        AutomationProperties.SetAutomationId(art,"StartIconChoiceArtwork."+style);
        return art;
    }

    internal static string StartIconCaption(string style)=>style switch
    {
        CornerStartIcon.SparkStyle=>"Spark · seated",
        "WindowsBlue"=>"Windows · blue",
        "WindowsGray"=>"Windows · gray",
        "WindowsGlass"=>"Windows · glass",
        "WindowsWhite"=>"Windows · white",
        _=>"MayBi · concept 10"
    };
}
