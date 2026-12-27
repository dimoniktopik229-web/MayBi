using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Mockup 30, tab "Chat": the kept conversations, whether to keep them, and clearing them all.
internal sealed partial class AssistantProviderSettings
{
    private void BuildHistoryCard(StackPanel page)
    {
        var search=new TextBox{Padding=new(34,8,10,8),MaxLength=200};UI.LocalizedName(search,"Search in conversations");SettingsWindow.KeepPlain(search);
        var glass=HistoryGlyph("M13.54 14.6a6.5 6.5 0 1 1 1.06-1.06l3.43 3.43a.75.75 0 0 1-.98 1.13l-.08-.07zm.96-5.1a5 5 0 1 0-10 0 5 5 0 0 0 10 0",SettingsTheme.Quiet,14);glass.Margin=new(12,0,0,0);glass.HorizontalAlignment=HorizontalAlignment.Left;glass.IsHitTestVisible=false;
        var hint=UI.Text(Localization.Text("Search in conversations"),13,SettingsTheme.Quiet);hint.Margin=new(36,0,0,0);hint.VerticalAlignment=VerticalAlignment.Center;hint.IsHitTestVisible=false;SettingsWindow.KeepPlain(hint);
        var field=new Grid{Children={search,glass,hint}};
        var rows=new StackPanel();
        var keep=Toggle("Keep conversations",ai.Options.KeepConversations,value=>
        {
            try{ai.SetKeepConversations(value);Feedback(value?"Conversations are kept.":"New conversations are not kept.");}
            catch(Exception ex){app.Store.Log(ex);Feedback("Could not save this setting.",true);}
        });
        var clear=Action("Clear¦history",()=>
        {
            if(app.DiagnosticMode||MessageBox.Show(Window.GetWindow(this),Localization.Text("Delete all kept conversations?"),Localization.Text("Clear history"),MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
            try{ai.History.Clear();}catch(Exception ex){app.Store.Log(ex);Feedback("The history could not be cleared.",true);}
        });
        void Render()
        {
            keep.IsChecked=ai.Options.KeepConversations;
            rows.Children.Clear();
            var list=ai.History.List(search.Text);
            clear.IsEnabled=ai.History.Any;
            if(list.Count==0)
            {
                var none=UI.Caption(ai.History.Any?"Nothing found.¦history":"No conversations yet.",12,SettingsTheme.Quiet);SettingsWindow.KeepPlain(none);
                rows.Children.Add(new Border{Child=none,Padding=new(2,8,2,8)});return;
            }
            foreach(var conversation in list)rows.Children.Add(HistoryRow(conversation));
        }
        search.TextChanged+=(_,_)=>{hint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;Render();};
        void Changed()=>Dispatcher.BeginInvoke(new Action(Render));
        Loaded+=(_,_)=>{ai.History.Changed-=Changed;ai.History.Changed+=Changed;Render();};
        Unloaded+=(_,_)=>ai.History.Changed-=Changed;
        var scroll=new ScrollViewer{Content=rows,MaxHeight=300,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new(0,8,0,0)};
        page.Children.Add(SettingsWindow.PageCard("Conversation history",
            SettingsWindow.CardRow(new StackPanel{Children={field,scroll}}),
            Row("Keep conversations","Only on this PC.","preview","notes",keep),
            Row("Clear history","It asks first.","label","chat",clear)));
        Render();
    }

    private Border HistoryRow(AssistantHistoryRow conversation)
    {
        var name=UI.Text(conversation.Title,14,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;
        var about=UI.Text(HistoryWhen(conversation.Updated,DateTimeOffset.Now)+" · "+(conversation.Voice?Localization.Text("by voice¦history"):HistoryCount(conversation.Count)),12,SettingsTheme.Quiet);
        about.Margin=new(0,3,0,0);
        SettingsWindow.KeepPlain(name);
        var names=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(12,0,12,0),Children={name,about}};
        var open=Action("Open¦history",()=>ai.OpenConversation(conversation.Id));
        var remove=Action("Delete the conversation",()=>
        {
            try{ai.History.Delete(conversation.Id);}catch(Exception ex){app.Store.Log(ex);Feedback("The conversation could not be deleted.",true);}
        });
        remove.Content=HistoryGlyph("M8.5 4h3a1.5 1.5 0 0 0-3 0m-1 0a2.5 2.5 0 0 1 5 0h5a.5.5 0 0 1 0 1h-1.05l-1.2 10.34A3 3 0 0 1 12.27 18H7.73a3 3 0 0 1-2.98-2.66L3.55 5H2.5a.5.5 0 0 1 0-1zM9 8a.5.5 0 0 0-1 0v6a.5.5 0 0 0 1 0zm2.5-.5a.5.5 0 0 0-.5.5v6a.5.5 0 0 0 1 0V8a.5.5 0 0 0-.5-.5",SettingsTheme.Bone,15);remove.ToolTip=Localization.Text("Delete the conversation");
        var right=Line(open,remove);
        var row=new Grid();row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var tile=Tile(conversation.Voice?"A spoken conversation":"A written conversation",conversation.Voice?"mk-green":"mk-indigo",conversation.Voice?"mic":"chat");
        Grid.SetColumn(names,1);Grid.SetColumn(right,2);row.Children.Add(tile);row.Children.Add(names);row.Children.Add(right);
        return new Border{Child=row,CornerRadius=new(12),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Padding=new(14,9,10,9),Margin=new(0,0,0,8),Background=SettingsTheme.CardRaised};
    }

    private static System.Windows.Shapes.Path HistoryGlyph(string data,Brush ink,double size)
        =>new(){Data=Geometry.Parse(data),Fill=ink,Width=size,Height=size,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};

    internal static string HistoryWhen(DateTimeOffset updated,DateTimeOffset now)
    {
        var day=updated.ToLocalTime().Date;var today=now.ToLocalTime().Date;
        if(day==today)return Localization.Text("Today¦history")+", "+updated.ToLocalTime().ToString("t",Localization.DisplayCulture);
        if(day==today.AddDays(-1))return Localization.Text("Yesterday¦history");
        return day.ToString(day.Year==today.Year?"d MMMM":"d MMMM yyyy",Localization.DisplayCulture);
    }
    // Russian has three forms: 1 and 21, 2 to 4, and the rest.
    internal static string HistoryCount(int count)
    {
        bool russian=Localization.DisplayCulture.TwoLetterISOLanguageName=="ru";
        int ten=count%10,hundred=count%100;
        string key=(russian?ten==1&&hundred!=11:count==1)?"{0} message¦history":russian&&ten is >=2 and <=4&&hundred is <12 or >14?"{0} messages¦few":"{0} messages¦history";
        return Localization.Format(key,count.ToString(CultureInfo.CurrentCulture));
    }
}
