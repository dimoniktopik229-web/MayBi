using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace MayBi;

internal static class PhoneLinkLiveRouteDiagnostics
{
    internal static async Task Run(App app,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!MayFinderCompositionDiagnostics.CanRunVisibleFixture(Environment.GetCommandLineArgs()))
            throw new InvalidOperationException("The real Phone Link route checks require isolated diagnostics and explicit visible-fixture opt-in.");

        check("Phone Link reports a connected phone on this Windows session",(await Task.Run(PhoneLinkPresence.Read)).Connected);
        await PhoneLinkBridge.Open("home");
        foreach(var (route,target,initial) in new[]{
            ("messages","MessagingNodeAutomationId","MediaNodeAutomationId"),
            ("calls","CallingNodeAutomationId","MediaNodeAutomationId"),
            ("photos","MediaNodeAutomationId","MessagingNodeAutomationId")})
        {
            bool prepared=await WaitForTab(initial,prepare:true);
            check("Phone Link "+route+" starts on a different selected tab",prepared);
            if(!prepared)continue;
            await PhoneLinkBridge.Open(route);
            check("Phone Link "+route+" selects the exact live tab",await WaitForTab(target,prepare:false));
        }
    }

    private static async Task<bool> WaitForTab(string id,bool prepare)
    {
        var deadline=Stopwatch.StartNew();
        do
        {
            if(await Task.Run(()=>CheckTab(id,prepare)))return true;
            await Task.Delay(200);
        }while(deadline.Elapsed<TimeSpan.FromSeconds(6));
        return false;
    }

    private static bool CheckTab(string id,bool prepare)
    {
        var condition=new AndCondition(
            new PropertyCondition(AutomationElement.AutomationIdProperty,id),
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem));
        foreach(var process in Process.GetProcessesByName("PhoneExperienceHost"))using(process)
        {
            try
            {
                var handle=process.MainWindowHandle;
                if(handle==IntPtr.Zero)continue;
                var tab=AutomationElement.FromHandle(handle).FindFirst(TreeScope.Descendants,condition);
                if(tab==null||tab.Current.IsOffscreen||!tab.Current.IsEnabled||
                   !tab.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var selection))continue;
                var item=(SelectionItemPattern)selection;
                if(prepare&&!item.Current.IsSelected)item.Select();
                if(item.Current.IsSelected)return true;
            }
            catch(ElementNotAvailableException){}
            catch(InvalidOperationException){}
        }
        return false;
    }
}
