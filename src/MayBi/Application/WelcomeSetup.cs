using System;
using System.IO;

namespace MayBi;

public sealed class WelcomeState
{
    public bool Pending {get;set;}
    public bool Completed {get;set;}
}

internal static class WelcomeSetup
{
    internal static bool ShouldOffer(Store store,bool existingProfile)
    {
        bool hasState=File.Exists(Path.Combine(store.DirectoryPath,"welcome.json"));
        var state=store.Load<WelcomeState>("welcome");
        if(state.Completed)return false;
        if(state.Pending)return true;
        if(hasState || existingProfile)return false;
        store.Save("welcome",new WelcomeState{Pending=true});
        return true;
    }

    internal static void Complete(Store store)=>store.Save("welcome",new WelcomeState{Completed=true});
}

public sealed partial class App
{
    private SetupFlow? setup;
    // While the setup covers the screen, MayBi's own windows stay away and nothing wakes them.
    internal bool SetupOpen {get;private set;}
    internal void ShowWelcome()
    {
        if(setup!=null){setup.Activate();return;}
        SetupOpen=true;VisibilityCoordinator.For(this).Request();
        setup=new SetupFlow(this);setup.Start();
    }
    internal SetupScene? SetupPage=>setup?.Scene;
    internal void ShowPanelsAfterSetup(){SetupOpen=false;VisibilityCoordinator.For(this).Request();}
    internal void SetupClosed(SetupFlow closed){if(setup!=closed)return;setup=null;ShowPanelsAfterSetup();}

    // The plain window of questions, for a PC where the page cannot be shown.
    private WelcomeWindow? welcomeWindow;
    internal void ShowWelcomeWindow()
    {
        if(welcomeWindow==null)
        {
            welcomeWindow=new WelcomeWindow(this);
            welcomeWindow.Closed+=(_,_)=>welcomeWindow=null;
        }
        welcomeWindow.Show();welcomeWindow.Activate();
    }
}
