using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace MayBi;

// Templates written as text are read once. Reading one takes milliseconds, and a panel with several sliders and
// switches used to pay for each of them on every opening. A sealed template can be shared by any number of controls.
internal static class XamlTemplates
{
    private static readonly ConcurrentDictionary<string,object> known=new();
    internal static ControlTemplate Control(string xaml)=>(ControlTemplate)known.GetOrAdd(xaml,static text=>
    {
        var template=(ControlTemplate)XamlReader.Parse(text);template.Seal();return template;
    });
    internal static Style Style(string xaml)=>(Style)known.GetOrAdd(xaml,static text=>
    {
        var style=(Style)XamlReader.Parse(text);style.Seal();return style;
    });
}
