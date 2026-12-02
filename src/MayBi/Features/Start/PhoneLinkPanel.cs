using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

internal static class PhoneLinkBridge
{
    internal static async Task Open(string page)
    {
        if(page=="mirror" && PhoneLinkCard.Read() is {Connected:true,MirrorUri:not null} card)
        {
            if(!await Windows.System.Launcher.LaunchUriAsync(new Uri(card.MirrorUri),new Windows.System.LauncherOptions{TargetApplicationPackageFamilyName="Microsoft.YourPhone_8wekyb3d8bbwe"}))throw new InvalidOperationException("Phone screen could not be activated.");
            return;
        }
        if(!await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-phone:"),new Windows.System.LauncherOptions{TargetApplicationPackageFamilyName="Microsoft.YourPhone_8wekyb3d8bbwe"}))throw new InvalidOperationException("Phone Link could not be activated.");
        if(page=="home")return;
        string[] names=page switch{"mirror"=>new[]{"Открыть экран телефона","Экран телефона","Phone screen","Open phone screen"},"messages"=>new[]{"Сообщения","Messages"},"calls"=>new[]{"Вызовы","Звонки","Calls"},"photos"=>new[]{"Фотографии","Photos"},_=>new[]{"Отправить файлы","Send files","Файлы","Files"}};
        // Navigate only a named tab in the user's Phone Link app; never compose/send a message or call.
        await Task.Run(async()=>
        {
            for(int attempt=0;attempt<8;attempt++)
            {
                foreach(var process in Process.GetProcesses().Where(p=>p.ProcessName is "PhoneExperienceHost" or "YourPhoneAppProxyHost"))using(process)
                {
                    try
                    {
                        if(process.MainWindowHandle==IntPtr.Zero)continue;
                        var window=AutomationElement.FromHandle(process.MainWindowHandle);
                        var matches=window.FindAll(TreeScope.Descendants,new OrCondition(names.Select(n=>new PropertyCondition(AutomationElement.NameProperty,n)).Cast<System.Windows.Automation.Condition>().ToArray()));
                        foreach(AutomationElement element in matches)
                        {
                            if(element.Current.IsOffscreen || !element.Current.IsEnabled)continue;
                            if(element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var select)){((SelectionItemPattern)select).Select();return;}
                            if(element.TryGetCurrentPattern(InvokePattern.Pattern,out var invoke)){((InvokePattern)invoke).Invoke();return;}
                        }
                    }catch(ElementNotAvailableException){}catch(InvalidOperationException){}
                }
                await Task.Delay(200).ConfigureAwait(false);
            }
            // Unsupported app versions remain on their home page for manual navigation.
        }).ConfigureAwait(false);
    }
}
