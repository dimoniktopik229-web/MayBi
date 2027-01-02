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
    // While the setup arranges the hot corners, or has given Windows back, a corner does nothing by itself.
    internal bool SetupHoldsCorners {get;set;}
    // The width of the question that hangs in place of the island; the panels beside it follow.
    internal double? SetupIslandWidth {get;private set;}
    internal void FollowSetup(double? width){if(SetupIslandWidth==width)return;SetupIslandWidth=width;MayFinder?.FollowIsland();}
    internal void ShowWelcome()
    {
        if(setup!=null){setup.Activate();return;}
        ActionHints.Waiting=true;ShowInterface();setup=new SetupFlow(this);setup.Start();
    }
    internal SetupScene? SetupPage=>setup?.Scene;
    // Something of the desk is moving in the setup right now: work that can wait waits.
    internal bool SetupMoves=>setup?.Moves==true;
    internal void SetupClosed(SetupFlow closed){if(setup==closed)setup=null;ActionHints.Waiting=setup!=null;}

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
