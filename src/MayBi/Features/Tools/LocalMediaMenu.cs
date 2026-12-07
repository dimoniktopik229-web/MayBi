using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace MayBi;

internal static class LocalMediaMenu
{
    internal static ContextMenu Create(Settings? settings)
    {
        string fill=Settings.ValidColor(settings?.LocalMediaMenuColor)?settings!.LocalMediaMenuColor:"#242527";
        string selected=Settings.ValidColor(settings?.LocalMediaMenuSelection)?settings!.LocalMediaMenuSelection:"#40464B";
        var palette = new ContextMenuMaterial.Palette(fill,selected,settings?.MayFinderStyle??"Dark");
        var menu = new ContextMenu
        {
            Placement=PlacementMode.Custom, MinWidth=248, MaxHeight=440,
            CustomPopupPlacementCallback=(popup, target, _) =>
            [
                new(new Point(target.Width-popup.Width,-popup.Height-6),PopupPrimaryAxis.Vertical),
                new(new Point(target.Width-popup.Width,target.Height+6),PopupPrimaryAxis.Vertical)
            ]
        };
        ContextMenuMaterial.UsePalette(menu,palette);
        menu.Opened+=(_,_)=>SetSubmenuPalettes(menu.Items);
        return menu;

        void SetSubmenuPalettes(ItemCollection items)
        {
            foreach (var item in items.OfType<MenuItem>())
            {
                ContextMenuMaterial.UsePalette(item,palette);
                SetSubmenuPalettes(item.Items);
            }
        }
    }

    internal static MenuItem Item(string label,string glyph,Action? action=null,string shortcut="")
    {
        var item = new MenuItem { Header=Localization.Text(label), InputGestureText=shortcut, Tag="MayBiIllustratedMenuItem" };
        var icon=Icons.Create(glyph,16,LocalMediaDisclosure.PanelText);
        if (icon is System.Windows.Shapes.Path path)
            path.SetBinding(System.Windows.Shapes.Shape.FillProperty,new Binding(nameof(Control.Foreground)){Source=item});
        else if (icon is Viewbox { Child:Canvas canvas } && canvas.Children.Count==1 && canvas.Children[0] is System.Windows.Shapes.Path outline)
            outline.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,new Binding(nameof(Control.Foreground)){Source=item});
        item.Icon=icon;
        UI.LocalizedName(item,label);
        if (action!=null) item.Click+=(_,_)=>action();
        return item;
    }

    internal static void Open(Button anchor,ContextMenu menu)
    {
        menu.PlacementTarget=anchor;
        menu.IsOpen=true;
    }
}
