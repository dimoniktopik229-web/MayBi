using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Interop;

namespace MayBi;

internal static class StartAccessibilityStress
{
    internal static int Probe(string[] args)
    {
        if(args.Length!=4||!int.TryParse(args[1],out int pid)||!long.TryParse(args[2],out long hwnd))return 2;
        int roots=0,controls=0,focus=0,patterns=0;string failure="";
        var worker=new Thread(()=>
        {
            try
            {
                AutomationFocusChangedEventHandler handler=(sender,_)=>{try{if(sender is AutomationElement e&&e.Current.ProcessId==pid)Interlocked.Increment(ref focus);}catch(ElementNotAvailableException){}};
                Automation.AddAutomationFocusChangedEventHandler(handler);
                try
                {
                    var until=DateTime.UtcNow.AddSeconds(9);
                    while(DateTime.UtcNow<until)
                    {
                        var root=AutomationElement.FromHandle(new IntPtr(hwnd));if(root.Current.ProcessId!=pid)throw new InvalidOperationException("Probe target changed.");
                        var elements=root.FindAll(TreeScope.Descendants,Condition.TrueCondition);roots++;controls=Math.Max(controls,elements.Count);
                        foreach(AutomationElement element in elements)if(element.Current.ControlType==ControlType.Edit&&element.TryGetCurrentPattern(ValuePattern.Pattern,out _)){patterns++;break;}
                        Thread.Sleep(25);
                    }
                }
                finally{Automation.RemoveAutomationFocusChangedEventHandler(handler);}
            }
            catch(Exception ex){failure=ex.GetType().Name;}
        }){IsBackground=true};worker.SetApartmentState(ApartmentState.MTA);worker.Start();
        if(!worker.Join(12000))failure="Probe timeout";
        File.WriteAllText(args[3],$"roots={roots}\ncontrols={controls}\nfocus={focus}\neditPatterns={patterns}\nfailure={failure}\n");
        return failure.Length==0&&roots>5&&controls>3&&patterns>0?0:1;
    }
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        app.Settings.StartMenuEnabled=true;app.Settings.StartMenuPhonePanel=false;app.Settings.ReduceMotion=true;Motion.Configure(app.Settings);
        var menu=new CornerStartWindow(app,true);var other=new StressWindow{Width=180,Height=80,ShowInTaskbar=false,Title="Synthetic focus target"};
        try
        {
            menu.Show();menu.Open();other.Show();await Task.Delay(150);
            string report=Path.Combine(directory,"accessibility-probe.txt");var start=new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false,CreateNoWindow=true};
            foreach(string arg in new[]{"--start-uia-probe",Environment.ProcessId.ToString(),new WindowInteropHelper(menu).Handle.ToInt64().ToString(),report})start.ArgumentList.Add(arg);
            using var probe=Process.Start(start)??throw new InvalidOperationException("Probe did not start.");
            try{for(int i=0;i<60;i++){other.Activate();menu.Collapse();await Task.Delay(55);menu.Open();menu.Activate();await Task.Delay(70);}await probe.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(8));}
            finally{if(!probe.HasExited)probe.Kill(true);}
            check("External accessibility queries survive repeated Start activation",probe.ExitCode==0);check("Accessibility child tree remains available",File.Exists(report)&&!File.ReadAllText(report).Contains("controls=0"));
        }
        finally{other.Close();menu.DisposeMenu();}
    }
    private sealed class StressWindow:System.Windows.Window
    {protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer()=>new StableWindowPeer(this);}
}
