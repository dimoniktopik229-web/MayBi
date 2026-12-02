using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private FrameworkElement FunctionIconEditor()
    {
        var root=new StackPanel();
        root.Children.Add(UI.Caption("Choose an outline symbol for Quick access and the corresponding activity capsule.",11,UI.Muted));
        var entries=QuickAccessCatalog.Entries.ToArray();
        var choice=new ComboBox{ItemsSource=entries.Select(x=>Localization.Text(x.Title)).ToArray(),SelectedIndex=0,Margin=new(0,6,0,5)};
        UI.LocalizedName(choice,"Choose function");root.Children.Add(choice);
        var preview=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,5,0,6)};root.Children.Add(preview);
        var symbols=new WrapPanel();root.Children.Add(symbols);
        void Update()
        {
            if(choice.SelectedIndex<0)return;
            var item=entries[choice.SelectedIndex];
            preview.Children.Clear();var icon=Icons.Create(FunctionIconCatalog.Resolve(Draft,item.Id,FunctionIconCatalog.Default(item)),22);icon.Margin=new(5,0,12,0);preview.Children.Add(icon);preview.Children.Add(UI.Caption(item.Title,13));
            symbols.Children.Clear();
            foreach(var glyph in FunctionIconCatalog.Icons)
            {
                var button=UI.CaptionButton(glyph.Caption,()=>{Draft.FunctionIcons[item.Id]=glyph.Id;Save();Update();});
                button.Content=Icons.Create(glyph.Id,19);button.ToolTip=Localization.Text(glyph.Caption);button.Width=41;button.Height=38;button.Padding=new(5);button.Margin=new(0,0,5,5);
                if(FunctionIconCatalog.Resolve(Draft,item.Id,FunctionIconCatalog.Default(item))==glyph.Id)button.SetResourceReference(Control.BackgroundProperty,"SelectionFill");
                symbols.Children.Add(button);
            }
        }
        root.Children.Add(UI.CaptionButton("Restore default icon",()=>{if(choice.SelectedIndex<0)return;Draft.FunctionIcons.Remove(entries[choice.SelectedIndex].Id);Save();Update();}));
        choice.SelectionChanged+=(_,_)=>Update();Update();return root;
    }
}
