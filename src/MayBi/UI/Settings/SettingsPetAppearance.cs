using System;
using System.Windows;
using System.Windows.Controls;
namespace MayBi;
public sealed partial class SettingsWindow
{
    private void PetAppearanceSettings()
    {
        var s=Draft;
        var reactions=new StackPanel();
        reactions.Children.Add(UI.Caption("Character",12,UI.Muted));
        var character=new ComboBox{ItemsSource=Array.ConvertAll(PetCharacters.Ids,PetCharacters.Caption),ItemTemplate=Localization.OptionTemplate,SelectedIndex=Array.IndexOf(PetCharacters.Ids,PetCharacters.Normalize(s.PetCharacter))};UI.LocalizedName(character,"Pet character");
        var characterPreview=new AssistantOrb{PreviewSettings=s,Character=s.PetCharacter,Width=64,Height=64,ReduceMotion=true,PreviewMode=true,IsHitTestVisible=false,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(0,8,0,8)};
        bool syncingCharacter=false;
        character.SelectionChanged+=(_,_)=>{if(syncingCharacter||character.SelectedIndex<0)return;s.SelectPetCharacter(PetCharacters.Ids[character.SelectedIndex]);Save();Navigate(current);};
        void SyncCharacter()
        {
            syncingCharacter=true;
            try{character.SelectedIndex=Array.IndexOf(PetCharacters.Ids,PetCharacters.Normalize(s.PetCharacter));characterPreview.Character=s.PetCharacter;characterPreview.InvalidateVisual();}
            finally{syncingCharacter=false;}
        }
        reactions.Loaded+=(_,_)=>{ShortcutDraftChanged-=SyncCharacter;ShortcutDraftChanged+=SyncCharacter;SyncCharacter();};
        reactions.Unloaded+=(_,_)=>ShortcutDraftChanged-=SyncCharacter;
        reactions.Children.Add(character);reactions.Children.Add(characterPreview);
        reactions.Children.Add(LazyToolSettings("tools-pet-editor"));
        reactions.Children.Add(UI.Caption("Each pet keeps its own appearance and reactions.",11,UI.Muted));
        reactions.Children.Add(UI.CaptionButton("Preview pet animations",()=>new PetAnimationPreviewWindow(Draft){Owner=this}.ShowDialog()));
        reactions.Children.Add(UI.Caption("Ordinary reactions play directly. Chance and pause apply only to rare scenes.",11,UI.Muted));reactions.Children.Add(Check("Live pet reactions",s.PetLiveReactions,v=>s.PetLiveReactions=v));reactions.Children.Add(Check("Rare pet scenes",s.PetRareReactions,v=>s.PetRareReactions=v));
        AddSlider(reactions,"Rare scene chance",s.PetReactionChance,0,100,v=>s.PetReactionChance=(int)v,"%",1);AddSlider(reactions,"Pause between rare scenes",s.PetReactionCooldownSeconds,10,600,v=>s.PetReactionCooldownSeconds=(int)v," s",10);
        reactions.Children.Add(UI.Caption("Timer appearance",12,UI.Muted));var appearances=new ComboBox{ItemsSource=new[]{"Auto","Liquid glass","Soft spring","Quiet appearance"},ItemTemplate=Localization.OptionTemplate};var appearanceIds=new[]{"Auto","Liquid","Spring","Quiet"};appearances.SelectedIndex=Math.Max(0,Array.IndexOf(appearanceIds,s.PowerTimerAppearance));UI.LocalizedName(appearances,"Timer appearance");appearances.SelectionChanged+=(_,_)=>{if(appearances.SelectedIndex>=0){s.PowerTimerAppearance=appearanceIds[appearances.SelectedIndex];Save();}};reactions.Children.Add(appearances);
        reactions.Children.Add(UI.Caption("Rare reactions are sampled once per real event, with a pause and no consecutive repeats. Timer urgency and assistant status take priority.",11,UI.Muted));page.Children.Add(Section("Pet appearance",reactions));
    }
}
