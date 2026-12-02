using System;
using System.Reflection;

namespace MayBi;

internal static class SettingsPreviewRoutingTests
{
    internal static void Run(Action<string,Action> test)
    {
        var context=typeof(SettingsWindow).GetMethod("UsesContextRail",BindingFlags.Static|BindingFlags.NonPublic)!;
        foreach(var category in SettingsWindow.AuditCategories)
        {
            string id=category.Id;
            test("Settings contextual preview covers "+id,()=>
            {
                if((bool)context.Invoke(null,[id])! != (id!="Home"))
                    throw new InvalidOperationException("Missing contextual draft preview: "+id);
            });
        }
    }
}
