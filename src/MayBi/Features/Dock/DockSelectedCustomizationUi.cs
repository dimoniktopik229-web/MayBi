using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class DockSelectedCustomizationUi
{
    private static MenuItem Item(string caption,Action action)
    {var item=new MenuItem{Header=Localization.Text(caption)};item.Click+=(_,_)=>action();return item;}
    internal static string StageLabel(MayStageAppPreference? mode)=>mode switch
    {MayStageAppPreference.Pinned=>"Stage · pinned first",MayStageAppPreference.Priority=>"Stage · priority",MayStageAppPreference.Excluded=>"Stage · excluded",_=>"Stage · normal"};
    internal static MenuItem StageMenu(App app,IMayDockSurfaceSettings settings,string id)
    {
        var menu=new MenuItem{Header=Localization.Text("MayStage application preference")};
        MayStageAppPreference? current=settings.MayStageAppPreferences.TryGetValue(id,out var value)?value:null;
        foreach(var option in new MayStageAppPreference?[]{null,MayStageAppPreference.Priority,MayStageAppPreference.Pinned,MayStageAppPreference.Excluded})
        {
            var choice=option;var item=Item(StageLabel(choice),()=>{if(choice is {} mode)settings.MayStageAppPreferences[id]=mode;else settings.MayStageAppPreferences.Remove(id);app.ChangeSettings();});
            item.IsCheckable=true;item.IsChecked=current==choice;menu.Items.Add(item);
        }
        return menu;
    }
    internal static MenuItem StageRestoreMenu(App app,IMayDockSurfaceSettings settings)
    {
        var menu=new MenuItem{Header=Localization.Text("MayStage app rules")};
        foreach(var pair in settings.MayStageAppPreferences.OrderBy(p=>p.Key,StringComparer.OrdinalIgnoreCase))
        {
            string id=pair.Key;var display=DockPersonalization.Name(settings,id,Path.GetFileNameWithoutExtension(id.StartsWith("target:",StringComparison.OrdinalIgnoreCase)?id[7..]:id));
            var restore=new MenuItem{Header=display+" · "+Localization.Text(StageLabel(pair.Value)),ToolTip=id};restore.Click+=(_,_)=>{settings.MayStageAppPreferences.Remove(id);app.ChangeSettings();};menu.Items.Add(restore);
        }
        if(menu.Items.Count>0){menu.Items.Add(new Separator());menu.Items.Add(Item("Reset all MayStage app rules",()=>{settings.MayStageAppPreferences.Clear();app.ChangeSettings();}));}
        menu.IsEnabled=menu.Items.Count>0;return menu;
    }
    internal static MenuItem DividerMenu(App app,IMayDockSurfaceSettings settings,string id)
    {
        var menu=new MenuItem{Header=Localization.Text("Separator before this item")};
        MayDockDividerKind? existing=settings.MayDockDividers.TryGetValue(id,out var value)?value:null;
        foreach(var entry in new (MayDockDividerKind? Kind,string Label)[]{(null,"No separator"),(MayDockDividerKind.Line,"Vertical or horizontal divider"),(MayDockDividerKind.SmallSpace,"Small space"),(MayDockDividerKind.LargeSpace,"Large space")})
        {
            var item=Item(entry.Label,()=>{if(entry.Kind is {} mode)settings.MayDockDividers[id]=mode;else settings.MayDockDividers.Remove(id);app.ChangeSettings();});
            item.IsCheckable=true;item.IsChecked=entry.Kind==existing;menu.Items.Add(item);
        }
        return menu;
    }
    private static Button Button(string name,Action clicked)
    {var button=new Button{Content=Localization.Text(name),Padding=new(12,7,12,7),Margin=new(0,4,7,4),MinWidth=76};button.Click+=(_,_)=>clicked();return button;}
    private static ComboBox Choice(string[] values,string selected)
    {
        var combo=new ComboBox{Margin=new(0,4,0,10),MinHeight=32};
        foreach(string value in values)combo.Items.Add(new ComboBoxItem{Content=Localization.Text(value),Tag=value});
        combo.SelectedIndex=Math.Max(0,Array.IndexOf(values,selected));return combo;
    }
    private static string Selected(ComboBox combo)=>(combo.SelectedItem as ComboBoxItem)?.Tag?.ToString()??"Center";
    private static StackPanel Panel()=>new(){Margin=new(18)};
    private static void Caption(Panel panel,string value)=>panel.Children.Add(UI.Caption(value,13,DockAppGroupTheme.Ink));
    private static TextBox TextField(Panel panel,string title,string initial)
    {
        Caption(panel,title);var input=new TextBox{Text=initial,MinHeight=32,MaxLength=7};
        UI.LocalizedName(input,title);
        var row=new DockPanel{Margin=new(0,4,0,10)};
        var sample=new Border{Width=26,Height=26,CornerRadius=new(6),BorderThickness=new(1),BorderBrush=DockAppGroupTheme.Line,Margin=new(0,0,6,0)};
        void Sample()=>sample.Background=DockAppearancePolicy.Brush(input.Text)??Brushes.Transparent;
        var choose=Button("Choose color…",()=>
        {
            using var picker=new System.Windows.Forms.ColorDialog{FullOpen=true};
            if(DockAppearancePolicy.ValidColor(input.Text))
                picker.Color=System.Drawing.ColorTranslator.FromHtml(input.Text);
            if(picker.ShowDialog()==System.Windows.Forms.DialogResult.OK)input.Text=$"#{picker.Color.R:X2}{picker.Color.G:X2}{picker.Color.B:X2}";
        });
        DockPanel.SetDock(choose,Dock.Right);row.Children.Add(choose);DockPanel.SetDock(sample,Dock.Left);row.Children.Add(sample);row.Children.Add(input);panel.Children.Add(row);
        input.TextChanged+=(_,_)=>Sample();Sample();return input;
    }
    internal static void EditAppearance(Window owner,App app,IMayDockSurfaceSettings settings,string id,string display,bool folder)
    {
        if(app.DiagnosticMode)return;
        var current=DockAppearancePolicy.Get(settings,id);var panel=Panel();
        panel.Children.Add(UI.Text(display,19,DockAppGroupTheme.Ink));Caption(panel,"Enter #RRGGBB for manual colors or leave blank for defaults.");
        var accent=TextField(panel,"Accent color",current.Accent);var indicator=TextField(panel,"Running indicator color",current.Indicator);
        var background=TextField(panel,"Icon background color",current.Background);
        Caption(panel,"Icon background opacity (%)");var opacity=new Slider{Minimum=0,Maximum=100,Value=current.BackgroundOpacity,TickFrequency=5,IsSnapToTickEnabled=true,Margin=new(0,4,0,12)};UI.LocalizedName(opacity,"Icon background opacity (%)");panel.Children.Add(opacity);
        Caption(panel,"Icon size (%)");var size=Choice(new[]{"65","75","85","90","100",current.SizePercent.ToString()}.Distinct().ToArray(),current.SizePercent.ToString());panel.Children.Add(size);
        Caption(panel,"Icon alignment");var align=Choice(["Center","Leading","Trailing"],current.Alignment);panel.Children.Add(align);
        Caption(panel,"Folder artwork");var style=Choice(["Mosaic","Glyph","Stack"],current.FolderStyle);panel.Children.Add(style);
        if(!folder){style.Visibility=Visibility.Collapsed;panel.Children[panel.Children.Count-2].Visibility=Visibility.Collapsed;}
        var status=UI.Text("",12,DockAppGroupTheme.Muted);panel.Children.Add(status);var actions=new WrapPanel();panel.Children.Add(actions);
        var dialog=DockAppGroupArtwork.Window(owner,"Customize icon",420,560,new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        actions.Children.Add(Button("Cancel",()=>dialog.Close()));actions.Children.Add(Button("Restore defaults",()=>{settings.MayDockItemAppearances.Remove(id);app.ChangeSettings();dialog.Close();}));
        actions.Children.Add(Button("Save",()=>
        {
            if(new[]{accent.Text,indicator.Text,background.Text}.Any(c=>c.Length>0&&!DockAppearancePolicy.ValidColor(c))){status.Text=Localization.Text("Use six hexadecimal digits, for example #FFAA55.");return;}
            DockAppearancePolicy.Set(settings,id,new(accent.Text,indicator.Text,background.Text,int.Parse(Selected(size)),Selected(align),Selected(style),(int)opacity.Value));
            app.ChangeSettings();dialog.Close();
        }));
        dialog.ShowDialog();
    }
    internal static void Batch(Window owner,App app,IMayDockSurfaceSettings settings,IEnumerable<(string Id,string Name)> items)
    {
        if(app.DiagnosticMode)return;
        var panel=Panel();Caption(panel,"Select icons to change size and alignment together.");
        var list=new StackPanel();var checks=new List<(string Id,CheckBox Check)>();
        foreach(var item in items.Where(i=>DockPersonalization.ValidId(i.Id)).DistinctBy(i=>i.Id,StringComparer.OrdinalIgnoreCase))
        {
            var check=new CheckBox{Content=item.Name,Margin=new(0,3,0,3),Foreground=DockAppGroupTheme.Ink};checks.Add((item.Id,check));list.Children.Add(check);
        }
        var select=new WrapPanel();select.Children.Add(Button("Select all",()=>{foreach(var item in checks)item.Check.IsChecked=true;}));select.Children.Add(Button("Clear selection",()=>{foreach(var item in checks)item.Check.IsChecked=false;}));panel.Children.Add(select);
        panel.Children.Add(new ScrollViewer{Content=list,Height=210,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        Caption(panel,"Icon size (%)");var size=Choice(["Keep existing","65","75","85","90","100"],"Keep existing");panel.Children.Add(size);
        Caption(panel,"Icon alignment");var align=Choice(["Keep existing","Center","Leading","Trailing"],"Keep existing");panel.Children.Add(align);
        var actions=new WrapPanel();panel.Children.Add(actions);var dialog=DockAppGroupArtwork.Window(owner,"Edit multiple dock icons",425,560,panel);
        actions.Children.Add(Button("Cancel",()=>dialog.Close()));actions.Children.Add(Button("Apply",()=>
        {
            foreach(var item in checks.Where(c=>c.Check.IsChecked==true))
            {
                var appearance=DockAppearancePolicy.Get(settings,item.Id);
                DockAppearancePolicy.Set(settings,item.Id,appearance with{SizePercent=int.TryParse(Selected(size),out int percent)?percent:appearance.SizePercent,Alignment=Selected(align)=="Keep existing"?appearance.Alignment:Selected(align)});
            }
            app.ChangeSettings();dialog.Close();
        }));dialog.ShowDialog();
    }
    internal static void Layouts(Window owner,App app,IMayDockSurfaceSettings surface)
    {
        if(app.DiagnosticMode)return;
        const int MaxTransferBytes=16*1024*1024;
        var settings=app.Settings;var panel=Panel();
        Caption(panel,"Save dock, Stage and My library pages together. Restoring preserves this display.");
        Caption(panel,"Personal pages and app groups are shared between displays. Layout files reference existing custom icon files.");
        var saved=new ComboBox{Margin=new(0,7,0,10),MinHeight=34};panel.Children.Add(saved);
        var name=new TextBox{MaxLength=120,Margin=new(0,5,0,8),MinHeight=34};Caption(panel,"Layout name");panel.Children.Add(name);
        var status=UI.Text("",12,DockAppGroupTheme.Muted);status.TextWrapping=TextWrapping.Wrap;
        var actions=new WrapPanel();panel.Children.Add(actions);panel.Children.Add(status);
        var dialog=DockAppGroupArtwork.Window(owner,"Saved dock layouts",560,480,panel);
        MayDockSavedLayout? Current()=>saved.SelectedItem as MayDockSavedLayout;
        void DescribeSelected(){status.Text=Current()==null?"":Localization.Text(Current()!.Library==null?"This older layout preserves My library.":"This layout contains My library pages and app groups.");}
        saved.SelectionChanged+=(_,_)=>DescribeSelected();
        void Refresh(string? preferred=null)
        {
            saved.ItemsSource=null;saved.ItemsSource=settings.MayDockSavedLayouts.ToArray();saved.DisplayMemberPath=nameof(MayDockSavedLayout.Name);
            saved.SelectedItem=settings.MayDockSavedLayouts.FirstOrDefault(l=>l.Name==preferred)??settings.MayDockSavedLayouts.FirstOrDefault();
        }
        void SaveNamed(MayDockSavedLayout item)
        {
            int found=settings.MayDockSavedLayouts.FindIndex(l=>l.Name.Equals(item.Name,StringComparison.OrdinalIgnoreCase));
            if(found>=0)
            {
                if(MessageBox.Show(dialog,Localization.Text("Replace the saved layout with this name?"),Localization.Text("Saved dock layouts"),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                settings.MayDockSavedLayouts[found]=item;
            }
            else if(settings.MayDockSavedLayouts.Count<48)settings.MayDockSavedLayouts.Add(item);
            else{status.Text=Localization.Text("There are too many saved layouts. Remove one first.");return;}
            app.ChangeSettings();Refresh(item.Name);
        }
        actions.Children.Add(Button("Save current layout",()=>{if(DockSavedLayoutPolicy.ValidName(name.Text))SaveNamed(DockSavedLayoutPolicy.Capture(settings,surface,name.Text.Trim()));else status.Text=Localization.Text("Enter a valid name.");}));
        void Apply(MayDockSavedLayout selected)
        {
            if(selected.Library!=null&&MessageBox.Show(dialog,Localization.Text("Apply this layout to the dock, Stage and shared personal pages and app groups? You can recover the previous layout."),Localization.Text("Saved dock layouts"),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            // Closing a visible library first commits pending page-name/note
            // edits to the old board, not to the restored page membership.
            if(selected.Library!=null)app.DesktopDock?.Library?.Close();
            DockSavedLayoutPolicy.Apply(settings,surface,selected);dialog.Close();app.ChangeSettings();
        }
        actions.Children.Add(Button("Apply layout",()=>{if(Current() is {} selected)Apply(selected);}));
        actions.Children.Add(Button("Recover previous layout",()=>
        {
            if(DockSavedLayoutPolicy.Previous(settings,surface) is not {} previous){status.Text=Localization.Text("There is no previous layout for this display.");return;}
            Apply(previous);
        }));
        actions.Children.Add(Button("Export layout",()=>
        {
            if(Current() is not {} selected)return;
            var picker=new Microsoft.Win32.SaveFileDialog{Filter=Localization.Text("MayBi layout")+" (*.json)|*.json",DefaultExt=".json",FileName="MayBi-layout.json"};if(picker.ShowDialog(dialog)!=true)return;
            try{var bytes=JsonSerializer.SerializeToUtf8Bytes(selected,new JsonSerializerOptions{WriteIndented=true});if(bytes.Length>MaxTransferBytes)throw new InvalidDataException();File.WriteAllBytes(picker.FileName,bytes);status.Text=Localization.Text("Layout exported.");}
            catch(Exception ex){app.Store.Log(ex);status.Text=Localization.Text("Could not export layout.");}
        }));
        actions.Children.Add(Button("Import layout",()=>
        {
            var picker=new Microsoft.Win32.OpenFileDialog{Filter=Localization.Text("MayBi layout")+" (*.json)|*.json",CheckFileExists=true};if(picker.ShowDialog(dialog)!=true)return;
            try
            {
                if(new FileInfo(picker.FileName).Length>MaxTransferBytes)throw new InvalidDataException();
                var item=JsonSerializer.Deserialize<MayDockSavedLayout>(File.ReadAllText(picker.FileName));if(item==null||!DockSavedLayoutPolicy.ValidName(item.Name)||item.Layout==null)throw new InvalidDataException();
                DockSavedLayoutPolicy.Normalize(item);SaveNamed(item);
            }
            catch(Exception ex){app.Store.Log(ex);status.Text=Localization.Text("Could not import layout.");}
        }));
        actions.Children.Add(Button("Delete saved layout",()=>{if(Current() is {} selected&&MessageBox.Show(dialog,Localization.Text("Delete this saved layout?"),Localization.Text("Saved dock layouts"),MessageBoxButton.YesNo)==MessageBoxResult.Yes){settings.MayDockSavedLayouts.Remove(selected);app.ChangeSettings();Refresh();}}));
        actions.Children.Add(Button("Close",()=>dialog.Close()));Refresh();dialog.ShowDialog();
    }
}
