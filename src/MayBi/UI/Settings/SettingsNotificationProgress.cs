using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Preview for "Progress on the island": the closed island in the draft's size, radius and accent,
// with the progress line, and the hover list for each source that is switched on in the draft.
public sealed partial class SettingsWindow
{
    private FrameworkElement NoticeProgressPreview(string id)
    {
        var accent=UI.Brush(Draft.Accent);
        var samples=new List<ProgressOperation>();
        if(Draft.ProgressSteam)samples.Add(new("steam",ProgressSource.Steam,Localization.Text("Game update"),.63,43_000_000_000,68_000_000_000,18_900_000,1380,"Downloading"));
        if(Draft.ProgressBrowser)samples.Add(new("browser",ProgressSource.Browser,"setup.exe",null,212_000_000,null,6_300_000,null,"Downloading",NotifyWhenDone:false));
        if(Draft.ProgressCopy)samples.Add(new("copy",ProgressSource.Copy,Localization.Text("Photos")+" → D:",.41,3_100_000_000,7_600_000_000,240_000_000,19,"Copying"));
        string closedText=samples.Count==0?Localization.Text("Off"):ProgressText.Closed(samples);
        var (fraction,_)=samples.Count==0?(null,0d):ProgressText.Combined(samples);

        double width=Math.Clamp(Draft.Width*.72,150,250),height=Math.Clamp(Draft.Height,26,40);
        var islandRow=new Grid{Margin=new(14,0,14,0)};islandRow.ColumnDefinitions.Add(new(){Width=GridLength.Auto});islandRow.ColumnDefinitions.Add(new());
        var icon=Icons.Create(samples.Count>0?samples[0].Icon:"downloads",13);icon.Margin=new(0,0,7,0);islandRow.Children.Add(icon);
        var label=UI.Text(closedText,11);label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;label.FontWeight=FontWeights.Medium;Grid.SetColumn(label,1);islandRow.Children.Add(label);
        var line=new Border{Height=2,CornerRadius=new(1),Background=UI.Brush("#26FFFFFF"),Margin=new(18,0,18,4),VerticalAlignment=VerticalAlignment.Bottom,ClipToBounds=true,
            Child=new Border{Height=2,CornerRadius=new(1),Background=accent,Opacity=fraction.HasValue?1:.55,HorizontalAlignment=HorizontalAlignment.Left,RenderTransformOrigin=new(0,.5),RenderTransform=new ScaleTransform(fraction??.28,1)}};
        line.SizeChanged+=(_,_)=>{if(line.Child is Border fill)fill.Width=line.ActualWidth;};
        var islandBody=new Grid();islandBody.Children.Add(islandRow);if(samples.Count>0)islandBody.Children.Add(line);
        var island=new Border{Width=width,Height=height,CornerRadius=new(Math.Min(Draft.Radius,height/2)),Background=UI.Brush("#F0101113"),HorizontalAlignment=HorizontalAlignment.Center,Child=islandBody};

        var list=new StackPanel{Margin=new(0,10,0,0)};
        foreach(var operation in samples)list.Children.Add(PreviewProgressCard(operation,accent));
        if(samples.Count==0)list.Children.Add(NoticeEmpty("All progress sources are off"));
        var scene=NoticeBackdrop(new StackPanel{Children={island,list}},150);
        return IllustratedScene(id,"download","Progress on the island",scene,
            "Uses your island size, corners and accent. Finished transfers become a regular notification.");
    }
    private static FrameworkElement PreviewProgressCard(ProgressOperation operation,Brush accent)
    {
        var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});grid.ColumnDefinitions.Add(new());
        var iconHost=new Border{Width=26,Height=26,CornerRadius=new(8),Background=UI.Brush("#1AFFFFFF"),Margin=new(0,0,9,0),Child=Icons.Create(operation.Icon,13),VerticalAlignment=VerticalAlignment.Center};grid.Children.Add(iconHost);
        var text=new StackPanel();Grid.SetColumn(text,1);
        var top=new DockPanel();var percent=UI.Text(operation.Fraction is double f?$"{Math.Floor(f*100):0}%":"",10.5,UI.Muted);DockPanel.SetDock(percent,Dock.Right);top.Children.Add(percent);
        var name=UI.Text(operation.Name,11.5);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;top.Children.Add(name);text.Children.Add(top);
        var bar=new Border{Height=3,CornerRadius=new(1.5),Background=UI.Brush("#24FFFFFF"),Margin=new(0,3,0,3),ClipToBounds=true};
        var fill=new Border{Height=3,CornerRadius=new(1.5),Background=accent,Opacity=operation.Fraction.HasValue?1:.5,RenderTransformOrigin=new(0,.5),RenderTransform=new ScaleTransform(operation.Fraction??.28,1)};bar.Child=fill;text.Children.Add(bar);
        var detail=UI.Text(ProgressText.SourceName(operation.Source,operation.Verb)+" · "+ProgressText.Detail(operation),10,UI.Muted);detail.TextWrapping=TextWrapping.NoWrap;detail.TextTrimming=TextTrimming.CharacterEllipsis;text.Children.Add(detail);
        grid.Children.Add(text);
        return new Border{Child=grid,CornerRadius=new(11),Padding=new(8,6,9,6),Margin=new(0,0,0,6),Background=UI.Brush("#30101113"),BorderBrush=UI.Brush("#24FFFFFF"),BorderThickness=new(1)};
    }
}
