using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace MayBi;

// The setup wizard shares the normal native settings presenters. Its examples
// own their collections and artwork, so opening one cannot edit the draft or
// discover applications, decode personal artwork, or invoke a desktop action.
internal static class QuickSetupModulePreviews
{
    internal static FrameworkElement Create(string id,Settings draft)
    {
        var sample=Sample(draft);
        var entry=id switch
        {
            "start"=>new PanelSettingPreview("StartMenu","MayBi Start","Try MayBi Start","TryStart"),
            "dock"=>new PanelSettingPreview("MayDock","MayDock","Enable MayDock","MayDockEnabled"),
            "library"=>new PanelSettingPreview("MayDock","Application library","Library icon size","MayDockLibraryIconSize"),
            "finder"=>new PanelSettingPreview("MayFinder","Capsule sizes","Left capsule size","MayFinderLeftCapsuleWidth"),
            "finder-right"=>new PanelSettingPreview("MayFinder","Capsule sizes","Right capsule size","MayFinderRightCapsuleWidth"),
            "stage"=>new PanelSettingPreview("MayStage","MayStage","Enable MayStage","MayStageEnabled"),
            _=>throw new ArgumentOutOfRangeException(nameof(id),id,"Unknown desktop module preview")
        };
        var source=new Control();
        var visual=PanelSettingPreviewScene.Create(entry,sample,sample,true,source);
        // The native library specimen has its own tabs, pager and zoom. Its app
        // tiles never launch targets; the other scenes remain static examples.
        visual.IsHitTestVisible=id=="library";
        visual.Focusable=false;
        if(id!="library")KeyboardNavigation.SetTabNavigation(visual,KeyboardNavigationMode.None);
        string title=id switch
        {
            "start"=>"MayBi Start","dock"=>"MayDock","library"=>"Application library",
            "finder-right"=>"Right capsule","finder"=>"Left capsule",_=>"MayStage"
        };
        return new PreviewSampleHost(visual,"quick-setup-preview:"+id,title);
    }

    private static Settings Sample(Settings draft)
    {
        var sample=draft.CopyForPreview();
        sample.ReduceMotion=true;
        sample.AnimationMs=0;
        sample.StartMenuEnabled=true;
        sample.StartMenuPhonePanel=false;
        sample.StartBackgroundPath="";
        sample.MayDockEnabled=true;
        sample.MayDockLibraryEnabled=true;
        sample.MayStageEnabled=true;
        sample.MayFinderTrafficEnabled=true;
        sample.MayFinderRightCapsuleEnabled=true;
        if(MayFinderSlotSettings.Normalize(sample.MayFinderLeftSlot)=="Hidden")sample.MayFinderLeftSlot="Network";

        sample.MayDockAppGroups=[];
        sample.MayDockCustomIcons=[];
        sample.MayDockCustomNames=[];
        sample.MayDockItemAppearances=[];
        sample.MayDockItemOrder=[];
        sample.MayDockHiddenUtilities=[];
        sample.MayDockDividers=[];
        sample.MayDockRecentFilesEnabled=false;

        var apps=PanelSettingPreviewScene.QuickSetupSampleApps(sample);
        sample.MayDockPins=apps.Take(4).ToList();
        sample.MayDockLibraryApps=apps.ToList();
        sample.MayDockLibraryCatalog=apps.ToList();
        sample.MayDockLibraryMode="Mine";
        sample.MayDockLibraryPages=[];
        sample.MayDockLibraryPagesInitialized=false;
        sample.MayDockLibraryPersonalInitialized=true;
        sample.MayDockLibraryInitialized=true;
        sample.MayDockLibraryPageBreaks=[];
        sample.MayDockLibraryPositions=[];
        sample.MayDockLibraryItemSizes=[];
        sample.MayDockLibraryAddedAt=[];
        sample.MayDockLibrarySortByCategory=false;
        return sample;
    }
}

internal static partial class PanelSettingPreviewScene
{
    // Seed the presenter's existing per-settings cache with its own synthetic
    // app artwork. Normal Loaded handlers then resolve entirely in memory.
    internal static List<Shortcut> QuickSetupSampleApps(Settings sample)
    {
        var cache=settingsArtwork.GetValue(sample,_=>new());
        var apps=new List<Shortcut>();
        for(int index=0;index<panelApps.Length;index++)
        {
            var shortcut=PanelSampleWindow(index+1,index,L(panelApps[index].Title)).Shortcut;
            apps.Add(shortcut);
            BitmapSource artwork=PanelSampleIcon(index);
            _=cache.GetAsync(MayDockLibraryPolicy.Id(shortcut)+"|256",()=>Task.FromResult<BitmapSource?>(artwork));
        }
        return apps;
    }
}
