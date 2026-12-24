using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal sealed partial class MayDockWindow
{
    private const int FolderPreviewLimit=4;

    private void SetAppGroupTooltip(Button button,MayDockAppGroup group,string caption)
    {
        string summary=caption+" · "+Localization.Text(group.Kind==MayDockAppGroupKind.Folder?"Application folder":"Launch set")+" · "+group.Items.Count;
        SetTooltip(button,caption);
        if(group.Kind!=MayDockAppGroupKind.Folder)return;
        var tooltip=new ToolTip
        {
            Content=summary,Tag=summary,PlacementTarget=button,Placement=DockPlacement.InwardPopup(SurfaceSettings.MayDockEdge),
            Background=MayFinderAppearance.Surface,BorderBrush=MayFinderAppearance.Line,Foreground=MayFinderAppearance.Ink,
            IsHitTestVisible=false,Focusable=false
        };
        button.ToolTip=tooltip;
        SetFolderTooltipDelay(button);
        button.ToolTipOpening+=(_,args)=>
        {
            // Without the picture of the folder the name capsule is enough.
            if(!SurfaceSettings.MayDockFolderHoverPreview||Dragging||dragOver||openMenu?.IsOpen==true||manualPreview&&windowPreview?.IsVisible==true){args.Handled=true;return;}
            if(SurfaceSettings.MayDockFolderHoverPreview&&windowPreview?.IsVisible==true)ClosePreview();
        };
        tooltip.Opened+=(_,_)=>{HideName(false);tooltip.Content=SurfaceSettings.MayDockFolderHoverPreview?AppFolderPreview(group,caption,summary):summary;};
        tooltip.Closed+=(_,_)=>{if(!tooltip.IsOpen)tooltip.Content=summary;};
        button.PreviewMouseDown+=(_,_)=>tooltip.IsOpen=false;
    }

    private void SetFolderTooltipDelay(Button button)
    {
        bool preview=SurfaceSettings.MayDockFolderHoverPreview;
        ToolTipService.SetInitialShowDelay(button,preview?SurfaceSettings.MayDockPreviewDelayMs:220);
        // A folder preview keeps its own delay even if a different tooltip was just visible.
        ToolTipService.SetBetweenShowDelay(button,preview?0:100);
        if(!preview&&button.ToolTip is ToolTip open)
        {
            open.Content=open.Tag;
            open.IsOpen=false;
        }
    }

    private void CloseFolderTooltips()
    {
        foreach(var button in groupItems.Values.OfType<Button>())
            if(button.ToolTip is ToolTip {IsOpen:true} tooltip)tooltip.IsOpen=false;
    }

    private FrameworkElement AppFolderPreview(MayDockAppGroup group,string caption,string summary)
    {
        var members=DockAppGroupPolicy.Members(app.Settings,group);
        if(members.Count==0)return UI.Text(summary,11,MayFinderAppearance.Ink);
        var list=new StackPanel{MinWidth=144,MaxWidth=245};
        var heading=UI.Text(caption+(members.Count>FolderPreviewLimit?Localization.Format(" · +{0} more",members.Count-FolderPreviewLimit):""),12,MayFinderAppearance.Ink);
        heading.FontWeight=FontWeights.SemiBold;heading.TextTrimming=TextTrimming.CharacterEllipsis;heading.Margin=new(0,0,0,3);list.Children.Add(heading);
        foreach(var item in members.Take(FolderPreviewLimit))
        {
            var row=new DockPanel{Margin=new(0,3,0,0),LastChildFill=true};
            var icon=DockAppGroupArtwork.AppIcon(app,item,19,SurfaceSettings);icon.Margin=new(0,0,7,0);DockPanel.SetDock(icon,Dock.Left);row.Children.Add(icon);
            var name=DockPersonalization.Name(SurfaceSettings,DockPinPolicy.Identity(item),item.Name);
            var text=UI.Text(name,11,MayFinderAppearance.Ink);text.TextWrapping=TextWrapping.NoWrap;text.TextTrimming=TextTrimming.CharacterEllipsis;text.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(text);
            list.Children.Add(row);
        }
        return list;
    }
}
