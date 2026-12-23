using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Path=System.IO.Path;

namespace MayBi;

// The page "Desktop tools" of mockup v3-24 (mk20-24-tools): quieter music while you speak, and a file for the phone.
public sealed partial class SettingsWindow
{
    private DesktopToolsStage? desktopToolsStage;
    private Action<int>? selectToolsTab;
    private int toolsTab;

    private void DesktopToolsSettings()
    {
        desktopToolsStage=null;
        var views=new FrameworkElement[]{TaggedCard("Microphone ducking",DuckingCard()),TaggedCard("File to phone",PhoneCard())};
        string[] labels=["Ducking¦tools","To the phone¦tools"];
        var strip=new SettingsTabStrip();
        for(int i=0;i<views.Length;i++)
        {
            int tab=i;
            strip.Add(labels[i],"tools-tab-"+i,()=>selectToolsTab?.Invoke(tab));
            page.Children.Add(views[i]);
        }
        pageTabsHost.Content=strip;
        selectToolsTab=selected=>
        {
            toolsTab=selected;
            for(int i=0;i<views.Length;i++)views[i].Visibility=i==selected?Visibility.Visible:Visibility.Collapsed;
            strip.Select(selected);
            ShowDesktopToolsStage();
        };
        // The notes move to the page "Widgets" together with its mockup; until then they are kept here.
        page.Children.Add(TaggedCard("Floating notes",new Border{Child=RareNotes()}));
        selectToolsTab(toolsTab);
    }

    // Search opens the tab that holds what was found.
    private void RevealToolsTab(string section)
    {
        if(section=="Microphone ducking")selectToolsTab?.Invoke(0);
        else if(section=="File to phone")selectToolsTab?.Invoke(1);
    }

    private Border DuckingCard()
    {
        var s=Draft;var rows=new List<Border>();
        void Rows(){foreach(var row in rows){row.IsEnabled=s.MusicDuckingEnabled;row.Opacity=s.MusicDuckingEnabled?1:.45;}}
        void Shown(bool play){ShowDesktopToolsStage();if(play)desktopToolsStage?.Play();}
        rows.Add(CardRow("Music volume meanwhile¦tools","",TrackNumber("Music volume during speech","tools-duck-level",s.MusicDuckingPercent,0,100,25," %",value=>{s.MusicDuckingPercent=(int)value;Shown(false);})));
        rows.Add(CardRow("Smooth transition¦tools","",TrackNumber("Smooth transition","tools-duck-time",s.MusicDuckingTransitionMs,100,3000,350,"ms¦tools",value=>{s.MusicDuckingTransitionMs=(int)value;Shown(true);},50)));
        // An application is remembered by its program file, as the mixer reports it.
        rows.Add(CardBlock("What gets quieter¦tools","",ProgramChips("Add a program that gets quieter",s.MusicDuckingApps,
            shortcut=>shortcut.AppId!=null?null:WorkspaceService.MatchExecutable(shortcut.Target),program=>(DuckingTitle(program),new Shortcut{Name=DuckingTitle(program),Target=program}),()=>Shown(false))));
        Rows();
        return PageCard("Ducking while you speak¦tools",new UIElement[]
        {
            CardRow("Make the music quieter when you speak¦tools","",GestureSwitch("Enable microphone ducking",s.MusicDuckingEnabled,on=>{s.MusicDuckingEnabled=on;Rows();Shown(true);}))
        }.Concat(rows).ToArray());
    }

    private static string DuckingTitle(string program)=>program.StartsWith("name:",StringComparison.Ordinal)?program[5..]:ProgramTitle(program);

    private Border PhoneCard()
    {
        var s=Draft;
        var hint=UI.Text("",12,SettingsTheme.Quiet);hint.Margin=new(0,3,0,0);hint.TextWrapping=TextWrapping.Wrap;
        AutomationProperties.SetLiveSetting(hint,AutomationLiveSetting.Polite);AutomationProperties.SetAutomationId(hint,"tools-phone-state");
        string problem="";
        void Share(string path)
        {
            problem="";
            if(app.Tools?.ShareWithPhone(path,s.PhoneTransferExpiryMinutes,out problem)==true)problem="";
            Refresh();
        }
        Button choose=null!,stop=null!;
        choose=WallpaperAccentButton(StartPill("Choose a file for the phone","Choose¦tools",()=>
        {
            var dialog=new OpenFileDialog{CheckFileExists=true,Title=Localization.Text("Choose a file for the phone")};
            if(dialog.ShowDialog(this)==true)Share(dialog.FileName);
        }));
        stop=StartPill("Cancel sharing","Stop¦tools",()=>{app.Tools?.StopPhoneShare();problem="";Refresh();});
        var name=RowHeading(RowBadge("Choose a file¦tools"),RowTitle("Choose a file¦tools"),"");((Panel)name.Children[1]).Children.Add(hint);
        var row=CardRow(RowLayout(name,new StackPanel{Orientation=Orientation.Horizontal,Children={choose,stop}}));
        void Refresh()
        {
            var share=app.Tools?.SharedWithPhone;
            choose.Visibility=share==null?Visibility.Visible:Visibility.Collapsed;
            stop.Visibility=share==null?Visibility.Collapsed:Visibility.Visible;
            hint.Text=share==null
                ?problem.Length>0?problem:Localization.Text("Or drop it here.¦tools")
                :share.State switch
                {
                    PhoneDownloadState.Completed=>Localization.Text("The phone has it. The link still works.¦tools"),
                    PhoneDownloadState.Sending=>Localization.Format("Sending: {0}%",(int)(share.Progress*100)),
                    PhoneDownloadState.Interrupted=>Localization.Text("The transfer broke off. Open the link again.¦tools"),
                    _=>Localization.Format("Waiting for the phone until {0}",share.Expires.ToLocalTime().ToString("HH:mm"))
                };
            if(toolsTab==1)ShowDesktopToolsStage();
        }
        int[] times=[5,15,60];
        // Another time chosen in the tool's own window stays in the list while it is in use.
        if(!times.Contains(s.PhoneTransferExpiryMinutes))times=[..times.Append(s.PhoneTransferExpiryMinutes).Order()];
        var card=PageCard("A file for the phone¦tools",row,
            CardRow("The link lives¦tools","Then it stops opening.¦tools",StartChoice("Receiver link lifetime",
                times.Select(minutes=>minutes switch{5=>Localization.Text("5 minutes¦tools"),15=>Localization.Text("15 minutes¦tools"),60=>Localization.Text("1 hour¦tools"),_=>Localization.Format("{0} min",minutes)}).ToArray(),Array.IndexOf(times,s.PhoneTransferExpiryMinutes),index=>s.PhoneTransferExpiryMinutes=times[index])));
        card.AllowDrop=true;
        card.DragOver+=(_,args)=>{args.Effects=args.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;args.Handled=true;};
        card.Drop+=(_,args)=>
        {
            args.Handled=true;
            if(args.Data.GetData(DataFormats.FileDrop) is not string[] paths)return;
            if(paths.Length==1&&File.Exists(paths[0]))Share(paths[0]);
            else{problem=Localization.Text("One file at a time, please.¦tools");Refresh();}
        };
        card.Loaded+=(_,_)=>{if(app.Tools is {} tools){tools.PhoneShareChanged-=Refresh;tools.PhoneShareChanged+=Refresh;}Refresh();};
        card.Unloaded+=(_,_)=>{if(app.Tools is {} tools)tools.PhoneShareChanged-=Refresh;};
        Refresh();
        return card;
    }

    private FrameworkElement RareNotes()
    {
        var s=Draft;
        return RareSettings("Rare note settings","Rare settings: notes on the desktop",PageCard(null,
            CardRow("Notes on the desktop¦tools","",GestureSwitch("Show floating notes",s.FloatingNoteEnabled,on=>s.FloatingNoteEnabled=on)),
            CardRow("Hide them by themselves¦tools","A pinned note and the one you write in stay.",GestureSwitch("Auto-hide floating notes",s.FloatingNoteAutoHide,on=>s.FloatingNoteAutoHide=on)),
            CardRow("Snap them to the grid¦tools","The same step as the widgets have.",GestureSwitch("Align notes to widget grid",s.FloatingNoteSnapToGrid,on=>s.FloatingNoteSnapToGrid=on)),
            CardRow("Your notes¦tools","",StartPill("Open floating notes","Open¦tools",()=>app.Tools?.OpenPage("tools-note"))),
            CardBlock("Where the notes stand¦tools","",FloatingNoteZoneEditor.Build(app,()=>app.Tools?.DesktopNotes,Draft,Save))));
    }

    // Reusable entry for the existing Visibility category.
    private void DesktopNotesVisibilitySettings()
    {
        var s=Draft;
        page.Children.Add(Section("Floating notes",Check("Show floating notes",s.FloatingNoteEnabled,v=>s.FloatingNoteEnabled=v),Check("Auto-hide floating notes",s.FloatingNoteAutoHide,v=>s.FloatingNoteAutoHide=v),UI.Caption("Pinned and focused notes stay visible. Other notes follow the shared fullscreen and maximized-window rules.",11,UI.Muted)));
    }

    // ---- Preview

    private void ShowDesktopToolsStage()
    {
        if(current!="DesktopTools")return;
        desktopToolsStage??=new(app.DiagnosticMode);
        desktopToolsStage.Scene.Height=CardSceneHeight;
        if(toolsTab==0)desktopToolsStage.ShowDucking(Draft);
        else desktopToolsStage.ShowPhone(app.Tools?.SharedWithPhone);
        PublishEffectsScene(desktopToolsStage.Scene,"Desktop tools");
    }

    private sealed class DesktopToolsStage
    {
        private const double Track=152;
        private readonly bool diagnostic;
        private readonly Grid stage=new();
        private readonly List<Border> levels=[];
        private Settings shown=new();
        private string drawn="";
        internal CardScene Scene {get;}

        internal DesktopToolsStage(bool diagnostic)
        {
            this.diagnostic=diagnostic;
            Scene=new CardScene(stage){Background=Brushes.Transparent,OwnCaption=true};
            AutomationProperties.SetAutomationId(Scene,"settings-tools-preview");
        }

        internal void ShowDucking(Settings s)
        {
            shown=s;
            string now=string.Join('|',s.MusicDuckingApps.Take(2).Prepend("duck:"+s.MusicDuckingEnabled+Accessibility.HighContrast));
            if(drawn!=now)
            {
                drawn=now;levels.Clear();stage.Children.Clear();
                var pair=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,14,0,0),Children={Voice(),Mixer(s)}};
                Fit(pair);
            }
            foreach(var level in levels){level.BeginAnimation(FrameworkElement.WidthProperty,null);level.Width=Track*Quiet;((TextBlock)level.Tag).Text=(int)Math.Round(Quiet*100)+"%";}
        }

        // A card taller than usual makes the scene narrower; both plates still have to fit.
        private void Fit(FrameworkElement pair)=>stage.Children.Add(new Viewbox{Child=pair,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly});

        private double Quiet=>shown.MusicDuckingEnabled?shown.MusicDuckingPercent/100d:1;

        // The music goes down in exactly the chosen time.
        internal void Play()
        {
            if(!shown.MusicDuckingEnabled||shown.ReduceMotion||!SystemParameters.ClientAreaAnimation)return;
            foreach(var level in levels)
                level.BeginAnimation(FrameworkElement.WidthProperty,new DoubleAnimation(Track,Track*Quiet,TimeSpan.FromMilliseconds(shown.MusicDuckingTransitionMs)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseInOut}});
        }

        private static Border Plate(UIElement child,double width)
        {
            var plate=new Border{Child=child,Width=width,CornerRadius=new(16),Padding=new(16,13,16,14),Margin=new(13,0,13,0),BorderThickness=new(1),
                Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#EB0E0F1A"),BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#24FFFFFF")};
            MayFinderAppearance.Preserve(plate);System.Windows.Documents.TextElement.SetFontFamily(plate,SettingsTheme.Body);
            return plate;
        }

        private static TextBlock Words(string text,double size,bool strong=true,bool quiet=false)
        {
            var words=UI.Text(text,size,Accessibility.HighContrast?SystemColors.WindowTextBrush:quiet?UI.Brush("#9A9DAA"):Brushes.White);
            if(strong)words.FontWeight=FontWeights.SemiBold;
            words.VerticalAlignment=VerticalAlignment.Center;words.TextTrimming=TextTrimming.CharacterEllipsis;
            MayFinderAppearance.Preserve(words);
            return words;
        }

        private static Border Voice()
        {
            var bars=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Height=52,Margin=new(0,12,0,12)};
            double[] shape=[6,11,18,27,37,45,39,29,20,40,48,38,29,18,11,8,6];
            for(int i=0;i<shape.Length;i++)
                bars.Children.Add(new Border{Width=5.5,Height=shape[i],CornerRadius=new(2.75),Margin=new(2.4,0,2.4,0),VerticalAlignment=VerticalAlignment.Center,Background=UI.Brush(i is >=8 and <=12?"#FFC562":"#46D66B")});
            var level=new Grid{Height=5,Children={new Border{CornerRadius=new(2.5),Background=UI.Brush("#2EFFFFFF")},new Border{CornerRadius=new(2.5),Background=UI.Brush("#46D66B"),Width=172,HorizontalAlignment=HorizontalAlignment.Left}}};
            return Plate(new StackPanel{Children={Words(Localization.Text("Microphone: you are speaking¦tools"),12.5),bars,level}},288);
        }

        private Border Mixer(Settings s)
        {
            var rows=new StackPanel{Children={Words(Localization.Text(s.MusicDuckingEnabled?"The music is quieter while you speak¦tools":"The music plays as usual¦tools"),12.5)}};
            var chosen=s.MusicDuckingApps.Take(2).ToArray();
            if(chosen.Length==0){Row(RowBadge("Player¦tools"),Localization.Text("Player¦tools"),true);Row(RowBadge("Browser¦tools"),Localization.Text("Browser¦tools"),true);}
            foreach(string program in chosen)
            {
                string title=DuckingTitle(program);
                var icon=new Grid{Width=26,Height=26};
                var plate=new Border{CornerRadius=new(8),Background=UI.Brush("#33FFFFFF"),Child=Words(title[..Math.Min(2,title.Length)],10.5)};
                ((TextBlock)plate.Child).HorizontalAlignment=HorizontalAlignment.Center;icon.Children.Add(plate);
                if(!diagnostic&&Path.IsPathFullyQualified(program))
                {
                    var own=new ShortcutIcon(new Shortcut{Name=title,Target=program}){Width=26,Height=26};
                    own.AvailabilityChanged+=known=>plate.Visibility=known?Visibility.Collapsed:Visibility.Visible;
                    icon.Children.Add(own);
                }
                Row(icon,title,true);
            }
            Row(RowBadge("Call¦tools"),Localization.Text("Call¦tools"),false);
            return Plate(rows,356);

            void Row(FrameworkElement icon,string title,bool quieter)
            {
                var line=new Grid{Height=39,Margin=new(0,rows.Children.Count==1?5:0,0,0)};
                foreach(double width in new[]{36,0,Track,48})line.ColumnDefinitions.Add(new(){Width=width==0?new GridLength(1,GridUnitType.Star):new GridLength(width)});
                var fit=new Viewbox{Width=26,Height=26,Child=icon,HorizontalAlignment=HorizontalAlignment.Left};
                var name=Words(title,12.5);name.Margin=new(0,0,10,0);
                var amount=Words("100%",12.5);amount.HorizontalAlignment=HorizontalAlignment.Right;
                var fill=new Border{CornerRadius=new(3),Height=6,Width=Track,HorizontalAlignment=HorizontalAlignment.Left,Background=quieter?SettingsTheme.NeutralAccent:UI.Brush("#8DB8FF"),Tag=amount};
                if(quieter)levels.Add(fill);
                var bar=new Grid{VerticalAlignment=VerticalAlignment.Center,Children={new Border{CornerRadius=new(3),Height=6,Background=UI.Brush("#2EFFFFFF")},fill}};
                Grid.SetColumn(name,1);Grid.SetColumn(bar,2);Grid.SetColumn(amount,3);
                foreach(var part in new UIElement[]{fit,name,bar,amount})line.Children.Add(part);
                rows.Children.Add(line);
            }
        }

        // The code of the shared file; before a file is chosen, a sample that only names the page.
        internal void ShowPhone(MayBiTools.PhoneShare? share)
        {
            string now="phone:"+share?.Name+share?.Link+(share!=null)+Accessibility.HighContrast;
            if(drawn==now)return;
            drawn=now;levels.Clear();stage.Children.Clear();
            bool noNetwork=share is {Link:null};
            var code=new Image{Source=CaptureQr.Create(share?.Link??"MayBi: "+Localization.Text("Choose a file and its code appears here.¦tools"),6),Width=118,Height=118,Stretch=Stretch.Uniform,Opacity=noNetwork?.15:1};
            RenderOptions.SetBitmapScalingMode(code,BitmapScalingMode.NearestNeighbor);
            UI.LocalizedName(code,"Scan this QR code on your phone");
            var sheet=new Border{Background=Brushes.White,CornerRadius=new(12),Padding=new(4),Margin=new(0,0,48,0),VerticalAlignment=VerticalAlignment.Center,Child=code};
            MayFinderAppearance.Preserve(sheet);
            var file=new Grid();
            file.ColumnDefinitions.Add(new(){Width=GridLength.Auto});file.ColumnDefinitions.Add(new());file.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            var icon=new Viewbox{Width=26,Height=26,Child=RowBadge("Shared file¦tools"),Margin=new(0,0,10,0)};
            var name=Words(share?.Name??Localization.Text("holiday_photo.jpg¦tools"),12.5);
            var size=Words(share==null?Localization.Text("4.2 MB¦tools"):ProgressText.Bytes(share.Length),12,false,true);size.Margin=new(12,0,0,0);
            Grid.SetColumn(name,1);Grid.SetColumn(size,2);
            foreach(var part in new UIElement[]{icon,name,size})file.Children.Add(part);
            var title=Words(Localization.Text(noNetwork?"No local network¦tools":"Point the phone’s camera¦tools"),15);
            var help=Words(Localization.Text(noNetwork?"Connect the computer and the phone to the same Wi-Fi.¦tools":"The phone and the computer are on the same Wi-Fi.¦tools"),12,false,true);help.Margin=new(0,5,0,14);help.TextWrapping=TextWrapping.Wrap;
            var card=Plate(new StackPanel{Children={title,help,new Border{CornerRadius=new(12),Background=UI.Brush("#17FFFFFF"),Padding=new(10,8,10,8),Child=file}}},386);
            card.Margin=new(0);card.VerticalAlignment=VerticalAlignment.Center;card.Padding=new(19,16,19,20);
            Fit(new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,8,0,0),Children={sheet,card}});
        }
    }
}
