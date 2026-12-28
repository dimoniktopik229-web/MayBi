using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private sealed class CustomWidgetCreationWindow : StableWindow
    {
        private sealed record Choice(string Id,string Title,string Description,CustomWidgetDefinition Sample,bool Personal);
        private readonly Settings settings;
        private readonly Choice[] choices;
        private readonly TextBox search;
        private readonly UniformGrid grid=new(){Columns=2};
        private readonly StackPanel details=new(){Margin=new(14,0,0,0)};
        private readonly ComboBox size=new(){MinHeight=35};
        private readonly ComboBox source=new(){MinHeight=35};
        private readonly Border visual=new(){Margin=new(0,10,0,10)};
        private readonly Button create;
        private readonly TextBlock empty=UI.Caption("No matching widgets.",12,SettingsTheme.Quiet);
        private readonly TextBlock title=UI.Text("",17,SettingsTheme.Bone);
        private readonly TextBlock description=UI.Text("",12,SettingsTheme.Quiet);
        private readonly TextBlock requirements=UI.Text("",11,SettingsTheme.Quiet);
        private Choice? selected;
        private int width=220;
        private bool populating;
        internal CustomWidgetDefinition? Created {get;private set;}

        internal CustomWidgetCreationWindow(SettingsWindow owner,Settings settings)
        {
            this.settings=settings;
            Owner=owner;
            WindowStartupLocation=WindowStartupLocation.CenterOwner;
            Title=Localization.Text("New widget");
            ShowInTaskbar=false;
            Width=Math.Clamp(owner.ActualWidth-34,510,910);
            Height=Math.Clamp(owner.ActualHeight-56,460,780);
            MinWidth=430;
            MinHeight=410;
            UseLayoutRounding=true;
            SnapsToDevicePixels=true;
            WindowStyle=WindowStyle.None;
            ResizeMode=ResizeMode.CanResizeWithGrip;
            WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=54,ResizeBorderThickness=new(6),
                CornerRadius=new(14),GlassFrameThickness=new(0),UseAeroCaptionButtons=false});
            Resources=SettingsTheme.ChromeResources();
            AutomationProperties.SetAutomationId(this,"widget-builder-catalog");
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:MayFinderAppearance.Light?UI.Brush("#EDF0ED"):UI.Brush("#252A29");
            choices=WidgetTemplates.Select(template=>new Choice(template.Id,Localization.Text(template.Name),Localization.Text(template.Description),
                new()
                {
                    Name=Localization.Text(template.Name),Blocks=template.Blocks.ToList(),Width=template.Width,Tint=template.Tint,
                    HeaderIcon=template.Blocks.Length==0?"":template.Icon,ClickAction=template.Action,Presentation=template.Meter,MetricFill=template.Fill
                },false))
                .Concat(settings.CustomIslandWidgets.Select(widget=>new Choice(widget.Id,BuilderWidgetName(widget),
                    Localization.Format("{0} of {1} blocks",widget.Blocks.Count,4),CopyWidget(widget),true))).ToArray();
            var root=new DockPanel{Margin=new(17)};
            var header=new DockPanel{Margin=new(0,0,0,14)};
            var close=BuilderIconButton("x","Close",()=>DialogResult=false);
            close.Margin=new(8,0,0,0);
            close.VerticalAlignment=VerticalAlignment.Top;
            WindowChrome.SetIsHitTestVisibleInChrome(close,true);
            DockPanel.SetDock(close,Dock.Right);
            header.Children.Add(close);
            var image=new Image{Source=new BitmapImage(new Uri("pack://application:,,,/Assets/SettingsCards/art-widget-create.jpg")),
                Stretch=Stretch.Uniform,Width=63,Height=63,IsHitTestVisible=false};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            var art=SettingsIllustrations.Rounded(image,9);
            DockPanel.SetDock(art,Dock.Right);
            header.Children.Add(art);
            var heading=UI.Caption("New widget",21,SettingsTheme.Bone);
            heading.FontWeight=FontWeights.SemiBold;
            AutomationProperties.SetHeadingLevel(heading,AutomationHeadingLevel.Level1);
            header.Children.Add(new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children=
            {
                heading,UI.Caption("Choose a template, reuse one of your own or start from scratch.",12,SettingsTheme.Quiet)
            }});
            DockPanel.SetDock(header,Dock.Top);
            root.Children.Add(header);

            create=GeneralAction("Create in draft","Create in draft",Commit);
            StyleBuilderPrimary(create);
            create.HorizontalAlignment=HorizontalAlignment.Right;
            AutomationProperties.SetAutomationId(create,"widget-builder-catalog-commit");
            var cancel=GeneralAction("Cancel","Cancel",()=>DialogResult=false);
            cancel.IsCancel=true;
            cancel.Margin=new(0,0,7,0);
            var footer=new DockPanel{LastChildFill=false,Margin=new(0,12,0,0)};
            var count=UI.Text(Localization.Format("{0} of {1} widgets",settings.CustomIslandWidgets.Count,12),11,SettingsTheme.Quiet);
            count.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(count,Dock.Left);
            footer.Children.Add(count);
            DockPanel.SetDock(create,Dock.Right);
            footer.Children.Add(create);
            DockPanel.SetDock(cancel,Dock.Right);
            footer.Children.Add(cancel);
            DockPanel.SetDock(footer,Dock.Bottom);
            root.Children.Add(footer);

            var filters=new DockPanel{Margin=new(0,0,0,9)};
            foreach(var (id,caption) in new[]{("all","All"),("factory","Templates"),("personal","My widgets")})
            {
                var item=new ComboBoxItem{Content=Localization.Text(caption),Tag=id};
                source.Items.Add(item);
            }
            source.SelectedIndex=0;
            source.Margin=new(7,0,0,0);
            UI.LocalizedName(source,"Filter widget templates");
            AutomationProperties.SetAutomationId(source,"widget-builder-catalog-source");
            DockPanel.SetDock(source,Dock.Right);
            filters.Children.Add(source);
            search=UI.Input("Search widget templates","","Search widget templates");
            search.Margin=new(0);
            AutomationProperties.SetAutomationId(search,"widget-builder-catalog-search");
            var hint=UI.Caption("Search widget templates",12,SettingsTheme.Quiet);
            hint.Margin=new(11,0,0,0);
            hint.IsHitTestVisible=false;
            var searchField=new Grid{Children={search,hint}};
            filters.Children.Add(searchField);
            DockPanel.SetDock(filters,Dock.Top);
            root.Children.Add(filters);

            var workspace=new Grid();
            workspace.ColumnDefinitions.Add(new(){Width=new(1.5,GridUnitType.Star)});
            workspace.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
            var gallery=UI.Scroll(new StackPanel{Children={empty,grid}});
            ScrollChrome.SetEnabled(gallery,false);
            workspace.Children.Add(gallery);
            var detailsScroller=UI.Scroll(details);
            ScrollChrome.SetEnabled(detailsScroller,false);
            Grid.SetColumn(detailsScroller,1);
            workspace.Children.Add(detailsScroller);
            root.Children.Add(workspace);
            title.FontWeight=FontWeights.SemiBold;
            requirements.Margin=new(0,10,0,0);
            details.Children.Add(title);
            details.Children.Add(description);
            details.Children.Add(visual);
            details.Children.Add(UI.Caption("Widget width",12,SettingsTheme.Quiet));
            details.Children.Add(size);
            details.Children.Add(requirements);
            UI.LocalizedName(size,"Widget width");
            AutomationProperties.SetAutomationId(size,"widget-builder-catalog-width");
            size.SelectionChanged+=(_,_)=>{if(!populating&&size.SelectedItem is ComboBoxItem {Tag:int value}){width=value;PaintSample();}};
            search.TextChanged+=(_,_)=>
            {
                hint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
                RenderChoices();
            };
            source.SelectionChanged+=(_,_)=>RenderChoices();
            gallery.SizeChanged+=(_,_)=>grid.Columns=gallery.ActualWidth<300*Accessibility.TextScale?1:2;
            Content=new Border{BorderBrush=SettingsTheme.Line,BorderThickness=new(1),CornerRadius=new(14),Child=root};
            MayFinderAppearance.Apply(root);
            RenderChoices();
            Loaded+=(_,_)=>search.Focus();
        }

        private void RenderChoices()
        {
            string[] terms=search.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
            string scope=(source.SelectedItem as ComboBoxItem)?.Tag as string??"all";
            var visible=choices.Where(choice=>(scope=="all"||(scope=="personal")==choice.Personal)&&
                terms.All(term=>SearchableText(choice).Contains(term,StringComparison.CurrentCultureIgnoreCase))).ToArray();
            if(selected==null||!visible.Contains(selected))Select(visible.FirstOrDefault());
            grid.Children.Clear();
            empty.Visibility=visible.Length==0?Visibility.Visible:Visibility.Collapsed;
            foreach(var choice in visible)
            {
                var tile=UI.Button(choice.Title,()=>
                {
                    Select(choice);
                    foreach(var candidate in grid.Children.OfType<Button>())PaintSelection(candidate);
                });
                tile.Tag=new CornerRadius(10);
                tile.Margin=new(0,0,7,7);
                tile.Padding=new(8);
                tile.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                AutomationProperties.SetAutomationId(tile,"widget-builder-template:"+choice.Id);
                AutomationProperties.SetName(tile,choice.Title);
                AutomationProperties.SetHelpText(tile,choice.Description);
                var thumbnail=CardThumbnail(choice.Sample);
                thumbnail.Height=125;
                thumbnail.Margin=new(0,0,0,7);
                var label=UI.Text(choice.Title,13,SettingsTheme.Bone);
                label.FontWeight=FontWeights.SemiBold;
                tile.Content=new StackPanel{Children={thumbnail,label,UI.Text(choice.Description,11,SettingsTheme.Quiet)}};
                grid.Children.Add(tile);
                PaintSelection(tile);
            }
            MayFinderAppearance.Apply(grid);
        }

        private static string SearchableText(Choice choice)=>choice.Title+" "+choice.Description+" "+choice.Id+" "+
            string.Join(" ",CustomWidgetCatalog.Blocks.Where(block=>choice.Sample.Blocks.Contains(block.Id))
                .Select(block=>block.Caption+" "+Localization.Text(block.Caption)));

        private void PaintSelection(Button card)
        {
            bool active=AutomationProperties.GetAutomationId(card)=="widget-builder-template:"+selected?.Id;
            card.BorderBrush=active?HomeAccentInk():SettingsTheme.LineSoft;
            card.Background=active?SettingsTheme.IconSurface:SettingsTheme.Card;
            card.BorderThickness=new(active?1.4:1);
            MayFinderAppearance.Preserve(card);
            AutomationProperties.SetItemStatus(card,Localization.Text(active?"Selected":""));
        }

        private void Select(Choice? choice)
        {
            selected=choice;
            create.IsEnabled=choice!=null;
            details.Visibility=choice==null?Visibility.Hidden:Visibility.Visible;
            if(choice==null)return;
            title.Text=choice.Title;
            description.Text=choice.Description;
            width=choice.Sample.Width;
            populating=true;
            size.Items.Clear();
            foreach(int option in new[]{180,220,280,340,width}.Distinct().Order())
            {
                var item=new ComboBoxItem{Content=Localization.Format("{0} px",option),Tag=option};
                size.Items.Add(item);
                if(option==width)size.SelectedItem=item;
            }
            populating=false;
            var dependencies=choice.Sample.Blocks.Where(block=>block is "gpu" or "battery" or "weather" or "event" or "calendar-count")
                .Select(block=>Localization.Text(block switch
                {
                    "gpu"=>"Graphics monitoring requires a supported GPU.",
                    "battery"=>"Battery information requires a battery.",
                    "weather"=>"Weather uses the location set in MayBi.",
                    _=>"Calendar blocks use events saved in MayBi."
                })).Distinct();
            requirements.Text=string.Join(Environment.NewLine,dependencies);
            requirements.Visibility=requirements.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
            PaintSample();
        }

        private Border CardThumbnail(CustomWidgetDefinition sample)
        {
            FrameworkElement card=sample.Blocks.Count==0
                ?Icons.Create("plus",31,HomeAccentInk())
                :CustomWidgetBuilderPreview.Card(settings,sample);
            card.IsHitTestVisible=false;
            return new Border{CornerRadius=new(9),Background=SettingsTheme.CardRaised,Padding=new(7),Child=
                new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=card},IsHitTestVisible=false};
        }

        private void PaintSample()
        {
            if(selected==null)return;
            var candidate=CopyWidget(selected.Sample);
            candidate.Width=width;
            var scene=CardThumbnail(candidate);
            scene.MinHeight=171;
            scene.Padding=new(12);
            scene.BorderBrush=SettingsTheme.LineSoft;
            scene.BorderThickness=new(1);
            if(!Accessibility.HighContrast)
            {
                var wallpaper=new BitmapImage(new Uri("pack://application:,,,/Assets/VisualPreviews/coast.jpg"));
                scene.Background=new ImageBrush(wallpaper){Stretch=Stretch.UniformToFill};
                scene.SizeChanged+=(_,e)=>scene.Clip=new RectangleGeometry(new Rect(e.NewSize),9,9);
            }
            visual.Child=scene;
        }

        private void Commit()
        {
            if(selected==null||settings.CustomIslandWidgets.Count>=12)return;
            var widget=CopyWidget(selected.Sample,true);
            widget.Width=width;
            if(selected.Id=="blank")widget.Name="";
            if(selected.Personal)
            {
                widget.Name=Localization.Format("Copy of {0}",selected.Title);
                if(widget.Name.Length>60)widget.Name=widget.Name[..60];
                widget.Position.X=Math.Clamp(widget.Position.X+.06,0,1);
                widget.Position.Y=Math.Clamp(widget.Position.Y+.08,0,1);
            }
            else
            {
                widget.Position.X=.85;
                widget.Position.Y=Math.Clamp(.18+settings.CustomIslandWidgets.Count*.12,.1,.85);
            }
            Created=widget;
            DialogResult=true;
        }
    }
}
