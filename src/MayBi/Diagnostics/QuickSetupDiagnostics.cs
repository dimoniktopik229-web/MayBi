using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

internal static class QuickSetupDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Quick setup fixtures require an isolated profile.");
        var window=new SettingsWindow(app){Width=1160,Height=850,ShowActivated=false};
        var initial=app.Settings.CopyForPreview();
        bool initialRight=initial.MayFinderRightCapsuleEnabled,initialVolume=initial.ReplaceSystemVolumeKeys;
        var moduleExamples=new[]
        {
            ("start","MayBiStartSettingsDrop"),("dock","MayDockSettingsSample"),
            ("library","MayDockLibrarySettingsBoard"),("finder","MayFinderSampleLeftCapsule"),
            ("finder-right","MayFinderSampleRightCapsule"),("stage","MayStageSettingsSample")
        };
        string[] windows=["desktopContextMenu","windowsTaskbars","dockTaskbar","winStart","explorerReplacement","volumeKeys","mediaRegistration"];

        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        static T Find<T>(DependencyObject parent,string identity) where T:FrameworkElement
            =>Diagnostics.Descendants(parent).OfType<T>().First(element=>UI.Identity(element)==identity);
        static bool Has(DependencyObject parent,string id)
            =>Diagnostics.Descendants(parent).OfType<FrameworkElement>().Any(element=>AutomationProperties.GetAutomationId(element)==id);

        void Open(Action<QuickSetupWindow> drive)
        {
            Exception? failure=null;
            window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,()=>
            {
                var wizard=Application.Current.Windows.OfType<QuickSetupWindow>().Single(w=>w.Owner==window&&w.IsVisible);
                try{drive(wizard);}
                catch(Exception exception){failure=exception;wizard.Close();}
            });
            Click(Find<Button>(window,"Run quick setup"));
            if(failure!=null)throw new InvalidOperationException("Quick setup fixture failed.",failure);
        }

        try
        {
            window.Show();window.OpenCategory("Home");await Task.Delay(110);
            Open(wizard=>
            {
                wizard.UpdateLayout();
                check("The first step lists five modules with separate MayFinder capsule switches",
                    new[]{"start","dock","finder","finder-right","stage"}.All(id=>Has(wizard,"quick-setup-module:"+id)));
                check("Windows integration is on its own step",!Has(wizard,"quick-setup-windows:desktopContextMenu"));
                foreach(var (id,inner) in moduleExamples)
                {
                    Click(Find<Button>(wizard,"quick-setup-module-preview:"+id));wizard.UpdateLayout();
                    wizard.Dispatcher.Invoke(wizard.UpdateLayout,System.Windows.Threading.DispatcherPriority.ContextIdle);
                    check("Module preview renders the shared native surface: "+id,Has(wizard,"quick-setup-preview:"+id)&&Has(wizard,inner));
                    StartVisualDiagnostics.Save(wizard,Path.Combine(directory,"quick-setup-preview-"+id+".png"));
                    if(id=="library")
                    {
                        var zoom=Find<Button>(wizard,"MayDockLibrarySampleZoom");
                        Click(zoom);wizard.UpdateLayout();
                        check("Library zoom opens inside the preview without activating an application",
                            Has(wizard,"MayDockLibrarySampleZoomViewport"));
                    }
                }
                Find<CheckBox>(wizard,"quick-setup-module:finder-right").IsChecked=!initialRight;
                Click(Find<Button>(wizard,"quick-setup-next"));wizard.UpdateLayout();
                check("Next opens Windows integration after Modules",Has(wizard,"quick-setup-step:windows")&&
                    windows.All(id=>Has(wizard,"quick-setup-windows:"+id))&&!Has(wizard,"quick-setup-module:finder-right"));
                foreach(string id in windows)
                {
                    Click(Find<Button>(wizard,"quick-setup-windows-preview:"+id));wizard.UpdateLayout();
                    check("Integration choice shows a comparison: "+id,Has(wizard,"general-scene:"+id));
                    if(id is "desktopContextMenu" or "volumeKeys")
                        StartVisualDiagnostics.Save(wizard,Path.Combine(directory,"quick-setup-windows-"+id+".png"));
                }
                Find<CheckBox>(wizard,"quick-setup-windows:volumeKeys").IsChecked=!initialVolume;
                Click(Find<Button>(wizard,"quick-setup-back"));wizard.UpdateLayout();
                check("Back keeps the module change in the wizard only",
                    Find<CheckBox>(wizard,"quick-setup-module:finder-right").IsChecked==!initialRight&&
                    app.Settings.MayFinderRightCapsuleEnabled==initialRight);
                Click(Find<Button>(wizard,"quick-setup-next"));wizard.UpdateLayout();
                check("Returning to Windows retains the chosen draft value",
                    Find<CheckBox>(wizard,"quick-setup-windows:volumeKeys").IsChecked==!initialVolume&&app.Settings.ReplaceSystemVolumeKeys==initialVolume);
                Click(Find<Button>(wizard,"quick-setup-close"));
            });
            Open(wizard=>
            {
                wizard.UpdateLayout();
                check("Closing the wizard cancels its module and Windows changes",
                    Find<CheckBox>(wizard,"quick-setup-module:finder-right").IsChecked==initialRight);
                Find<CheckBox>(wizard,"quick-setup-module:finder-right").IsChecked=!initialRight;
                Click(Find<Button>(wizard,"quick-setup-next"));wizard.UpdateLayout();
                check("Canceled Windows change was not retained",Find<CheckBox>(wizard,"quick-setup-windows:volumeKeys").IsChecked==initialVolume);
                Find<CheckBox>(wizard,"quick-setup-windows:volumeKeys").IsChecked=!initialVolume;
                Click(Find<Button>(wizard,"quick-setup-next"));
            });
            check("Adding to the outer Settings draft leaves live choices alone",
                app.Settings.MayFinderRightCapsuleEnabled==initialRight&&app.Settings.ReplaceSystemVolumeKeys==initialVolume);
            Click(Find<Button>(window,"Apply changes"));await Task.Delay(160);
            var saved=app.Store.Load<Settings>("settings");
            check("One Apply saves the right capsule and Windows volume choices",
                app.SettingsSaveSucceeded&&saved.MayFinderRightCapsuleEnabled!=initialRight&&saved.ReplaceSystemVolumeKeys!=initialVolume);
            check("The right capsule switch preserves the left slot and enabled state",
                saved.MayFinderLeftSlot==initial.MayFinderLeftSlot&&saved.MayFinderTrafficEnabled==initial.MayFinderTrafficEnabled);

            window.Width=660;window.Height=700;await Task.Delay(90);window.UpdateLayout();
            Open(wizard=>
            {
                wizard.UpdateLayout();
                var preview=Find<Border>(wizard,"quick-setup-preview-pane:module");
                var last=Find<CheckBox>(wizard,"quick-setup-module:stage");
                check("A narrow wizard places the module preview above the controls",
                    preview.TransformToAncestor(wizard).Transform(new Point()).Y<last.TransformToAncestor(wizard).Transform(new Point()).Y);
                StartVisualDiagnostics.Save(wizard,Path.Combine(directory,"quick-setup-narrow.png"));
                last.BringIntoView();wizard.UpdateLayout();
                check("The last module can be scrolled into the narrow viewport",last.IsVisible&&last.ActualWidth>0);
                Click(Find<Button>(wizard,"quick-setup-next"));wizard.UpdateLayout();
                StartVisualDiagnostics.Save(wizard,Path.Combine(directory,"quick-setup-windows-narrow.png"));
                Click(Find<Button>(wizard,"quick-setup-close"));
            });
        }
        finally
        {
            window.Close();
            app.Settings.MayFinderRightCapsuleEnabled=initialRight;
            app.Settings.ReplaceSystemVolumeKeys=initialVolume;
            app.ChangeSettings();
        }
    }
}
