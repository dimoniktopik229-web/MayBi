using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;
internal sealed partial class AssistantProviderSettings
{
    private Expander? hermesSetup;
    private PasswordBox? hermesPassword;
    internal void OpenHermesSetup()
    {
        if(hermesSetup==null)return;SelectSetupSection("Hermes");connectionEditor.IsExpanded=false;hermesSetup.IsExpanded=true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>hermesSetup.BringIntoView(new Rect(0,0,Math.Max(1,hermesSetup.ActualWidth),40))));
    }
    private FrameworkElement HermesSetup()
    {
        var saved=ai.Options.Providers.FirstOrDefault(p=>p.Backend=="Hermes");
        var p=new StackPanel();p.Children.Add(UI.Heading(Localization.Text("Your Hermes, inside May Ai"),16));p.Children.Add(UI.Text(Localization.Text("May Ai handles chat, voice and the window/display you choose to share. Your Hermes agent keeps its own skills, memory, tools and permissions."),11,UI.Muted));
        Label(p,"1 · Enable API server in Hermes",UI.Text(Localization.Text("Open Hermes → API server, enable it, and set an API_SERVER_KEY for your profile. Start or restart the gateway with hermes gateway. Your model/provider must already be configured in Hermes. Webhooks are for external events."),11,UI.Muted));
        p.Children.Add(AssistantWindow.Pill("Copy gateway setup template",()=>Clipboard.SetText("API_SERVER_ENABLED=true\nAPI_SERVER_KEY=<your-own-long-random-key>\n\n# Start or restart after saving the profile .env:\nhermes gateway")));
        p.Children.Add(AssistantWindow.Pill("Open Hermes API setup guide",()=>Process.Start(new ProcessStartInfo("https://hermes-agent.nousresearch.com/docs/user-guide/features/api-server/"){UseShellExecute=true})));
        var address=UI.Input("Hermes API address",saved?.BaseUrl??"http://127.0.0.1:8642/v1/");address.MaxLength=2048;Label(p,"2 · Paste your Hermes API address",address);
        p.Children.Add(UI.Text(Localization.Text("Same PC: http://127.0.0.1:8642/v1/. Remote server: use its public HTTPS address, or forward its port to localhost. May Ai does not install or start Hermes for you."),10,UI.Muted));
        var profile=UI.Input("Optional Hermes profile name","");profile.MaxLength=64;Label(p,"Profile · optional",profile);p.Children.Add(UI.Text(Localization.Text("Leave empty for the default profile or a complete profile URL. With shared multi-profile routing enabled in Hermes, a name adds /p/name/v1/. Use that profile’s own key. Separate profile ports can also be pasted directly."),10,UI.Muted));
        var secret=new PasswordBox{MaxLength=2000};hermesPassword=secret;Label(p,"API_SERVER_KEY · from Hermes, not the underlying LLM provider",secret);
        p.Children.Add(UI.Text(Localization.Text("An existing saved key is kept only for the exact same Hermes address/profile. Keys stay in Windows Credential Manager; they are not put in chat or copied by the setup template."),10,UI.Muted));
        var agent=new ComboBox{IsEditable=true,IsTextSearchEnabled=true,Text=saved?.Model??"hermes-agent"};Label(p,"3 · Check the server and choose its advertised agent",agent);
        var images=new CheckBox{Content=UI.Text(Localization.Text("Allow the window/display images I choose to share"),11),IsChecked=saved?.Vision==true,Margin=new(0,12,0,8)};p.Children.Add(images);
        p.Children.Add(UI.Text(Localization.Text("Image understanding depends on the model configured in Hermes. The agent/model list is not a list of all underlying LLMs; change the agent’s LLM in Hermes."),10,UI.Muted));
        var result=UI.Text(embeddedLook?"":Localization.Text("Not connected yet. Check server reads metadata only; it does not start an agent task."),11,UI.Muted);result.Margin=new(0,8,0,8);p.Children.Add(result);if(embeddedLook)QuietWhenEmpty(result);
        var buttons=new WrapPanel();var check=AssistantWindow.Pill("Check server",()=>{});var connect=AssistantWindow.Pill("Connect & use Hermes",()=>{},true);buttons.Children.Add(check);buttons.Children.Add(connect);p.Children.Add(buttons);
        CancellationTokenSource? pending=null;
        string BaseUrl()
        {
            string value=address.Text.Trim().TrimEnd('/');string name=profile.Text.Trim();
            if(name.Length>0)
            {
                if(name.Any(c=>!char.IsAsciiLetterOrDigit(c) && c!='-' && c!='_'))throw new InvalidOperationException("Use letters, numbers, hyphens or underscores for the profile name.");
                if(new Uri(value,UriKind.Absolute).AbsolutePath.Contains("/p/",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("The address already includes a profile. Leave Profile empty.");
                if(value.EndsWith("/v1",StringComparison.OrdinalIgnoreCase))value=value[..^3];value+="/p/"+Uri.EscapeDataString(name)+"/v1";
            }
            else if(!value.EndsWith("/v1",StringComparison.OrdinalIgnoreCase))value+="/v1";
            return AssistantTransport.ValidateEndpoint(value).AbsoluteUri;
        }
        AssistantProvider? Existing(string endpoint)=>ai.Options.Providers.FirstOrDefault(v=>v.Backend=="Hermes" && string.Equals(v.BaseUrl.TrimEnd('/'),endpoint.TrimEnd('/'),StringComparison.Ordinal));
        async Task<bool> Check()
        {
            if(pending!=null)return false;pending=new();pending.CancelAfter(TimeSpan.FromSeconds(25));check.IsEnabled=connect.IsEnabled=address.IsEnabled=profile.IsEnabled=secret.IsEnabled=agent.IsEnabled=false;
            try
            {
                string endpoint=BaseUrl();var old=Existing(endpoint);string? token=secret.Password.Length>0?secret.Password:old==null?null:ai.Keys.Read(old.Id);
                if(string.IsNullOrWhiteSpace(token))throw new InvalidOperationException("Enter the API_SERVER_KEY from this Hermes profile.");
                result.Text=Localization.Text("Checking Hermes address, key and advertised agents…");var candidate=AssistantProviderCatalog.Create("Hermes Agent");candidate.BaseUrl=endpoint;
                using var api=new AssistantTransport();string[] models=await api.Models(candidate,token,pending.Token);if(models.Length==0)throw new InvalidOperationException("Server returned no agent/model IDs. Check its API server setup.");
                string typed=agent.Text.Trim();agent.ItemsSource=models;agent.Text=models.Contains(typed)?typed:models.Length==1?models[0]:"";result.Text=Localization.Format("Server available · {0} agent(s). Choose one, then Connect & use Hermes. No chat or tool task was started.", models.Length);return true;
            }
            catch(OperationCanceledException){result.Text=Localization.Text("Connection check stopped or timed out. Check the gateway address and whether Hermes is running.");return false;}
            catch(Exception ex){result.Text=Localization.Text("Could not connect: ")+ex.Message;return false;}
            finally{pending?.Dispose();pending=null;check.IsEnabled=connect.IsEnabled=address.IsEnabled=profile.IsEnabled=secret.IsEnabled=agent.IsEnabled=true;}
        }
        check.Click+=async(_,_)=>await Check();connect.Click+=async(_,_)=>
        {
            if(!await ConfirmProviderChanges() || !await Check())return;
            try
            {
                string endpoint=BaseUrl();string modelId=agent.Text.Trim();if(modelId.Length==0 || modelId.Length>160)throw new InvalidOperationException("Choose or paste an advertised agent ID first.");
                var old=Existing(endpoint);var candidate=AssistantProviderCatalog.Create("Hermes Agent");candidate.BaseUrl=endpoint;candidate.Model=modelId;candidate.Name=profile.Text.Trim().Length>0?"Hermes · "+profile.Text.Trim():"Hermes Agent";candidate.Vision=images.IsChecked==true;
                if(old!=null){candidate.Id=old.Id;ai.SaveProvider(old.Id,candidate,secret.Password);}
                else
                {
                    if(ai.Options.Providers.Count>=12)throw new InvalidOperationException("Remove an unused provider before adding Hermes.");
                    string previous=ai.Options.SelectedProvider;ai.Keys.Write(candidate.Id,secret.Password);
                    try{ai.Options.Providers.Add(candidate);ai.Options.SelectedProvider=candidate.Id;app.Store.Save("assistant",ai.Options);}
                    catch{ai.Options.Providers.Remove(candidate);ai.Options.SelectedProvider=previous;ai.Keys.Remove(candidate.Id);throw;}
                    ai.SelectProvider(candidate.Id);
                }
                ai.Options.Enabled=true;app.Store.Save("assistant",ai.Options);secret.Clear();Reload(candidate.Id);RefreshEnabled();Feedback("Hermes connection saved · selected for chat.");result.Text=Localization.Text("Hermes selected for chat. Return to May Ai to start. For spoken replies, choose a local speech pack in Voice setup.");app.Inform(Localization.Text("Hermes connected"),Localization.Text("Your agent is selected for May Ai chat."));
            }
            catch(Exception ex){result.Text=Localization.Text("Could not save Hermes connection: ")+ex.Message;Feedback(result.Text,true);}
        };
        if(!embeddedLook){p.Unloaded+=(_,_)=>{pending?.Cancel();secret.Clear();};return hermesSetup=new Expander{Header=Localization.Text("Connect Hermes · guided setup"),Content=p,Margin=new(0,12,0,10)};}
        // Mockup 30: four numbered steps in one card, the rest below. The controls and handlers are the ones above.
        p.Children.Clear();buttons.Children.Clear();
        foreach(var box in new FrameworkElement[]{address,profile,secret,agent}){box.Margin=new(0);box.MinHeight=36;box.Height=36;box.VerticalAlignment=VerticalAlignment.Center;}
        foreach(var box in new Control[]{address,profile,secret}){box.Background=SettingsTheme.Void;box.BorderBrush=SettingsTheme.Line;}
        address.Width=250;profile.Width=130;secret.Width=300;agent.Width=230;images.Content=null;images.Margin=new(0);images.VerticalAlignment=VerticalAlignment.Center;UI.LocalizedName(images,"Allow window and screen pictures");
        SettingsWindow.Pill(check,false);check.Margin=connect.Margin=new(0);result.Margin=new(2,6,0,0);result.FontSize=12;result.TextWrapping=TextWrapping.Wrap;
        var marks=new (Border Circle,TextBlock Number)[4];
        Border Step(int index,string title,string help,params FrameworkElement[] controls)
        {
            var number=UI.Text((index+1).ToString(),12,SettingsTheme.Bone);number.FontWeight=FontWeights.SemiBold;number.HorizontalAlignment=HorizontalAlignment.Center;number.VerticalAlignment=VerticalAlignment.Center;
            var circle=new Border{Width=28,Height=28,CornerRadius=new(14),Child=number,Background=SettingsTheme.LineSoft,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
            marks[index]=(circle,number);
            var heading=SettingsWindow.RowHeading(circle,SettingsWindow.RowTitle(title),help);
            var row=SettingsWindow.CardRow(SettingsWindow.RowLayout(heading,Line(controls)));
            return new Border{CornerRadius=new(12),Padding=new(14,0,14,0),Margin=new(0,0,0,6),Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1),Child=row};
        }
        // An empty box says what goes into it.
        static Grid Hinted(TextBox box,string hint)
        {
            var words=UI.Caption(hint,12,SettingsTheme.Quiet);words.IsHitTestVisible=false;words.VerticalAlignment=VerticalAlignment.Center;words.Margin=new(12,0,0,0);
            void Show()=>words.Visibility=box.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
            box.TextChanged+=(_,_)=>Show();Show();
            return new Grid{Children={box,words}};
        }
        var numbered=new StackPanel{Children=
        {
            Step(0,"Hermes address","The profile can be left empty.",address,Hinted(profile,"Profile¦hermes")),
            Step(1,"Key","API_SERVER_KEY from your Hermes.",secret),
            Step(2,"Check the server","No tasks are sent to the agent.",check),
            Step(3,"Choose an agent","It will answer in chat.",agent,connect)
        }};
        var steps=SettingsWindow.PageCard("Connect step by step",numbered,result);
        var more=SettingsWindow.PageCard("More¦options",
            Row("Allow window and screen pictures","Only the ones you share yourself.","background","screen",images),
            Row("Setup on the Hermes side","A ready template and a guide.","size","settings",
                Action("Copy template",()=>Clipboard.SetText("API_SERVER_ENABLED=true\nAPI_SERVER_KEY=<your-own-long-random-key>\n\n# Start or restart after saving the profile .env:\nhermes gateway")),
                Action("Guide",()=>Process.Start(new ProcessStartInfo("https://hermes-agent.nousresearch.com/docs/user-guide/features/api-server/"){UseShellExecute=true}))));
        void Mark()
        {
            bool[] done={address.Text.Trim().Length>0,secret.Password.Length>0||ai.Options.Providers.Any(v=>v.Backend=="Hermes"),agent.ItemsSource!=null,ai.Provider?.Backend=="Hermes"};
            for(int i=0;i<4;i++)
            {
                // A drawn tick sits in the middle of the circle; the text one hangs below it.
                marks[i].Circle.Child=done[i]?new System.Windows.Shapes.Path{Data=System.Windows.Media.Geometry.Parse("M0,5 L4.5,9.5 L13,0"),Stroke=Good,StrokeThickness=2.4,StrokeStartLineCap=System.Windows.Media.PenLineCap.Round,StrokeEndLineCap=System.Windows.Media.PenLineCap.Round,StrokeLineJoin=System.Windows.Media.PenLineJoin.Round,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}:marks[i].Number;
                marks[i].Circle.Background=done[i]?UI.Brush("#334ADE80"):SettingsTheme.LineSoft;
            }
        }
        address.TextChanged+=(_,_)=>Mark();secret.PasswordChanged+=(_,_)=>Mark();System.ComponentModel.DependencyPropertyDescriptor.FromProperty(ItemsControl.ItemsSourceProperty,typeof(ComboBox)).AddValueChanged(agent,(_,_)=>Mark());
        var layout=new StackPanel{Children={steps,more}};layout.IsVisibleChanged+=(_,_)=>Mark();Mark();
        layout.Unloaded+=(_,_)=>{pending?.Cancel();secret.Clear();};
        hermesSetup=new Expander{Content=layout};UI.LocalizedName(hermesSetup,"Connect Hermes");WithoutHeader(hermesSetup);return hermesSetup;
    }
}
