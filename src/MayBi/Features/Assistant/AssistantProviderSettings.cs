using System;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal sealed partial class AssistantProviderSettings : UserControl
{
    private readonly AssistantRuntime ai;
    private readonly App app;
    private readonly ComboBox model=new(){IsEditable=true,IsTextSearchEnabled=true,StaysOpenOnEdit=true},realtimeModel=new(){IsEditable=true,IsTextSearchEnabled=true,StaysOpenOnEdit=true};
    private readonly ComboBox list=new(),preset=new(){ItemsSource=AssistantProviderCatalog.Presets,SelectedIndex=0},voiceProvider=new(),chatProvider=new();
    private readonly ComboBox protocol=new(){ItemsSource=new[]{"ChatCompletions","Responses","Anthropic","Gemini"}};
    private readonly ComboBox realtimeProtocol=new(){ItemsSource=AssistantVoiceSession.Protocols};
    private readonly TextBox name=UI.Input("Provider name",""),url=UI.Input("API base URL",""),realtimeUrl=UI.Input("Realtime WebSocket URL",""),voiceName=UI.Input("Voice name",""),instructions=UI.Input("Assistant instructions","");
    private readonly PasswordBox key=new(){MaxLength=2000};
    private readonly TextBlock status=UI.Text(Localization.Text(""),11,UI.Muted),keyStatus=UI.Text(Localization.Text(""),11,UI.Muted);
    private readonly TextBlock hermesHelp=UI.Text(Localization.Text("Connect your own Hermes API server. Its tools, skills and memory stay in Hermes. May Ai handles chat, voice and the sharing source you select. Use Connect Hermes for the setup guide."),11,UI.Muted);
    private readonly Button enable;
    private readonly CheckBox vision,imageReplies;
    private readonly TextBlock capabilityStatus=UI.Text(Localization.Text(""),11,UI.Muted);
    internal event Action<string,bool>? FeedbackChanged;
    private void Feedback(string text,bool error=false){status.Foreground=error?UI.Brush("#F0B8B2"):UI.Muted;Accessibility.Announce(status,text);FeedbackChanged?.Invoke(text,error);}
    private bool syncing,imageInput,imageOutput;
    private readonly Expander connectionEditor=new(){Header="Edit connection details",IsExpanded=false,Margin=new(0,14,0,8)};
    internal AssistantProviderSettings(App app,bool embedded=true)
    {
        this.app=app;ai=app.Assistant;embeddedLook=embedded;if(embedded){Loaded+=(_,_)=>InsetActions();SetupSectionChanged+=_=>Dispatcher.BeginInvoke(new Action(InsetActions),System.Windows.Threading.DispatcherPriority.Loaded);}Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/MayBi;component/Features/Assistant/AssistantTheme.xaml",UriKind.Relative)});
        var page=new StackPanel{Margin=embedded?new Thickness(0):new Thickness(24,20,24,24)};
        var header=new DockPanel();var orb=new AssistantOrb{Width=54,Height=54,ReduceMotion=app.Settings.ReduceMotion};header.Children.Add(orb);var intro=new StackPanel{Margin=new(12,0,0,0)};intro.Children.Add(UI.Heading(Localization.Text("Your AI, your provider"),22));intro.Children.Add(UI.Text(Localization.Text("Connect an API. Choose how you chat, speak and share context."),12,UI.Muted));header.Children.Add(intro);if(!embedded)page.Children.Add(header);
        BuildSetupNavigation(page);var chatPage=setupPages["Chat"];var voicePage=setupPages["Voice"];var advancedPage=setupPages["Advanced"];
        enable=AssistantWindow.Pill("",()=>{ai.Options.Enabled=!ai.Options.Enabled;SaveConfiguration("AI companion");RefreshEnabled();});enable.Margin=new(0,16,0,12);advancedPage.Children.Insert(0,enable);
        var character=AssistantWindow.Pill(ai.Options.IslandCharacter?"Idle character visible":"Idle character hidden",()=>{});
        character.Click+=(_,_)=>{try{ai.SetIslandCharacter(!ai.Options.IslandCharacter);character.Content=ai.Options.IslandCharacter?Localization.Text("Idle character visible"):Localization.Text("Idle character hidden");Feedback("Idle character saved · "+(ai.Options.IslandCharacter?"On":"Off")+".");}catch{Feedback("Could not save the island character preference.",true);}};
        advancedPage.Children.Add(character);setupPages["Hermes"].Children.Add(HermesSetup());
        if(embedded)
        {
            // Settings template v3: each on/off pill is a row with its icon and name, the pill on the right.
            advancedPage.Children.Remove(enable);advancedPage.Children.Remove(character);
            advancedPage.Children.Insert(0,PillRow("AI companion","sparkles",enable));
            advancedPage.Children.Insert(1,PillRow("Idle character","eye",character));
        }
        chatPage.Children.Add(UI.Heading(Localization.Text("Your chat connection"),20));chatPage.Children.Add(UI.Text(Localization.Text("Choose who answers your messages. Your connection stays saved on this PC."),13,UI.Muted));
        Label(chatPage,"Use for chat",chatProvider);UI.LocalizedName(chatProvider,"Chat provider");chatProvider.SelectionChanged+=async(_,_)=>{if(!syncing && chatProvider.SelectedItem is AssistantProvider selected && selected.Id!=ai.Options.SelectedProvider){try{if(!await ConfirmProviderChanges()){syncing=true;chatProvider.SelectedItem=ai.Provider;syncing=false;return;}ai.SelectProvider(selected.Id);Reload(selected.Id);Feedback("Chat provider saved · "+selected.Name+".");}catch(Exception){Feedback("Could not save the chat provider.",true);}}};
        voiceProvider.SelectionChanged+=(_,_)=>{if(!syncing && voiceProvider.SelectedItem is AssistantProvider selected){ai.Options.SelectedVoiceProvider=selected.Id;SaveConfiguration("Voice provider");}};
        var add=new Grid();add.ColumnDefinitions.Add(new());add.ColumnDefinitions.Add(new(){Width=GridLength.Auto});add.Children.Add(preset);var addButton=AssistantWindow.Pill("Add provider",AddProvider);addButton.Margin=new(8,0,0,0);Grid.SetColumn(addButton,1);add.Children.Add(addButton);var providerLibrary=new StackPanel();providerLibrary.Children.Add(UI.Text(Localization.Text("Add another provider, or choose which saved connection to edit."),12,UI.Muted));providerLibrary.Children.Add(add);
Label(providerLibrary,"Saved connection to edit",list);chatPage.Children.Add(new Expander{Header=Localization.Text("Add or manage connections"),Content=providerLibrary,Margin=new(0,16,0,16)});UI.LocalizedName(list,"Saved AI providers");list.SelectionChanged+=async(_,_)=>{if(!syncing)await ChangeEditedProvider();};
        var chatStatus=new StackPanel();chatStatus.Children.Add(connectionStatus);chatStatus.Margin=new(0,14,0,14);chatPage.Children.Insert(4,chatStatus);
        var quick=new WrapPanel{Margin=new(0,0,0,12)};quick.Children.Add(AssistantWindow.Pill("Edit connection",()=>{connectionEditor.IsExpanded=true;connectionEditor.BringIntoView();}));quick.Children.Add(AssistantWindow.Pill("Check connection",()=>_=TestConnection()));quick.Children.Add(AssistantWindow.Pill("Open chat",app.ShowAssistant,true));chatPage.Children.Add(quick);
        var connection=new StackPanel();
        var saveActions=new WrapPanel{Margin=new(0,4,0,14)};saveActions.Children.Add(AssistantWindow.Pill("Save provider",()=>_=SaveProvider(),true));saveActions.Children.Add(AssistantWindow.Pill("Test connection",()=>_=TestConnection()));connection.Children.Add(saveActions);
        name.MaxLength=60;var technical=new StackPanel();Label(technical,"Connection name",name);Label(technical,"Chat API protocol",protocol);connection.Children.Add(new Expander{Header=Localization.Text("Advanced · API protocol"),Content=technical,Margin=new(0,8,0,4)});Label(connection,"API base URL",url);url.MaxLength=2048;Label(connection,"Model · choose one or paste its name",model);UI.LocalizedName(model,"Chat model");InitializeModelPicker(connection);
        Label(connection,"API key",key);UI.LocalizedName(key,"API key");connection.Children.Add(keyStatus);
        hermesHelp.Margin=new(0,10,0,10);connection.Children.Add(hermesHelp);
        connection.Children.Add(UI.Text(Localization.Text("Your key is stored securely in Windows. Leave it blank to keep the saved key."),11,UI.Muted));
        var imageOptions=new StackPanel();
        vision=new CheckBox{Margin=new(0,10,0,8)};UI.LocalizedName(vision,"Image input");vision.Click+=(_,_)=>{imageInput=vision.IsChecked==true;RefreshCapabilities();RefreshDraftFeedback();};imageOptions.Children.Add(vision);imageOptions.Children.Add(UI.Text(Localization.Text("Enable image input if this model can understand attached images, PDF pages, video frames and shared windows. Agent tools are managed in Hermes; May Ai does not execute local actions."),11,UI.Muted));
        imageReplies=new CheckBox();UI.LocalizedName(imageReplies,"Image replies");imageReplies.Click+=(_,_)=>{imageOutput=imageReplies.IsChecked==true;RefreshCapabilities();RefreshDraftFeedback();};imageOptions.Children.Add(imageReplies);capabilityStatus.Margin=new(0,6,0,10);imageOptions.Children.Add(capabilityStatus);imageOptions.Children.Add(UI.Text(Localization.Text("Enable image replies only for compatible image models: Responses image generation, Gemini image models or Chat Completions endpoints with image output. Hermes uses its own configured image tools. Image links returned in chat can always be displayed."),11,UI.Muted));protocol.SelectionChanged+=(_,_)=>RefreshCapabilities();
        BuildImageCheck(imageOptions);connection.Children.Add(new Expander{Header=Localization.Text("Images & files"),Content=imageOptions,Margin=new(0,16,0,10)});
        var realtime=new StackPanel();Label(realtime,"Voice protocol",realtimeProtocol);Label(realtime,"Realtime WebSocket URL",realtimeUrl);realtimeUrl.MaxLength=2048;realtime.Children.Add(AssistantWindow.Pill("Use protocol URL",()=>realtimeUrl.Text=AssistantVoiceSession.DefaultUrl(realtimeProtocol.SelectedItem?.ToString()??"OpenAIRealtime")));Label(realtime,"Realtime model ID",realtimeModel);UI.LocalizedName(realtimeModel,"Realtime model");Label(realtime,"Provider voice name",voiceName);voiceName.MaxLength=60;realtime.Children.Add(UI.Text(Localization.Text("OpenAI Realtime and Gemini Live use different protocols. Model access and charges depend on your provider. No microphone or screen is opened by saving."),11,UI.Muted));connection.Children.Add(new Expander{Header=Localization.Text("Advanced · live voice connection"),Content=realtime,Margin=new(0,14,0,8)});
        var maintenance=new WrapPanel();maintenance.Children.Add(AssistantWindow.Pill("Forget key",ForgetKey));maintenance.Children.Add(AssistantWindow.Pill("Remove provider + key",RemoveProvider));connection.Children.Add(new Expander{Header=Localization.Text("Remove connection or key"),Content=maintenance,Margin=new(0,16,0,10)});
        connectionEditor.Content=connection;chatPage.Children.Add(connectionEditor);

        BuildVoiceWorkspace(voicePage);
        advancedPage.Children.Add(WidgetNavigationSettings());
        var prompt=new StackPanel();Label(prompt,"Assistant instructions",instructions);instructions.AcceptsReturn=true;instructions.TextWrapping=TextWrapping.Wrap;instructions.Height=92;instructions.MaxLength=8000;instructions.Text=ai.Options.Instructions;prompt.Children.Add(AssistantWindow.Pill("Save instructions",()=>{ai.Options.Instructions=instructions.Text;SaveConfiguration("Assistant instructions");}));advancedPage.Children.Add(new Expander{Header=Localization.Text("Assistant instructions"),Content=prompt,Margin=new(0,14,0,8)});
        status.Margin=new(0,12,0,0);page.Children.Add(status);
        page.Children.Add(UI.Text(Localization.Text("You choose when to use the microphone or share your screen. Hermes manages its own tools and permissions."),11,UI.Muted));
        Content=page;
        Reload();RefreshEnabled();SelectSetupSection("Overview");InitializeDraftFeedback();RefreshDraftFeedback();
    }
    private readonly bool embeddedLook;
    // Inside the settings window the panel speaks in the settings type scale: section titles, not poster headings.
    internal void UseSettingsTypeScale()
    {
        foreach(var text in Descendants(this).OfType<TextBlock>())
        {
            if(text.FontSize>=16){text.FontSize=15;text.FontWeight=FontWeights.SemiBold;}
            else if(text.FontSize<11)text.FontSize=11;
        }
        static System.Collections.Generic.IEnumerable<DependencyObject> Descendants(DependencyObject root)
        {
            foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                yield return child;
                foreach(var deeper in Descendants(child))yield return deeper;
            }
        }
    }
    internal void ClearSecrets(){key.Clear();hermesPassword?.Clear();}
    // Settings template v3: an action sits at its natural width where row names start, not as a bar across the page.
    private void InsetActions()
    {
        foreach(var body in setupPages.Values)
        {
            // Loose notes directly on a page read as quiet help under the rows.
            foreach(var note in body.Children.OfType<TextBlock>().Where(text=>text.FontSize<=13.5&&text.FontWeight<=FontWeights.Normal&&text.Margin.Left<44
                &&!(body.Children.IndexOf(text)>0&&body.Children[body.Children.IndexOf(text)-1] is TextBlock{FontSize:>=15})).ToArray())
            {note.Margin=new(46,Math.Max(note.Margin.Top,4),0,Math.Max(note.Margin.Bottom,8));note.FontSize=12;note.MaxWidth=640;note.HorizontalAlignment=HorizontalAlignment.Left;note.TextWrapping=TextWrapping.Wrap;}
            Walk(body);
        }
        static void Walk(DependencyObject node)
        {
            foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
            {
                // Big window headings read as the quiet group titles of the settings pages.
                // A row of action buttons starts where row names start too.
                if(child is WrapPanel buttons&&buttons.Children.Count>0&&buttons.Children.OfType<UIElement>().All(item=>item is Button)&&buttons.Margin.Left<44&&LogicalTreeHelper.GetParent(buttons) is StackPanel)
                {buttons.Margin=new(46,Math.Max(buttons.Margin.Top,6),0,Math.Max(buttons.Margin.Bottom,6));continue;}
                // Nested notes too, unless they sit in a row (a grid) or explain the heading just above them.
                if(child is TextBlock{FontSize:<=13.5} nested&&nested.FontWeight<=FontWeights.Normal&&nested.Margin.Left<44
                    &&LogicalTreeHelper.GetParent(nested) is StackPanel{Orientation:Orientation.Vertical} holder&&LogicalTreeHelper.GetParent(holder) is not (Grid or DockPanel or WrapPanel)
                    &&!(holder.Children.IndexOf(nested)>0&&holder.Children[holder.Children.IndexOf(nested)-1] is TextBlock{FontSize:>=15}))
                {nested.Margin=new(46,Math.Max(nested.Margin.Top,4),0,Math.Max(nested.Margin.Bottom,8));nested.FontSize=12;nested.MaxWidth=640;nested.HorizontalAlignment=HorizontalAlignment.Left;nested.TextWrapping=TextWrapping.Wrap;continue;}
                if(child is TextBlock{FontSize:>=16.5} heading){heading.FontSize=15;heading.FontWeight=FontWeights.SemiBold;heading.Margin=new(2,Math.Max(heading.Margin.Top,14),0,4);continue;}
                if(child is Button{HorizontalAlignment:HorizontalAlignment.Stretch} action&&LogicalTreeHelper.GetParent(action) is StackPanel{Orientation:Orientation.Vertical})
                {
                    action.HorizontalAlignment=HorizontalAlignment.Left;
                    action.Margin=new(46,Math.Max(action.Margin.Top,6),0,Math.Max(action.Margin.Bottom,8));
                    continue;
                }
                Walk(child);
            }
        }
    }
    private static FrameworkElement PillRow(string title,string glyph,Button pill)
    {
        var row=new Grid{MinHeight=64,Margin=new(2,0,0,0)};
        row.ColumnDefinitions.Add(new(){Width=new GridLength(44)});row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var tile=SettingsRowIcons.SectionBadge(title,Icons.Create(glyph,16,System.Windows.Media.Brushes.White));tile.VerticalAlignment=VerticalAlignment.Center;tile.HorizontalAlignment=HorizontalAlignment.Left;
        var name=UI.Caption(title,14,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.VerticalAlignment=VerticalAlignment.Center;
        pill.Margin=new(0);pill.VerticalAlignment=VerticalAlignment.Center;pill.HorizontalAlignment=HorizontalAlignment.Right;
        Grid.SetColumn(name,1);Grid.SetColumn(pill,2);
        var line=new Border{Height=1,Margin=new(44,0,0,0),VerticalAlignment=VerticalAlignment.Bottom,Background=SettingsTheme.LineSoft,IsHitTestVisible=false};Grid.SetColumnSpan(line,3);
        row.Children.Add(line);row.Children.Add(tile);row.Children.Add(name);row.Children.Add(pill);
        return row;
    }
    private static void Label(Panel page,string title,UIElement control)
    {var label=UI.Text(Localization.Text(title),13,UI.Muted);label.Margin=new(0,12,0,5);page.Children.Add(label);if(control is Control c){c.MinHeight=40;if(System.Windows.Automation.AutomationProperties.GetName(c).Length==0)UI.Named(c,title);}page.Children.Add(control);}
    private AssistantProvider? editorProvider;
    private AssistantProvider? Selected=>editorProvider;
    private void RefreshEnabled(){RefreshSetupOverview();enable.Content=ai.Options.Enabled?Localization.Text("AI companion on"):Localization.Text("Enable AI companion");if(speechEnable!=null)speechEnable.Content=enable.Content;}
    private void RefreshCapabilities()
    {
        vision.IsChecked=imageInput;vision.Content=Localization.Text("Image input · ")+(imageInput?"On":"Off");
        bool managed=Selected?.Backend=="Hermes",supported=!managed && protocol.SelectedItem?.ToString()!="Anthropic";
        imageReplies.IsEnabled=supported;imageReplies.IsChecked=supported && imageOutput;
        imageReplies.Content=managed?Localization.Text("Image replies · managed in Hermes"):!supported?Localization.Text("Image replies · unavailable for this protocol"):Localization.Text("Image replies · ")+(imageOutput?"On":"Off");
        bool pending=Selected is {} saved && (imageInput!=saved.Vision || (supported && imageOutput!=saved.ImageOutput));
        capabilityStatus.Text=pending?Localization.Text("Not saved yet · choose Save provider to apply these image preferences."):Localization.Text("Saved image input: ")+(Selected?.Vision==true?"On":"Off")+Localization.Text(". Your selected model must support images.");
    }
    private void Reload(string? selectedId=null)
    {
        syncing=true;chatProvider.ItemsSource=ai.Options.Providers.ToArray();chatProvider.SelectedItem=ai.Provider;list.ItemsSource=ai.Options.Providers.ToArray();list.SelectedItem=ai.Options.Providers.FirstOrDefault(p=>p.Id==(selectedId??ai.Options.SelectedProvider))??ai.Options.Providers.FirstOrDefault();voiceProvider.ItemsSource=ai.Options.Providers.ToArray();voiceProvider.SelectedItem=ai.VoiceProvider;syncing=false;LoadSelected();
    }
    private void LoadSelected()
    {
        CancelProviderRequest();imageCheckStatus.Text=Localization.Text("Image support: not tested for this selected connection.");loadingProvider=true;editorProvider=list.SelectedItem as AssistantProvider;draftPending=false;connectionStatus.Text=Localization.Text("Not tested yet.");model.ItemsSource=null;realtimeModel.ItemsSource=null;var selected=Selected;key.Clear();connectionEditor.Visibility=selected==null?Visibility.Collapsed:Visibility.Visible;
        list.IsEnabled=chatProvider.IsEnabled=voiceProvider.IsEnabled=ai.Options.Providers.Count>0;
        hermesHelp.Visibility=selected?.Backend=="Hermes"?Visibility.Visible:Visibility.Collapsed;
        if(selected==null){loadingProvider=false;status.Text=Localization.Text("Choose a preset and Add provider to get started.");keyStatus.Text="";RefreshCapabilities();return;}
        name.Text=selected.Name;url.Text=selected.BaseUrl;model.Text=selected.Model;protocol.SelectedItem=selected.Protocol;realtimeProtocol.SelectedItem=selected.RealtimeProtocol;realtimeUrl.Text=selected.RealtimeUrl;realtimeModel.Text=selected.RealtimeModel;voiceName.Text=selected.Voice;key.Clear();imageInput=selected.Vision;imageOutput=selected.ImageOutput;RefreshCapabilities();
        try{keyStatus.Text=ai.Keys.Exists(selected.Id)?Localization.Text("A key is saved for this Windows user. Leave blank to keep it."):Localization.Text("No key saved.");}catch{keyStatus.Text=Localization.Text("Windows credential storage is unavailable.");}
        connectionEditor.IsExpanded=selected.BaseUrl.Length==0 || selected.Model.Length==0 && selected.RealtimeModel.Length==0;loadingProvider=false;RefreshDraftFeedback();
    }
    private async void AddProvider()
    {
        if(!await ConfirmProviderChanges())return;
        if(ai.Options.Providers.Count>=12){status.Text=Localization.Text("Keep up to 12 providers. Remove one before adding another.");return;}
        var selected=AssistantProviderCatalog.Create(preset.SelectedItem?.ToString()??"OpenAI");
        if(selected.Name is "OpenAI" or "Google Gemini")
        {selected.RealtimeProtocol=selected.Name=="OpenAI"?"OpenAIRealtime":"GeminiLive";selected.RealtimeUrl=AssistantVoiceSession.DefaultUrl(selected.RealtimeProtocol);selected.Voice=selected.Name=="OpenAI"?"marin":"Kore";}
        ai.Options.Providers.Add(selected);if(ai.Options.SelectedProvider.Length==0)ai.Options.SelectedProvider=selected.Id;SaveConfiguration();Reload(selected.Id);
    }
    private AssistantProvider ReadFields(bool allowEmptyModel=false)
    {
        var original=Selected??throw new InvalidOperationException("Add a provider first.");
        var candidate=JsonSerializer.Deserialize<AssistantProvider>(JsonSerializer.Serialize(original))!;
        candidate.Name=name.Text.Trim();candidate.BaseUrl=url.Text.Trim();candidate.Model=model.Text.Trim();candidate.Protocol=protocol.SelectedItem?.ToString()??"ChatCompletions";candidate.Vision=imageInput;candidate.Tools=false;candidate.RealtimeUrl=realtimeUrl.Text.Trim();candidate.RealtimeModel=realtimeModel.Text.Trim();candidate.RealtimeProtocol=realtimeProtocol.SelectedItem?.ToString()??"OpenAIRealtime";candidate.Voice=voiceName.Text.Trim();
        candidate.ImageOutput=imageOutput && candidate.Backend!="Hermes" && candidate.Protocol!="Anthropic";
        if(candidate.Name.Length==0)throw new InvalidOperationException("Enter a provider name.");
        if(candidate.Backend=="Hermes"){candidate.Tools=false;if(candidate.Protocol!="ChatCompletions")throw new InvalidOperationException("Select ChatCompletions for Hermes Agent.");}
        if(candidate.BaseUrl.Length>0)AssistantTransport.ValidateEndpoint(candidate.BaseUrl);
        if(!allowEmptyModel && candidate.Model.Length==0 && candidate.RealtimeModel.Length==0)throw new InvalidOperationException("Enter a chat model or realtime model ID.");
        if(candidate.Model.Length>0 && candidate.BaseUrl.Length==0)throw new InvalidOperationException("Enter an API base URL for chat.");
        if(candidate.RealtimeUrl.Length>0)
        {if(!Uri.TryCreate(candidate.RealtimeUrl,UriKind.Absolute,out var endpoint) || endpoint.Scheme is not ("wss" or "ws") || endpoint.UserInfo.Length>0 || endpoint.Fragment.Length>0)throw new InvalidOperationException("Enter a valid realtime WebSocket URL.");var validation=new UriBuilder(endpoint){Scheme=endpoint.Scheme=="wss"?"https":"http"};AssistantTransport.ValidateEndpoint(validation.Uri.AbsoluteUri);}
        return candidate;
    }
    private async System.Threading.Tasks.Task<bool> SaveProvider()
    {
        if(providerBusy){ConnectionResult("Finish or cancel the current check before saving.");return false;}
        try
        {
            if(model.Text.Trim().Length==0 && realtimeModel.Text.Trim().Length==0 && !await EnsureModel())return false;
            var original=Selected!;var candidate=ReadFields();
            string savedId=ai.SaveProvider(original.Id,candidate,key.Password);key.Clear();Reload(savedId);Feedback("Provider saved · image input "+(candidate.Vision?"On":"Off")+" · "+(candidate.Backend=="Hermes"?"image replies managed in Hermes":candidate.ImageOutput?"image replies On":"image replies Off")+". Test connection to check API access.");return true;
        }
        catch(Exception ex){Feedback("Not saved · "+ex.Message,true);return false;}
    }
    private void Check(){try{ReadFields();status.Text=Localization.Text("Configuration looks valid. No network request was sent; model support is checked by your provider when you use it.");}catch(Exception ex){Feedback("Not saved · "+ex.Message,true);}}
    private void ForgetKey(){try{if(Selected is { } selected){ai.Keys.Remove(selected.Id);ai.ForgetConnectionCheck(selected.Id);key.Clear();keyStatus.Text=Localization.Text("Key removed from Windows Credential Manager.");}}catch(Exception ex){Feedback("Not saved · "+ex.Message,true);}}
    private async void RemoveProvider()
    {if(!await ConfirmProviderChanges())return;try{if(Selected is not { } selected)return;ai.ForgetConnectionCheck(selected.Id);ai.Keys.Remove(selected.Id);ai.Options.Providers.Remove(selected);if(ai.Options.SelectedProvider==selected.Id)ai.Options.SelectedProvider=ai.Options.Providers.FirstOrDefault()?.Id??"";if(ai.Options.SelectedVoiceProvider==selected.Id)ai.Options.SelectedVoiceProvider="";SaveConfiguration();Reload();}catch(Exception ex){Feedback("Not saved · "+ex.Message,true);}}
    private bool SaveConfiguration(string preference="AI preferences"){try{ai.SaveOptions();Feedback(preference+" saved · companion "+(ai.Options.Enabled?"On":"Off")+".");return true;}catch(Exception){Feedback("Not saved · could not save AI preferences. Check the local settings folder.",true);return false;}}
}
