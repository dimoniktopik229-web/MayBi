using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;

namespace MayBi;

// Controllers on an app that was never started: it has settings, a store in a temporary folder and this thread, nothing else.
internal static class ControllerTests
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
    internal static App BareApp(Settings settings)
    {
        var app=(App)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(App));
        typeof(DispatcherObject).GetField("_dispatcher",Hidden)!.SetValue(app,Dispatcher.CurrentDispatcher);
        typeof(App).GetProperty(nameof(App.Settings))!.SetValue(app,settings);
        return app;
    }
    internal static DispatcherTimer Timer(object owner,string name)=>(DispatcherTimer)owner.GetType().GetField(name,Hidden)!.GetValue(owner)!;
    private static void Settle()=>Dispatcher.CurrentDispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);

    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        test("A desktop widget that comes back shows what changed while it was hidden",()=>
        {
            string folder=Path.Combine(Path.GetTempPath(),"MayBi-widget-"+Guid.NewGuid().ToString("N"));
            try
            {
                var app=BareApp(new Settings());
                using var productivity=new ProductivityService(new Store(folder),_=>{},false);
                typeof(App).GetProperty(nameof(App.Productivity))!.SetValue(app,productivity);
                foreach(string[] blocks in new string[][]{["tasks"],["clock","tasks"]})
                {
                    productivity.Tasks.Clear();productivity.Tasks.Add(new(){Text="Before"});
                    var card=new CustomWidgetDefinition{Enabled=true,ShowWhen="Library",Background="Dark",Blocks=[..blocks]};
                    // Nothing of it is seen on the screen.
                    var window=new CustomWidgetWindow(app,card){Opacity=0};
                    try
                    {
                        void Show(bool shown){app.SetDesktopLibraryVisible(shown);window.Evaluate(VisibilitySnapshot.Empty);Assert(window.IsVisible==shown,"The widget did not follow the desktop library.");}
                        string Shown()=>string.Join("|",System.Windows.Automation.AutomationProperties.GetName(window),Texts(window));
                        window.Configure(card);Show(true);Assert(Shown().Contains("Before"),"The widget did not show its task: "+Shown());
                        Show(false);productivity.Tasks[0].Text="After";Assert(!Shown().Contains("After"),"A hidden widget was kept up to date.");
                        Show(true);Assert(Shown().Contains("After")&&!Shown().Contains("Before"),"The widget came back with old tasks: "+Shown());
                    }
                    finally{window.Close();}
                }
            }
            finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
        });
    }
    private static string Texts(DependencyObject root)
    {
        string own=root is System.Windows.Controls.TextBlock block?block.Text:"";
        return own+"|"+string.Join("|",LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().Select(Texts));
    }
}
