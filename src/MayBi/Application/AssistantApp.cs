namespace MayBi;

public sealed partial class App
{
    internal AssistantRuntime Assistant {get;private set;}=null!;
    private AssistantWindow? assistantWindow;
    internal void ShowAssistant()
    {
        if(overlay!=null){overlay.OpenAssistant();return;}
        ShowAssistantWindow();
    }
    internal void ShowAssistantWindow()
    {
        if(assistantWindow==null){assistantWindow=new(this);assistantWindow.Closed+=(_,_)=>assistantWindow=null;}
        assistantWindow.Show();if(assistantWindow.WindowState==System.Windows.WindowState.Minimized)assistantWindow.WindowState=System.Windows.WindowState.Normal;assistantWindow.Activate();
    }
    // Opens the chat with a text in the message field. Nothing is sent until the person presses Send.
    internal async System.Threading.Tasks.Task<bool> DraftForAssistant(string text)
    {
        ShowAssistant();
        await Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.Loaded);
        var view=overlay?.IslandAssistantView??assistantWindow?.Chat;
        view?.Compose(text);return view!=null;
    }
    internal void ShowAssistantProviders()
    {
        ShowSettings();settingsWindow?.OpenAiSettings();
    }
    internal void ShowHermesSettings(){ShowSettings();settingsWindow?.OpenAiHermesSettings();}
    internal void ShowVoiceSettings()
    {
        ShowSettings();settingsWindow?.OpenAiVoiceSettings();
    }
    internal void HideAssistant(){Assistant?.StopSession();assistantWindow?.Hide();}
}
