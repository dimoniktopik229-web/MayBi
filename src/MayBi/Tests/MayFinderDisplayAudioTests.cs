using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Windows.Devices.Enumeration;

namespace MayBi;
internal static class MayFinderDisplayAudioTests
{
    // These tests use synthetic modes and an injected driver. They must never
    // change a real monitor, default endpoint, volume, mute, or privacy setting.
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool condition){if(!condition)throw new InvalidOperationException("Display/audio assertion failed");}
        test("MayFinder display/audio diagnostics gate every new native action",()=>
        {
            var driver=new Driver();using var display=new MayFinderDisplay(true,driver);
            var screens=display.Snapshot();var mode=display.Modes(screens[0].Device)[0];bool restored=false;
            Assert(display.Preview(mode,()=>restored=true).GetAwaiter().GetResult().Contains("отключено",StringComparison.Ordinal));
            Assert(display.PreviewPlacement(screens[1],screens[0],MayFinderDisplaySide.Left,()=>restored=true).GetAwaiter().GetResult().Contains("отключено",StringComparison.Ordinal));
            Assert(display.SetColor(screens[0].Device,true).Contains("отключено",StringComparison.Ordinal));
            Assert(display.Confirm().Contains("отключено",StringComparison.Ordinal));display.Revert();
            Assert(display.Color(screens[0].Device).Readable && display.ThemeStatus().Length>0 && display.CurrentMode(screens[0].Device)!=null);
            Assert(!restored && !display.PreviewActive && display.NativeWriteCount==0 && driver.Calls.Count==0 && driver.Reads==0);
            var output=MayFinderAudioConfiguration.Read("not-a-real-device",false,true);var input=MayFinderAudioConfiguration.Read("not-a-real-device",true,true);
            Assert(output.Spatial.Contains("поддерживается",StringComparison.Ordinal) && input.Access.Contains("пример",StringComparison.Ordinal));
        });
        test("MayFinder display orientation swaps dimensions only on odd quarter turns",()=>
        {
            using var display=new MayFinderDisplay(true);var mode=display.Modes("fixture")[0];
            var portrait=MayFinderDisplay.Oriented(mode,1);var reversePortrait=MayFinderDisplay.Oriented(portrait,3);var landscape=MayFinderDisplay.Oriented(portrait,2);
            Assert(portrait.Width==1440 && portrait.Height==2560 && portrait.Hertz==144 && portrait.Native.DisplayOrientation==1);
            Assert(reversePortrait.Width==1440 && reversePortrait.Height==2560 && reversePortrait.Native.DisplayOrientation==3);
            Assert(landscape.Width==2560 && landscape.Height==1440 && landscape.Native.DisplayOrientation==2);
            bool rejected=false;try{MayFinderDisplay.Oriented(mode,4);}catch(ArgumentOutOfRangeException){rejected=true;}Assert(rejected);
        });
        test("MayFinder monitor placement preserves adjacency with negative desktop coordinates",()=>
        {
            var anchor=new MayFinderDisplayMonitor("a","A",true,-1920,-200,1920,1080,100);var moving=new MayFinderDisplayMonitor("b","B",false,0,0,1280,1024,100);
            Assert(MayFinderDisplay.AdjacentPosition(moving,anchor,MayFinderDisplaySide.Right)==(0,-200));
            Assert(MayFinderDisplay.AdjacentPosition(moving,anchor,MayFinderDisplaySide.Left)==(-3200,-200));
            Assert(MayFinderDisplay.AdjacentPosition(moving,anchor,MayFinderDisplaySide.Above)==(-1920,-1224));
            Assert(MayFinderDisplay.AdjacentPosition(moving,anchor,MayFinderDisplaySide.Below)==(-1920,880));
            Assert(!MayFinderDisplay.Overlaps(0,-200,moving,anchor) && MayFinderDisplay.Overlaps(-1,-200,moving,anchor));
        });
        test("MayFinder temporary display mode validates before applying and reverts on disposal",()=>
        {
            var driver=new Driver();using(var display=new MayFinderDisplay(false,driver))
            {
                display.Preview(driver.Next,()=>{}).GetAwaiter().GetResult();Assert(display.PreviewActive && driver.Current.PelsWidth==2560);
                Assert(driver.Calls.Select(c=>c.Flags).SequenceEqual(new[]{2,0}));
            }
            Assert(driver.Current.PelsWidth==1920 && driver.Calls.Select(c=>c.Flags).SequenceEqual(new[]{2,0,0}));
        });
        test("MayFinder rejected display mode never shows a pending confirmation",()=>
        {
            var driver=new Driver{TestResult=-2};using var display=new MayFinderDisplay(false,driver);
            Assert(display.Preview(driver.Next,()=>{}).GetAwaiter().GetResult().Contains("не поддерживается",StringComparison.Ordinal));
            display.Confirm();Assert(!display.PreviewActive && display.NativeWriteCount==0 && driver.Calls.Count==1 && driver.Calls[0].Flags==2);
        });
        test("MayFinder confirmation persists exactly the previewed mode and disables rollback",()=>
        {
            var driver=new Driver();var display=new MayFinderDisplay(false,driver);display.Preview(driver.Next,()=>{}).GetAwaiter().GetResult();
            Assert(display.Confirm().Contains("сохранено",StringComparison.Ordinal) && !display.PreviewActive);display.Dispose();
            Assert(driver.Current.PelsWidth==2560 && driver.Calls.Select(c=>c.Flags).SequenceEqual(new[]{2,0,1}));
        });
        test("MayFinder failed display persistence retains its restore path",()=>
        {
            var driver=new Driver{PersistResult=-3};using var display=new MayFinderDisplay(false,driver);display.Preview(driver.Next,()=>{}).GetAwaiter().GetResult();
            Assert(display.Confirm().Contains("Откат остаётся включён",StringComparison.Ordinal) && display.PreviewActive);
            display.Revert();Assert(!display.PreviewActive && driver.Current.PelsWidth==1920);
        });
        test("MayFinder confirmed registry save requiring restart is reported as saved",()=>
        {
            var driver=new Driver{PersistResult=1};using var display=new MayFinderDisplay(false,driver);display.Preview(driver.Next,()=>{}).GetAwaiter().GetResult();
            Assert(display.Confirm().Contains("нужен перезапуск",StringComparison.Ordinal) && !display.PreviewActive);
        });
        test("MayFinder failed display restore remains retryable",()=>
        {
            var driver=new Driver();using var display=new MayFinderDisplay(false,driver);display.Preview(driver.Next,()=>{}).GetAwaiter().GetResult();
            driver.RestoreResult=-1;display.Revert();Assert(display.PreviewActive && display.LastRestoreStatus.Contains("Не удалось",StringComparison.Ordinal));
            driver.RestoreResult=0;display.Revert();Assert(!display.PreviewActive && driver.Current.PelsWidth==1920);
        });
        test("Choosing another monitor turns off the mode and HDR controls until its own answer arrives",()=>WithPanel((slow,find,pump)=>
        {
            var monitors=find.One<ComboBox>("Display monitor");var modes=find.One<ComboBox>("Display mode");var attempt=find.One<Button>("Try this mode for 15 seconds");CheckBox Hdr()=>find.One<CheckBox>("HDR");
            void Press(ButtonBase button)=>typeof(ButtonBase).GetMethod("OnClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(button,null);
            pump(()=>attempt.IsEnabled);var first=Hdr();var firstModes=modes.Items.Cast<object>().ToArray();
            Assert(first.IsEnabled && firstModes.Length>0 && firstModes.Cast<MayFinderDisplayMode>().All(m=>m.Device=="A"));
            slow.Hold("B");monitors.SelectedIndex=1;
            Assert(!attempt.IsEnabled && !modes.IsEnabled && !first.IsEnabled && !firstModes.Any(modes.Items.Contains));
            // Even a press that slips through a disabled control must not reach either monitor.
            Press(attempt);Press(first);Assert(slow.Changed.Count==0 && first.IsChecked==false);
            // A, B, A again: the late answer about B and an old answer about A enable nothing.
            slow.Hold("A");monitors.SelectedIndex=0;Assert(!attempt.IsEnabled && !first.IsEnabled);
            slow.Release("B");pump(null);Assert(!attempt.IsEnabled && !first.IsEnabled && modes.Items.Count==0);
            Press(attempt);Press(first);Assert(slow.Changed.Count==0);
            slow.Release("A");pump(()=>attempt.IsEnabled);
            Assert(modes.Items.Cast<MayFinderDisplayMode>().All(m=>m.Device=="A"));Press(Hdr());Assert(slow.Changed.SequenceEqual(["A"]));
            monitors.SelectedIndex=1;pump(()=>attempt.IsEnabled);slow.Changed.Clear();Press(attempt);Assert(slow.Changed.Count>0 && slow.Changed.All(device=>device=="B"));
        }));
        test("MayFinder display interop matches Windows SDK structure sizes",()=>Assert(Marshal.SizeOf<MayFinderDisplay.NativeMode>()==220 && MayFinderDisplay.ColorInteropLayoutValid()));
        test("MayFinder audio balance never amplifies or changes the peak channel",()=>
        {
            foreach(double position in new[]{0d,10,50,73,100})
            {
                var levels=MayFinderAudioConfiguration.BalanceLevels(.65,position);
                Assert(Math.Abs(Math.Max(levels.Left,levels.Right)-.65)<.00001 && levels.Left>=0 && levels.Right>=0 && levels.Left<=.65f && levels.Right<=.65f);
                Assert(Math.Abs(MayFinderAudioConfiguration.BalancePosition(levels.Left,levels.Right)-position)<.00001);
            }
            var silent=MayFinderAudioConfiguration.BalanceLevels(0,0);Assert(silent==(0f,0f) && MayFinderAudioConfiguration.BalancePosition(0,0)==50);
            Assert(MayFinderAudioConfiguration.BalanceLevels(double.NaN,double.PositiveInfinity)==(0f,0f));
        });
        test("MayFinder spatial and microphone statuses distinguish unavailable and denied access",()=>
        {
            Assert(!MayFinderAudioConfiguration.HasSpatialFormat(null) && !MayFinderAudioConfiguration.HasSpatialFormat("") && !MayFinderAudioConfiguration.HasSpatialFormat(Guid.Empty.ToString()));
            Assert(MayFinderAudioConfiguration.HasSpatialFormat("{7f93c2b9-a4b6-41e6-89c4-995280eedaaa}"));
            Assert(MayFinderAudioConfiguration.AccessStatus(DeviceAccessStatus.DeniedBySystem).Contains("политикой",StringComparison.Ordinal));
            Assert(MayFinderAudioConfiguration.AccessStatus(DeviceAccessStatus.DeniedByUser).Contains("пользователем",StringComparison.Ordinal));
            Assert(MayFinderAudioConfiguration.AccessStatus(DeviceAccessStatus.Unspecified).Contains("не определено",StringComparison.Ordinal));
        });
    }
    private sealed class Finder(FrameworkElement root)
    {
        internal T One<T>(string caption) where T:FrameworkElement=>Diagnostics.LogicalDescendants(root).OfType<T>().Single(item=>UI.Identity(item)==caption);
    }
    // The real panel on synthetic monitors A and B. Nothing is shown, and the panel's other sources stay in diagnostics mode.
    private static void WithPanel(Action<SlowDriver,Finder,Action<Func<bool>?>> body)
    {
        const System.Reflection.BindingFlags Hidden=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public;
        var before=System.Threading.SynchronizationContext.Current;var driver=new SlowDriver();
        try
        {
            System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var app=(App)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(App));
            typeof(App).GetProperty(nameof(App.Settings))!.SetValue(app,new Settings());
            using var panels=new MayFinderPanels(app,true,_=>{},null!);typeof(MayFinderPanels).GetField("display",Hidden)!.SetValue(panels,new MayFinderDisplay(false,driver));
            body(driver,new Finder(panels.Build("display")),until=>
            {
                var frame=new DispatcherFrame();var clock=System.Diagnostics.Stopwatch.StartNew();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(10)};
                timer.Tick+=(_,_)=>{if(until?.Invoke() ?? clock.ElapsedMilliseconds>=200)frame.Continue=false;else if(clock.ElapsedMilliseconds>5000)frame.Continue=false;};
                timer.Start();Dispatcher.PushFrame(frame);timer.Stop();if(until!=null && !until())throw new TimeoutException("The display panel did not answer.");
            });
        }
        finally{driver.Release("A");driver.Release("B");System.Threading.SynchronizationContext.SetSynchronizationContext(before);}
    }
    private sealed class SlowDriver : MayFinderDisplay.IModeApi
    {
        private readonly Dictionary<string,System.Threading.ManualResetEventSlim> gates=new(){["A"]=new(true),["B"]=new(true)};
        internal readonly List<string> Changed=[];
        internal void Hold(string device)=>gates[device].Reset();
        internal void Release(string device)=>gates[device].Set();
        private static MayFinderDisplay.NativeMode Mode(string device)=>new(){PelsWidth=device=="A"?2560:1920,PelsHeight=device=="A"?1440:1080,DisplayFrequency=60,BitsPerPel=32,Fields=0x580080,Size=220,DeviceName="",FormName=""};
        public MayFinderDisplay.NativeMode? Read(string device)=>Mode(device);
        public IEnumerable<MayFinderDisplay.NativeMode> Enumerate(string device){gates[device].Wait(10000);return [Mode(device)];}
        public int Change(string device,MayFinderDisplay.NativeMode mode,int flags){lock(Changed)Changed.Add(device);return 0;}
        public MayFinderDisplayMonitor[]? Screens()=>[new("A","Screen A",true,0,0,2560,1440,100),new("B","Screen B",false,2560,0,1920,1080,100)];
        public MayFinderColorState? Color(string device)=>new(true,true,false,true,true,"HDR "+device);
        public string? SetColor(string device,bool enabled){Changed.Add(device);return "";}
    }
    private sealed class Driver : MayFinderDisplay.IModeApi
    {
        internal MayFinderDisplay.NativeMode Current=new(){PelsWidth=1920,PelsHeight=1080,DisplayFrequency=60,BitsPerPel=32,Fields=0x580080,Size=220,DeviceName="",FormName=""};
        internal readonly List<(MayFinderDisplay.NativeMode Mode,int Flags)> Calls=[];
        internal int Reads,TestResult,PersistResult,RestoreResult;
        internal MayFinderDisplayMode Next{get{var next=Current;next.PelsWidth=2560;next.PelsHeight=1440;next.DisplayFrequency=144;return new("fixture",2560,1440,144,next);}}
        public MayFinderDisplay.NativeMode? Read(string device){Reads++;return Current;}
        public IEnumerable<MayFinderDisplay.NativeMode> Enumerate(string device)=>new[]{Current,Next.Native};
        public int Change(string device,MayFinderDisplay.NativeMode mode,int flags)
        {
            Calls.Add((mode,flags));int result=flags==2?TestResult:flags==1?PersistResult:mode.PelsWidth==1920?RestoreResult:0;
            if(result==0 && flags!=2)Current=mode;return result;
        }
    }
}
