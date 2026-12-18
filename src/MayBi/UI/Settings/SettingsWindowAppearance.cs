using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private const string SettingsWindowAppearanceCategory="SettingsWindowAppearance";
    private SettingsMaterialPreviewWindow? settingsMaterialPreviewWindow;

    private void SettingsWindowAppearancePage()
    {
        appearanceRows.Clear();
        var choice=new ComboBox
        {
            ItemsSource=SettingsBackdrop.Choices,ItemTemplate=Localization.OptionTemplate,
            SelectedItem=SettingsBackdrop.Requested(Draft),HorizontalContentAlignment=HorizontalAlignment.Stretch
        };
        choice.SelectionChanged+=(_,_)=>
        {
            if(choice.SelectedItem is not string material)return;
            Draft.SettingsMaterial=material;
            Save();
        };
        var reset=GeneralAction("Reset this category","Reset preferences",()=>
        {
            var factory=FactoryDefaults.Create();
            Draft.SettingsMaterial=factory.SettingsMaterial;Draft.SettingsContentScale=factory.SettingsContentScale;
            Draft.SettingsWindowTransparency=factory.SettingsWindowTransparency;Draft.SettingsWheelZoom=factory.SettingsWheelZoom;
            Draft.SettingsRowDensity=factory.SettingsRowDensity;
            Save();Navigate(current);
        });
        var editors=new Dictionary<string,AppearanceEditor>(StringComparer.Ordinal)
        {
            ["material"]=new(choice,()=>Localization.Text(SettingsBackdrop.Requested(Draft))),
            [AppearanceReset.Id]=new(reset)
        };
        // The pinned preview above already shows this window; the dials follow it, as in the mockup.
        AddArcDials(page,("Content scale",Math.Round(Draft.SettingsContentScale*100),65,150,v=>{if(Math.Round(Draft.SettingsContentScale*100)!=Math.Round(v))Draft.SettingsContentScale=v/100;}," %",5),
            ("Window transparency",Draft.SettingsWindowTransparency,0,40,v=>Draft.SettingsWindowTransparency=(int)v," %",5));
        // Ctrl + wheel and the footer buttons move this dial too.
        contentScaleDial=SettingTree(page).OfType<ArcDial>().FirstOrDefault();
        if(contentScaleDial is {} dial)dial.Unloaded+=(_,_)=>{if(ReferenceEquals(contentScaleDial,dial))contentScaleDial=null;};
        // The mockup's two rows under the dials.
        var density=new ComboBox{ItemsSource=new[]{Localization.Text("Spacious"),Localization.Text("Normal"),Localization.Text("Compact")},
            SelectedIndex=Array.IndexOf(RowDensities,Draft.SettingsRowDensity),Style=SettingsChoiceMenu.SegmentsStyle};
        UI.LocalizedName(density,"Row density");
        // The page is rebuilt to show the new spacing, so this choice has no preview on hover.
        density.SelectionChanged+=(_,_)=>
        {
            if(density.SelectedIndex<0)return;
            Draft.SettingsRowDensity=RowDensities[density.SelectedIndex];Save();
            Dispatcher.BeginInvoke(()=>Navigate(current));
        };
        page.Children.Add(WindowRow("Row density",density));
        var wheel=Check("Zoom with Ctrl and mouse wheel",Draft.SettingsWheelZoom,v=>Draft.SettingsWheelZoom=v);
        wheel.Content=null;
        page.Children.Add(WindowRow("Zoom with Ctrl and mouse wheel",wheel));
        BuildAppearanceRows([Array.Find(AppearanceGroups,group=>group.Section=="Settings material")!],editors);
        var size=page.Children.OfType<FrameworkElement>().ToArray();
        var behavior=new StackPanel{Margin=new(6,12,6,0)};
        var action=GeneralAction("Preview native Settings window","Preview native Settings window",OpenSettingsMaterialPreview);
        AutomationProperties.SetAutomationId(action,"settings-material-native-preview");
        behavior.Children.Add(action);
        behavior.Children.Add(Note("Try the draft material in a separate native window. Apply changes saves it; Discard changes restores the current material."));
        page.Children.Add(behavior);
        ArrangeWindowTabs(size,behavior);
    }

    private ArcDial? contentScaleDial;
    private int windowTab;

    // Mockup 5: "Size and view" and "Behavior" above the preview.
    private void ArrangeWindowTabs(FrameworkElement[] size,FrameworkElement behavior)
    {
        var strip=new WrapPanel{Margin=new(0,12,0,-8)};
        var buttons=new[]{"Size and view","Behavior"}.Select((label,i)=>
        {
            var button=UI.CaptionButton(label,()=>selectDockTab?.Invoke(i));
            button.Padding=new(8,6,8,6);button.Margin=new(0,0,10,4);button.BorderThickness=new(0,0,0,2);button.Background=Brushes.Transparent;
            AutomationProperties.SetAutomationId(button,"window-tab-"+i);
            strip.Children.Add(button);
            return button;
        }).ToArray();
        pageTabsHost.Content=strip;
        selectDockTab=selected=>
        {
            windowTab=selected;
            ShowWindowTab(selected,size,behavior);
            for(int i=0;i<buttons.Length;i++)
            {
                buttons[i].BorderBrush=selected==i?SettingsTheme.NeutralAccent:Brushes.Transparent;
                buttons[i].Foreground=selected==i?SettingsTheme.Bone:SettingsTheme.Quiet;
                AutomationProperties.SetItemStatus(buttons[i],selected==i?Localization.Text("Selected"):"");
            }
        };
        // Search can expand the material section while Behavior is selected.
        foreach(var frame in size.OfType<Border>())
            if(frame.Child is Expander disclosure)disclosure.Expanded+=(_,_)=>{if(windowTab!=0)selectDockTab?.Invoke(0);};
        selectDockTab(windowTab);
    }

    internal static void ShowWindowTab(int selected,FrameworkElement[] size,FrameworkElement behavior)
    {
        foreach(var element in size)
        {
            // Collapsing the disclosure also detaches its body from the workspace editor.
            if(selected!=0&&element is Border{Child:Expander disclosure})disclosure.IsExpanded=false;
            element.Visibility=selected==0?Visibility.Visible:Visibility.Collapsed;
        }
        behavior.Visibility=selected==1?Visibility.Visible:Visibility.Collapsed;
    }

    private static readonly string[] RowDensities=["Spacious","Normal","Compact"];

    private FrameworkElement WindowRow(string label,FrameworkElement control)
    {
        var row=new DockPanel{MinHeight=50+RowDensity,LastChildFill=true};
        control.VerticalAlignment=VerticalAlignment.Center;control.HorizontalAlignment=HorizontalAlignment.Right;
        DockPanel.SetDock(control,Dock.Right);row.Children.Add(control);
        if(SettingsRowIcons.Badge(label) is {} badge){badge.Margin=new(0,0,12,0);DockPanel.SetDock(badge,Dock.Left);row.Children.Add(badge);}
        var title=UI.Text(Localization.Text(label),14,MayFinderAppearance.Ink);title.FontWeight=FontWeights.SemiBold;title.VerticalAlignment=VerticalAlignment.Center;
        row.Children.Add(title);
        return new Border{Child=row,Padding=new(6,4,6,4),BorderThickness=new(0,0,0,1),BorderBrush=SettingsTheme.LineSoft};
    }

    // Added to the height and vertical padding of the one-line setting rows.
    private double RowDensity=>Draft.SettingsRowDensity switch{"Spacious"=>9,"Compact"=>-9,_=>0};

    // The saved transparency applies to the whole window, as a layered window's alpha.
    private bool windowLayered;
    private void ApplyWindowTransparency()
    {
        var handle=new WindowInteropHelper(this).Handle;
        if(handle==IntPtr.Zero)return;
        int percent=Accessibility.HighContrast?0:app.Settings.SettingsWindowTransparency;
        if(percent==0&&!windowLayered)return;
        const int ExtendedStyle=-20,Layered=0x80000;
        int style=GetWindowLong(handle,ExtendedStyle);
        windowLayered=percent>0;
        SetWindowLong(handle,ExtendedStyle,windowLayered?style|Layered:style&~Layered);
        if(windowLayered)SetLayeredWindowAttributes(handle,0,(byte)Math.Round(255*(100-percent)/100d),2);
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetWindowLongW")] private static extern int GetWindowLong(IntPtr window,int index);
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SetWindowLongW")] private static extern int SetWindowLong(IntPtr window,int index,int value);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr window,int key,byte alpha,int flags);

    private void OpenSettingsMaterialPreview()
    {
        if(settingsMaterialPreviewWindow is {IsVisible:true} existing)
        {
            existing.Refresh(Draft);existing.Activate();return;
        }
        var comparison=new SettingsMaterialPreviewWindow(Draft){Owner=this};
        settingsMaterialPreviewWindow=comparison;
        comparison.Closed+=(_,_)=>settingsMaterialPreviewWindow=null;
        comparison.Show();
    }

    // These are the normal Settings controls and paint, with synthetic content.
    // DWM requires an ordinary HWND, so inline paint never pretends to blur the desktop.
    private FrameworkElement CreateSettingsMaterialContents(Settings source,bool native,bool inline=true)
    {
        bool light=AppearancePreviewPaint.IsLight(source,ThemeInk.SystemLight);
        Brush ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:light?UI.Brush("#242327"):UI.Brush("#EEEAE4");
        Brush quiet=Accessibility.HighContrast?SystemColors.WindowTextBrush:light?UI.Brush("#58545C"):UI.Brush("#C7C1BA");
        string material=SettingsBackdrop.Requested(source);
        var body=new StackPanel{Margin=new(16,10,16,14)};
        var heading=UI.Caption("Settings window",18,ink);heading.FontWeight=FontWeights.Bold;
        body.Children.Add(heading);
        var help=UI.Caption("The preview uses your draft settings.",12,quiet);help.Margin=new(0,3,0,12);body.Children.Add(help);
        var input=UI.Input("Settings search example",Localization.Text("Settings window"));
        input.IsReadOnly=true;input.FontSize=13*Accessibility.TextScale;
        AutomationProperties.SetAutomationId(input,"settings-material-preview-input");
        body.Children.Add(input);
        var label=UI.Caption("Settings material",13,ink);label.Margin=new(0,12,0,4);label.FontWeight=FontWeights.SemiBold;body.Children.Add(label);
        var choice=new ComboBox
        {
            ItemsSource=SettingsBackdrop.Choices,ItemTemplate=Localization.OptionTemplate,
            SelectedItem=material,IsHitTestVisible=false,Focusable=false,MinHeight=34,
            HorizontalContentAlignment=HorizontalAlignment.Stretch
        };
        KeyboardNavigation.SetTabNavigation(choice,KeyboardNavigationMode.None);
        body.Children.Add(choice);
        var status=UI.Caption(!inline?"Native material preview · no settings are saved":"Open the native preview to compare the Windows backdrop.",12,quiet);
        status.Margin=new(0,12,0,0);body.Children.Add(status);
        UIElement readingBody=body;
        if(inline)
        {
            var shell=new Grid();
            shell.RowDefinitions.Add(new(){Height=new GridLength(42)});shell.RowDefinitions.Add(new());
            var caption=CreateSettingsCaption(this,false);
            caption.IsHitTestVisible=false;caption.Focusable=false;
            KeyboardNavigation.SetTabNavigation(caption,KeyboardNavigationMode.None);
            var title=UI.Caption("MayBi · Settings",13,ink);title.Margin=new(16,0,145,0);title.VerticalAlignment=VerticalAlignment.Center;
            title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
            caption.Children.Insert(0,title);shell.Children.Add(caption);
            Grid.SetRow(body,1);shell.Children.Add(body);readingBody=shell;
        }
        var content=new Border
        {
            Child=readingBody,Opacity=inline&&!Accessibility.HighContrast?1-source.SettingsWindowTransparency/100d:1,
            Resources=SettingsTheme.ChromeResources(source),Background=Accessibility.HighContrast?SystemColors.WindowBrush:
                SettingsWindowPaint(light,material!="Solid"),BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:
                UI.Brush(light?"#C6C2BD":"#514B47"),BorderThickness=new(1),CornerRadius=new(10)
        };
        AutomationProperties.SetAutomationId(content,"settings-material-preview-components");
        ThemeInk.SetTone(content,light?Tone.Light:Tone.Dark);
        MayFinderAppearance.Preserve(content);
        return content;
    }

    private sealed class SettingsMaterialPreviewWindow : Window
    {
        private readonly Grid frame=new();
        private readonly Border body=new();
        private readonly StackPanel reading=new();
        private readonly TextBlock result=UI.Text("",12);
        private Settings source;
        internal SettingsMaterialPreviewWindow(Settings draft)
        {
            source=new SettingsDraft(draft).Working;
            Title=Localization.Text("Preview native Settings window");
            Width=700;Height=420;MinWidth=420;MinHeight=320;
            WindowStartupLocation=WindowStartupLocation.CenterOwner;
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.CanResize;
            AllowsTransparency=false;UseLayoutRounding=true;
            FontFamily=SettingsTheme.Body;FontSize=13;
            AutomationProperties.SetAutomationId(this,"settings-material-native-window");
            WindowChrome.SetWindowChrome(this,new WindowChrome
            {
                CaptionHeight=42,ResizeBorderThickness=new(6),CornerRadius=new(10),
                GlassFrameThickness=new(0),UseAeroCaptionButtons=false
            });
            frame.RowDefinitions.Add(new(){Height=new GridLength(42)});
            frame.RowDefinitions.Add(new());
            var caption=CreateSettingsCaption(this);
            var title=UI.Caption("Settings window",14);title.Margin=new(16,0,145,0);title.VerticalAlignment=VerticalAlignment.Center;
            title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
            caption.Children.Insert(0,title);frame.Children.Add(caption);
            body.Margin=new(16,4,16,12);Grid.SetRow(body,1);frame.Children.Add(body);
            body.Child=UI.Scroll(reading);
            result.TextWrapping=TextWrapping.Wrap;result.TextTrimming=TextTrimming.None;
            result.VerticalAlignment=VerticalAlignment.Top;result.Margin=new(2,10,2,4);
            AutomationProperties.SetAutomationId(result,"settings-material-native-status");
            Content=frame;
            SourceInitialized+=(_,_)=>Refresh(source);
            PreviewKeyDown+=(_,args)=>{if(args.Key==Key.Escape){Close();args.Handled=true;}};
        }
        internal void Refresh(Settings draft)
        {
            source=new SettingsDraft(draft).Working;
            var hwnd=new WindowInteropHelper(this).Handle;
            if(hwnd==IntPtr.Zero)return;
            bool light=AppearancePreviewPaint.IsLight(source,ThemeInk.SystemLight);
            SettingsBackdrop.ApplyColorMode(hwnd,!light);
            var actual=SettingsBackdrop.Resolve(SettingsBackdrop.Requested(source),
                SettingsBackdrop.ReadConditions() with {HighContrast=Accessibility.HighContrast},type=>SettingsBackdrop.Apply(hwnd,type));
            if(!actual.Native)SettingsBackdrop.Apply(hwnd,1);
            WindowChrome.GetWindowChrome(this).GlassFrameThickness=actual.Native?new Thickness(-1):new Thickness(0);
            if(HwndSource.FromHwnd(hwnd)?.CompositionTarget is {} composition)
                composition.BackgroundColor=actual.Native?Colors.Transparent:light?Colors.White:Color.FromRgb(17,18,20);
            Background=Brushes.Transparent;
            frame.Background=Accessibility.HighContrast?SystemColors.WindowBrush:SettingsWindowPaint(light,actual.Actual!="Solid",actual.Native);
            Foreground=Accessibility.HighContrast?SystemColors.WindowTextBrush:light?UI.Brush("#242327"):UI.Brush("#EEEAE4");
            ThemeInk.SetTone(frame,light?Tone.Light:Tone.Dark);
            SettingsTheme.UpdateChromeResources(Resources,source);SettingsChoiceMenu.UpdateColors(Resources);
            // The owner constructs the same reusable reading surface as the inline preview.
            reading.Children.Clear();
            if(Owner is SettingsWindow owner)
            {
                var controls=owner.CreateSettingsMaterialContents(source,actual.Native,false);
                controls.VerticalAlignment=VerticalAlignment.Top;
                reading.Children.Add(controls);
            }
            reading.Children.Add(result);
            result.Text=Localization.Format("Requested: {0}. Actual: {1}. {2}",Localization.Text(actual.Requested),Localization.Text(actual.Actual),Localization.Text(actual.Reason));
            result.Foreground=Foreground;
            AutomationProperties.SetItemStatus(this,actual.Actual);
        }
    }
}
