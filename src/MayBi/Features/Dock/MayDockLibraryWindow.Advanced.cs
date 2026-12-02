using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace MayBi;

internal sealed partial class MayDockLibraryWindow
{
    private string? smartCollectionId;
    private MayDockSmartCollection? SmartCollection=>app.Settings.MayDockSmartCollections.FirstOrDefault(c=>c.Id==smartCollectionId);
    private readonly Canvas alignmentGuides=new(){IsHitTestVisible=false,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,ClipToBounds=true};
    private string coverKey="";
    private ImageBrush? coverBrush;
    private void BuildAdvancedEditor(Panel content,Panel icons,Panel material)
    {
        EditorMenuAction(pageTools,"Page icon and cover",ShowPageIdentity);
        EditorAction(pageTools,"Show all application pages",ShowPageOverview,showExample:true);
        EditorMenuAction(pageTools,"Apply layout preset",ShowLayoutPresets);
        var materialTools=new StackPanel();material.Children.Add(materialTools);libraryMineSections.Add(materialTools);
        EditorMenuAction(materialTools,"Page material",ShowPageMaterial);
        EditorMenuAction(icons,"Library labels and artwork",ShowLibraryArtwork);
        var libraryRibbon=LibrarySection(content,"Library ribbon and collections");
        EditorMenuAction(libraryRibbon,"Manage library ribbon pins",ShowRibbonPins);
        EditorMenuAction(libraryRibbon,"Smart collections",ShowSmartCollections);
        EditorMenuAction(libraryRibbon,"Application groups",ShowGroupManagement);
        var sortSection=LibrarySection(content,"Categories and application order");
        var sortTools=new StackPanel();sortSection.Children.Add(sortTools);libraryAllSections.Add(sortSection);
        EditorMenuAction(sortTools,"Sort applications",ShowSort);
        sortTools.Children.Add(new TextBlock{Text=Localization.Text("Sorting changes All, not your personal pages."),Foreground=Muted,FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new(0,4,0,0)});
        var advanced=LibrarySection(content,"Advanced library tools");
        EditorAction(advanced,"Import local icon set",()=>_=ImportLocalIconSet(),showExample:true).ToolTip=Localization.Text("Use local PNG or ICO files named exactly like applications. Ambiguous matches are skipped. The previous set can be restored.");
        EditorAction(advanced,"Restore icons before import",RestoreImportedIcons,showExample:true);
        var guides=new CheckBox{Content=Localization.Text("Snap alignment guides"),IsChecked=app.Settings.MayDockLibraryAlignmentGuides,Foreground=Ink,Margin=new(0,12,0,6)};
        UI.LocalizedName(guides,"Snap alignment guides");guides.Click+=(_,_)=>{app.Settings.MayDockLibraryAlignmentGuides=guides.IsChecked==true;coordinator.SaveLibrary();RefreshLibrarySettingExamples();};
        advanced.Children.Add(SettingWithExample(guides,LibrarySettingExample("Snap alignment guides",()=>guides.IsChecked==true?1:0)));
        viewport.Children.Add(alignmentGuides);Panel.SetZIndex(alignmentGuides,8);
    }
    private Button EditorMenuAction(Panel parent,string caption,Action<Button> action)
    {
        Button? button=null;
        button=EditorAction(parent,caption,()=>{if(button!=null)action(button);},showExample:true);
        return button;
    }
    private void ChangePage(Action<MayDockLibraryPageSettings> change)
    {if(!Editing||CurrentPageSettings is not {} page)return;RememberLayout();change(page);coordinator.SaveLibrary();Render();}
    private void ShowPageIdentity(Button anchor)
    {
        if(CurrentPageSettings is not {} page||!Editing)return;var choice=ExtrasMenu();
        AddMenu(choice,"Page icon",()=>{string? value=AskDecorationText("Page icon",page.PageIcon);if(value!=null)ChangePage(p=>p.PageIcon=MayDockLibraryAdvanced.PageIcon(value));});
        AddMenu(choice,"Choose page cover",ChoosePageCover);
        AddMenu(choice,"Remove page cover",()=>ChangePage(p=>p.CoverPath="")).IsEnabled=page.CoverPath.Length>0;
        PresentMenu(anchor,choice);
    }
    private void ChoosePageCover()
    {
        if(coordinator.Fixture||!Editing)return;
        var picker=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Choose page cover"),Filter=Localization.Text("Image files")+"|*.png;*.jpg;*.jpeg;*.bmp",CheckFileExists=true};
        dialogOpen=true;
        try
        {
            if(picker.ShowDialog(this)!=true||!MayDockLibraryAdvanced.LocalImage(picker.FileName))return;
            // Decode and copy into MayBi's profile; source moves cannot break the page.
            var info=new FileInfo(picker.FileName);if(info.Length>24*1024*1024)throw new InvalidDataException();
            var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=1600;bitmap.UriSource=new Uri(picker.FileName);bitmap.EndInit();bitmap.Freeze();
            string directory=Path.Combine(app.Store.DirectoryPath,"LibraryCovers");Directory.CreateDirectory(directory);
            string path=Path.Combine(directory,Guid.NewGuid().ToString("N")+".png");
            using(var stream=File.Create(path)){var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));encoder.Save(stream);}
            ChangePage(p=>p.CoverPath=path);
        }
        catch(Exception ex){app.Store.Log(ex);app.Notify(Localization.Text("Could not load the custom icon"),Localization.Text("Choose a valid PNG, JPG, BMP or ICO image."));}
        finally{dialogOpen=false;Raise();}
    }
    private void ShowPageMaterial(Button anchor)
    {
        if(!Editing||CurrentPageSettings is not {} page)return;var choice=ExtrasMenu();
        var materials=new MenuItem{Header=Localization.Text("Page material")};
        foreach(string material in MayDockLibraryAdvanced.Materials)
        {
            string caption="Library material "+material;
            var item=new MenuItem{Header=MenuExample(caption,MaterialExample(material,page.MaterialOpacity)),IsCheckable=true,IsChecked=page.Material==material};
            UI.LocalizedName(item,caption);
            item.Click+=(_,_)=>ChangePage(p=>p.Material=material);materials.Items.Add(item);
        }
        choice.Items.Add(materials);
        MenuScale(choice,"Page material opacity",0,100,page.MaterialOpacity,v=>ChangePage(p=>p.MaterialOpacity=v),v=>MaterialExample(page.Material,v));
        MenuScale(choice,"Page background blur",0,100,page.Blur??app.Settings.MayDockLibraryBlur,v=>ChangePage(p=>p.Blur=v));
        PresentMenu(anchor,choice);
    }
    private void MenuScale(ItemsControl choice,string caption,int minimum,int maximum,int value,Action<int> apply,Func<int,FrameworkElement>? example=null)
    {
        var panel=new StackPanel{Width=220,Margin=new(4)};var label=new TextBlock{Text=Localization.Text(caption)+" · "+value,Foreground=Ink,TextWrapping=TextWrapping.Wrap};
        var slider=new Slider{Minimum=minimum,Maximum=maximum,Value=value,TickFrequency=1,IsSnapToTickEnabled=true,Margin=new(0,8,0,4)};UI.LocalizedName(slider,caption);
        var host=new Border{Child=example?.Invoke(value)??LibrarySettingExample(caption,()=>(int)slider.Value,refreshWithEditor:false),HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,4,0,0)};
        slider.ValueChanged+=(_,_)=>{label.Text=Localization.Text(caption)+" · "+(int)slider.Value;if(example!=null)host.Child=example((int)slider.Value);else host.Child.InvalidateVisual();};
        int applied=value;
        void Commit(){int next=(int)slider.Value;if(next!=applied){applied=next;apply(next);}}
        slider.AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler((_,e)=>{if(e.ChangedButton==MouseButton.Left)Commit();}),true);
        slider.KeyUp+=(_,_)=>Commit();
        slider.LostKeyboardFocus+=(_,_)=>Commit();
        panel.Children.Add(label);panel.Children.Add(slider);panel.Children.Add(host);
        choice.Items.Add(new MenuItem{Header=panel,StaysOpenOnClick=true});
    }
    private void ShowLibraryArtwork(Button anchor)
    {
        var page=!All&&!Filtering?CurrentPageSettings:null;var choice=ExtrasMenu();
        void Change(Action<Settings> global,Action<MayDockLibraryPageSettings> local){if(page!=null){RememberLayout();local(page);}else global(app.Settings);coordinator.SaveLibrary();Render();}
        string shape=page?.IconShape is {} selected&&selected!="Inherit"?selected:app.Settings.MayDockLibraryIconShape;
        int size=page?.LabelSize??app.Settings.MayDockLibraryLabelSize,shadow=page?.Shadow??app.Settings.MayDockLibraryShadow;
        bool show=page?.ShowNames??app.Settings.MayDockLibraryShowNames;
        var names=new MenuItem{Header=MenuExample("Show application labels",LibraryArtworkExample(shape,size,shadow,show)),IsCheckable=true,IsChecked=show};
        UI.LocalizedName(names,"Show application labels");
        names.Click+=(_,_)=>Change(s=>s.MayDockLibraryShowNames=names.IsChecked,p=>p.ShowNames=names.IsChecked);choice.Items.Add(names);
        bool hoverOnly=(page?.LabelMode is {} mode&&mode!="Inherit"?mode:app.Settings.MayDockLibraryLabelMode)=="Hover";
        var hover=new MenuItem{Header=MenuExample("Application labels on hover",LibraryArtworkExample(shape,size,shadow,!hoverOnly)),IsCheckable=true,IsChecked=hoverOnly};
        UI.LocalizedName(hover,"Application labels on hover");
        hover.Click+=(_,_)=>Change(s=>{s.MayDockLibraryLabelMode=hover.IsChecked?"Hover":"Always";s.MayDockLibraryShowNames=true;},p=>{p.LabelMode=hover.IsChecked?"Hover":"Always";p.ShowNames=true;});choice.Items.Add(hover);
        var labelSize=new MenuItem{Header=Localization.Text("Application label size")};choice.Items.Add(labelSize);
        MenuScale(labelSize,"Application label size",10,20,size,v=>Change(s=>s.MayDockLibraryLabelSize=v,p=>p.LabelSize=v),v=>LibraryArtworkExample(shape,v,shadow));
        var shadowSize=new MenuItem{Header=Localization.Text("Library icon shadow")};choice.Items.Add(shadowSize);
        MenuScale(shadowSize,"Library icon shadow",0,100,shadow,v=>Change(s=>s.MayDockLibraryShadow=v,p=>p.Shadow=v),v=>LibraryArtworkExample(shape,size,v));
        var shapes=new MenuItem{Header=Localization.Text("Library icon shape")};
        foreach(string shapeId in MayDockLibraryAdvanced.Shapes)
        {
            string caption="Library shape "+shapeId;
            var option=new MenuItem{Header=MenuExample(caption,LibraryArtworkExample(shapeId,size,shadow,false)),IsCheckable=true,IsChecked=shape==shapeId};
            UI.LocalizedName(option,caption);
            option.Click+=(_,_)=>Change(s=>s.MayDockLibraryIconShape=shapeId,p=>p.IconShape=shapeId);shapes.Items.Add(option);
        }
        choice.Items.Add(shapes);
        if(page!=null)AddMenu(choice,"Use library artwork settings",()=>ChangePage(p=>{p.ShowNames=null;p.LabelSize=null;p.LabelMode="Inherit";p.Shadow=null;p.IconShape="Inherit";}));
        PresentMenu(anchor,choice);
    }
    private void ApplyPageAppearance()
    {
        var page=!All&&!Filtering?CurrentPageSettings:null;root.Background=PageMaterialBrush(page?.Material??"Inherit",page?.MaterialOpacity??55);
        MayFinderGlass.Blur(this,(page?.Blur??app.Settings.MayDockLibraryBlur)/100d);
        string key=Accessibility.HighContrast?"":page?.CoverPath??"";
        if(coverKey!=key)
        {
            coverKey=key;coverBrush=null;
            if(key.Length>0&&File.Exists(key))try
            {
                var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=1600;bitmap.UriSource=new Uri(key);bitmap.EndInit();bitmap.Freeze();
                coverBrush=new ImageBrush(bitmap){Stretch=Stretch.UniformToFill,Opacity=.24};coverBrush.Freeze();
            }catch(Exception ex){app.Store.Log(ex);}
        }
        viewport.Background=coverBrush;
    }
    private MayDockLibraryPageSettings? ArtworkPage=>!All&&!Filtering?CurrentPageSettings:null;
    private void ApplyLibraryArtwork(Border tile)
    {
        var page=ArtworkPage;string shape=page?.IconShape is {} p&&p!="Inherit"?p:app.Settings.MayDockLibraryIconShape;
        bool customBackground=tile.Tag is string id&&DockAppearancePolicy.Get(app.Settings,id).Background.Length>0;
        ShapeLibraryArtwork(tile,shape,page?.Shadow??app.Settings.MayDockLibraryShadow,customBackground);
    }
    private static void ShapeLibraryArtwork(Border tile,string shape,int strength,bool customBackground)
    {
        tile.CornerRadius=new(shape switch{"Circle"=>tile.Width/2,"Square" or "Original"=>0,_=>tile.Width*.24});
        if(shape=="Original"&&!customBackground)tile.Background=Brushes.Transparent;
        tile.Clip=shape=="Circle"?new EllipseGeometry(new Rect(0,0,tile.Width,tile.Height)):shape=="Square"?new RectangleGeometry(new Rect(0,0,tile.Width,tile.Height)):null;
        tile.Effect=strength==0||Accessibility.HighContrast||Motion.SimplifyEffects?null:new DropShadowEffect{Color=Colors.Black,Opacity=strength/125d,BlurRadius=4+strength*.16,ShadowDepth=2+strength*.03,RenderingBias=RenderingBias.Performance};
    }
    private void ShowLayoutPresets(Button anchor)
    {
        if(!Editing||CurrentPageSettings is not {} page)return;var choice=ExtrasMenu();
        foreach(var (preset,caption) in new[]{("Compact","Apply compact layout"),("Balanced","Apply balanced layout"),("Spacious","Apply spacious layout")})
            AddMenu(choice,caption,()=>{RememberLayout();if(MayDockLibraryAdvanced.ApplyPreset(app.Settings,page,preset)){coordinator.SaveLibrary();Render();}else editorHint.Text=Localization.Text("Preset needs enough cells and no locked icons or page elements");});
        PresentMenu(anchor,choice);
    }
    private void ShowPageOverview()
    {
        if(All||Filtering)return;SavePageName();var list=MayDockLibraryPolicy.Pages(app.Settings,Capacity);var wrap=new WrapPanel{Margin=new(12),MaxWidth=900};
        var dialog=new StableWindow{Title=Localization.Text("Show all application pages"),Owner=this,Width=Math.Min(940,Width-40),Height=Math.Min(650,Height-40),WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=MayFinderAppearance.Surface,ShowInTaskbar=false,Content=new ScrollViewer{Content=wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        for(int i=0;i<list.Count;i++)
        {
            int index=i;var page=app.Settings.MayDockLibraryPages.ElementAtOrDefault(i);var content=new StackPanel();
            var mini=new Canvas{Width=220,Height=132,ClipToBounds=true,Background=Fill};
            var locations=MayDockLibraryPolicy.GridLocations(app.Settings,list[i],page?.Columns??columns,page?.Rows??rows);
            foreach(var item in list[i].Take(60))
            {
                var image=new Image{Width=23,Height=23,Stretch=Stretch.Uniform};string id=MayDockLibraryPolicy.Id(item);
                var position=locations.GetValueOrDefault(id);Canvas.SetLeft(image,6+position.X*188);Canvas.SetTop(image,5+position.Y*100);mini.Children.Add(image);
                image.Loaded+=(_,_)=>{if(image.Source==null&&!coordinator.Fixture)_=LoadOverviewIcon(image,item,dialog);};
            }
            foreach(var widget in page?.Widgets??[])
            {
                var marker=new Border{Width=Math.Clamp(widget.Width/5d,25,100),Height=Math.Clamp(widget.Height/5d,20,65),Background=Fill,BorderBrush=Line,BorderThickness=new(1),CornerRadius=new(3),Child=new TextBlock{Text=Localization.Text(WidgetCaption(widget.Kind)),FontSize=8,Foreground=Ink,TextTrimming=TextTrimming.CharacterEllipsis}};
                Canvas.SetLeft(marker,widget.X*(220-marker.Width));Canvas.SetTop(marker,widget.Y*(132-marker.Height));mini.Children.Add(marker);
            }
            content.Children.Add(mini);content.Children.Add(new TextBlock{Text=(page?.PageIcon??"")+" "+(string.IsNullOrWhiteSpace(page?.Name)?Localization.Text("Application page")+" "+(i+1):page.Name),Foreground=Ink,Margin=new(6,8,6,4),TextTrimming=TextTrimming.CharacterEllipsis});
            var button=new Button{Content=content,Padding=new(4),Margin=new(6),BorderBrush=i==pageIndex?Ink:Line,BorderThickness=new(1),Background=Fill};
            button.Click+=(_,_)=>{dialog.DialogResult=true;TurnTo(index,false);};wrap.Children.Add(button);
        }
        dialogOpen=true;try{dialog.ShowDialog();}finally{dialogOpen=false;Raise();}
    }
    private async Task LoadOverviewIcon(Image image,Shortcut item,Window dialog)
    {try{var source=DockPersonalization.Icon(app.Settings,MayDockLibraryPolicy.Id(item)) is {} custom?await DockFiles.Icon(custom,256):await MayDockLibraryIcons.GetAsync(item,256);if(!closed)image.Source=source;}catch(Exception ex){app.Store.Log(ex);}}
    private void ShowSmartCollections(Button anchor)
    {
        var choice=ExtrasMenu();
        foreach(var collection in app.Settings.MayDockSmartCollections)
        {
            var entry=new MenuItem{Header=collection.Name};var open=new MenuItem{Header=Localization.Text("Open")};open.Click+=(_,_)=>OpenSmartCollection(collection.Id);entry.Items.Add(open);
            var edit=new MenuItem{Header=Localization.Text("Edit smart collection")};edit.Click+=(_,_)=>EditSmartCollection(collection);entry.Items.Add(edit);
            var remove=new MenuItem{Header=Localization.Text("Remove smart collection")};remove.Click+=(_,_)=>{app.Settings.MayDockSmartCollections.Remove(collection);if(smartCollectionId==collection.Id)smartCollectionId=null;coordinator.SaveLibrary();Render();};entry.Items.Add(remove);choice.Items.Add(entry);
        }
        AddMenu(choice,"New smart collection",()=>EditSmartCollection(null)).IsEnabled=app.Settings.MayDockSmartCollections.Count<24;PresentMenu(anchor,choice);
    }
    private void OpenSmartCollection(string id)
    {SavePageName();SetMode(true);smartCollectionId=id;selectedCategory=null;pageIndex=0;editing=settingsOpen=false;Render();}
    private void EditSmartCollection(MayDockSmartCollection? original)
    {
        var panel=new StackPanel{Margin=new(16)};
        TextBox Field(string caption,string value){panel.Children.Add(new TextBlock{Text=Localization.Text(caption),Foreground=Ink,Margin=new(0,8,0,4)});var input=new TextBox{Text=value,MaxLength=80,MinHeight=30};UI.LocalizedName(input,caption);panel.Children.Add(input);return input;}
        var name=Field("Collection name",original?.Name??"");var contains=Field("Application name contains",original?.NameContains??"");var target=Field("Launch target contains",original?.TargetContains??"");
        var category=new ComboBox{Margin=new(0,10,0,8)};category.Items.Add(new ComboBoxItem{Content=Localization.Text("All applications"),Tag=""});foreach(string key in MayDockCategorization.Categories)category.Items.Add(new ComboBoxItem{Content=Localization.Text(key),Tag=key});category.SelectedItem=category.Items.Cast<ComboBoxItem>().First(i=>(string)i.Tag==(original?.Category??""));panel.Children.Add(category);
        var used=new CheckBox{Content=Localization.Text("Only previously opened apps"),Foreground=Ink,IsChecked=original?.UsedOnly??false};panel.Children.Add(used);
        panel.Children.Add(new TextBlock{Text=Localization.Text("Collection rules are combined and never add apps to Mine."),Foreground=Muted,TextWrapping=TextWrapping.Wrap,Margin=new(0,12,0,8)});
        var dialog=new StableWindow{Owner=this,Title=Localization.Text("Smart collections"),Width=400,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,Background=MayFinderAppearance.Surface,Content=panel};
        var save=new Button{Content=Localization.Text("Save"),IsDefault=true,Margin=new(0,10,0,0),Height=32};save.Click+=(_,_)=>{if(name.Text.Trim().Length>0)dialog.DialogResult=true;};panel.Children.Add(save);
        dialogOpen=true;try
        {
            if(dialog.ShowDialog()!=true)return;var collection=original??new();collection.Name=MayDockLibraryCustomization.CleanText(name.Text);collection.NameContains=contains.Text.Trim();collection.TargetContains=target.Text.Trim();collection.Category=(string)((ComboBoxItem)category.SelectedItem).Tag;collection.UsedOnly=used.IsChecked==true;
            if(original==null)app.Settings.MayDockSmartCollections.Add(collection);coordinator.SaveLibrary();OpenSmartCollection(collection.Id);
        }finally{dialogOpen=false;Raise();}
    }
    private void RenderSmartCollectionCategories()
    {
        foreach(var collection in app.Settings.MayDockSmartCollections)
        {
            var button=ButtonFrame(collection.Name,true);button.Content=new TextBlock{Text=collection.Name,Foreground=Ink,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new(12,0,8,0)};button.Height=38;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.BorderBrush=smartCollectionId==collection.Id?Ink:Line;button.Margin=new(0,3,0,3);button.Click+=(_,_)=>OpenSmartCollection(collection.Id);categories.Children.Add(button);
        }
    }
    private void ShowGroupManagement(Button anchor)
    {
        var choice=ExtrasMenu();foreach(var group in app.Settings.MayDockAppGroups)
        {var item=new MenuItem{Header=group.Name};item.Click+=(_,_)=>WithLibraryDialog(()=>coordinator.EditAppGroup(this,group.Kind,DockAppGroupPolicy.Identity(group)));choice.Items.Add(item);}
        AddMenu(choice,"New application folder",()=>EditLibraryGroup(MayDockAppGroupKind.Folder));AddMenu(choice,"New launch set",()=>EditLibraryGroup(MayDockAppGroupKind.LaunchSet));PresentMenu(anchor,choice);
    }
    private void AddLibraryRibbonPinChoice(ContextMenu choice,string id)
    {
        bool pinned=app.Settings.MayDockLibraryRibbonPins.Contains(id,StringComparer.OrdinalIgnoreCase);
        AddMenu(choice,pinned?"Unpin from library ribbon":"Pin to library ribbon",()=>
        {if(pinned)app.Settings.MayDockLibraryRibbonPins.RemoveAll(p=>p.Equals(id,StringComparison.OrdinalIgnoreCase));else if(app.Settings.MayDockLibraryRibbonPins.Count<12)app.Settings.MayDockLibraryRibbonPins.Add(id);coordinator.SaveLibrary();ribbonRankKey=null;RenderSmartRibbon();}).IsEnabled=pinned||app.Settings.MayDockLibraryRibbonPins.Count<12;
    }
    private void ShowRibbonPins(Button anchor)
    {
        var choice=ExtrasMenu();foreach(string id in app.Settings.MayDockLibraryRibbonPins)
        {
            string pin=id;var item=MayDockLibraryPolicy.Find(app.Settings,pin);var entry=new MenuItem{Header=DockPersonalization.Name(app.Settings,pin,item?.Name??pin)};
            var remove=new MenuItem{Header=Localization.Text("Unpin from library ribbon")};remove.Click+=(_,_)=>{app.Settings.MayDockLibraryRibbonPins.Remove(pin);coordinator.SaveLibrary();ribbonRankKey=null;RenderSmartRibbon();};entry.Items.Add(remove);
            var first=new MenuItem{Header=Localization.Text("Move ribbon pin first")};first.Click+=(_,_)=>{app.Settings.MayDockLibraryRibbonPins.Remove(pin);app.Settings.MayDockLibraryRibbonPins.Insert(0,pin);coordinator.SaveLibrary();ribbonRankKey=null;RenderSmartRibbon();};entry.Items.Add(first);choice.Items.Add(entry);
        }
        if(choice.Items.Count==0)choice.Items.Add(new MenuItem{Header=Localization.Text("Right-click an application to pin it to this ribbon"),IsEnabled=false});PresentMenu(anchor,choice);
    }
    private async Task ImportLocalIconSet()
    {
        if(coordinator.Fixture)return;var picker=new Microsoft.Win32.OpenFolderDialog{Title=Localization.Text("Import local icon set")};dialogOpen=true;
        try
        {
            if(picker.ShowDialog(this)!=true||!MayDockLibraryIcons.Local(picker.FolderName))return;
            // Exact names only. An ambiguous filename never replaces any icon.
            var apps=app.Settings.MayDockLibraryCatalog.Concat(app.Settings.MayDockLibraryApps).DistinctBy(MayDockLibraryPolicy.Id,StringComparer.OrdinalIgnoreCase).ToArray();
            var paths=Directory.EnumerateFiles(picker.FolderName).Where(p=>new[]{".png",".ico"}.Contains(Path.GetExtension(p),StringComparer.OrdinalIgnoreCase)).Take(4097).ToArray();
            if(paths.Length>4096)throw new InvalidDataException();
            var matched=MayDockLibraryAdvanced.IconMatches(apps,paths);
            var imported=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(var entry in matched)
            {
                var info=new FileInfo(entry.Path);if(info.Length>8*1024*1024)continue;
                var image=await DockFiles.Icon(entry.Path,256);if(image==null)continue;
                imported[MayDockLibraryPolicy.Id(entry.App)]=DockPersonalization.SaveIcon(app.Store.DirectoryPath,image);
            }
            if(imported.Count==0){editorHint.Text=Localization.Text("No unique PNG or ICO filenames match application names");return;}
            MayDockLibraryAdvanced.ApplyImportedIcons(app.Settings,imported);
            coordinator.SaveLibrary();artwork.Clear();Render();editorHint.Text=Localization.Text("Local icon set imported")+" · "+imported.Count;
        }
        catch(Exception ex){app.Store.Log(ex);editorHint.Text=Localization.Text("Could not import local icon set");}
        finally{dialogOpen=false;if(!closed)Raise();}
    }
    private void RestoreImportedIcons()
    {
        MayDockLibraryAdvanced.RestoreImportedIcons(app.Settings);coordinator.SaveLibrary();artwork.Clear();Render();
    }
    private Rect AlignLibraryDrag(string id,Rect desired,bool show)
    {
        if(All||Filtering||shown.Count<=pageIndex){alignmentGuides.Children.Clear();return desired;}
        if(MayDockLibraryPolicy.Snap(app.Settings,shown[pageIndex],pageIndex)){alignmentGuides.Children.Clear();return desired;}
        var occupied=visibleButtons.Where(b=>b.Tag is string other&&!other.Equals(id,StringComparison.OrdinalIgnoreCase)).Select(b=>new Rect(Canvas.GetLeft(b),Canvas.GetTop(b),b.Width,b.Height))
            .Concat((CurrentPageSettings?.Widgets??[]).Select(w=>MayDockLibraryCustomization.WidgetBounds(w,tiles.Width,tiles.Height)))
            .Concat((CurrentPageSettings?.Decorations??[]).Select(d=>MayDockLibraryCustomization.DecorationBounds(d,tiles.Width,tiles.Height)));
        return AlignPageElement(desired,occupied,show);
    }
    private Rect AlignPageElement(Rect desired,IEnumerable<Rect> occupied,bool show)
    {
        alignmentGuides.Children.Clear();alignmentGuides.Width=tiles.Width;alignmentGuides.Height=tiles.Height;
        if(!app.Settings.MayDockLibraryAlignmentGuides||All||Filtering||CurrentPageSettings==null)return desired;
        if(shown.Count<=pageIndex)return desired;
        // Preserve the old alignment behaviour for non-app elements in Grid.
        // Equal spacing and field centre affect only free placement.
        if(MayDockLibraryPolicy.Snap(app.Settings,shown[pageIndex],pageIndex))
        {
            var previous=MayDockLibraryAdvanced.Align(desired,occupied);
            if(show){LineAt(previous.X,true);LineAt(previous.Y,false);}
            var bounds=previous.Bounds;bounds.X=Math.Clamp(bounds.X,4,Math.Max(4,tiles.Width-bounds.Width-4));bounds.Y=Math.Clamp(bounds.Y,4,Math.Max(4,tiles.Height-bounds.Height-4));return bounds;
        }
        var work=new Rect(4,4,Math.Max(0,tiles.Width-8),Math.Max(0,tiles.Height-8));
        var aligned=MayDockLibraryGuideLayout.Snap(desired,occupied,work);
        if(show){ShowGuide(aligned.Horizontal,true);ShowGuide(aligned.Vertical,false);}
        return aligned.Bounds;

        void LineAt(double? value,bool vertical,bool center=false)
        {
            if(value is not {} v)return;
            Segment(vertical?v:0,vertical?0:v,vertical?v:tiles.Width,vertical?tiles.Height:v,center);
        }
        void Segment(double x1,double y1,double x2,double y2,bool dash=false)
        {
            var line=new System.Windows.Shapes.Line{X1=x1,X2=x2,Y1=y1,Y2=y2,Stroke=Ink,StrokeThickness=1,Opacity=Accessibility.HighContrast?1:.8,SnapsToDevicePixels=true};
            if(dash)line.StrokeDashArray=new DoubleCollection{4,3};
            alignmentGuides.Children.Add(line);
        }
        void ShowGuide(MayDockLibraryGuide? guide,bool horizontal)
        {
            if(guide is not {} g)return;
            if(g.Kind!=MayDockLibraryGuideKind.EqualGap){LineAt(g.Line,horizontal,g.Kind==MayDockLibraryGuideKind.BoardCenter);return;}
            double cross=horizontal?(aligned.Bounds.Top+aligned.Bounds.Bottom)/2:(aligned.Bounds.Left+aligned.Bounds.Right)/2;
            void Bracket(double start,double end)
            {
                if(horizontal){Segment(start,cross,end,cross);Segment(start,cross-4,start,cross+4);Segment(end,cross-4,end,cross+4);}
                else {Segment(cross,start,cross,end);Segment(cross-4,start,cross+4,start);Segment(cross-4,end,cross+4,end);}
            }
            Bracket(g.FirstStart,g.FirstEnd);Bracket(g.SecondStart,g.SecondEnd);
        }
    }
    private void PreviewAlignment(DragEventArgs e)
    {
        if(LibraryId(e) is not {} id)return;var point=e.GetPosition(tiles);var grip=DockDragGhost.ReadDropGrip(e.Data);
        AlignLibraryDrag(id,new Rect(point.X-tileWidth*grip.X,point.Y-tileHeight*grip.Y,tileWidth,tileHeight),true);
    }
}
