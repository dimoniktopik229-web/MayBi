using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;

namespace MayBi;

internal sealed record PhoneLinkState(bool Connected,string Name,IntPtr Source,Rect Picture,string Evidence,bool Mirroring=false,string? PictureData=null,string? MirrorUri=null)
{
    internal static readonly PhoneLinkState Offline=new(false,"",IntPtr.Zero,Rect.Empty,"");
}
internal sealed class PhoneLinkPresence:IDisposable
{
    private readonly DispatcherTimer timer=new(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(30)};
    private readonly Func<Task<PhoneLinkState>> read;
    private bool busy,disposed,enabled,interactive;
    private int generation,pendingGeneration;
    private Task<PhoneLinkState>? pendingRead;
    internal PhoneLinkState State {get;private set;}=PhoneLinkState.Offline;
    internal event Action? Changed;
    internal TimeSpan ProbeInterval=>timer.Interval;
    internal PhoneLinkPresence(Func<Task<PhoneLinkState>>? read=null){this.read=read??(()=>Task.Run(Read));timer.Tick+=async(_,_)=>await Refresh();}
    internal void Configure(bool enabled)
    {
        if(disposed||this.enabled==enabled)return;this.enabled=enabled;generation++;
        if(enabled){timer.Start();_=Refresh();}else{timer.Stop();Publish(PhoneLinkState.Offline);}
    }
    // Native UI Automation can enumerate hundreds of elements. A closed Start
    // only needs a warm connection hint, not interactive-rate refreshes.
    // Opening restores the original cadence and immediately requests fresh data.
    internal void SetInteractive(bool active)
    {
        if(disposed||interactive==active)return;interactive=active;
        timer.Stop();timer.Interval=TimeSpan.FromSeconds(active?4:30);
        if(enabled){timer.Start();if(active)_=Refresh();}
    }
    private void Publish(PhoneLinkState state){if(State==state)return;State=state;Changed?.Invoke();}
    internal async Task Refresh()
    {
        if(busy || disposed || !enabled)return;busy=true;
        try
        {
            if(pendingRead==null){pendingGeneration=generation;pendingRead=read();}
            var state=await pendingRead.WaitAsync(TimeSpan.FromSeconds(2));
            if(!disposed && enabled && pendingGeneration==generation)Publish(state);
        }
        catch{if(!disposed && enabled && pendingGeneration==generation)Publish(PhoneLinkState.Offline);}
        finally
        {
            bool stale=pendingGeneration!=generation;
            if(pendingRead?.IsCompleted==true)pendingRead=null;busy=false;
            // Never publish an older enable cycle, and avoid running parallel
            // native UIA queries if the previous one has not yet returned.
            if(stale && pendingRead==null && enabled && !disposed)_=Refresh();
        }
    }
    internal static PhoneLinkState Read()
    {
        var card=PhoneLinkCard.Read();
        if(card!=null)return card;
        foreach(string processName in new[]{"PhoneExperienceHost","YourPhoneAppProxyHost"})
        foreach(var process in Process.GetProcessesByName(processName))using(process)
        {
            try
            {
                var handle=process.MainWindowHandle;
                if(handle==IntPtr.Zero)EnumWindows((window,_)=>{GetWindowThreadProcessId(window,out uint id);if(id!=(uint)process.Id)return true;var title=new StringBuilder(160);GetWindowText(window,title,160);Native.GetWindowRect(window,out var r);if(title.Length>0 && r.Right-r.Left>20 && r.Bottom-r.Top>20){handle=window;return false;}return true;},IntPtr.Zero);
                if(handle==IntPtr.Zero)continue;
                Native.GetWindowRect(handle,out var bounds);if(bounds.Right<=bounds.Left || bounds.Bottom<=bounds.Top)continue;
                var root=AutomationElement.FromHandle(handle);
                var elements=root.FindAll(TreeScope.Descendants,System.Windows.Automation.Condition.TrueCondition).Cast<AutomationElement>().Take(600).ToArray();
                var header=elements.Where(e=>!e.Current.BoundingRectangle.IsEmpty && e.Current.BoundingRectangle.Top<bounds.Top+300).ToArray();
                if(header.Length<3)header=elements.TakeWhile(e=>e.Current.Name is not ("Недавние" or "Recent")).Take(70).ToArray();
                string[] names=header.Select(e=>e.Current.Name??"").Where(n=>n.Length>0).Distinct().ToArray();
                bool offline=elements.Select(e=>e.Current.Name??"").Any(n=>n.Contains("Не подключ",StringComparison.OrdinalIgnoreCase) || n.Contains("отключен",StringComparison.OrdinalIgnoreCase) || n.Contains("Disconnected",StringComparison.OrdinalIgnoreCase) || n.Contains("Not connected",StringComparison.OrdinalIgnoreCase) || n.Contains("Повторить попытку",StringComparison.OrdinalIgnoreCase) || n.Contains("Не удалось подключиться",StringComparison.OrdinalIgnoreCase) || n.Contains("Connecting to",StringComparison.OrdinalIgnoreCase) || n.Contains("Не удаётся подключиться",StringComparison.OrdinalIgnoreCase) || n.Contains("Не удается подключиться",StringComparison.OrdinalIgnoreCase) || n.Contains("Подключение к телефону",StringComparison.OrdinalIgnoreCase) || n.Contains("связь прервана",StringComparison.OrdinalIgnoreCase));
                bool connected=names.Any(n=>n.Contains("Подключено",StringComparison.OrdinalIgnoreCase) || n.Equals("Connected",StringComparison.OrdinalIgnoreCase) || n.StartsWith("Connected to ",StringComparison.OrdinalIgnoreCase));
                var picture=header.FirstOrDefault(e=>e.Current.ControlType==ControlType.Image && e.Current.BoundingRectangle.Width>=24 && e.Current.BoundingRectangle.Height>=35);
                var rect=picture?.Current.BoundingRectangle??Rect.Empty;
                if(!rect.IsEmpty)rect.Offset(-bounds.Left,-bounds.Top);
                string evidence=string.Join(" | ",header.Where(e=>e.Current.ControlType==ControlType.Button || e.Current.ControlType==ControlType.Image || (e.Current.Name??"").Contains('%') || (e.Current.Name??"").Contains("подключ",StringComparison.OrdinalIgnoreCase)).Select(e=>e.Current.ControlType.ProgrammaticName+":"+e.Current.AutomationId+":"+e.Current.Name).Take(22));
                if(!connected && !offline && processName=="YourPhoneAppProxyHost" && header.Any(e=>e.Current.AutomationId=="BackButton"))connected=true;
                if(!connected || offline)continue;
                if(rect.IsEmpty && processName=="YourPhoneAppProxyHost")rect=new Rect(4,Math.Min(80,(bounds.Bottom-bounds.Top)/5),Math.Max(1,bounds.Right-bounds.Left-8),Math.Max(1,bounds.Bottom-bounds.Top-84));
                var windowTitle=new StringBuilder(160);GetWindowText(handle,windowTitle,160);
                return new(connected && !offline,windowTitle.ToString(),handle,rect,evidence,processName=="YourPhoneAppProxyHost" && header.Any(e=>e.Current.AutomationId=="BackButton"));
            }
            catch(ElementNotAvailableException){}catch(InvalidOperationException){}catch(System.Runtime.InteropServices.COMException){}
        }
        return PhoneLinkState.Offline;
    }
    private delegate bool EnumWindow(IntPtr window,IntPtr data);
    [DllImport("user32.dll")]private static extern bool EnumWindows(EnumWindow callback,IntPtr data);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetWindowText(IntPtr window,StringBuilder text,int max);
    public void Dispose(){disposed=true;timer.Stop();Changed=null;}
}
