using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
namespace MayBi;
internal static class SettingsDropdownDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Dropdown fixtures require an isolated profile.");
        string style=app.Settings.MayFinderStyle,material=app.Settings.SettingsMaterial;bool all=app.Settings.SettingsShowAll;
        app.Settings.SettingsShowAll=true;app.Settings.SettingsMaterial="Solid";
        var window=new SettingsWindow(app){Width=900,Height=740};
        try
        {
            window.Show();await Task.Delay(120);
            foreach(string theme in new[]{"Glass","Dark","Light"})
            {
                app.Settings.MayFinderStyle=theme;window.ApplyMaterial();
                foreach(var target in new[]{(Category:"MayFinder",Control:"Left capsule content"),(Category:"Performance",Control:"Interface rendering"),(Category:"StartMenu",Control:"MayBi Start corner")})
                {
                    window.OpenCategory(target.Category);await Task.Delay(60);
                    string inputId=target.Category=="Performance"?"illustrated-control:render":target.Control;
                    var box=Diagnostics.LogicalDescendants(window).OfType<ComboBox>().Single(control=>UI.Identity(control)==inputId);
                    Diagnostics.ExpandSettingsAncestors(box);await Task.Delay(50);
                    box.ApplyTemplate();box.IsDropDownOpen=true;await Task.Delay(60);
                    MayFinderAppearance.Apply(window);MayFinderAppearance.Apply(box);window.UpdateLayout();
                    var popup=(Popup)box.Template.FindName("PART_Popup",box);var surface=(Border)popup.Child;
                    string name=theme+" / "+target.Control;
                    check("Settings dropdown retains final opaque surface after theming: "+name,popup.IsOpen&&surface.IsVisible&&surface.Background is SolidColorBrush fill&&fill.Color.A==255);
                    var item=box.ItemContainerGenerator.ContainerFromIndex(Math.Max(0,box.SelectedIndex)) as ComboBoxItem;
                    check("Settings dropdown retains readable option text: "+name,item!=null&&Contrast(item.Foreground,surface.Background)>=4.5);
                    StartVisualDiagnostics.Save(surface,Path.Combine(directory,"settings-dropdown-"+theme+"-"+target.Category+".png"));
                    box.IsDropDownOpen=false;
                }
            }
            window.OpenCategory("StartMenu");await Task.Delay(50);
            var sections=Diagnostics.Descendants(window).OfType<Border>().Where(border=>border.Tag is string).ToArray();
            var monitoring=sections.FirstOrDefault(section=>section.Tag as string=="Start monitoring");
            var start=sections.FirstOrDefault(section=>section.Tag as string=="MayBi Start");
            var disk=monitoring==null?null:Diagnostics.LogicalDescendants(monitoring).OfType<CheckBox>().SingleOrDefault(control=>UI.Identity(control)=="Show disk activity widget");
            if(disk!=null){Diagnostics.ExpandSettingsAncestors(disk);await Task.Delay(50);}
            check("Disk activity switch is discoverable before the long Start settings",monitoring!=null&&start!=null&&
                disk is {IsVisible:true}&&monitoring.TranslatePoint(new Point(),window).Y<start.TranslatePoint(new Point(),window).Y);
            window.OpenCategory("Appearance");await Task.Delay(50);
            var reactions=Diagnostics.LogicalDescendants(window).OfType<CheckBox>().Single(control=>UI.Identity(control)=="Live pet reactions");
            Diagnostics.ExpandSettingsAncestors(reactions);
            check("Pet reactions live in Appearance",reactions.IsVisible);
            window.OpenCategory("Visibility");await Task.Delay(50);
            var widgetToggles=new[]{"Automatically hide MayBi Start","Automatically hide MayFinder controls","Automatically hide the left capsule","Automatically hide monitoring pins"}
                .Select(id=>Diagnostics.LogicalDescendants(window).OfType<CheckBox>().Single(control=>UI.Identity(control)==id)).ToArray();
            Diagnostics.ExpandSettingsAncestors(widgetToggles[0]);
            check("Floating widget auto-hide settings live in Show and hide",widgetToggles.All(toggle=>toggle.IsVisible));
        }
        finally{window.Close();app.Settings.MayFinderStyle=style;app.Settings.SettingsMaterial=material;app.Settings.SettingsShowAll=all;}
    }
    private static double Contrast(Brush foreground,Brush background)
    {
        static double Luminance(Brush brush)
        {
            if(brush is not SolidColorBrush solid)return 0;
            static double Linear(byte value){double v=value/255d;return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);}
            return .2126*Linear(solid.Color.R)+.7152*Linear(solid.Color.G)+.0722*Linear(solid.Color.B);
        }
        double a=Luminance(foreground),b=Luminance(background);return (Math.Max(a,b)+.05)/(Math.Min(a,b)+.05);
    }
}
