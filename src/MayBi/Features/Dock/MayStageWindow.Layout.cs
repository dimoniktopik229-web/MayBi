using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal sealed partial class MayStageWindow
{
    internal const double GroupPadding=6,GroupHeaderHeight=23,GroupCardGap=8;
    internal readonly record struct StageRow(int Start,int Count,double Width,double Height,StageWindowCollection? Group);
    internal readonly record struct StageGroupPlacement(StageWindowCollection Group,Rect Bounds);
    internal readonly record struct StagePageLayout(double Width,double Height,Point[] Positions,StageGroupPlacement[] Groups);

    internal static StageRow[] StageRows(CardLayout[] layouts,StageWindowCollection?[] groups,double availableWidth,int maximum)
    {
        var rows=new List<StageRow>();
        for(int start=0;start<layouts.Length;)
        {
            var group=groups[start];
            double width=layouts[start].Width,height=layouts[start].Height;
            int end=start+1;
            if(group!=null)
            {
                while(end<layouts.Length&&groups[end]?.Id==group.Id&&end-start<maximum)
                {
                    double combined=width+GroupCardGap+layouts[end].Width;
                    if(combined+2*GroupPadding>availableWidth)break;
                    width=combined;
                    height=Math.Max(height,layouts[end++].Height);
                }
            }
            rows.Add(new(start,end-start,width,height,group));
            start=end;
        }
        return rows.ToArray();
    }

    internal static int[] PaginateRows(IReadOnlyList<StageRow> rows,double available,int maximum)
    {
        var starts=new List<int>{0};
        double used=0;
        int count=0;
        string? previousGroup=null;
        for(int i=0;i<rows.Count;i++)
        {
            var row=rows[i];
            string? group=row.Group?.Id;
            bool sameGroup=group!=null&&group==previousGroup;
            double next=row.Height+(count>0?(sameGroup?GroupCardGap:CardGap):0)+(group!=null&&!sameGroup?GroupHeaderHeight+GroupPadding:0);
            if(count>0&&(count+row.Count>Math.Max(1,maximum)||used+next>available))
            {
                starts.Add(i);
                used=0;
                count=0;
                next=row.Height+(group!=null?GroupHeaderHeight+GroupPadding:0);
            }
            used+=next;
            count+=row.Count;
            previousGroup=group;
        }
        return starts.ToArray();
    }

    internal static StagePageLayout PlaceStageRows(StageRow[] rows,CardLayout[] dimensions,bool left,double minimumWidth)
    {
        double width=rows.Select(r=>r.Width+(r.Group!=null?2*GroupPadding:0)).Append(minimumWidth).Max();
        var positions=new List<Point>();
        var groups=new List<StageGroupPlacement>();
        double y=0;
        for(int index=0;index<rows.Length;)
        {
            if(index>0)y+=CardGap;
            var row=rows[index];
            if(row.Group is not {} group)
            {
                positions.Add(new(left?0:width-row.Width,y));
                y+=row.Height;
                index++;
                continue;
            }
            int end=index+1;
            while(end<rows.Length&&rows[end].Group?.Id==group.Id)end++;
            double groupWidth=0;
            for(int i=index;i<end;i++)groupWidth=Math.Max(groupWidth,rows[i].Width+2*GroupPadding);
            double groupX=left?0:width-groupWidth,groupY=y;
            y+=GroupHeaderHeight;
            for(int i=index;i<end;i++)
            {
                row=rows[i];
                double x=groupX+GroupPadding;
                for(int card=row.Start;card<row.Start+row.Count;card++)
                {
                    positions.Add(new(x,y));
                    x+=dimensions[card].Width+GroupCardGap;
                }
                y+=row.Height+(i+1<end?GroupCardGap:0);
            }
            y+=GroupPadding;
            groups.Add(new(group,new(groupX,groupY,groupWidth,y-groupY)));
            index=end;
        }
        return new(width,y,positions.ToArray(),groups.ToArray());
    }

    private void RenderGroupFrames(StageGroupPlacement[] groups)
    {
        groupFrames.Children.Clear();
        foreach(var group in groups)groupFrames.Children.Add(CreateGroupFrame(group));
    }

    internal static Border CreateGroupFrame(StageGroupPlacement group)
    {
        var title=UI.Text($"{group.Group.Name} · {group.Group.Windows.Length}",11,MayFinderAppearance.Ink);
        title.Height=GroupHeaderHeight-2;title.Margin=new(GroupPadding+2,4,GroupPadding+2,0);title.VerticalAlignment=VerticalAlignment.Top;
        title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
        var frame=new Border{Width=group.Bounds.Width,Height=group.Bounds.Height,CornerRadius=new(10),BorderThickness=new(.8),BorderBrush=CardEdge,Background=CardMaterial,Child=title};
        Canvas.SetLeft(frame,group.Bounds.X);Canvas.SetTop(frame,group.Bounds.Y);
        return frame;
    }
}
