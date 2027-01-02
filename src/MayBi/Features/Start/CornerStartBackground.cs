using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal sealed partial class CornerStartWindow
{
    private Grid? startPhoto;
    private Button? pinStartButton;
    private ContextMenu? startBackgroundMenu;
    private bool backgroundEditorActive;
    private int backgroundGeneration;
    private string paintedBackground="";
    internal string BackgroundImagePath {get;private set;}="";
    internal bool StartPinned=>startPinned;
    internal ContextMenu? BackgroundMenu=>startBackgroundMenu;
    internal FrameworkElement? BackgroundVisual=>startPhoto;
    private Thickness StartPhotoMargin=>new((searchMode?0:CornerStartVisual.RailWidth)+content.Margin.Left,content.Margin.Top,content.Margin.Right,content.Margin.Bottom);
    private void BuildStartBackgroundMenu()
    {
        content.Background=Brushes.Transparent;
        startBackgroundMenu=new ContextMenu{PlacementTarget=content};
        var background=new MenuItem{Header=Localization.Text("Customize Start background"),Icon=StartLineIcons.Create("photo-style",17)};
        UI.LocalizedName(background,"Customize Start background");background.Click+=(_,_)=>EditStartBackground();startBackgroundMenu.Items.Add(background);
        var settings=new MenuItem{Header=Localization.Text("Start settings"),Icon=StartLineIcons.Create("settings",17)};
        UI.LocalizedName(settings,"Start settings");settings.Click+=(_,_)=>Run(()=>app.ShowSettings("StartMenu"));startBackgroundMenu.Items.Add(settings);
        content.ContextMenu=startBackgroundMenu;
        AddQuickSettings(startBackgroundMenu);
    }
    private async void RefreshStartBackground()
    {
        var settings=app.Settings;
        string key=string.Join("|",settings.StartBackgroundPath,settings.StartBackgroundDim,settings.StartBackgroundSaturation,settings.StartBackgroundOpacity,settings.StartBackgroundBlur,settings.StartBackgroundFit,MayFinderAppearance.EffectiveStyle,Accessibility.HighContrast);
        if(startPhoto!=null&&key==paintedBackground)return;
        int generation=++backgroundGeneration;BitmapSource? source=null;
        if(settings.StartBackgroundPath.Length>0)
            try{source=await Task.Run(()=>StartBackground.LoadFile(settings.StartBackgroundPath));}catch(Exception ex){app.Store.Log(ex);}
        if(disposed||generation!=backgroundGeneration)return;
        if(startPhoto!=null)root.Children.Remove(startPhoto);
        startPhoto=StartBackground.Surface(settings,source);startPhoto.Margin=StartPhotoMargin;
        startPhoto.VerticalAlignment=VerticalAlignment.Top;startPhoto.Opacity=content.Opacity;root.Children.Insert(root.Children.IndexOf(skin)+1,startPhoto);paintedBackground=key;BackgroundImagePath=source==null?"":settings.StartBackgroundPath;
    }
    private void EditStartBackground()
    {
        if(backgroundEditorActive)return;
        backgroundEditorActive=true;
        try
        {
            var editor=new StartBackgroundWindow(this,app);editor.ShowDialog();
        }
        finally{backgroundEditorActive=false;if(opened){Activate();search.Focus();}}
    }
}
