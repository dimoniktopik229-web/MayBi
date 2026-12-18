using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

partial class SettingsWindow
{
    // Mockup 2: resting on a pill shows that choice in the preview; leaving returns the chosen one.
    // The draft is only borrowed: nothing is saved until the pill is clicked.
    private void PreviewChoiceOnHover(ComboBox box,(string Id,string Caption)[] options,Action<string> changed)
    {
        var rest=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
        int pointed=-1;bool borrowed=false;

        void Show(int index)
        {
            changed(options[index].Id);
            previewRevision++;InvalidateExamples(box);RefreshPreview();
        }
        void Return()
        {
            rest.Stop();pointed=-1;
            if(!borrowed)return;
            borrowed=false;
            if(box.SelectedIndex>=0)Show(box.SelectedIndex);
        }
        rest.Tick+=(_,_)=>
        {
            rest.Stop();
            if(pointed<0||!box.IsMouseOver)return;
            borrowed=pointed!=box.SelectedIndex;
            Show(pointed);
        };
        box.PreviewMouseMove+=(_,e)=>
        {
            // Only the side-by-side pills preview; a drop-down list keeps its ordinary behaviour.
            if(box.Style!=SettingsChoiceMenu.SegmentsStyle)return;
            var node=e.OriginalSource as DependencyObject;
            while(node is Visual && node is not ComboBoxItem)node=VisualTreeHelper.GetParent(node);
            int index=node is ComboBoxItem item?box.ItemContainerGenerator.IndexFromContainer(item):-1;
            if(index<0||index==pointed)return;
            pointed=index;rest.Stop();rest.Start();
        };
        box.MouseLeave+=(_,_)=>Return();
        box.Unloaded+=(_,_)=>Return();
        // A click keeps the shown value; the ordinary selection handler has already saved it.
        box.SelectionChanged+=(_,_)=>{rest.Stop();borrowed=false;pointed=box.SelectedIndex;};
    }
}
