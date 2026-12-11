using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// Small comforts for everyday library use: matched text is highlighted while
// searching, tiles lift gently under the pointer, typing anywhere searches and
// the item menu can reveal a file or start it as administrator.
internal sealed partial class MayDockLibraryWindow
{
    private const double TileLift=1.06;
    private static Brush SearchMatch=>Accessibility.HighContrast?SystemColors.HighlightTextBrush:UI.Brush("#9CC4E9");

    private const int LibraryArtworkPixels=256;
    private int artworkPrefetchVersion;

    // One high-resolution cached source serves every display density; custom
    // icons and internet shortcuts need a file read to name their artwork.
    private static async Task<string> LibraryArtworkKey(Shortcut item,string? custom)
        =>custom!=null||Path.GetExtension(item.Target).Equals(".url",StringComparison.OrdinalIgnoreCase)
            ?await Task.Run(()=>MayDockLibraryIcons.ArtworkKey(item,custom,LibraryArtworkPixels))
            :MayDockLibraryPolicy.Id(item)+"|"+LibraryArtworkPixels;

    // Warm the next and previous pages while the library is idle so turning a
    // page shows icons at once. The shared cache keeps one request per icon.
    private void PrefetchNeighbourArtwork()
    {
        if(closed||coordinator.Fixture||dragging)return;
        int version=++artworkPrefetchVersion;
        var neighbours=new[]{pageIndex+1,pageIndex-1}.Where(i=>i>=0&&i<shown.Count).SelectMany(i=>shown[i]).ToArray();
        // Never push the visible page out of the bounded cache.
        if(neighbours.Length==0||neighbours.Length+shown[pageIndex].Count>MayDockLibraryArtworkCache.Limit/2)return;
        _=Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(async()=>
        {
            foreach(var item in neighbours)
            {
                if(closed||version!=artworkPrefetchVersion)return;
                try
                {
                    string? custom=DockPersonalization.Icon(app.Settings,MayDockLibraryPolicy.Id(item));
                    string key=await LibraryArtworkKey(item,custom);
                    if(closed||version!=artworkPrefetchVersion)return;
                    await LoadLibraryArtwork(item,custom,key,LibraryArtworkPixels);
                }
                catch(Exception ex){if(!closed)app.Store.Log(ex);}
            }
        }));
    }

    private void ApplySearchHighlight(TextBlock title,string name)
    {
        if(!Filtering||MayDockLibrarySearch.Highlight(name,search.Text) is not {} match)return;
        title.Inlines.Clear();
        if(match.Start>0)title.Inlines.Add(new Run(name[..match.Start]));
        title.Inlines.Add(new Run(name.Substring(match.Start,match.Length)){FontWeight=FontWeights.SemiBold,Foreground=SearchMatch});
        if(match.Start+match.Length<name.Length)title.Inlines.Add(new Run(name[(match.Start+match.Length)..]));
    }

    private void AttachTileLift(Button button,FrameworkElement content)
    {
        if(Editing)return;
        var scale=new ScaleTransform(1,1);content.RenderTransformOrigin=new(.5,.5);content.RenderTransform=scale;
        void Update()
        {
            double target=!dragging&&!Editing&&(button.IsMouseOver||button.IsKeyboardFocused)?TileLift:1;
            if(!LibraryMotionEnabled){scale.BeginAnimation(ScaleTransform.ScaleXProperty,null);scale.BeginAnimation(ScaleTransform.ScaleYProperty,null);scale.ScaleX=scale.ScaleY=target;return;}
            AnimateLibraryValue(scale,ScaleTransform.ScaleXProperty,target,140);
            AnimateLibraryValue(scale,ScaleTransform.ScaleYProperty,target,140);
        }
        button.MouseEnter+=(_,_)=>Update();button.MouseLeave+=(_,_)=>Update();
        button.GotKeyboardFocus+=(_,_)=>Update();button.LostKeyboardFocus+=(_,_)=>Update();
        // A drag captures the pointer; settle the tile so the drag image is not enlarged.
        button.GotMouseCapture+=(_,_)=>{if(dragging){scale.BeginAnimation(ScaleTransform.ScaleXProperty,null);scale.BeginAnimation(ScaleTransform.ScaleYProperty,null);scale.ScaleX=scale.ScaleY=1;}};
    }

    // Esc first clears a search, then closes the library.
    private bool ClearSearchKey(KeyEventArgs e)
    {
        if(e.Key!=Key.Escape||settingsOpen||!Filtering)return false;
        search.Clear();search.Focus();e.Handled=true;return true;
    }

    // Typing while the library is open starts a search without clicking the box first.
    private void TypeToSearch(object sender,TextCompositionEventArgs e)
    {
        if(Editing||settingsOpen||widgetPicker!=null||search.IsKeyboardFocusWithin||Keyboard.FocusedElement is TextBoxBase or ComboBox or ComboBoxItem or PasswordBox||string.IsNullOrWhiteSpace(e.Text)||char.IsControl(e.Text[0]))return;
        if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)||Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))return;
        search.Focus();search.Text+=e.Text;search.CaretIndex=search.Text.Length;e.Handled=true;
    }

    private static string? LocalTarget(Shortcut item)
    {
        if(item.AppId!=null||string.IsNullOrWhiteSpace(item.Target))return null;
        try
        {
            string target=Environment.ExpandEnvironmentVariables(item.Target.Trim());
            if(Uri.TryCreate(target,UriKind.Absolute,out var uri)&&!uri.IsFile)return null;
            return Path.IsPathRooted(target)&&(File.Exists(target)||Directory.Exists(target))?target:null;
        }
        catch(ArgumentException){return null;}
    }

    private void AddFileChoices(ContextMenu choice,Shortcut item)
    {
        if(LocalTarget(item) is not {} target)return;
        AddMenu(choice,"Open file location",()=>
        {
            if(!ExplorerLaunch.TryRevealItem(target))app.Notify(Localization.Text("Could not open item"),Localization.Text("The folder could not be opened."));
        });
        string extension=Path.GetExtension(target);
        if(extension.Equals(".exe",StringComparison.OrdinalIgnoreCase)||extension.Equals(".lnk",StringComparison.OrdinalIgnoreCase))
            AddMenu(choice,"Run as administrator",()=>{Close();coordinator.OpenAsAdministrator(item,target);});
    }

    /// <summary>Puts every unlocked icon on this page back onto whole grid cells.</summary>
    private void AlignPageToGrid()
    {
        if(!Editing||All||Filtering||shown.Count<=pageIndex)return;
        MayDockLibraryPolicy.EnsurePersonalPages(app.Settings,Capacity);
        RememberLayout();
        if(CurrentPageSettings is not {} page)return;
        if(MayDockLibraryPolicy.AlignPage(app.Settings,page,shown[pageIndex],columns,rows)){coordinator.SaveLibrary();Render();}
    }
}
