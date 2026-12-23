using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;

// A card with a background of its own: a large clock, the weather, levels with short names.
// The buttons and the handle of the ordinary card appear over it only under the pointer.
internal sealed partial class CustomWidgetCard
{
    private readonly List<Action<Func<string,string>,Func<string,double?>,bool,Func<string,bool>?>> lookUpdates=new();
    private FrameworkElement? closedTitle;

    private void BuildLook(Action? close,Action? open,Action? quick,MouseButtonEventHandler? drag)
    {
        // This card owns its colors in every theme.
        MayFinderAppearance.Preserve(Body);Body.Margin=new(0);
        // The three sizes scale the whole card, not only its width.
        double zoom=Math.Clamp(definition.Width/220d,.8,1.35);
        Details.Margin=new(14*zoom,12*zoom,14*zoom,12*zoom);Details.LayoutTransform=new ScaleTransform(zoom,zoom);
        Details.Effect=WidgetLook.Halo(definition.Background);Grid.SetIsSharedSizeScope(Details,true);
        var ink=WidgetLook.Ink(definition.TextColor);
        var frame=new Grid{Background=Brushes.Transparent};frame.Children.Add(Details);
        string name=string.IsNullOrWhiteSpace(definition.Name)?Localization.Text("Custom widget"):definition.Name;
        var handle=LookText(name,12,ink,FontWeights.SemiBold);handle.Margin=new(14,9,14,9);handle.Visibility=Visibility.Collapsed;
        closedTitle=handle;frame.Children.Add(handle);
        // A clock or the weather speaks for itself; a list of readings carries its name.
        if(!string.IsNullOrWhiteSpace(definition.Name)&&definition.Blocks.Any(id=>!IsPicture(id)))
        {
            var title=LookText(definition.Name,12,ink,FontWeights.Bold);title.Margin=new(0,0,0,3);Details.Children.Add(title);
        }
        foreach(string id in definition.Blocks)AddLookBlock(id,ink,quick);
        if(close!=null)
        {
            var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,6,6,0),Opacity=0};
            void Add(string caption,string glyph,Action? invoke)
            {
                var button=Button(caption,invoke);button.Content=Icons.Create(glyph,11,Brushes.White);
                button.Width=24;button.Height=24;button.MinHeight=0;button.Padding=new(0);button.Margin=new(4,0,0,0);
                button.Background=UI.Brush("#99000000");button.BorderBrush=Brushes.Transparent;button.Foreground=Brushes.White;buttons.Children.Add(button);
            }
            if(definition.ClickAction.Length>0)Add("Open widget action","external-link",open);
            Add("Hide custom widget","x",close);
            frame.Children.Add(buttons);
            void Show()=>buttons.Opacity=Body.IsMouseOver||buttons.IsKeyboardFocusWithin?1:0;
            Body.MouseEnter+=(_,_)=>Show();Body.MouseLeave+=(_,_)=>Show();buttons.IsKeyboardFocusWithinChanged+=(_,_)=>Show();
        }
        if(drag!=null){frame.Cursor=Cursors.SizeAll;frame.MouseLeftButtonDown+=drag;}
        Body.Children.Add(frame);
    }

    private static bool IsPicture(string id)=>id is "clock" or "weather"||CustomWidgetCatalog.IsHero(id);

    private static TextBlock LookText(string text,double size,Brush ink,FontWeight weight)
    {
        var line=UI.Text(text,size,ink);line.FontFamily=IslandMockupStyle.Font;line.FontWeight=weight;line.Margin=new(0);line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;
        return line;
    }

    private void AddLookBlock(string id,Brush ink,Action? quick)
    {
        if(CustomWidgetCatalog.IsHero(id)||id=="quick"){AddBlock(id,quick);return;}
        if(id=="clock")
        {
            var time=LookText("",40,ink,FontWeights.Bold);time.LineHeight=42;time.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
            var day=LookText("",11.5,WidgetLook.Quiet,FontWeights.Normal);day.Margin=new(0,2,0,0);
            Details.Children.Add(new StackPanel{Children={time,day}});
            heroes.Add(text=>{var parts=text("clock-card").Split('\n');time.Text=parts[0];day.Text=parts.Length>1?parts[1]:"";});
            return;
        }
        if(id=="weather")
        {
            var art=new WeatherArtwork{Width=44,Height=44,DecorativeMotion=false,ReduceMotion=true};
            var degrees=LookText("",30,ink,FontWeights.Bold);degrees.Margin=new(10,0,0,0);degrees.VerticalAlignment=VerticalAlignment.Center;
            var place=LookText("",11.5,WidgetLook.Quiet,FontWeights.Normal);place.Margin=new(0,4,0,0);
            Details.Children.Add(new StackPanel{Children={new StackPanel{Orientation=Orientation.Horizontal,Children={art,degrees}},place}});
            heroes.Add(text=>
            {
                // temperature, city, weather code, daylight
                var parts=text("weather-card").Split('\n');if(parts.Length<4)return;
                degrees.Text=parts[0];place.Text=parts[1];
                bool known=int.TryParse(parts[2],out int code),day=parts[3]=="1";
                art.Visibility=known?Visibility.Visible:Visibility.Collapsed;
                if(known&&(art.Code!=code||art.Day!=day)){art.Code=code;art.Day=day;art.InvalidateVisual();}
            });
            return;
        }
        bool meter=WidgetPresentation.IsMeter(id),shown=meter&&definition.MetricFill;
        // Levels line up in shared columns. A row of words gives its value all the room it needs and shortens the name.
        var row=new Grid{Margin=new(0,3.5,0,3.5)};
        row.ColumnDefinitions.Add(shown?new(){Width=GridLength.Auto,SharedSizeGroup="name"}:new());row.ColumnDefinitions.Add(shown?new():new(){Width=GridLength.Auto});
        row.ColumnDefinitions.Add(shown?new(){Width=GridLength.Auto,SharedSizeGroup="value"}:new(){Width=GridLength.Auto});
        var label=LookText(meter||id=="uptime"?WidgetLook.Short(id):Localization.Text(CustomWidgetCatalog.Blocks.First(block=>block.Id==id).Caption),11,ink,FontWeights.Bold);
        label.Margin=new(0,0,10,0);label.VerticalAlignment=VerticalAlignment.Center;label.Visibility=definition.ShowLabels?Visibility.Visible:Visibility.Collapsed;
        var value=LookText("—",11,ink,FontWeights.Bold);value.TextAlignment=TextAlignment.Right;value.VerticalAlignment=VerticalAlignment.Center;value.Margin=new(10,0,0,0);
        AutomationProperties.SetAutomationId(value,"custom-widget-value:"+id);
        Grid.SetColumn(value,2);row.Children.Add(label);row.Children.Add(value);
        var paint=UI.Brush(definition.Tint=="Neutral"?MiniWidgets.Color(id):((SolidColorBrush)WidgetPresentation.Tint(definition.Tint,false)).Color.ToString());
        if(definition.Background=="Color")paint=Brushes.White;
        WidgetLevelBar? bar=null;WidgetVectorMeter? ring=null;
        if(shown&&definition.Presentation=="Fill"){bar=new WidgetLevelBar(paint);Grid.SetColumn(bar,1);row.Children.Add(bar);}
        if(shown&&definition.Presentation=="Ring")
        {
            ring=new WidgetVectorMeter(true){Width=20,Height=20,HorizontalAlignment=HorizontalAlignment.Right};Grid.SetColumn(ring,1);row.Children.Add(ring);
        }
        if(id=="event")
        {
            // A calendar title takes the whole second line.
            row.RowDefinitions.Add(new(){Height=GridLength.Auto});row.RowDefinitions.Add(new(){Height=GridLength.Auto});
            Grid.SetColumnSpan(label,3);Grid.SetRow(value,1);Grid.SetColumn(value,0);Grid.SetColumnSpan(value,3);
            value.TextAlignment=TextAlignment.Left;value.Margin=new(0,2,0,0);value.FontWeight=FontWeights.Normal;
        }
        Details.Children.Add(row);
        lookUpdates.Add((text,amount,animate,include)=>
        {
            if(include!=null&&!include(id))return;
            string next=text(id);if(value.Text!=next)value.Text=next;
            var sample=WidgetPresentation.MeterValue(amount(id));ring?.Update(sample,paint);
            if(bar==null)return;
            double previous=bar.Value,target=sample??0;if(Math.Abs(previous-target)<=.01)return;
            bar.BeginAnimation(WidgetLevelBar.ValueProperty,null);bar.Value=target;
            if(animate)bar.BeginAnimation(WidgetLevelBar.ValueProperty,new DoubleAnimation(previous,target,TimeSpan.FromMilliseconds(180)){FillBehavior=FillBehavior.Stop});
        });
    }
}
