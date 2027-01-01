using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// The list view shows every application in the current scope as one calm,
// scrollable column: artwork, name and category. It is switched from the
// library header, remembered between visits, and makes way for the grid
// while the layout editor is open, because arranging pages needs the grid.
internal sealed partial class MayDockLibraryWindow
{
    private const double ListRowHeight=52,ListArtwork=32,ListMaxWidth=760;
    private Button? viewToggle;
    private ItemsControl? listView;
    private ScrollViewer? listScroll;
    private string listSignature="";

    private bool ListMode=>app.Settings.MayDockLibraryView=="List"&&!settingsOpen;

    private Button BuildViewToggle()
    {
        viewToggle=Tool("Library view","",ToggleLibraryView,42);
        UpdateViewToggle();
        return viewToggle;
    }

    private void UpdateViewToggle()
    {
        if(viewToggle==null)return;
        bool list=app.Settings.MayDockLibraryView=="List";
        // The button shows the view it switches to, like a light switch label.
        viewToggle.Content=Icons.Create(list?"tiles":"rows",20,Ink);
        string next=Localization.Text(list?"Show as grid":"Show as list");
        viewToggle.ToolTip=next;System.Windows.Automation.AutomationProperties.SetName(viewToggle,next);
        viewToggle.IsEnabled=!settingsOpen;
    }

    private void ToggleLibraryView()
    {
        app.Settings.MayDockLibraryView=app.Settings.MayDockLibraryView=="List"?"Grid":"List";
        coordinator.SaveLibrary();listSignature="";Render();
    }

    private ItemsControl BuildListView()
    {
        var template=new ControlTemplate(typeof(ItemsControl));
        var scroll=new FrameworkElementFactory(typeof(ScrollViewer));
        scroll.SetValue(ScrollViewer.CanContentScrollProperty,true);
        scroll.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty,ScrollBarVisibility.Disabled);
        scroll.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty,ScrollBarVisibility.Auto);
        scroll.SetValue(FocusableProperty,false);
        scroll.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        template.VisualTree=scroll;
        listView=new ItemsControl{Template=template,Focusable=false,Visibility=Visibility.Collapsed,MaxWidth=ListMaxWidth,
            HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,
            ItemsPanel=new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)))};
        // Rows are created up front but only joined to the screen when they
        // scroll into view, so artwork loads lazily even for long catalogs.
        VirtualizingPanel.SetIsVirtualizing(listView,true);
        VirtualizingPanel.SetScrollUnit(listView,ScrollUnit.Pixel);
        KeyboardNavigation.SetDirectionalNavigation(listView,KeyboardNavigationMode.Contained);
        UI.LocalizedName(listView,"Applications as a list");
        listView.Loaded+=(_,_)=>listScroll=FindListScroll();
        return listView;
    }

    private ScrollViewer? FindListScroll()
    {
        if(listView==null||VisualTreeHelper.GetChildrenCount(listView)==0)return null;
        return VisualTreeHelper.GetChild(listView,0) as ScrollViewer;
    }

    private void RenderListView(int count)
    {
        if(listView==null)return;
        UpdateViewToggle();
        bool list=ListMode&&count>0;
        var grid=list?Visibility.Hidden:Visibility.Visible;
        tiles.Visibility=widgetLayer.Visibility=decorationLayer.Visibility=grid;
        UpdateLibraryWidgetDemand();
        pages.Visibility=ListMode?Visibility.Hidden:Visibility.Visible;
        listView.Visibility=list?Visibility.Visible:Visibility.Collapsed;
        if(!list){listSignature="";return;}
        var items=shown.SelectMany(page=>page).ToList();
        string signature=string.Join("\n",items.Select(MayDockLibraryPolicy.Id))+"\n"+search.Text+"\n"+MayDockCategorization.IsReady+"\n"+app.Settings.MayDockLibraryIconShape+"\n"+Localization.Text("Search")+"\n"+string.Join(",",items.Select(MayDockLibraryPolicy.Id).Where(id=>MayDockLibraryNew.IsNew(app.Settings,id)));
        if(signature==listSignature)return;
        listSignature=signature;
        listView.Items.Clear();
        foreach(var item in items)listView.Items.Add(ListRow(item));
        (listScroll??=FindListScroll())?.ScrollToTop();
    }

    private Button ListRow(Shortcut item)
    {
        string id=MayDockLibraryPolicy.Id(item);
        string name=DockPersonalization.Name(app.Settings,id,item.Name);
        var button=ButtonFrame(name,true);button.Tag=id;button.Height=ListRowHeight;button.Margin=new(0,2,0,2);
        button.HorizontalAlignment=button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var content=new Grid{Margin=new(12,0,14,0),VerticalAlignment=VerticalAlignment.Center};
        content.ColumnDefinitions.Add(new(){Width=GridLength.Auto});content.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});content.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var artwork=DockIconVisual.Create(ListArtwork,true,"nav-launch",Muted);artwork.Tag=id;artwork.Margin=new(0,0,14,0);artwork.VerticalAlignment=VerticalAlignment.Center;
        ApplyLibraryArtwork(artwork);content.Children.Add(artwork);
        var title=new TextBlock{Text=name,Foreground=Ink,FontSize=14,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap};
        ApplySearchHighlight(title,name);Grid.SetColumn(title,1);content.Children.Add(title);
        var right=new Grid{VerticalAlignment=VerticalAlignment.Center};
        right.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        right.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        Grid.SetColumn(right,2);content.Children.Add(right);
        bool isNew=IsNewApp(id);
        if(isNew)right.Children.Add(NewPill());
        string? category=MayDockCategorization.IsReady||coordinator.Fixture
            ?MayDockCategorization.Category(item,app.Settings):null;
        if(category!=null)
        {
            var chip=CategoryChip(category);
            Grid.SetColumn(chip,1);right.Children.Add(chip);
        }
        // The content presenter uses the actual viewport slot after the
        // scrollbar and button border; never feed its width back on resize.
        button.ToolTip=name+(category==null?"":" · "+Localization.Text(category))+
            (isNew?" · "+Localization.Text("New app"):"");
        button.Content=content;
        bool loading=false;
        button.Loaded+=async(_,_)=>{if(loading||artwork.Child is Image||DockIconVisual.IsShared(artwork))return;loading=true;try
        {
            string? custom=DockPersonalization.Icon(app.Settings,id);
            string key=await LibraryArtworkKey(item,custom);
            if(closed||!button.IsLoaded)return;
            var loaded=await LoadLibraryArtwork(item,custom,key,LibraryArtworkPixels);
            if(!closed&&button.IsLoaded&&loaded.Source is {} source)
            {
                var appearance=DockAppearancePolicy.Get(app.Settings,id) with{SizePercent=100,Alignment="Center"};
                bool shared=app.Settings.MayDockSharedAppIcons&&DockIconVisual.SharedAppEligible(item,loaded.Custom,appearance);
                DockIconVisual.SetImage(artwork,source,ListArtwork,true,shared);ApplyLibraryArtwork(artwork);
            }
        }catch(Exception ex){if(!closed)app.Store.Log(ex);}finally{loading=false;}};
        button.Click+=(_,_)=>Launch(item);
        button.ContextMenuOpening+=(_,e)=>{e.Handled=true;ShowItemMenu(button,item);};
        button.ContextMenu=new ContextMenu();
        return button;
    }

    /// <summary>Keys that mean something different in the list: paging scrolls, and Down or Enter in search reach the first row.</summary>
    private bool ListKey(KeyEventArgs e)
    {
        if(!ListMode||listView==null||listView.Items.Count==0)return false;
        if(e.Key is Key.PageDown or Key.PageUp&&!Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            var scroll=listScroll??=FindListScroll();
            if(e.Key==Key.PageDown)scroll?.PageDown();else scroll?.PageUp();
            e.Handled=true;return true;
        }
        if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)&&e.Key is Key.Left or Key.Right){e.Handled=true;return true;}
        if(search.IsKeyboardFocusWithin)
        {
            if(e.Key==Key.Down&&listView.Items[0] is Button first){first.Focus();e.Handled=true;return true;}
            if(e.Key==Key.Enter&&shown.SelectMany(p=>p).FirstOrDefault() is {} top){Launch(top);e.Handled=true;return true;}
        }
        return false;
    }

    internal (bool List,int Rows,string[] Names) DiagnosticListView()
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();
        return (listView?.Visibility==Visibility.Visible,listView?.Items.Count??0,
            listView?.Items.OfType<Button>().Select(b=>System.Windows.Automation.AutomationProperties.GetName(b)).ToArray()??[]);
    }
}
