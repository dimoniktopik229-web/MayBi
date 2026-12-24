using System;
using System.Windows.Controls;

namespace MayBi;

// Window arranging and the middle mouse button on MayStage cards.
internal sealed partial class MayStageWindow
{
    // After a card brings its window forward, move it clear of the Stage.
    internal void ArrangeAfterSelection(DockWindow window,DockWindowActionStatus status)
    {
        if(coordinator.Fixture||coordinator.Headless||status!=DockWindowActionStatus.Activated)return;
        string mode=MayStageArrange.Choice(app.Settings.MayStageArrange);
        if(mode=="Off")return;
        Arrange(window,mode);
    }
    private bool Arrange(DockWindow window,string mode)
    {
        if(coordinator.Fixture||coordinator.Headless||!DockWindowCatalog.Valid(window))return false;
        return MayStageArrange.Apply(window.Handle,WorkPixels,DesiredPixels,SurfaceSettings.MayStageEdge=="Left",mode,app.Settings.MayStageArrangeGap*Scale);
    }
    private void AppendArrangeMenu(ContextMenu menu,DockWindow window)
    {
        if(window.Minimized)return;
        var parent=new MenuItem{Header=Localization.Text("Arrange window")};
        void Item(string name,string mode)
        {
            var item=new MenuItem{Header=Localization.Text(name)};
            item.Click+=(_,_)=>{CloseStageMenu();Arrange(window,mode);};
            parent.Items.Add(item);
        }
        Item("Move beside MayStage","Aside");Item("Center in free space","Center");Item("Fill free space","Fill");
        menu.Items.Add(parent);
    }

    private DockWindowIdentity middleTarget;
    // A middle click on a single card closes or minimizes its window,
    // like closing a browser tab. Collapsed stacks and the active chip ignore it.
    internal bool CaptureMiddleDown(IntPtr position)
    {
        middleTarget=default;
        string action=MayStagePolicy.Choice(MayStagePolicy.MiddleClick(app.Settings,SurfaceSettings),MayStagePolicy.MiddleClickActions);
        if(action=="None"||CardAt(position) is not {IsChip:false} card)return false;
        if(visual.TryGetValue(card.Window.Handle,out var visualCard)&&visualCard.Dimensions.Stack)return false;
        middleTarget=new(card.Window.Handle,card.Window.Pid);
        return true;
    }
    internal bool CaptureMiddleUp(IntPtr position)
    {
        var target=middleTarget;middleTarget=default;
        if(target.Handle==IntPtr.Zero)return false;
        if(CardAt(position) is not {IsChip:false} card||!target.Matches(card.Window))return true;
        string action=MayStagePolicy.Choice(MayStagePolicy.MiddleClick(app.Settings,SurfaceSettings),MayStagePolicy.MiddleClickActions);
        if(coordinator.Fixture){DiagnosticMiddleAction=action;return true;}
        if(action=="Close")coordinator.CloseWindow(card.Window);
        else if(action=="Minimize"&&!card.Window.Minimized)coordinator.Minimize(card.Window);
        return true;
    }
    internal string DiagnosticMiddleAction {get;private set;}="";
}
