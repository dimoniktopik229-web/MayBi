using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// The rule of mockup dep-rule (mk34-dep): a setting that needs another one is grey, says in small print what to
// switch on first, and the line leads there. The back arrow then returns to where the person was.
public sealed partial class SettingsWindow
{
    private static readonly object NeedLine=new();
    private Button? backArrow;
    private (string From,string To,string Section,string Control)? returnPlace;

    // One row of a card. “switchName” is the label of what has to be on; category, section and control say where it is.
    private void Depend(FrameworkElement row,bool met,string switchName,string category,string section,string control,string sentence="Turn on “{0}” first¦need")
    {
        var heading=SettingTree(row).Prepend(row).OfType<Grid>().FirstOrDefault(grid=>grid.ColumnDefinitions.Count==2&&grid.Children.Count==2&&grid.ColumnDefinitions[0].Width.IsAbsolute
            &&grid.Children[1] is StackPanel words&&Grid.GetColumn(words)==1);
        if(heading==null){row.IsEnabled=met;row.Opacity=met?1:.45;return;}
        var badge=(UIElement)heading.Children[0];var labels=(StackPanel)heading.Children[1];
        var link=labels.Children.OfType<Button>().FirstOrDefault(button=>ReferenceEquals(button.Resources[NeedLine],NeedLine));
        if(link==null)
        {
            if(met)return;
            string text=Localization.Format(sentence,Localization.Text(switchName))+"  ›";
            link=UI.Button(text,()=>JumpTo(switchName,category,section,control));
            var words=UI.Text(text,12,SettingsTheme.NeutralAccent);words.FontWeight=FontWeights.SemiBold;words.TextWrapping=TextWrapping.Wrap;
            link.Content=words;link.Padding=new(0,2,6,2);link.Margin=new(0,2,0,0);link.MinHeight=0;link.MinWidth=0;
            link.Background=Brushes.Transparent;link.BorderThickness=new(0);link.HorizontalAlignment=HorizontalAlignment.Left;
            link.Resources[NeedLine]=NeedLine;
            AutomationProperties.SetAutomationId(link,"need:"+control);
            MayFinderAppearance.Preserve(link);
            labels.Children.Add(link);
        }
        link.Visibility=met?Visibility.Collapsed:Visibility.Visible;
        // The name and the picture fade, the explanation gives way to the link; the control cannot be used.
        for(int i=0;i<labels.Children.Count;i++)
        {
            var part=labels.Children[i];
            if(ReferenceEquals(part,link))continue;
            if(i==0)part.Opacity=met?1:.5;else part.Visibility=met?Visibility.Visible:Visibility.Collapsed;
        }
        // The picture tile turns plain grey, not a faded version of its own colour.
        if(badge is Border tile)
        {
            if(!tile.Resources.Contains(NeedLine))tile.Resources[NeedLine]=tile.Background;
            tile.Background=met?(Brush?)tile.Resources[NeedLine]:UI.Brush("#6C6C72");
        }
        badge.Opacity=met?1:.55;
        if(heading.Parent is Panel holder)
            foreach(UIElement other in holder.Children)
                // Mockup mk34-dep: what is switched off stays readable.
                if(!ReferenceEquals(other,heading))
                {
                    other.IsEnabled=met;
                    bool pictures=other is FrameworkElement area&&GrayPictures(area,met);
                    other.Opacity=met||pictures?1:.7;
                }
    }

    // Every row of a card or a group. What has no row is only greyed.
    private void DependRows(FrameworkElement area,bool met,string switchName,string category,string section,string control,string sentence="Turn on “{0}” first¦need")
    {
        var rows=SettingTree(area).Prepend(area).OfType<Border>().Where(found=>found.Padding.Top==10&&found.Padding.Bottom==10).ToList();
        rows.RemoveAll(row=>rows.Any(outer=>!ReferenceEquals(outer,row)&&SettingTree(outer).Contains(row)));
        if(rows.Count==0){area.IsEnabled=met;area.Opacity=met?1:.45;return;}
        foreach(var row in rows)Depend(row,met,switchName,category,section,control,sentence);
    }

    private SettingsSearchItem? lastJump;

    private void JumpTo(string title,string category,string section,string control)
    {
        var item=ResolveWindowsIntegrationRoute(new(title,category,section,control,""));
        returnPlace=item.Category==current?null:(current,item.Category,"","");
        lastJump=item;
        OpenSettingsSearchResult(item);
        PaintBackArrow();
        int revision=navigationRevision;
        // After the result has been opened: show which row it was.
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,()=>
        {
            if(revision==navigationRevision)OutlineRow(item.Control);
        });
    }

    private void OutlineRow(string control)
    {
        var target=SettingTree(page).OfType<Control>().FirstOrDefault(found=>UI.Identity(found)==control);
        Border? row=null;
        for(DependencyObject? node=target;node!=null&&!ReferenceEquals(node,page);node=LogicalTreeHelper.GetParent(node))
            if(node is Border {Child:not null} border&&border.Padding.Top==10&&border.Padding.Bottom==10){row=border;break;}
        if(row==null)return;
        var (brush,thickness,radius,padding)=(row.BorderBrush,row.BorderThickness,row.CornerRadius,row.Padding);
        row.SetResourceReference(Border.BorderBrushProperty,"Accent");row.BorderThickness=new(1.5);row.CornerRadius=new(12);
        row.Padding=new(padding.Left+6,padding.Top,padding.Right+6,padding.Bottom);
        var done=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2.5)};
        done.Tick+=(_,_)=>{done.Stop();row.BorderBrush=brush;row.BorderThickness=thickness;row.CornerRadius=radius;row.Padding=padding;};
        done.Start();
    }

    private void BackFromHere()
    {
        if(returnPlace is not {} place){Navigate("Home");return;}
        returnPlace=null;
        Navigate(place.From);
    }

    // The arrow names the page it returns to while a jump is open; otherwise it leads home.
    private void PaintBackArrow()
    {
        if(backArrow==null)return;
        var arrow=Icons.Create("back",20,Brushes.White);
        if(returnPlace is {} place&&place.To==current)
        {
            var name=UI.Text(CategoryTitle(place.From),13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.Margin=new(8,0,0,0);name.TextWrapping=TextWrapping.NoWrap;
            backArrow.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={arrow,name}};
            backArrow.Width=double.NaN;backArrow.Padding=new(8,4,12,4);backArrow.Tag=new CornerRadius(10);backArrow.Background=SettingsTheme.CardRaised;
            AutomationProperties.SetName(backArrow,Localization.Format("Back to {0}¦need",CategoryTitle(place.From)));
        }
        else
        {
            returnPlace=null;
            backArrow.Content=arrow;backArrow.Width=30;backArrow.Padding=new(5);backArrow.Tag=new CornerRadius(15);backArrow.Background=Brushes.Transparent;
            AutomationProperties.SetName(backArrow,Localization.Text("Back to Home"));
        }
    }
}
