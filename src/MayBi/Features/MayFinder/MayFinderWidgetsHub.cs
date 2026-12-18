using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MayFinderWidgets
{
    private static readonly string[] HubKeys=["cpu","ram","gpu","network","disk-activity"];
    private sealed class HubView
    {
        internal readonly Dictionary<string,TextBlock> Values=new();
    }

    // The footer links to the same Start settings that supply its summary.
    private void RenderHub(StackPanel panel)
    {
        if(panel.Tag is not HubView view)
        {
            panel.Loaded-=AlignNetworkScroll;panel.Loaded+=AlignNetworkScroll;
            view=new();panel.Tag=view;panel.Children.Clear();
            var list=new StackPanel();
            for(int index=0;index<HubKeys.Length;index++)
            {
                string key=HubKeys[index];
                var row=new Grid{Height=52};row.ColumnDefinitions.Add(new(){Width=new GridLength(34)});row.ColumnDefinitions.Add(new(){Width=new GridLength(12)});row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=new GridLength(18)});
                var tone=NetworkTone(HubTone(key));
                var chip=new Border{Width=34,Height=34,CornerRadius=new(11),Background=Faded(tone,.2),VerticalAlignment=VerticalAlignment.Center};
                var code=NetworkText(HubCode(key),9);code.Foreground=tone;code.FontWeight=FontWeights.Bold;code.HorizontalAlignment=HorizontalAlignment.Center;code.VerticalAlignment=VerticalAlignment.Center;code.TextWrapping=TextWrapping.NoWrap;chip.Child=code;MayFinderAppearance.Preserve(chip);row.Children.Add(chip);
                var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(text,2);
                var name=NetworkText(HubName(key),12.5);name.FontWeight=FontWeights.Medium;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;text.Children.Add(name);
                var value=NetworkText("",11,true);value.FontWeight=FontWeights.Medium;value.Foreground=MayFinderAppearance.Muted;value.Margin=new(0,1,0,0);text.Children.Add(value);row.Children.Add(text);
                var chevron=Icons.Create("chevron-right",11,MayFinderAppearance.Muted);chevron.HorizontalAlignment=HorizontalAlignment.Right;chevron.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(chevron,3);row.Children.Add(chevron);
                if(index<HubKeys.Length-1){var divider=new Border{Height=1,Background=Faded(MayFinderAppearance.Ink,.06),VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,-4,-1)};Grid.SetColumn(divider,2);Grid.SetColumnSpan(divider,2);row.Children.Add(divider);}
                var button=new Button{Content=row,Padding=new(8,0,8,0),Margin=new(0),Background=Brushes.Transparent,BorderThickness=new(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,Cursor=System.Windows.Input.Cursors.Hand,Tag=new CornerRadius(12)};
                string target="widget-"+key;Motion.Button(button);button.Click+=(_,_)=>navigate(target,button);UI.Named(button,name.Text);
                System.Windows.Automation.AutomationProperties.SetAutomationId(button,"MonitoringHub:"+key);
                list.Children.Add(button);view.Values[key]=value;
            }
            var listCard=SectionCard(list,true);listCard.Padding=new(4,9,4,1);UI.LocalizedName(listCard,"Monitoring");panel.Children.Add(listCard);

            // RepaintSettings recreates the hub whenever the selection changes.
            var footer=HubFooter(HubKeys.Where(Enabled).ToArray());
            footer.Click+=(_,_)=>{app.MayFinder?.HidePanel();app.ShowSettings("StartMenu");};
            panel.Children.Add(footer);
        }
        foreach(var (key,value) in view.Values)Motion.Text(value,HubValue(key));
    }
    private static Button HubFooter(string[] enabled)
    {
        var selection=enabled.Length switch
        {
            0=>Localization.Text("none"),
            var n when n==HubKeys.Length=>Localization.Text("all"),
            >3=>string.Join(" · ",enabled.Take(3).Select(HubShort))+" +"+(enabled.Length-3).ToString(Localization.DisplayCulture),
            _=>string.Join(" · ",enabled.Select(HubShort))
        };
        var line=new Grid();
        line.ColumnDefinitions.Add(new());line.ColumnDefinitions.Add(new(){Width=new GridLength(8)});line.ColumnDefinitions.Add(new());
        var caption=NetworkText(Localization.Text("Show in Start"),12);caption.FontWeight=FontWeights.Medium;
        line.Children.Add(FitReading(caption));
        var shown=NetworkText(selection,11);shown.FontWeight=FontWeights.Medium;shown.Foreground=MayFinderAppearance.Muted;
        var summary=FitReading(shown,right:true);Grid.SetColumn(summary,2);line.Children.Add(summary);
        var footer=new Button{Content=line,Padding=new(12,8,12,8),Margin=new(0,2,0,0),Background=Brushes.Transparent,BorderThickness=new(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,Cursor=System.Windows.Input.Cursors.Hand,Tag=new CornerRadius(12)};
        Motion.Button(footer);UI.Named(footer,caption.Text+" · "+selection);
        System.Windows.Automation.AutomationProperties.SetAutomationId(footer,"MonitoringHub:start");
        return footer;
    }
    private static string HubName(string key)=>Localization.Text(key switch{"ram"=>"Memory","disk-activity"=>"Drive","cpu"=>"CPU","gpu"=>"GPU",_=>"Internet"});
    private static string HubShort(string key)=>key is "network" or "disk-activity"?HubName(key):HubCode(key);
    private string HubValue(string key)=>key switch
    {
        "network"=>diagnostics?"↓ 344 КБ/с":"↓ "+Rate(NetworkRates.Download),
        "disk-activity"=>DiskActivityValue(),
        "ram" when snapshot?.Total is ulong total&&snapshot.Available is ulong available&&total>0=>Bytes(total-available),
        _=>Value(key)
    };
    private static string HubCode(string key)=>key switch{"cpu"=>"CPU","ram"=>"RAM","gpu"=>"GPU","network"=>"NET",_=>"HDD"};
    private static string HubTone(string key)=>key switch{"cpu"=>"cpu","ram"=>"ram","gpu"=>"gpu","network"=>"down",_=>"disk"};
}
