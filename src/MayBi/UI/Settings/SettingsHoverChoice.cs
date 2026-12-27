using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

partial class SettingsWindow
{
    private readonly ConditionalWeakTable<ComboBox,object> hoverWired=new();
    // Choices whose selection rebuilds the page: hovering them would pull the pill from under the pointer.
    private readonly HashSet<string> hoverRebuilds=new(StringComparer.Ordinal);

    private static readonly string[] HoverSkipped=["Running applications","Application labels","Display to configure","MayBi Start display"];

    // Mockup 2: resting on a pill shows that choice in the preview; leaving returns the chosen one.
    // It goes through the ordinary selection, so it only ever touches the draft, and a click keeps it.
    private void PreviewChoiceOnHover(ComboBox box)
    {
        if(hoverWired.TryGetValue(box,out _))return;
        hoverWired.Add(box,box);
        var rest=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
        int pointed=-1,chosen=-1;string value="";

        void Label(string choice)
        {
            string shown=Localization.Format("Hovering: {0} · click to choose",choice);
            Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>{if(chosen>=0)appearancePreviewValue.Text=shown;});
        }
        void Return()
        {
            rest.Stop();pointed=-1;
            if(chosen<0)return;
            int back=chosen;chosen=-1;
            appearancePreviewValue.Text=value;
            box.SelectedIndex=back;
        }
        rest.Tick+=(_,_)=>
        {
            rest.Stop();
            if(pointed<0||!box.IsMouseOver||pointed==box.SelectedIndex)return;
            if(chosen<0){chosen=box.SelectedIndex;value=appearancePreviewValue.Text;}
            if(chosen<0)return;
            int revision=navigationRevision;
            string name=AutomationProperties.GetName(box);
            var option=box.Items[pointed];
            box.SelectedIndex=pointed;
            if(revision!=navigationRevision){hoverRebuilds.Add(name);return;}
            Label(Localization.Text(option as string??option?.ToString()??""));
        };
        box.PreviewMouseMove+=(_,e)=>
        {
            string shown=AutomationProperties.GetName(box);
            // Choices that also change other values, or open another page, cannot be undone by re-selecting.
            if(box.Style!=SettingsChoiceMenu.SegmentsStyle||hoverRebuilds.Contains(shown)||HoverSkipped.Any(name=>shown==Localization.Text(name)))return;
            var node=e.OriginalSource as DependencyObject;
            while(node is Visual && node is not ComboBoxItem)node=VisualTreeHelper.GetParent(node);
            int index=node is ComboBoxItem item?box.ItemContainerGenerator.IndexFromContainer(item):-1;
            if(index<0||index==pointed)return;
            pointed=index;rest.Stop();rest.Start();
        };
        box.PreviewMouseLeftButtonDown+=(_,_)=>{rest.Stop();if(chosen>=0){chosen=-1;appearancePreviewValue.Text=value;}};
        box.MouseLeave+=(_,_)=>Return();
        box.Unloaded+=(_,_)=>Return();
    }
}
