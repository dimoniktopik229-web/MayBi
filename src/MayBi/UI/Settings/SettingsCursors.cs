using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly string[] CursorPreviewRoles=["Arrow","Hand","IBeam","Wait","Help","SizeAll","Crosshair","No"];

    // The card is a try-on: the main cursors drawn over the wallpaper, and the pointer itself becomes
    // the chosen cursor while it is over a tile. Windows changes only after Apply.
    private void CursorsSettings()
    {
        var s=Draft;

        var tiles=new System.Windows.Controls.Primitives.UniformGrid{Columns=8,Margin=new(22,44,22,44)};
        var hint=new Border{CornerRadius=new(10),Padding=new(10,5,10,6),Margin=new(0,0,0,14),Background=new SolidColorBrush(Color.FromArgb(0x99,0,0,0)),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,
            Child=UI.Caption("Point at a cursor to try it.",11.5,Brushes.White)};
        var scene=new Grid{Children={tiles}};
        UI.LocalizedName(scene,"Cursor preview");AutomationProperties.SetAutomationId(scene,"cursor-preview");

        var stage=CreateStudioStage("Cursors",scene,fitted:true,overlays:hint);
        var controls=StudioSection("Style",stage);AutomationProperties.SetAutomationId(controls,"cursors-page");
        var looks=new StackPanel();
        var swatchButtons=new List<(Button Button,string Id)>();
        var swatchImages=new List<(Image Image,CursorArt.Palette Palette)>();
        void Paint()
        {
            var s=Draft;
            bool mine=s.CursorStyle!="Windows";
            looks.IsEnabled=mine;looks.Opacity=mine?1:.5;
            tiles.Children.Clear();
            var accent=CursorController.Accent(s);
            var shape=CursorArt.ShapeFor(mine?s.CursorStyle:"Classic");var palette=CursorArt.PaletteFor(mine?s.CursorPalette:"Glass");
            foreach(string role in CursorPreviewRoles)
            {
                var image=new Image{Source=CursorArt.Render(role,shape,palette,64,s.CursorShadow,accent),Width=12+s.CursorSize*.4,Height=12+s.CursorSize*.4,
                    HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                var label=UI.Caption(CursorRoleName(role),10.5,Brushes.White);label.HorizontalAlignment=HorizontalAlignment.Center;label.Margin=new(0,6,0,0);
                var tile=new Border{Margin=new(6),Padding=new(6,12,6,10),CornerRadius=new(14),Background=new SolidColorBrush(Color.FromArgb(0x55,0,0,0)),
                    BorderBrush=new SolidColorBrush(Color.FromArgb(40,255,255,255)),BorderThickness=new(.8),
                    Child=new StackPanel{Children={image,label}},Opacity=mine?1:.55};
                UI.LocalizedName(tile,CursorRoleName(role));
                // Trying on: the real pointer turns into this cursor while it is over the tile.
                if(mine)
                {
                    var bytes=CursorArt.Cursor(role,shape,palette,s.CursorSize,s.CursorShadow,accent);
                    tile.Cursor=new Cursor(new MemoryStream(bytes),true);
                }
                tiles.Children.Add(tile);
            }
            hint.Visibility=mine?Visibility.Visible:Visibility.Collapsed;
        }
        stage.Repaint=Paint;
        var styleChips=new List<(Button Button,string Id)>();
        void PaintStyles()
        {
            foreach(var (button,id) in styleChips)
            {
                bool on=id==s.CursorStyle;
                button.Background=on?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Line):Brushes.Transparent;
                if(button.Content is TextBlock text)text.Foreground=on?(Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.Bone):SettingsTheme.Quiet;
                AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
            }
        }
        var styles=new WrapPanel{Margin=new(0,0,0,4)};UI.LocalizedName(styles,"Style");
        foreach(var (id,title) in new[]{("Windows","Windows cursors")}.Concat(CursorArt.Shapes.Select(shape=>(shape.Id,shape.Title))))
        {
            var button=UI.CaptionButton(title,()=>{s.CursorStyle=id;PaintStyles();PaintSwatches();Paint();Save();});
            var text=UI.Caption(title,12,SettingsTheme.Quiet);MayFinderAppearance.Preserve(text);
            button.Content=text;button.Padding=new(12,4,12,5);button.MinHeight=28;button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(14);
            button.BorderThickness=new(.7);button.BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Line;
            AutomationProperties.SetAutomationId(button,"cursor-style-"+id);MayFinderAppearance.Preserve(button);
            styleChips.Add((button,id));styles.Children.Add(button);
        }
        controls.Children.Add(StudioRow("Style",styles));
        controls.Children.Add(looks);

        var swatches=new WrapPanel();UI.LocalizedName(swatches,"Colors");
        void PaintSwatches()
        {
            // Each swatch shows the arrow in the chosen style.
            foreach(var (image,palette) in swatchImages)
                image.Source=CursorArt.Render("Arrow",CursorArt.ShapeFor(s.CursorStyle=="Windows"?"Classic":s.CursorStyle),palette,32,true,CursorController.Accent(s));
            foreach(var (button,id) in swatchButtons)
            {
                bool on=id==s.CursorPalette;
                button.BorderBrush=on?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Bone):SettingsTheme.Line;
                button.BorderThickness=new(on?1.6:.7);
                AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
            }
        }
        foreach(var palette in CursorArt.Palettes)
        {
            string id=palette.Id;
            var sample=new Image{Width=26,Height=26};swatchImages.Add((sample,palette));
            var caption=UI.Caption(palette.Title,10.5,SettingsTheme.Quiet);caption.HorizontalAlignment=HorizontalAlignment.Center;caption.Margin=new(0,3,0,0);
            var button=UI.CaptionButton(palette.Title,()=>{s.CursorPalette=id;PaintSwatches();Paint();Save();});
            button.Content=new StackPanel{Children={sample,caption}};button.Width=82;button.Padding=new(4,8,4,6);button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(12);
            button.Background=UI.Brush("#14FFFFFF");
            AutomationProperties.SetAutomationId(button,"cursor-palette-"+id);
            swatchButtons.Add((button,id));swatches.Children.Add(button);
        }
        looks.Children.Add(StudioRow("Colors",swatches));

        AddSlider(looks,"Cursor size",s.CursorSize,Settings.MinCursorSize,Settings.MaxCursorSize,
            v=>{s.CursorSize=(int)v;Paint();}," px");
        looks.Children.Add(Check("Soft shadow",s.CursorShadow,v=>{s.CursorShadow=v;Paint();}));

        controls.Children.Add(StudioNote("Apply sets these cursors in Windows. The cursors you had are saved and come back when you choose Windows cursors or reset this page."));
        CursorTrailSection();
        PaintStyles();PaintSwatches();Paint();
    }

    private static string CursorRoleName(string role)=>Localization.Text(role switch
    {
        "Arrow"=>"Pointer","Hand"=>"Link","IBeam"=>"Text","Wait"=>"Busy","Help"=>"Help","SizeAll"=>"Move","Crosshair"=>"Precision","No"=>"Unavailable",_=>role
    });
}
