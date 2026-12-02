using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MayBi;

internal sealed partial class MayDockLibraryWindow
{
    private readonly HashSet<string> batchIds=new(StringComparer.OrdinalIgnoreCase);
    private string? batchPage;
    private readonly StackPanel batchTools=new(){Margin=new(0,10,0,8)};
    private readonly TextBlock batchCount=new(){Foreground=Muted,FontSize=12,Margin=new(0,6,0,2),TextWrapping=TextWrapping.Wrap};
    private Slider batchSize=null!;
    private Button batchRow=null!,batchColumn=null!;

    private void EnsureBatchPage()
    {
        string? page=CurrentPageSettings?.Id;
        if(batchPage!=page||All||!Editing){batchPage=page;batchIds.Clear();}
        if(CurrentPageSettings is {} p)batchIds.RemoveWhere(id=>!p.AppIds.Contains(id,StringComparer.OrdinalIgnoreCase));
    }
    private void SetBatchSelection(string id,bool additive)
    {
        EnsureBatchPage();
        if(!additive){batchIds.Clear();batchIds.Add(id);selectedId=id;}
        else if(batchIds.Remove(id)){selectedId=batchIds.FirstOrDefault();}
        else{batchIds.Add(id);selectedId=id;}
    }
    private bool BatchSelected(string id)=>Editing&&(batchIds.Contains(id)||id.Equals(selectedId,StringComparison.OrdinalIgnoreCase));
    private void PaintBatchSelection()
    {
        foreach(var button in visibleButtons)
        {
            bool marked=button.Tag is string key&&BatchSelected(key);
            button.BorderBrush=marked?Ink:System.Windows.Media.Brushes.Transparent;button.Background=marked?Fill:System.Windows.Media.Brushes.Transparent;
        }
    }
    private void BuildBatchEditor(Panel parent,Func<Panel,string,int,int,Action<int>,string?,Slider> scale)
    {
        parent.Children.Add(batchTools);
        var label=new TextBlock{Text=Localization.Text("Select multiple icons with Ctrl+click"),Foreground=Muted,FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new(0,0,0,6)};
        batchTools.Children.Add(label);batchTools.Children.Add(batchCount);
        var pick=new WrapPanel();batchTools.Children.Add(pick);
        EditorAction(pick,"Select all on this page",()=>
        {EnsureBatchPage();if(CurrentPageSettings is {} page){batchIds.Clear();batchIds.UnionWith(page.AppIds);selectedId=batchIds.FirstOrDefault();PaintBatchSelection();RefreshEditor();}},134);
        EditorAction(pick,"Clear selected icons",()=>{batchIds.Clear();selectedId=null;PaintBatchSelection();RefreshEditor();},124);
        batchSize=scale(batchTools,"Size of selected icons",52,140,v=>{if(batchIds.Count>=2)foreach(string id in batchIds)app.Settings.MayDockLibraryItemSizes[id]=v;},null);
        var align=new WrapPanel();batchTools.Children.Add(align);
        batchRow=EditorAction(align,"Align selected in a row",()=>AlignBatch(true),134);
        batchColumn=EditorAction(align,"Align selected in a column",()=>AlignBatch(false),124);
    }
    private void RefreshBatchEditor()
    {
        EnsureBatchPage();PaintBatchSelection();
        if(batchSize==null)return;
        int count=batchIds.Count;
        batchCount.Text=Localization.Format("{0} selected icons",count);
        batchSize.IsEnabled=count>=2;
        bool movable=count>=2&&batchIds.All(id=>!MayDockLibraryCustomization.IsLocked(app.Settings,id));
        batchRow.IsEnabled=batchColumn.IsEnabled=movable;
        if(count>0)batchSize.Value=MayDockLibraryPolicy.ItemSize(app.Settings,batchIds.First(),(int)pageSize.Value);
    }
    private void AlignBatch(bool horizontal)
    {
        EnsureBatchPage();if(!Editing||CurrentPageSettings is not {} page||batchIds.Count<2||batchIds.Any(id=>MayDockLibraryCustomization.IsLocked(app.Settings,id)))return;
        var selected=visibleButtons.Where(b=>b.Tag is string id&&batchIds.Contains(id)).Select(b=>(Id:(string)b.Tag,Bounds:new Rect(Canvas.GetLeft(b),Canvas.GetTop(b),b.Width,b.Height))).ToArray();
        var obstacles=visibleButtons.Where(b=>b.Tag is string id&&!batchIds.Contains(id)).Select(b=>new Rect(Canvas.GetLeft(b),Canvas.GetTop(b),b.Width,b.Height))
            .Concat(page.Decorations.Select(d=>MayDockLibraryCustomization.DecorationBounds(d,tiles.Width,tiles.Height)))
            .Concat(page.Widgets.Select(w=>MayDockLibraryCustomization.WidgetBounds(w,tiles.Width,tiles.Height))).ToArray();
        if(!LibraryBatchAlignment.TryArrange(selected,obstacles,tiles.Width,tiles.Height,horizontal,out var arranged))
        {editorHint.Text=Localization.Text("No free space to align selected icons");return;}
        RememberLayout();var points=visibleButtons.Where(b=>b.Tag is string).ToDictionary(b=>(string)b.Tag,b=>
        {
            Rect bounds=arranged.TryGetValue((string)b.Tag,out var target)?target:new Rect(Canvas.GetLeft(b),Canvas.GetTop(b),b.Width,b.Height);
            return (X:Math.Clamp((bounds.X-4)/Math.Max(1,tiles.Width-b.Width-8),0,1),Y:Math.Clamp((bounds.Y-4)/Math.Max(1,tiles.Height-b.Height-8),0,1));
        },StringComparer.OrdinalIgnoreCase);
        MayDockLibraryPolicy.SetPagePlacement(app.Settings,page,MayDockLibraryPolicy.Snap(app.Settings,shown[pageIndex],pageIndex),points);
        page.PrecisePositions=true;coordinator.SaveLibrary();Render(reuseTiles:true);editorHint.Text=Localization.Text("Selected icons aligned");
    }
    internal bool DiagnosticBatchSelection(string first,string second)
    {
        if(!coordinator.Fixture||!Editing)throw new InvalidOperationException();SelectItem(first);SelectItem(second,true);
        if(batchIds.Count!=2)return false;batchSize.Value=88;
        bool sized=batchIds.All(id=>app.Settings.MayDockLibraryItemSizes.GetValueOrDefault(id)==88);SelectItem(first);return sized;
    }
    internal bool DiagnosticFinerGrid(int before)
    {
        if(!coordinator.Fixture||!Editing)throw new InvalidOperationException();int apps=VisibleAppCount;
        gridPrecision.Value=6;return DiagnosticGridCenters().Length>before&&VisibleAppCount==apps;
    }
}

internal static class LibraryBatchAlignment
{
    // Plan all selected positions before modifying any record. Never shift
    // unselected/locked icons, page decorations or widgets to make room.
    internal static bool TryArrange(IReadOnlyList<(string Id,Rect Bounds)> selected,IReadOnlyList<Rect> obstacles,double width,double height,bool horizontal,out Dictionary<string,Rect> result)
    {
        result=new(StringComparer.OrdinalIgnoreCase);if(selected.Count<2||width<9||height<9)return false;
        var ordered=selected.OrderBy(x=>horizontal?x.Bounds.X:x.Bounds.Y).ToArray();double gap=8;
        double groupLength=ordered.Sum(x=>horizontal?x.Bounds.Width:x.Bounds.Height)+gap*(ordered.Length-1),cross=ordered.Max(x=>horizontal?x.Bounds.Height:x.Bounds.Width);
        double maxAlong=(horizontal?width:height)-groupLength-4,maxCross=(horizontal?height:width)-cross-4;
        if(maxAlong<4||maxCross<4)return false;
        double oldAlong=ordered.Min(x=>horizontal?x.Bounds.X:x.Bounds.Y),oldCross=ordered.Average(x=>horizontal?x.Bounds.Y:x.Bounds.X);
        IEnumerable<double> Positions(double ideal,double max)=>new[]{Math.Clamp(ideal,4,max),4,max}.Concat(Enumerable.Range(0,Math.Max(1,(int)((max-4)/16)+1)).Select(i=>4+16d*i)).Distinct().OrderBy(v=>Math.Abs(v-ideal));
        var candidates=from a in Positions(oldAlong,maxAlong) from c in Positions(oldCross,maxCross) orderby Math.Pow(a-oldAlong,2)+Math.Pow(c-oldCross,2) select(a,c);
        foreach(var candidate in candidates)
        {
            var plan=new Dictionary<string,Rect>(StringComparer.OrdinalIgnoreCase);double cursor=candidate.a;bool valid=true;
            foreach(var item in ordered)
            {
                Rect bounds=horizontal?new(cursor,candidate.c,item.Bounds.Width,item.Bounds.Height):new(candidate.c,cursor,item.Bounds.Width,item.Bounds.Height);
                if(obstacles.Any(obstacle=>MayDockLibraryCustomization.Overlap(bounds,obstacle))){valid=false;break;}
                plan[item.Id]=bounds;cursor+=(horizontal?bounds.Width:bounds.Height)+gap;
            }
            if(valid){result=plan;return true;}
        }
        return false;
    }
}
