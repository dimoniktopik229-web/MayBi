using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    internal static CustomWidgetDefinition CreateDesktopStarter(string id)
    {
        var template=WidgetTemplates.Single(item=>item.Id==id&&item.Blocks.Length>0);
        return new(){Id=DesktopStarterId(id),Name=Localization.Text(template.Name),Blocks=template.Blocks.ToList(),Tint=template.Tint,
            Width=template.Width,HeaderIcon=template.Icon,MetricFill=template.Fill,Presentation=template.Meter,
            ClickAction=template.Action,ShowWhen="Always",Enabled=true};
    }
    internal static CustomWidgetDefinition? FindDesktopStarter(Settings settings,string id)
        =>settings.CustomIslandWidgets.FirstOrDefault(widget=>widget.Id==DesktopStarterId(id));

    private static string DesktopStarterId(string id)
        =>new Guid(SHA256.HashData(Encoding.UTF8.GetBytes("MayBi.DesktopWidgetStarter:"+id)).AsSpan(0,16)).ToString("N");
}
