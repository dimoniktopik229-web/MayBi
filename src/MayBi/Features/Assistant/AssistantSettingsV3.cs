using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// The May Ai page as settings shows it (mockup 30): cards of rows. The standalone provider window keeps its own layout.
internal sealed partial class AssistantProviderSettings
{
    private Action? refreshOverviewCard,refreshConnections,refreshToggles;
    private (string Id,double Seconds)? lastAnswer;

    private static readonly object OwnScale=new();
    private static readonly Brush Good=UI.Brush("#4ADE80"),Bad=UI.Brush("#F28B82");

    private static FrameworkElement Tile(string identity,string hue,string glyph)
    {
        var icon=Icons.Create(glyph,16,Brushes.White);
        var tile=SettingsBadgeArt.Badge(identity,SettingsRowGlyphs.ByRow.TryGetValue(identity,out var drawn)?drawn.Hue:hue,SettingsBadgeArt.OutlineOf(icon),icon);
        tile.VerticalAlignment=VerticalAlignment.Center;tile.HorizontalAlignment=HorizontalAlignment.Left;
        return tile;
    }
    private static Grid Heading(string name,string help,string hue,string glyph)
        =>SettingsWindow.RowHeading(Tile(name,hue,glyph),SettingsWindow.RowTitle(name),help);
    private static Border Row(string name,string help,string hue,string glyph,params FrameworkElement[] controls)
    {
        FrameworkElement control=controls.Length==1?controls[0]:Line(controls);
        return SettingsWindow.CardRow(SettingsWindow.RowLayout(Heading(name,help,hue,glyph),control));
    }
    private static Border Block(string name,string help,string hue,string glyph,FrameworkElement content)
    {
        content.Margin=new(SettingsWindow.RowTextInset,12,0,2);
        return SettingsWindow.CardRow(new StackPanel{Children={Heading(name,help,hue,glyph),content}});
    }
    private static StackPanel Line(params FrameworkElement[] items)
    {
        var line=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        for(int i=0;i<items.Length;i++){items[i].Margin=new(i==0?0:8,0,0,0);items[i].VerticalAlignment=VerticalAlignment.Center;line.Children.Add(items[i]);}
        return line;
    }
    private static Button Action(string english,Action action,bool primary=false)
    {
        var button=AssistantWindow.Pill(english,action,primary);SettingsWindow.Pill(button,primary);button.Margin=new(0);return button;
    }
    private static CheckBox Toggle(string english,bool value,Action<bool> changed)
    {
        var toggle=new CheckBox{IsChecked=value,VerticalAlignment=VerticalAlignment.Center};UI.LocalizedName(toggle,english);
        toggle.Click+=(_,_)=>changed(toggle.IsChecked==true);return toggle;
    }
    private static TextBlock State(string english,Brush color)
    {
        var text=UI.Text("● "+Localization.Text(english),12,color);text.FontWeight=FontWeights.SemiBold;text.VerticalAlignment=VerticalAlignment.Center;
        return text;
    }
    // A panel that already folds itself stays a plain block here: the row above it is the only switch.
    private static void WithoutHeader(Expander expander)
    {
        expander.IsExpanded=true;expander.Margin=new(0);
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetBinding(ContentPresenter.ContentProperty,new Binding("Content"){Source=expander});
        expander.Template=new ControlTemplate(typeof(Expander)){VisualTree=presenter};
    }

    private void BuildOverviewCards(StackPanel overview)
    {
        var face=new AssistantOrb{Width=64,Height=64,Character=app.Settings.PetCharacter,PreviewSettings=app.Settings,ReduceMotion=app.Settings.ReduceMotion};
        var title=UI.Text("",22,SettingsTheme.Bone);title.Margin=new(-1,0,0,0);title.FontWeight=FontWeights.SemiBold;title.Tag=OwnScale;
        var detail=UI.Text("",12,SettingsTheme.Quiet);detail.TextWrapping=TextWrapping.Wrap;detail.Margin=new(0,4,0,0);
        var check=Action("Check connection¦assistant",()=>_=CheckFromOverview());
        var fix=Action("Change key",()=>{SelectSetupSection("Chat");connectionEditor.IsExpanded=true;key.Focus();},true);
        var names=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(16,0,16,0),Children={title,detail}};
        var head=new Grid();head.ColumnDefinitions.Add(new(){Width=GridLength.Auto});head.ColumnDefinitions.Add(new());head.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var buttons=Line(check,fix);Grid.SetColumn(names,1);Grid.SetColumn(buttons,2);// Mockup 30: the pet stands on a dark tile.
        var stand=new Border{Width=72,Height=72,CornerRadius=new(16),Background=UI.Brush("#17181C"),Child=face,VerticalAlignment=VerticalAlignment.Center};
        head.Children.Add(stand);head.Children.Add(names);head.Children.Add(buttons);
        var facts=new UniformGrid{Rows=1,Margin=new(0,18,0,0)};
        var fact=new (TextBlock Value,ContentControl State)[3];
        for(int i=0;i<3;i++)
        {
            var caption=UI.Caption(new[]{"Model","Voice","Link¦assistant"}[i],12,SettingsTheme.Quiet);
            var value=UI.Text("",14,SettingsTheme.Bone);value.FontWeight=FontWeights.SemiBold;value.Margin=new(0,3,0,4);value.TextTrimming=TextTrimming.CharacterEllipsis;
            var state=new ContentControl{Focusable=false};fact[i]=(value,state);
            caption.Tag=OwnScale;caption.HorizontalAlignment=value.HorizontalAlignment=state.HorizontalAlignment=HorizontalAlignment.Left;caption.TextAlignment=value.TextAlignment=TextAlignment.Left;
            facts.Children.Add(new Border{BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(i==0?0:1,0,0,0),Padding=new(i==0?0:16,0,12,0),Child=new StackPanel{Children={caption,value,state}}});
        }
        overview.Children.Add(SettingsWindow.PageCard(null,new StackPanel{Margin=new(2,6,2,6),Children={head,facts}}));
        overview.Children.Add(SettingsWindow.PageCard("How to use it",
            Row("Chat","Questions, pictures and files.","preview","chat",Action("Set up¦assistant",()=>SelectSetupSection("Chat")),Action("Open chat",app.ShowAssistant,true)),
            Row("Talk hands-free","Voice, microphone and wake word.","indigo","mic",Action("Set up¦assistant",OpenVoiceSetup)),
            Row("Hermes agent","Your agent's memory and tools inside May Ai.","shape","link",Action("Connect¦assistant",OpenHermesSetup))));
        refreshOverviewCard=()=>
        {
            var chat=ai.Setup.Chat;var provider=ai.Provider;bool failed=chat.Configured&&!chat.Verified&&chat.Title=="Connection needs attention";
            title.Text=Localization.Text(chat.Verified?"May Ai is ready":failed?"May Ai is not answering":chat.Configured?"May Ai has not been checked yet":"May Ai is not set up yet");
            detail.Text=chat.Verified&&lastAnswer is {} answer&&answer.Id==provider?.Id
                ?Localization.Format("Checked just now: the answer came in {0} seconds.",answer.Seconds.ToString("0.0"))
                :Localization.Text(chat.Detail);
            check.IsEnabled=!providerBusy;check.Content=Localization.Text(chat.Configured?"Check connection¦assistant":"Set up chat");
            fix.Visibility=failed?Visibility.Visible:Visibility.Collapsed;
            fact[0].Value.Text=string.IsNullOrWhiteSpace(provider?.Model)?Localization.Text("Not chosen"):provider!.Model;
            fact[0].State.Content=chat.Verified?State("Ready¦assistant",Good):failed?State("Not answering",Bad):State("Not checked",SettingsTheme.Quiet);
            var local=ai.Options.LocalVoice;
            fact[1].Value.Text=local.Enabled?Localization.Text(local.Managed?local.OwnModels?"My model files":"On this PC":"External server"):ai.VoiceProvider?.Name??Localization.Text("Online provider");
            fact[1].State.Content=ai.Setup.Voice.Configured?State("Ready¦assistant",Good):State("Not set up",SettingsTheme.Quiet);
            fact[2].Value.Text=provider?.Name??Localization.Text("Not chosen");
            fact[2].State.Content=chat.Verified?State("Connected¦assistant",Good):failed?State("No¦connection",Bad):State("Not checked",SettingsTheme.Quiet);
        };
    }
    private async System.Threading.Tasks.Task CheckFromOverview()
    {
        if(!ai.Setup.Chat.Configured){SelectSetupSection("Chat");return;}
        if(!await ConfirmProviderChanges())return;
        Reload(ai.Options.SelectedProvider);await TestConnection();RefreshSetupOverview();
    }

    private void BuildChatCards(StackPanel page)
    {
        var cards=new StackPanel();UI.LocalizedName(cards,"Chat provider");
        connectionStatus.Margin=new(0,8,0,0);connectionStatus.TextWrapping=TextWrapping.Wrap;
        var chips=new Grid();
        foreach(var (label,name) in new[]{("OpenAI","OpenAI"),("Anthropic","Anthropic"),("Google Gemini","Google Gemini"),("xAI","xAI"),("Ollama","Ollama"),("LM Studio","LM Studio"),("Own address","Custom Chat Completions")})
        {
            string chosen=name;var chip=Action(label,()=>{preset.SelectedItem=chosen;AddProvider();});
            // One row across the card, longer names get more room.
            chips.ColumnDefinitions.Add(new(){Width=new GridLength(label.Length+5,GridUnitType.Star)});Grid.SetColumn(chip,chips.ColumnDefinitions.Count-1);
            chip.Margin=new(0,0,label=="Own address"?0:8,8);chip.MinWidth=0;chip.HorizontalAlignment=HorizontalAlignment.Stretch;chips.Children.Add(chip);
        }
        // The two lists keep their selection handlers; the cards above are what the person clicks.
        var kept=new StackPanel{Visibility=Visibility.Collapsed,Children={chatProvider,list,preset}};
        page.Children.Add(SettingsWindow.PageCard("Who answers",
            Block("Connections","Click one to choose who answers in chat.","shape","link",new StackPanel{Children={cards,connectionStatus,kept}}),
            Block("Add a connection","The key stays on this PC only.","label","plus",chips)));
        var editor=SettingsWindow.PageCard(null,connectionEditor);
        connectionEditor.Margin=new(0);
        void Follow()=>editor.Visibility=connectionEditor.IsExpanded&&connectionEditor.Visibility==Visibility.Visible?Visibility.Visible:Visibility.Collapsed;
        connectionEditor.Expanded+=(_,_)=>Follow();connectionEditor.Collapsed+=(_,_)=>Follow();
        Follow();page.Children.Add(editor);
        BuildHistoryCard(page);
        refreshConnections=()=>
        {
            Follow();cards.Children.Clear();
            foreach(var provider in ai.Options.Providers)cards.Children.Add(ConnectionCard(provider));
            connectionStatus.Visibility=ai.Options.Providers.Count==0?Visibility.Collapsed:Visibility.Visible;
            if(ai.Options.Providers.Count==0){var none=UI.Caption("No connections yet. Add one below.",12,SettingsTheme.Quiet);SettingsWindow.KeepPlain(none);cards.Children.Add(new Border{Child=none,Padding=new(0,0,0,8)});}
        };
    }
    private Border ConnectionCard(AssistantProvider provider)
    {
        bool selected=provider.Id==ai.Options.SelectedProvider;var check=ai.ChatSetupFor(provider);
        var name=UI.Text(provider.Name,14,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;
        bool here=Uri.TryCreate(provider.BaseUrl,UriKind.Absolute,out var address)&&address.IsLoopback;
        var about=UI.Text((string.IsNullOrWhiteSpace(provider.Model)?Localization.Text("Model not chosen"):provider.Model)+" · "+Localization.Text(here?"on this PC":"over the internet"),12,SettingsTheme.Quiet);
        about.Margin=new(0,3,0,0);about.TextTrimming=TextTrimming.CharacterEllipsis;
        var names=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(12,0,12,0),Children={name,about}};
        var state=check.Verified?State("Answers",Good):check.Title=="Connection needs attention"?State("Not answering",Bad):State("Not checked",SettingsTheme.Quiet);
        var test=Action("Check",async()=>{if(!await ConfirmProviderChanges())return;Reload(provider.Id);await TestConnection();RefreshSetupOverview();});
        var change=Action("Change",async()=>{if(!await ConfirmProviderChanges())return;Reload(provider.Id);connectionEditor.IsExpanded=true;connectionEditor.BringIntoView();});
        test.IsEnabled=change.IsEnabled=!providerBusy;
        var right=Line(state,test,change);
        var row=new Grid();row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var tile=Tile(provider.Name,here?"gap":"preview",here?"screen":"sparkles");
        Grid.SetColumn(names,1);Grid.SetColumn(right,2);row.Children.Add(tile);row.Children.Add(names);row.Children.Add(right);
        var card=new Border{Child=row,CornerRadius=new(12),BorderThickness=new(1),BorderBrush=selected?SettingsTheme.NeutralAccent:SettingsTheme.LineSoft,
            Padding=new(14,10,14,10),Margin=new(0,0,0,8),Background=Brushes.Transparent,Cursor=Cursors.Hand,Focusable=true};
        System.Windows.Automation.AutomationProperties.SetName(card,provider.Name);
        void Choose(){if(chatProvider.Items.Contains(provider))chatProvider.SelectedItem=provider;}
        card.MouseLeftButtonUp+=(_,_)=>Choose();
        card.KeyDown+=(_,args)=>{if(args.Key is Key.Enter or Key.Space&&ReferenceEquals(args.OriginalSource,card)){args.Handled=true;Choose();}};
        return card;
    }

    private void BuildVoiceCards(StackPanel host)
    {
        var microphone=MicrophoneSettings();
        var voice=LocalVoiceSettings();
        var wake=WakeWordSettings();if(wake is Expander wakeFold)WithoutHeader(wakeFold);
        var models=InstalledSpeechSettings();if(models is Expander modelFold)WithoutHeader(modelFold);
        var audio=SpeechChecks();if(audio is Expander audioFold)WithoutHeader(audioFold);
        var extras=new Dictionary<string,FrameworkElement>
        {
            ["Wake"]=SettingsWindow.PageCard("Wake word",wake),["Models"]=SettingsWindow.PageCard("Voice models",models),["Audio"]=SettingsWindow.PageCard("Check your audio",audio)
        };
        string open="Setup";
        void Select(string id)
        {
            open=id;
            foreach(var item in extras)item.Value.Visibility=item.Key==id?Visibility.Visible:Visibility.Collapsed;
            if(extras.TryGetValue(id,out var shown))Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>shown.BringIntoView()));
        }
        selectVoicePage=Select;openVoicePage=id=>Select(open==id?"Setup":id);
        revealVoiceTarget=target=>
        {
            for(DependencyObject? node=target;node!=null;node=LogicalTreeHelper.GetParent(node))
                foreach(var item in extras)if(ReferenceEquals(node,item.Value)){Select(item.Key);return;}
        };
        host.Children.Add(microphone);host.Children.Add(voice);
        foreach(var item in extras.Values)host.Children.Add(item);
        Select("Setup");
    }
    private Action<string>? openVoicePage;

    private void BuildAdvancedCards(StackPanel page)
    {
        var enabled=Toggle("May Ai enabled",ai.Options.Enabled,value=>{ai.Options.Enabled=value;SaveConfiguration("AI companion");RefreshEnabled();});
        var character=Toggle("Spark is visible at rest",ai.Options.IslandCharacter,value=>
        {
            try{ai.SetIslandCharacter(value);Feedback("Idle character saved · "+(value?"On":"Off")+".");}
            catch{Feedback("Could not save the island character preference.",true);}
        });
        page.Children.Add(SettingsWindow.PageCard("Assistant¦card",
            Row("May Ai enabled","When off it does not start at all, and the widget link is closed too.","shape","sparkles",enabled),
            Row("Spark is visible at rest","Stays nearby even without a conversation.","magnify","eye",character)));
        var widgets=Toggle("Open widgets and tools",ai.Options.WidgetNavigation,value=>
        {
            try{ai.SetWidgetNavigation(value);Feedback("AI widget navigation saved · "+(value?"On":"Off")+".");}catch(Exception ex){status.Text=ex.Message;}
        });
        var change=Toggle("Change MayBi settings",ai.Options.MayChangeSettings,value=>
        {
            try{ai.SetMayChangeSettings(value);Feedback(value?"May Ai may change settings.":"May Ai may not change settings.");}
            catch(Exception ex){app.Store.Log(ex);Feedback("Could not save this setting.",true);}
        });
        page.Children.Add(SettingsWindow.PageCard("What it may do",
            Row("Change MayBi settings","For example: “make the island smaller”. It changes the draft, you apply it.","label","settings",change),
            Row("Open widgets and tools","Ask “Open Weather” or “Show my tasks”. It only changes the visible page.","indigo","nav-tools",widgets),
            Row("Connect other programs","Hermes and programs that support MCP.","preview","link",Action("Copy setup",()=>CopyMcpSetup(false)),Action("Save file…",SaveMcpSetup)),
            SettingsWindow.RareSettings("More connection options","More connection options",McpHelp())));
        instructions.AcceptsReturn=true;instructions.TextWrapping=TextWrapping.Wrap;instructions.MinHeight=72;instructions.MaxHeight=200;instructions.MaxLength=8000;
        instructions.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;SettingsWindow.KeepPlain(instructions);
        // The built-in instruction is shown in the interface language; it is saved only after the user edits it.
        string shown=ai.Options.Instructions==new AssistantOptions().Instructions?Localization.Text(ai.Options.Instructions):ai.Options.Instructions;
        instructions.Text=shown;
        instructions.LostKeyboardFocus+=(_,_)=>{if(instructions.Text!=shown&&instructions.Text!=ai.Options.Instructions){ai.Options.Instructions=instructions.Text;SaveConfiguration("Assistant instructions");}};
        page.Children.Add(SettingsWindow.PageCard("Instructions",Block("How to answer","May Ai keeps this in mind in every conversation. Saved when you leave the box.","preview","notes",instructions)));
        refreshToggles=()=>{change.IsChecked=ai.Options.MayChangeSettings;enabled.IsChecked=ai.Options.Enabled;character.IsChecked=ai.Options.IslandCharacter;widgets.IsChecked=ai.Options.WidgetNavigation;};
    }
}
