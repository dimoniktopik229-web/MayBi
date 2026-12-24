using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MayBi;

internal sealed partial class CornerStartWindow
{
    private Panel? startListBody;
    // Recent items get their own place only when they no longer follow the pinned apps.
    private readonly StackPanel recentApart=new();
    private Panel RecentTarget=>FromDock||StartSections.Arrange(app.Settings.StartSectionOrder).RecentApart?recentApart:entries;

    private void ArrangeSections()
    {
        if(startHeader==null||startSearch==null||startListBody==null||startList is not Grid list||startChips==null)return;
        if(FromDock){ArrangeDock(list);return;}
        if(dockPair?.Parent is Panel pairOwner){dockPair.Children.Clear();pairOwner.Children.Remove(dockPair);startHeader.ClearValue(FrameworkElement.HorizontalAlignmentProperty);startHeader.ClearValue(FrameworkElement.VerticalAlignmentProperty);if(dropFace!=null)dropFace.Visibility=app.Settings.StartShowGreeting?Visibility.Visible:Visibility.Hidden;if(finderStartWidgets!=null)Grid.SetColumn(finderStartWidgets,0);}
        var plan=StartSections.Arrange(app.Settings.StartSectionOrder);
        FrameworkElement? Element(string id)=>id switch
        {"Greeting"=>startHeader,"Search"=>startSearch,"Pinned"=>entries,"Recent"=>recentApart,"Monitoring"=>finderStartWidgets,"Tools"=>startChips,_=>null};
        foreach(var element in StartSections.Ids.Select(Element))
            if(element?.Parent is Panel owner)owner.Children.Remove(element);
        for(int row=0;row<plan.Top.Length;row++)
        {var element=Element(plan.Top[row])!;Grid.SetRow(element,row);content.Children.Add(element);}
        foreach(var id in plan.List)
        {
            if(Element(id) is not {} element)continue;
            if(id=="Greeting")element.Margin=new(0,20,0,0);else if(id=="Search")element.Margin=new(0,14,0,0);
            startListBody.Children.Add(element);
        }
        if(plan.ToolsFixed){Grid.SetRow(startChips,1);list.Children.Add(startChips);}
        if(finderStartWidgets!=null)finderStartWidgets.Visibility=!searchMode&&app.Settings.StartShowMonitoring?Visibility.Visible:Visibility.Collapsed;
        ShowSearchBox();
    }
    // A hidden search box comes back as soon as the person types.
    private void ShowSearchBox()
    {if(startSearch!=null)startSearch.Visibility=app.Settings.StartShowSearch||search.Text.Length>0?Visibility.Visible:Visibility.Collapsed;}
    private void RevealSearchOnTyping(KeyEventArgs e)
    {
        if(app.Settings.StartShowSearch||!opened||startSearch==null||startSearch.Visibility==Visibility.Visible||powerFlyout!=null)return;
        if(Keyboard.Modifiers is not (ModifierKeys.None or ModifierKeys.Shift)||e.Key is not (>=Key.A and <=Key.Z or >=Key.D0 and <=Key.D9 or >=Key.NumPad0 and <=Key.NumPad9))return;
        startSearch.Visibility=Visibility.Visible;startSearch.UpdateLayout();search.Focus();
    }
}
