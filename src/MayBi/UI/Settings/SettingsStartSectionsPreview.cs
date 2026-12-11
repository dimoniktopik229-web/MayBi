using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

// A small drawing of Start that follows the section switches and the person's own pins.
internal sealed class StartSectionsPreview : FrameworkElement
{
    private readonly Settings settings;
    private readonly Func<IReadOnlyList<StartRecentItem>> recent;
    internal StartSectionsPreview(Settings settings,Func<IReadOnlyList<StartRecentItem>> recent){this.settings=settings;this.recent=recent;Height=232;Margin=new(0,0,0,14);UI.LocalizedName(this,"Start menu preview");}

    // The parts drawn, in order; the same rules the real menu follows.
    internal static string[] Parts(Settings s,IEnumerable<StartRecentItem>? recent=null)=>new[]
    {
        s.StartShowGreeting?"greeting":"",
        "search",
        StartContent.ShowPinned(s,s.Shortcuts.Count)?"pinned":"",
        StartContent.ShowRecent(s,StartContent.Visible(recent??Array.Empty<StartRecentItem>(),s).Length)?"recent":"",
        s.StartShowTools?"tools":"",
    }.Where(part=>part.Length>0).ToArray();

    protected override void OnRender(DrawingContext dc)
    {
        double width=Math.Min(ActualWidth,300),left=(ActualWidth-width)/2;
        if(width<120)return;
        var ink=MayFinderAppearance.Ink;
        var soft=ink.CloneCurrentValue();soft.Opacity=.16;
        var line=ink.CloneCurrentValue();line.Opacity=.26;
        dc.DrawRoundedRectangle(MayFinderAppearance.Surface,new Pen(line,1),new Rect(left,0,width,Height),14,14);
        double x=left+16,inner=width-32,y=14;
        void Bar(double bx,double by,double w,double h,double r=3)=>dc.DrawRoundedRectangle(soft,null,new Rect(bx,by,w,h),r,r);
        void Label(string text,double ty)=>dc.DrawText(new FormattedText(Localization.Text(text),System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),10,ink,VisualTreeHelper.GetDpi(this).PixelsPerDip){MaxTextWidth=inner,MaxLineCount=1},new(x,ty));
        foreach(string part in Parts(settings,recent()))
        {
            switch(part)
            {
                case "greeting":Bar(x,y,92,10);Bar(x,y+15,58,6);y+=32;break;
                case "search":Bar(x,y,inner,18,9);y+=28;break;
                case "pinned":
                    Label("Pinned",y);y+=17;
                    int count=Math.Clamp(settings.Shortcuts.Count,1,6);
                    for(int i=0;i<count;i++)Bar(x+i*(inner-26)/5,y,26,26,7);
                    y+=36;break;
                case "recent":
                    Label(settings.StartContentMode=="Recent"?"Recent":"Recommended",y);y+=17;
                    for(int i=0;i<Math.Clamp(settings.StartRecommendedRows,1,3);i++){Bar(x,y,14,14,4);Bar(x+20,y+4,inner*.34,6);Bar(x+inner/2,y,14,14,4);Bar(x+inner/2+20,y+4,inner*.3,6);y+=19;}
                    y+=6;break;
                case "tools":
                    for(int i=0;i<6;i++)dc.DrawEllipse(soft,null,new(x+9+i*(inner-18)/5,Height-20),9,9);break;
            }
        }
    }
}
