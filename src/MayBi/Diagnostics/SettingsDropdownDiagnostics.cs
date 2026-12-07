using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
namespace MayBi;
internal static class SettingsDropdownDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Dropdown fixtures require an isolated profile.");
        string style=app.Settings.MayFinderStyle,material=app.Settings.SettingsMaterial,pet=app.Settings.PetCharacter;
        bool all=app.Settings.SettingsShowAll;
        app.Settings.SettingsShowAll=true;app.Settings.SettingsMaterial="Solid";app.Settings.PetCharacter="Spark";
        var window=new SettingsWindow(app){Width=900,Height=740};
        try
        {
            window.Show();await Task.Delay(120);
            foreach(string theme in new[]{"Glass","Dark","Light"})
            {
                app.Settings.MayFinderStyle=theme;window.ApplyMaterial();
                foreach(var target in new[]
                {
                    (Category:"Application",Label:"How should MayBi start?",Control:"general-control:startupMode",File:"StartupMode"),
                    (Category:"MayFinder",Label:"Left capsule content",Control:"Left capsule content",File:"MayFinder"),
                    (Category:"Performance",Label:"Interface rendering",Control:"illustrated-control:render",File:"Performance"),
                    (Category:"StartMenu",Label:"MayBi Start corner",Control:"MayBi Start corner",File:"StartMenu"),
                    (Category:"Appearance",Label:"Island shape",Control:"illustrated-control:shape",File:"Appearance"),
                    (Category:"IslandPet",Label:"Pet character",Control:"illustrated-control:character",File:"PetCharacter"),
                    (Category:"IslandPet",Label:"Pet mood",Control:"illustrated-control:mood",File:"PetMood"),
                    (Category:"Controls",Label:"Hotkey key",Control:"Hotkey key",File:"Hotkey")
                })
                {
                    window.OpenCategory(target.Category);await Task.Delay(60);
                    var box=Diagnostics.LogicalDescendants(window).OfType<ComboBox>().Single(control=>UI.Identity(control)==target.Control);
                    if(target.File=="Hotkey")box.SelectedIndex=7;
                    Diagnostics.ExpandSettingsAncestors(box);await Task.Delay(50);
                    box.ApplyTemplate();box.Focus();
                    var closedPortraits=Diagnostics.Descendants(box).OfType<AppearanceOptionThumbnail>().ToArray();
                    box.IsDropDownOpen=true;await Task.Delay(60);
                    MayFinderAppearance.Apply(window);MayFinderAppearance.Apply(box);window.UpdateLayout();
                    var popup=(Popup)box.Template.FindName("PART_Popup",box);var surface=(Border)popup.Child;
                    string name=theme+" / "+target.Label;
                    check("Settings dropdown retains final opaque surface after theming: "+name,popup.IsOpen&&surface.IsVisible&&surface.Background is SolidColorBrush fill&&fill.Color.A==255);
                    var item=box.ItemContainerGenerator.ContainerFromIndex(Math.Max(0,box.SelectedIndex)) as ComboBoxItem;
                    check("Settings dropdown retains readable option text: "+name,item!=null&&Contrast(item.Foreground,surface.Background)>=4.5);
                    check("Settings dropdown marks just the selected item: "+name,
                        Diagnostics.Descendants(surface).OfType<Border>().Count(border=>border.Name=="SelectionMark"&&border.IsVisible)==1);
                    if(target.File is "PetCharacter" or "PetMood")
                    {
                        var portraits=Diagnostics.Descendants(surface).OfType<AppearanceOptionThumbnail>().Where(art=>art.IsVisible).ToArray();
                        check("Pet selector renders every distinct option and keeps the closed selector compact: "+name,
                            closedPortraits.All(art=>art.Visibility==Visibility.Collapsed)&&portraits.Length==box.Items.Count&&
                            portraits.Select(art=>art.Option?.ValueId).Distinct().Count()==box.Items.Count);
                    }
                    if(target.File=="StartupMode")
                    {
                        var rows=Enumerable.Range(0,box.Items.Count)
                            .Select(index=>box.ItemContainerGenerator.ContainerFromIndex(index) as ComboBoxItem).ToArray();
                        var ratings=rows.OfType<ComboBoxItem>().Select(option=>
                            Diagnostics.Descendants(option).OfType<System.Windows.Shapes.Path>()
                                .SingleOrDefault(path=>path.Name=="RatingStars")?.Data as GeometryGroup).ToArray();
                        var icons=Diagnostics.Descendants(surface).OfType<System.Windows.Shapes.Path>()
                            .Where(path=>path.Name=="StartupModeIcon").ToArray();
                        check("Startup modes show different icons and one, three and five stars: "+name,
                            ratings.Select(rating=>rating?.Children.Count??0).SequenceEqual(new[]{1,3,5})&&
                            icons.All(icon=>icon.IsVisible&&icon.Stroke!=null)&&
                            icons.Select(icon=>icon.Data?.ToString()).Distinct().Count()==3);
                        check("Startup choice captions and ratings are available to screen readers: "+name,
                            rows.OfType<ComboBoxItem>().Select(option=>AutomationProperties.GetName(option))
                                .SequenceEqual(new[]{"Startup folder shortcut","Current-user registry (Run)","MayBi startup service"}.Select(Localization.Text))&&
                            rows.OfType<ComboBoxItem>().Select(option=>AutomationProperties.GetHelpText(option))
                                .SequenceEqual(new[]{1,3,5}.Select(stars=>Localization.Format("Rating {0} out of 5",stars))));
                    }
                    StartVisualDiagnostics.Save(surface,Path.Combine(directory,"settings-dropdown-"+theme+"-"+target.File+".png"));
                    if(target.File=="Hotkey")
                    {
                        var scroll=(ScrollViewer)box.Template.FindName("PopupScroll",box);
                        PressKey(box,Key.End);await Task.Delay(30);
                        check("A long settings dropdown scrolls to the last option from the keyboard: "+name,
                            scroll.ScrollableHeight>0&&scroll.VerticalOffset>0&&surface.ActualHeight<=box.MaxDropDownHeight);
                        PressKey(box,Key.Enter);await Task.Delay(30);
                        check("Enter commits the highlighted option and closes the settings dropdown: "+name,
                            box.SelectedIndex==box.Items.Count-1&&!box.IsDropDownOpen);
                        box.IsDropDownOpen=true;await Task.Delay(30);
                    }
                    if(target.File=="StartupMode")
                    {
                        string liveMode=app.Settings.StartupMode;
                        object previous=box.SelectedValue;
                        PressKey(box,Key.End);PressKey(box,Key.Enter);await Task.Delay(30);
                        check("Choosing service with the keyboard changes only the draft: "+name,
                            Equals(box.SelectedValue,"Service")&&!box.IsDropDownOpen&&app.Settings.StartupMode==liveMode);
                        box.SelectedValue=previous;
                        box.IsDropDownOpen=true;await Task.Delay(30);
                    }
                    int selection=box.SelectedIndex;
                    PressKey(box,Key.Escape);await Task.Delay(30);
                    check("Escape closes the settings dropdown without changing its selection: "+name,
                        !box.IsDropDownOpen&&box.SelectedIndex==selection);
                    if(target.File=="StartupMode")
                    {
                        box.BringIntoView();
                        await Task.Delay(80);
                        var selected=Diagnostics.Descendants(box).OfType<System.Windows.Shapes.Path>()
                            .SingleOrDefault(path=>path.Name=="RatingStars");
                        check("The closed startup selector shows its selected rating: "+name,
                            selected is {IsVisible:true,Fill:not null,Data:GeometryGroup}
                            && ((GeometryGroup)selected.Data).Children.Count==new[]{1,3,5}[selection]);
                    }
                }
            }
            window.OpenCategory("StartMenu");await Task.Delay(50);
            var sections=Diagnostics.Descendants(window).OfType<Border>().Where(border=>border.Tag is string).ToArray();
            var monitoring=sections.FirstOrDefault(section=>section.Tag as string=="Start monitoring");
            var start=sections.FirstOrDefault(section=>section.Tag as string=="MayBi Start");
            var disk=monitoring==null?null:Diagnostics.LogicalDescendants(monitoring).OfType<CheckBox>().SingleOrDefault(control=>UI.Identity(control)=="Show disk activity widget");
            if(disk!=null){Diagnostics.ExpandSettingsAncestors(disk);await Task.Delay(50);}
            var monitoringPoint=monitoring?.TranslatePoint(new Point(),window);
            var startPoint=start?.TranslatePoint(new Point(),window);
            check("Disk activity switch is discoverable before the long Start settings",disk is {IsVisible:true}&&
                monitoringPoint is {} leading && startPoint is {} trailing&&
                (leading.Y<trailing.Y || Math.Abs(leading.Y-trailing.Y)<1&&leading.X<trailing.X));
            window.OpenCategory("IslandPet");await Task.Delay(50);
            var reactions=Diagnostics.LogicalDescendants(window).OfType<CheckBox>().Single(control=>
                AutomationProperties.GetName(control)==Localization.Text("Live pet reactions"));
            Diagnostics.ExpandSettingsAncestors(reactions);
            check("Pet reactions live in the Island pet category",reactions.IsVisible);
            window.OpenCategory("Visibility");await Task.Delay(50);
            var widgetToggles=new[]{"Automatically hide MayBi Start","Automatically hide MayFinder controls","Automatically hide the left capsule","Automatically hide monitoring pins"}
                .Select(id=>Diagnostics.LogicalDescendants(window).OfType<CheckBox>().Single(control=>UI.Identity(control)==id)).ToArray();
            Diagnostics.ExpandSettingsAncestors(widgetToggles[0]);
            check("Floating widget auto-hide settings live in Show and hide",widgetToggles.All(toggle=>toggle.IsVisible));
        }
        finally{window.Close();app.Settings.MayFinderStyle=style;app.Settings.SettingsMaterial=material;app.Settings.SettingsShowAll=all;app.Settings.PetCharacter=pet;}
    }
    private static void PressKey(ComboBox box,Key key)=>box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,
        PresentationSource.FromVisual(box)!,Environment.TickCount,key){RoutedEvent=Keyboard.KeyDownEvent});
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
