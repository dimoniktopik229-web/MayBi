using System;
using System.Windows;
using System.Windows.Controls;
namespace MayBi;
public sealed partial class SettingsWindow
{
    private readonly IslandSurface ambientPreview=new(){Fill=System.Windows.Media.Brushes.Transparent,Notch=false,IsHitTestVisible=false};
    private void InitializeAmbientPreview()
    {
        ambientPreview.SizeChanged+=(_,_)=>{ambientPreview.BeginUpdate();ambientPreview.SurfaceWidth=ambientPreview.ActualWidth;ambientPreview.SurfaceHeight=ambientPreview.ActualHeight;ambientPreview.EndUpdate();};
        IsVisibleChanged+=(_,_)=>RefreshAmbientPreview();StateChanged+=(_,_)=>RefreshAmbientPreview();previewStage.IsVisibleChanged+=(_,_)=>RefreshAmbientPreview();
        Closed+=(_,_)=>app.AmbientAudio.Remove(ambientPreview);
    }
    private void RefreshAmbientPreview()
    {
        var s=Draft;
        string widget=previewMode=="Closed"?"closed":previewContent switch{"Music"=>"media","Timer"=>"timer","Focus"=>"focus","Stopwatch"=>"stopwatch","System"=>"system","Note"=>"notes","Tasks"=>"tasks","Calendar"=>"calendar","Shelf"=>"files","Smart clipboard"=>"clips","AI"=>"ai","Launch"=>"shortcuts",_=>"preview"};
        bool allowed=AmbientPolicy.Includes(s,widget),moving=app.Media.Playing && s.LiveActivity && IsVisible && WindowState!=WindowState.Minimized && previewStage.IsVisible;
        ambientPreview.Radius=s.Radius;
        ambientPreview.SetAmbient(AmbientPolicy.ColorsFor(s,app.AmbientAudio.CoverColors),allowed?s.AmbientStrength:0,s.AmbientSpread,s.AmbientMotion,moving,AmbientLook.From(s));
        app.AmbientAudio.Set(ambientPreview,allowed && moving);
    }
    private FrameworkElement PremiumChoice(string name,string value,string[] values,Action<string> change)
    {
        var choice=new ComboBox{ItemTemplate=Localization.OptionTemplate,ItemsSource=values,SelectedItem=value,MinHeight=32,Margin=new(0,4,0,10)};UI.Named(choice,name);
        choice.SelectionChanged+=(_,_)=>{if(choice.SelectedItem is string selected){change(selected);Save();}};
        string label=name switch{"Interaction feedback"=>"Hover & click feedback","Dock side"=>"Dock position",_=>name};
        var field=new StackPanel();var caption=UI.Caption(label,11,UI.Muted);caption.Margin=new(0,4,0,0);field.Children.Add(caption);field.Children.Add(choice);return field;
    }
}
