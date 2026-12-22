using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MayBi;

public sealed partial class SettingsWindow : StableWindow
{
    private const double PreferredSettingsWidth=1230,MinimumSettingsWidth=660;
    private readonly App app;
    private readonly SettingsDraft settingsDraft;
    private readonly ResourceDictionary settingsMainChrome;
    private Settings Draft=>comparingSaved?app.Settings:settingsDraft.Working;
    private bool draftPending;
    private readonly Button applyDraft=UI.CaptionButton("Apply changes",()=>{},true);
    private readonly Button discardDraft=UI.CaptionButton("Discard changes",()=>{});
    private readonly StackPanel page=new(){Margin=new(28,20,28,28)};
    private readonly System.Windows.Shapes.Ellipse saveIndicator=new(){Width=6,Height=6,Margin=new(0,0,9,0),VerticalAlignment=VerticalAlignment.Center};
    private readonly TextBlock status=UI.Caption("No unapplied changes",11,UI.Muted);
    private readonly Border preview;
    private readonly Border previewStage;
    private readonly System.Collections.Generic.Dictionary<string,Button> navigationButtons=new();
    private readonly Border sectionIndexHost=new(){Margin=new(28,12,28,8)};
    private int navigationRevision,previewRevision;
    private int? previewBuildKey;
    private bool applyingSettings,previewDefaultPending;
    private readonly Button retrySave=UI.CaptionButton("Retry save",()=>{});
    private System.Text.Json.JsonElement savedSettings;
    private Action? refreshSettingsLayout;
    private readonly System.Collections.Generic.List<SettingsScene> settingExamples=new();
    private string current="Home";
    private readonly TextBlock categoryHeading=UI.Caption("",25),categoryDescription=UI.Caption("",13,UI.Muted);
    private readonly TextBlock previewHelp=UI.Caption("",11,UI.Muted);

    private AssistantProviderSettings? aiSettings;
    internal void OpenCategory(string id)=>Navigate(id);
    internal void OpenAiSettings(){Navigate("AI");ExpandSettingSection("AI companion");aiSettings?.OpenSetupOverview();}
    internal void OpenAiHermesSettings(){Navigate("AI");ExpandSettingSection("AI companion");Dispatcher.BeginInvoke(()=>aiSettings?.OpenHermesSetup());}
    internal void OpenAiVoiceSettings(){Navigate("AI");ExpandSettingSection("AI companion");Dispatcher.BeginInvoke(()=>aiSettings?.OpenVoiceSetup());}
    private Action<string>? followAiTab;
    private void AiSettings()
    {
        if(aiSettings==null){aiSettings=new(app);aiSettings.FeedbackChanged+=SetSaveFeedback;aiSettings.UseSettingsTypeScale();}
        // The panel's own steps become the page's tabs, like every other v3 page.
        var strip=new SettingsTabStrip();var sections=AssistantProviderSettings.SetupSections;
        foreach(var (key,label) in sections){string section=key;strip.Add(label,"ai-tab:"+key,()=>aiSettings.ShowSetupSection(section));}
        if(followAiTab!=null)aiSettings.SetupSectionChanged-=followAiTab;
        followAiTab=key=>strip.Select(Array.FindIndex(sections,item=>item.Key==key));
        aiSettings.SetupSectionChanged+=followAiTab;
        strip.Select(Math.Max(0,Array.FindIndex(sections,item=>item.Key==aiSettings.CurrentSetupSection)));
        pageTabsHost.Content=strip;
        page.Children.Add(Section("AI companion",aiSettings));
    }

    private readonly TextBlock frameStatus=UI.Caption("",11,UI.Muted);
    public SettingsWindow(App app)
    {
        this.app=app;settingsDraft=new(app.Settings);savedSettings=System.Text.Json.JsonSerializer.SerializeToElement(app.Settings);UI.LocalizedName(status,"Settings status");Accessibility.Live(status);Title=Localization.Text("MayBi · Settings");Width=PreferredSettingsWidth;Height=750;MinWidth=MinimumSettingsWidth;MinHeight=300;WindowStartupLocation=WindowStartupLocation.Manual;
        Background=Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.Void;Foreground=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Bone;FontFamily=SettingsTheme.Body;FontSize=13;
        Icon=System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/island.ico"));
        Resources[typeof(CheckBox)]=FindResource("SettingsSwitch");
        // Tile previews show the real tool page; it is inert here because its navigation is never current.
        ToolSettingsPreview.ToolPage=route=>
        {
            if(app.Tools==null)return null;
            try{return app.Tools.Page(route,new ToolPageNavigation(()=>false,_=>{},()=>{},()=>new ToolPageLease(()=>{})));}
            catch(Exception ex) when(ex is InvalidOperationException or ArgumentException){app.Store.Log(ex);return null;}
        };
        Closed+=(_,_)=>ToolSettingsPreview.ToolPage=null;
        InitializeSettingsBounds();InitializeMaterial();
        SettingsTheme.UpdateChromeResources(Resources,app.Settings);
        SettingsChoiceMenu.Install(Resources);SettingsChoiceMenu.InstallControls(Resources);SettingsSliderWheel.Install();
        var root=new Grid();
        root.RowDefinitions.Add(new(){Height=new GridLength(48)});
        root.RowDefinitions.Add(new(){Height=GridLength.Auto});
        root.RowDefinitions.Add(new());
        FontFamily=SettingsTheme.Body;System.Windows.Documents.TextElement.SetFontFamily(appearancePreviewBody,SettingsTheme.Scene);
        settingsSidebarTop.Width=SidebarWidth*Draft.SettingsContentScale;root.Children.Add(settingsSidebarTop);
        var top=new Grid{Margin=new(18,4,148,4)};top.ColumnDefinitions.Add(new(){Width=new GridLength(SidebarWidth-18)});top.ColumnDefinitions.Add(new());
        var brand=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        var settingsMark=CreateHomeBrandMark(32,32);
        settingsMark.Margin=new(0,0,9,0);
        brand.Children.Add(settingsMark);
        var brandName=UI.Text("MayBi",16,SettingsTheme.Bone);brandName.FontWeight=FontWeights.Bold;brandName.VerticalAlignment=VerticalAlignment.Center;brand.Children.Add(brandName);
        var brandPlace=UI.Text(Localization.Text("Settings"),13,SettingsTheme.Quiet);brandPlace.Margin=new(7,1,0,0);brandPlace.VerticalAlignment=VerticalAlignment.Center;brand.Children.Add(brandPlace);top.Children.Add(brand);
        var trail=new DockPanel{VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(trail,1);top.Children.Add(trail);
        var back=Icons.Button("back","Back to Home",()=>Navigate("Home"),false,30);back.Background=Brushes.Transparent;back.Margin=new(0,0,10,0);trail.Children.Add(back);
        breadcrumb.Foreground=SettingsTheme.Quiet;breadcrumb.VerticalAlignment=VerticalAlignment.Center;breadcrumb.TextTrimming=TextTrimming.CharacterEllipsis;breadcrumb.TextWrapping=TextWrapping.NoWrap;trail.Children.Add(breadcrumb);
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(back,true);
        root.Children.Add(top);
        var navigation=new StackPanel();BuildNavigation(navigation);InitializeSettingsDetailSwitch();
        var bodyLayout=new Grid();bodyLayout.ColumnDefinitions.Add(new(){Width=new GridLength(SidebarWidth)});bodyLayout.ColumnDefinitions.Add(new());
        bodyLayout.Children.Add(SidebarNavigation(navigation));
        settingsMainChrome=SettingsTheme.ChromeResources(app.Settings);
        var main=new Grid{Resources=settingsMainChrome};Grid.SetColumn(main,1);bodyLayout.Children.Add(main);main.RowDefinitions.Add(new());main.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var workspace=new Grid();Grid.SetRow(workspace,0);main.Children.Add(workspace);InitializePresetsGallery(main,workspace);
        workspace.RowDefinitions.Add(new(){Height=GridLength.Auto});workspace.RowDefinitions.Add(new(){Height=new GridLength(0)});workspace.RowDefinitions.Add(new());
        workspace.ColumnDefinitions.Add(new());
        workspace.ColumnDefinitions.Add(new(){Width=new GridLength(0)});
        Grid.SetRow(settingsReadingSurface,1);Grid.SetRowSpan(settingsReadingSurface,2);Grid.SetColumnSpan(settingsReadingSurface,2);
        workspace.Children.Add(settingsReadingSurface);
        var form=new Grid{ClipToBounds=true};form.RowDefinitions.Add(new(){Height=GridLength.Auto});form.RowDefinitions.Add(new());Grid.SetRow(form,2);workspace.Children.Add(form);
        InitializeSettingInspector(workspace);InitializeAppearanceRail(workspace);
        var column=new StackPanel{HorizontalAlignment=HorizontalAlignment.Left};
        var pageHeader=new Grid{Margin=new(0,0,0,20)};
        pageHeader.ColumnDefinitions.Add(new());
        pageHeader.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        pageHeader.RowDefinitions.Add(new(){Height=GridLength.Auto});
        pageHeader.RowDefinitions.Add(new(){Height=GridLength.Auto});
        pageHeader.RowDefinitions.Add(new(){Height=GridLength.Auto});Grid.SetRow(pageTabsHost,2);Grid.SetColumnSpan(pageTabsHost,2);pageHeader.Children.Add(pageTabsHost);
        categoryHeading.Focusable=true;
        KeyboardNavigation.SetIsTabStop(categoryHeading,false);
        AutomationProperties.SetHeadingLevel(categoryHeading,AutomationHeadingLevel.Level1);
        categoryHeading.FontFamily=SettingsTheme.Display;categoryHeading.FontWeight=FontWeights.SemiBold;categoryHeading.Foreground=SettingsTheme.Bone;
        var titleRow=new DockPanel{VerticalAlignment=VerticalAlignment.Center};Grid.SetRow(titleRow,1);pageHeader.Children.Add(titleRow);
        DockPanel.SetDock(categoryBadge,Dock.Left);titleRow.Children.Add(categoryBadge);
        categoryHeading.VerticalAlignment=VerticalAlignment.Center;titleRow.Children.Add(categoryHeading);
        var headerTools=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        headerTools.Children.Add(PinWindowButton());headerTools.Children.Add(DetailSwitch());headerTools.Children.Add(ModeBar());headerTools.Children.Add(featureSwitchHost);Grid.SetRow(headerTools,1);Grid.SetColumn(headerTools,1);pageHeader.Children.Add(headerTools);
        Grid.SetColumnSpan(pageHeader,2);workspace.Children.Add(pageHeader);
        var scroll=UI.Scroll(column);scroll.Padding=new(0,0,0,20);form.Children.Add(scroll);Grid.SetRow(scroll,1);settingsScroll=scroll;InitializePinnedAmbientPreview(form,scroll);
        scroll.ScrollChanged+=(_,e)=>{if(ReferenceEquals(e.Source,scroll)&&e.VerticalChange!=0)CompactPreviewOnScroll(scroll.VerticalOffset);};
        InitializePreviewEditorRegistration();
        InitializeSettingsSearch(sidebarSearchHost);
        InitializeSettingsCatalogue(main);
        preview=new Border{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top};
        var previewColumn=new StackPanel{Margin=new(13,10,13,9)};previewFocus.Margin=new(0,2,0,0);previewFocus.Foreground=SettingsTheme.Bone;previewColumn.Children.Add(previewFocus);
        var modes=new Grid{Margin=new(0,6,0,5)};for(int i=0;i<3;i++)modes.ColumnDefinitions.Add(new());int modeColumn=0;
        foreach(string mode in new[]{"Closed","Hover","Panel"})
        {
            var button=UI.CaptionButton(mode,()=>{previewMode=mode;RefreshPreview();});button.FontSize=11;button.Padding=new(3,5,3,5);button.Margin=new(0,0,4,0);button.MinHeight=34;button.Tag=new CornerRadius(15);UI.Named(button,"Preview "+mode);
            string caption=mode switch{"Closed"=>"Closed view","Hover"=>"Hover view",_=>"Open view"};
            var label=new TextBlock{Text=Localization.Text(caption),TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center};
            label.SetBinding(TextBlock.ForegroundProperty,new System.Windows.Data.Binding(nameof(Control.Foreground)){Source=button});
            MayFinderAppearance.Preserve(label);MayFinderAppearance.Preserve(button);button.Content=label;
            button.ToolTip=Localization.Text(mode);
            Grid.SetColumn(button,modeColumn++);modes.Children.Add(button);previewModeButtons[mode]=button;
        }
        previewColumn.Children.Add(modes);
        previewStage=new Border{Height=StageHeight,Background=Brushes.Transparent,ClipToBounds=true,Child=new System.Windows.Controls.Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=preview,VerticalAlignment=VerticalAlignment.Top,Margin=new(16,15,16,11)}};
        previewDimensions.Margin=new(0,0,0,6);previewColumn.Children.Add(previewDimensions);var examples=new ComboBox{ItemTemplate=Localization.OptionTemplate};previewExamples=examples;foreach(string item in new[]{"Music","Timer","Focus","Stopwatch","Calendar","Note","Shelf","Tools","System","Launch","Navigation","Volume feedback","Drop zone","Detached preview","Cover gestures","Smart clipboard","Control colors","Typography","Panel navigation","Visibility","Tasks","Startup","AI"})examples.Items.Add(item);examples.SelectedIndex=0;UI.LocalizedName(examples,"Preview content");examples.ToolTip=Localization.Text("Preview content");examples.SelectionChanged+=(_,_)=>{previewContent=examples.SelectedItem?.ToString()??"Music";RefreshPreview();};previewColumn.Children.Add(examples);
        var stage=StageFrame(previewStage,previewColumn);
        System.Windows.Automation.AutomationProperties.SetHelpText(stage,previewHelp.Text);
        previewExpander=new Expander{Header=UI.Caption("Live preview",12,UI.Muted),Foreground=UI.Muted,Margin=new(0,0,0,13),Content=stage,IsExpanded=false};
        previewExpander.Expanded+=(_,args)=>{if(ReferenceEquals(args.Source,previewExpander))RefreshPreview();};
        var rail=new Border{Child=previewExpander,Margin=new(0,10,0,0)};
        sectionIndexHost.Visibility=Visibility.Collapsed;column.Children.Add(sectionIndexHost);column.Children.Add(page);column.Children.Add(rail);
        // Accepted item K9.23: no bar at the bottom. The zoom pill stands alone, and the counter with Cancel and Apply floats in the middle while something is changed.
        var saveRow=new Grid();saveRow.ColumnDefinitions.Add(new());saveRow.ColumnDefinitions.Add(new(){Width=GridLength.Auto});saveRow.RowDefinitions.Add(new(){Height=GridLength.Auto});saveRow.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var saveStatus=new DockPanel{VerticalAlignment=VerticalAlignment.Center,MinHeight=36};saveRow.Children.Add(saveStatus);
        var saveHelp=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(saveHelp,1);saveRow.Children.Add(saveHelp);
        undoSettings.Visibility=Visibility.Collapsed;undoSettings.Click+=(_,_)=>UndoSettings();saveHelp.Children.Add(undoSettings);
        retrySave.Visibility=Visibility.Collapsed;retrySave.Click+=(_,_)=>CommitSettings();saveHelp.Children.Add(retrySave);
        var saveActions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        saveIndicator.Fill=SettingsTheme.NeutralAccent;saveStatus.Children.Add(saveIndicator);status.VerticalAlignment=VerticalAlignment.Center;status.Foreground=SettingsTheme.Quiet;saveStatus.Children.Add(status);saveActions.Children.Add(ChangesPill());
        changesCapsule=ChangesCapsule(saveActions);saveRow.Children.Add(changesCapsule);
        var footer=new Border{Background=Accessibility.HighContrast?SystemColors.WindowBrush:Brushes.Transparent,Child=saveRow};
        settingsFooter=footer;
        applyDraft.Margin=new(8,0,0,0);discardDraft.Margin=new(8,0,0,0);
        var applyCaption=UI.Caption("Apply changes",12,SettingsTheme.NeutralAccentInk);
        MayFinderAppearance.Preserve(applyCaption);
        applyDraft.Content=applyCaption;
        void DraftButtonAppearance()
        {
            if(!Accessibility.HighContrast)
            {
                applyDraft.Background=applyDraft.IsEnabled?SettingsTheme.NeutralAccent
                    :SettingsTheme.Paint(SettingsTheme.Mix(SettingsTheme.Signal,SettingsTheme.Tone("#20201F","#F6F3EE",0),.55));
                applyCaption.Foreground=SettingsTheme.NeutralAccentInk;
            }
            else
            {
                applyDraft.SetResourceReference(Control.BackgroundProperty,"Accent");
                applyCaption.Foreground=SystemColors.HighlightTextBrush;
            }
            discardDraft.Content=Localization.Text("Cancel¦changes");
            AutomationProperties.SetName(discardDraft,Localization.Text("Cancel¦changes"));
            discardDraft.Background=Brushes.Transparent;discardDraft.BorderThickness=new(0);discardDraft.FontWeight=FontWeights.SemiBold;
        }
        applyDraft.IsEnabledChanged+=(_,_)=>DraftButtonAppearance();
        applyDraft.Click+=(_,_)=>CommitSettings();
        discardDraft.Click+=(_,_)=>DiscardSettingsDraft();
        var scaledBody=InitializeSettingsContentScale(bodyLayout,saveStatus);
        Grid.SetRow(scaledBody,2);root.Children.Add(scaledBody);
        saveActions.Children.Add(discardDraft);saveActions.Children.Add(applyDraft);
        UpdateDraftActions();
        status.TextWrapping=TextWrapping.NoWrap;status.TextTrimming=TextTrimming.CharacterEllipsis;
        void Responsive()
        {
            double inset=NavigationInset(root.ActualWidth);
            trail.Margin=new(inset-8,0,0,0);
            bool narrow=workspace.ActualWidth<650,shortScreen=ActualHeight<600;
            bool noPreview=UsesContextRail(current)||current!="Audio";
            rail.Visibility=noPreview?Visibility.Collapsed:Visibility.Visible;
            if(previewDefaultPending){previewExpander.IsExpanded=false;previewDefaultPending=false;}
            previewStage.Height=shortScreen?90:140;StageCompact(stage,narrow);
            examples.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;
            bool home=current=="Home";
            // Mockup v3-8: Home has no way back, only a quiet line in the breadcrumb's place.
            back.Visibility=home?Visibility.Collapsed:Visibility.Visible;
            categoryHeading.Visibility=Visibility.Visible;
            Accessibility.SetFontSize(categoryHeading,shortScreen?20:24);
            pageHeader.Margin=new(inset,shortScreen?2:6,inset,shortScreen?4:6);
            DraftButtonAppearance();
            ArrangeAppearanceRail(workspace,inset);
            // The extra bottom space equals what the preview gave up, so the scroll range stays the same and the offset is not clamped.
            column.Margin=new(inset,0,0,20+previewShrink);
            column.Width=Math.Max(160,workspace.ActualWidth-inset*2);page.Width=column.Width;page.Margin=new(0);
            footer.Padding=new(inset,shortScreen?2:5,inset,shortScreen?4:11);
            bool stackedFooter=ActualHeight>=390&&(workspace.ActualWidth<760||Accessibility.TextScale>1.1);
            footerStacked=stackedFooter;Grid.SetRow(saveStatus,stackedFooter?1:0);Grid.SetRow(saveHelp,stackedFooter?1:0);saveStatus.Margin=new(0,stackedFooter?4:0,12,0);ArrangeChangesCapsule();
        }
        refreshSettingsLayout=Responsive;
        UI.LocalizedName(previewExpander,"Settings live preview");UI.LocalizedName(scroll,"Settings form viewport");UI.LocalizedName(rail,"Settings preview rail");
        SizeChanged+=(_,_)=>Responsive();workspace.SizeChanged+=(_,_)=>Responsive();Loaded+=(_,_)=>{Responsive();Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,new Action(()=>{if(settingsSearch!=null){settingsSearch.Focus();Keyboard.Focus(settingsSearch);}}));};
        page.HorizontalAlignment=HorizontalAlignment.Left;
        Grid.SetRow(footer,1);main.Children.Add(footer);Content=SettingsFrame(root);InitializePreviewMotion(previewColumn);InitializeAmbientPreview();
        app.SettingsChanged+=SettingsApplied;app.Updated+=UpdateFrameStatus;
        bool closeApproved=false,closePrompt=false;
        Closing+=async(_,e)=>
        {
            if(closeApproved)return;
            if(closePrompt){e.Cancel=true;return;}
            if(!app.DiagnosticMode&&draftPending&&settingsDraft.IsDirty&&
                MessageBox.Show(this,Localization.Text("Discard unapplied settings changes?"),Title,MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)
            {e.Cancel=true;return;}
            if(aiSettings?.HasProviderDraft!=true)return;
            e.Cancel=true;closePrompt=true;
            try{if(await aiSettings.ConfirmProviderChanges()){closeApproved=true;_ =Dispatcher.BeginInvoke(()=>{if(IsLoaded)Close();});}}
            finally{closePrompt=false;}
        };
        Closed+=(_,_)=>{app.CancelNativeRunDialogPreview();app.WindowBorders?.ClosePreview();ClearStartAppearanceDraft();aiSettings?.ClearSecrets();closePrecisePreview?.Invoke();app.SettingsChanged-=SettingsApplied;app.Updated-=UpdateFrameStatus;};InitializeHomeStatuses();Navigate("Home");RefreshPreview();
    }
    private void CommitSettings()
    {
        if(!draftPending)return;
        if(!app.ConfirmExplorerReplacement(this, Draft.ExplorerReplacementEnabled)) return;
        try
        {
            if(!PrepareStartAppearanceDraft())return;
            applyingSettings=true;
            if(!app.ApplySettingsDraft(settingsDraft)){SetSaveFeedback(app.SettingsApplyError,true);return;}
            draftPending=false;ClearStartAppearanceDraft();
            UpdateDraftActions();
            string summary=CaptureSavedSettings();
            Navigate(current);
            SetSaveFeedback(summary);
        }
        catch(Exception ex){SetSaveFeedback("Could not save changes. Choose Retry save.",true);app.Store.Log(ex);}
        finally{applyingSettings=false;}
    }
    private void DiscardSettingsDraft()
    {
        app.CancelNativeRunDialogPreview();
        app.WindowBorders?.ClosePreview();
        settingsDraft.ResetFrom(app.Settings);ClearStartAppearanceDraft();
        draftPending=false;
        UpdateDraftActions();
        Navigate(current);
        SetSaveFeedback("Draft discarded.");
    }
    private void UpdateDraftActions()
    {
        applyDraft.IsEnabled=draftPending;
        discardDraft.IsEnabled=draftPending;
        UpdateChangesPill();
    }
    private void SetSaveFeedback(string text,bool error=false)
    {
        saveMessage=text!="No unapplied changes";saveFailed=error;
        saveIndicator.Fill=Accessibility.HighContrast?SystemColors.WindowTextBrush:error?UI.Brush("#F0B8B2"):SettingsTheme.NeutralAccent;
        retrySave.Visibility=error && current!="AI"?Visibility.Visible:Visibility.Collapsed;
        status.Foreground=Accessibility.HighContrast?SystemColors.WindowTextBrush:error?UI.Brush(MayFinderAppearance.Light?"#9A2420":"#F0B8B2"):MayFinderAppearance.Ink;
        UpdateSaveMessage();
        Accessibility.Announce(status,Localization.Text(text));status.ToolTip=Localization.Text(text);
    }
    private string CaptureSavedSettings()
    {
        // Undo, feedback and the next baseline describe the same committed snapshot.
        var after=System.Text.Json.JsonSerializer.SerializeToElement(app.Settings);
        CaptureSettingsUndo(savedSettings,after);
        string summary=SettingsChangeFeedback.Describe(savedSettings,after);
        savedSettings=after;
        return summary;
    }
    private void Save()
    {
        RefreshSettingsContentScale();
        CaptureDisplayDraftEdits();
        if(current=="Layout")RefreshModeMenu();
        RequestAppearancePreview();
        RequestAmbiencePreview();
        RequestGeometryPreview();
        previewRevision++;
        InvalidateExamples(System.Windows.Input.Keyboard.FocusedElement as DependencyObject??System.Windows.Input.Mouse.DirectlyOver as DependencyObject);
        RefreshPreview();
        RefreshSelectedSetting();
        RequestDesktopOverviewRefresh();
        ShortcutDraftChanged?.Invoke();
        if(!settingsDraft.IsDirty)
        {
            draftPending=false;
            UpdateDraftActions();
            SetSaveFeedback("No unapplied changes");
            return;
        }
        if(draftPending){UpdateChangesPill();return;}
        draftPending=true;
        UpdateDraftActions();
        saveIndicator.Fill=SettingsTheme.Quiet;
        Accessibility.Announce(status,Localization.Text("Unapplied changes"));
    }
    private void SettingsApplied()
    {
        ApplyMaterial();
        SettingsTheme.UpdateChromeResources(Resources,app.Settings);
        SettingsTheme.UpdateChromeResources(settingsMainChrome,app.Settings);
        ApplyWindowTransparency();
        if(applyingSettings)return;
        if(!draftPending)
        {
            settingsDraft.ResetFrom(app.Settings);
            savedSettings=System.Text.Json.JsonSerializer.SerializeToElement(app.Settings);
            Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>
            {
                if(IsLoaded&&!draftPending)Navigate(current);
            });
        }
        previewRevision++;InvalidateExamples(null);RefreshPreview();RefreshSelectedSetting();
    }
    private void InvalidateExamples(DependencyObject? source)
    {
        for(var node=source;node!=null;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))
            if(node is Border {Tag:string title}){var example=settingExamples.FirstOrDefault(e=>e.Section==title);if(example!=null){example.InvalidateVisual();return;}}
        foreach(var example in settingExamples)example.InvalidateVisual();
    }
    private readonly Expander previewExpander;
    private void RefreshPreview()
    {
        pinnedAmbientScene?.InvalidateVisual();
        RefreshAmbientPreview();
        if(previewExpander is not {IsExpanded:true,IsVisible:true}){SyncPreviewRendering();return;}
        int key=HashCode.Combine(HashCode.Combine(current,previewMode,previewContent,previewRevision),app.Media.Title,app.Media.Artist,app.Media.Playing,app.Media.Artwork,app.Audio.Volume,app.Audio.Muted);
        if(previewBuildKey!=key){previewBuildKey=key;RenderSettingsPreview();}SyncPreviewRendering();
    }
    private void Navigate(string name)
    {
        RefreshSettingsContentScale();
        CloseSettingsNavigationOverlay();ClosePresets();
        Accessibility.Announce(status,Localization.Text(draftPending?"Unapplied changes":"No unapplied changes"));status.ToolTip=name=="AI"?Localization.Text("Connection fields use Save provider. Voice and wake word changes use their Save buttons."):null;previewHelp.Text=Localization.Text("The preview uses your draft settings.");
        bool same=name==current && page.Children.Count>0;previewDefaultPending|=!same;revealAllSettings=revealAllNext || DetailedCategories.Contains(name) || same && revealAllSettings;revealAllNext=false;double offset=settingsScroll.VerticalOffset;int revision=++navigationRevision;
        // Only a same-category rebuild restores the old controls. On a category
        // switch, walking the page about to be detached cannot affect the result.
        var expanded=same?SettingTree(page).OfType<Expander>().Where(e=>e.IsExpanded).Select(SettingDisclosureKey).ToHashSet():null;
        string focused=same && System.Windows.Input.Keyboard.FocusedElement is DependencyObject oldFocus?UI.Identity(oldFocus):"";
        string? desktopPreview=same?desktopPreviewKey:null;
        dockTabs=[];selectDockTab=null;wallpaperDisplayPicker=null;
        ClearWorkspaceTiles();
        if(!same)illustratedPreviewId=null;
        if(UsesDesktopPreviewRail(current))CloseSettingInspector();
        desktopPreviewKey=null;
        if(current is "Appearance" or IslandPetCategory or SettingsWindowAppearanceCategory)ClearAppearancePreview();
        if(current=="Ambience")ClearAmbiencePreview();
        if(UsesGeometryPage(current))ClearGeometryPreview();
        illustratedPreview=null;
        revealWidgetBuilderTarget=null;
        previewRevision++;settingExamples.Clear();HidePinnedAmbientPreview();current=name;homeHeroPaint=null;RememberPage(name);categoryHeading.Text=SpacedTitle(CategoryTitle(SidebarPlace(name)));AutomationProperties.SetName(categoryHeading,CategoryTitle(SidebarPlace(name)));categoryDescription.Text=Localization.Text(SidebarGroupLabel(name)??Category(name).Group);ShowPagePlace(name);previewFocus.Text=Localization.Text(CategoryTitle(name))+Localization.Text(" — ")+Localization.Text("Overview");previewContent="Music";previewMode="Closed";if(name=="Launch"){previewContent="Launch";previewMode="Panel";}if(name=="Content"){previewContent="Navigation";previewMode="Panel";}if(name=="Controls"){previewContent="Music";previewMode="Hover";}if(name=="System"){previewContent="System";previewMode="Panel";}if(name=="Audio"){previewContent="Music";previewMode="Panel";}if(name=="AI"){previewContent="AI";previewMode="Panel";}if(name=="Application"){previewContent="Startup";previewMode="Panel";}if(!same)settingsScroll.ScrollToTop();page.Children.Clear();
        AutomationProperties.SetHelpText(categoryHeading,Localization.Text(Category(name).Description));
        StyleNavigationSelection(name);
        switch(SettingsRoot(name))
        {
            case "Home":SettingsHome();break;
            case "Application":General();break;
            case "Updates":MayBiUpdatesPage();break;
            case WindowsIntegrationCategory:WindowsIntegrationSettings();break;
            case "Notifications":NotificationCards();break;
            case "Weather":WeatherSettingsPage();break;
            case "Appearance":AppearancePage();break;
            case IslandPetCategory:PetPage();break;
            case SettingsWindowAppearanceCategory:SettingsWindowAppearancePage();break;
            case "Ambience":AmbiencePage();break;
            case "Motion":MotionSettingsNative();break;
            case "Layout":LayoutSettingsNative();break;
            case "Content":ContentSettings();break;
            case "ModeFeatures":ModeFeaturesSettings();break;
            case "WidgetBuilder":WidgetBuilderSettings();break;
            case "OrganizationTools":OrganizationFeaturesSettings();break;
            case "MayFinder":MayFinderSettings();break;
            case "MayDock":MayDockSettingsPage();break;
            case "MayStage":MayStageSettingsPage();break;
            case "CaptureTools":CaptureToolsSettings();break;
            case "DesktopTools":DesktopToolsSettings();break;
            case "SmartWarnings":SmartWarningsSettings();break;
            case "ActivityCapsules":ActivityCapsulesSettings();break;
            case "Performance":PerformanceCards();break;
            case "Wallpapers":WallpapersSettings();break;
            case "Colors":ColorsSettings();break;
            case "Effects":EffectsSettings();break;
            case "Cursors":CursorsSettings();break;
            case "Sounds":SoundsSettings();break;
            case "FrameGlow":FrameGlowSettings();break;
            case "Sandbox":SandboxSettings();break;
            case "StartMenu":StartMenuSettings();break;
            case StartPetCategory:StartPetSettings();break;
            case StartMenuAppearanceCategory:StartMenuAppearanceSettings();break;
            case "Launch":LaunchSettings();break;
            case "Controls" when name=="Controls":ControlsPage();break;
            case "Controls":Interactions();break;
            case "Audio":AudioSettings();break;
            case "System":SystemSettings();break;
            case "AI":AiSettings();break;
        }
        if(name==IslandPetCategory)
        {
            // Cards of its own around the fitting room; nothing is regrouped.
            sectionIndexHost.Child=null;sectionIndexHost.Visibility=Visibility.Collapsed;
            AttachPrecisePreviews([]);
        }
        else if(name is "Controls" or "StartMenu" or StartMenuAppearanceCategory)
        {
            // Cards of its own: nothing here is regrouped. Gestures have no preview; Start shows its rows on one menu.
            if(page.Children.OfType<Border>().Any(section=>section.Tag is string))
                page.Children.Add(CompactReset(()=>ResetPreferences(current),name==StartMenuAppearanceCategory?"StartBackgroundReset":"category-reset"));
            sectionIndexHost.Child=null;sectionIndexHost.Visibility=Visibility.Collapsed;
            AttachPrecisePreviews([]);
        }
        else if(name!="Updates" && !UsesIllustratedSettings(name))
        {
            FilterSettingsCategory(name);
            if(PreferenceReset.Categories.TryGetValue(current,out var resetKeys) && resetKeys.Length>0)
                page.Children.Add(CompactReset(()=>ResetPreferences(current),"category-reset"));
            ApplyEssentialsFilter();
            OrganizeSettings();
        }
        else
        {
            sectionIndexHost.Child=null;
            sectionIndexHost.Visibility=Visibility.Collapsed;
            AttachPrecisePreviews([]);
        }
        ArrangeWorkspaceTiles();
        RefreshSettingsDetailSwitch();
        if(same)
        {
            restoringAppearanceDisclosures=UsesContextRail(name);
            try{foreach(var group in SettingTree(page).OfType<Expander>())group.IsExpanded=expanded!.Contains(SettingDisclosureKey(group));}
            finally{restoringAppearanceDisclosures=false;}
            page.UpdateLayout();
            settingsScroll.ScrollToVerticalOffset(offset);
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>
            {
                if(revision!=navigationRevision)return;
                if(focused.Length>0)SettingTree(page).OfType<Control>().FirstOrDefault(c=>UI.Identity(c)==focused && c.IsVisible)?.Focus();
                settingsScroll.ScrollToVerticalOffset(offset);
            });
        }
        refreshSettingsLayout?.Invoke();
        if(UsesDesktopPreviewRail(name)&&name!="WidgetBuilder")
        {
            if(desktopPreview!=null&&desktopPreviewRows.TryGetValue(desktopPreview,out var restorePreview))restorePreview();
            // A page opens on its overview; a rebuild of the same page keeps the row the person was on.
            else if(!same||!UsesIllustratedSettings(name))RestoreWorkspaceOverview();
        }
        MayFinderAppearance.Apply(page);SettingsTheme.UseNeutralControls(page.Resources);
        ShowFeatureSwitch();
        ApplySettingsReadingMaterials();
        RefreshPreview();
    }
    private Border Section(string title,params UIElement[] children)
    {
        var content=new StackPanel();var label=UI.Caption(FriendlySection(title),15);label.FontFamily=SettingsTheme.Display;label.FontWeight=FontWeights.Bold;label.Foreground=SettingsTheme.Bone;label.Margin=new(0,0,0,12);content.Children.Add(label);
        // The dedicated preview rail already shows visual changes; avoid duplicate preview drawers.
        var details=new StackPanel();
        foreach(var child in children)
        {
            if(child is Button action){action.HorizontalAlignment=HorizontalAlignment.Left;action.Margin=new(0,8,0,0);}
            if(child is FrameworkElement element && element.Parent is Panel old)old.Children.Remove(child);else if(child is FrameworkElement owned && owned.Parent is Expander expander)expander.Content=null;
            if(child is TextBlock paragraph && paragraph.Text.Length>220 && title!="Clipboard history")details.Children.Add(child);else content.Children.Add(child);
        }
        if(details.Children.Count>0)content.Children.Add(new Expander{Header=Localization.Text("More details")+Localization.Text(" · ")+Localization.Text(FriendlySection(title)),Content=details,Foreground=UI.Muted,IsExpanded=false,FontSize=11,Margin=new(0,10,0,0)});
        return new Border{Tag=title,Background=Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.Card,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1),CornerRadius=new(14),Padding=new(16,14,16,12),Margin=new(0,0,0,14),Child=content};
    }
    private static Expander Advanced(string title,UIElement content)
    {
        if(content is FrameworkElement element && element.Parent is Expander previous)previous.Content=null;
        return new(){Header=Localization.Text("Advanced")+" · "+Localization.Text(title),Content=content,Foreground=Brushes.White,Margin=new(0,8,0,0)};
    }
    private const double SliderRowWidth=340;
    private void AddSlider(StackPanel target,string label,double value,double min,double max,Action<double> change,string unit="",double step=1)
    {
        // Name and help on the left, a thin line and a field with the exact value on the right.
        string help=SettingDescription(label);
        var (track,slider,number)=TrackField(label,value,min,max,unit,step);
        slider.Help=help;track.Width=SliderRowWidth;
        // The row keeps its colored icon like every other row on the page.
        target.Children.Add(RowLayout(RowHeading(RowBadge(label),RowTitle(label),help),track));
        UI.LocalizedName(slider,label);slider.ValueChanged+=(_,_)=>{if(!number.IsKeyboardFocusWithin)number.Text=NumberText(slider.Value);change(slider.Value);ConfigurePreviewForSetting(label);if(label is "Panel width" or "Maximum panel height" or "Content inset" or "Content size" or "Section spacing")previewMode="Panel";else if(label.StartsWith("Preview"))previewMode="Hover";else if(label.StartsWith("Closed") || label=="Corner radius")previewMode="Closed";Save();};
        WireSettingPreview(slider,label);WireSettingPreview(number,label);
        void Commit(){if(double.TryParse(number.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double n) && double.IsFinite(n))slider.Value=Math.Clamp(Math.Round(n/step)*step,min,max);else Accessibility.Announce(status,Localization.Format("Enter a number from {0} to {1} {2}.",min.ToString("0.##"),max.ToString("0.##"),unit));number.Text=NumberText(slider.Value);}
        number.LostKeyboardFocus+=(_,_)=>Commit();number.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){Commit();e.Handled=true;}};
    }
    private CheckBox Check(string name,bool value,Action<bool> change)
    {
        // The switch itself shows On/Off; the label stays a plain name so rows scan quickly.
        var label=new StackPanel{VerticalAlignment=VerticalAlignment.Center};label.Children.Add(RowTitle(name));
        string help=SettingDescription(name);if(help.Length>0){var description=UI.Caption(help,12,SettingsTheme.Quiet);description.Margin=new(0,3,0,0);label.Children.Add(description);}
        var check=new CheckBox{Content=label,IsChecked=value,Foreground=MayFinderAppearance.Ink};UI.LocalizedName(check,name);check.ToolTip=help.Length>0?Localization.Text(help):null;
        check.SetValue(RowNameProperty,name);
        WireSettingPreview(check,name);
        void ApplyValue(object sender,RoutedEventArgs args)
        {
            change(check.IsChecked==true);
            ConfigurePreviewForSetting(name);
            Save();
        }
        check.Checked+=ApplyValue;
        check.Unchecked+=ApplyValue;
        return check;
    }
    private void Appearance()
    {
        var s=Draft;
        ThemeControls();
        void Preset(string name){s.Preset=name;s.Top=name=="Mac"?0:Math.Max(8,s.Top);Save();Navigate(current);}
        page.Children.Add(Section("Shape",ShapeChoices(Preset)));
        MaterialControls();var colors=new StackPanel();IslandColorControls(colors);ColorControl(colors,"Accent color",ThemePalette.Hex(ThemeSurface.Island, s),v=>ThemePalette.SetLegacyAccent(s, v),new[]{"#FFFFFF","#E3D2AF","#A8C6F2","#B7D6BC"});AddSlider(colors,"Opacity",s.Opacity*100,65,100,v=>s.Opacity=v/100,"%",1);page.Children.Add(Section("Color & material",colors,Check("Black glass",s.GlassStyle,v=>s.GlassStyle=v),Check("Color from album artwork",s.AlbumAccent,v=>s.AlbumAccent=v),LazyToolSettings("tools-contrast")));
        ControlColorSettings();
        var material=new StackPanel();AddSlider(material,"Glass intensity",s.GlassStrength*100,0,100,v=>s.GlassStrength=v/100,"%");page.Children.Add(Section("Surface",material));
        page.Children.Add(Section("Text and navigation",UI.Caption("Dots keep your panels easy to reach. Hover over a dot to see its name.",11,UI.Muted)));
        page.Children.Add(Section("Typography",Check("Bold media titles",s.BoldMediaTitle,v=>s.BoldMediaTitle=v),Check("Bold panel and tool headings",s.BoldHeadings,v=>s.BoldHeadings=v),UI.Caption("Use stronger titles without changing body text, timestamps or counters. Each option is independent; the adjacent preview shows both weights.",11,UI.Muted)));
        var motion=new StackPanel();AddSlider(motion,"Animation duration",s.AnimationMs,0,600,v=>s.AnimationMs=v," ms",10);
        motion.Children.Add(PremiumChoice("Interaction feedback",s.InteractionMotion,new[]{"Off","Subtle","Expressive"},v=>s.InteractionMotion=v));
        motion.Children.Add(Check("Live activity · audio, progress & focus breathing",s.LiveActivity,v=>s.LiveActivity=v));
        motion.Children.Add(Check("Reduce motion",s.ReduceMotion,v=>s.ReduceMotion=v));page.Children.Add(Section("Motion",motion));
        // Keep saved profile IDs compatible while showing English labels.
        var profiles=new[]{("Auto (recommended)","Auto"),("Save power","Hemat"),("Smoother motion","Maksimal")};
        var performance=new ComboBox{ItemTemplate=Localization.OptionTemplate};foreach(var profile in profiles)performance.Items.Add(profile.Item1);performance.SelectedIndex=Math.Max(0,Array.FindIndex(profiles,p=>p.Item2==s.Performance));UI.LocalizedName(performance,"Performance profile");performance.SelectionChanged+=(_,_)=>{if(performance.SelectedIndex>=0){s.Performance=profiles[performance.SelectedIndex].Item2;Save();}};
        performance.ToolTip=Localization.Text("Auto follows your display. Save power reduces update frequency; Smoother motion allows more frequent frames.");
        UpdateFrameStatus();
        var statistics=Advanced("Render statistics",frameStatus);
        statistics.ToolTip=Localization.Text("Animations follow the Windows compositor. Actual FPS depends on your display and GPU load.");
        page.Children.Add(Section("Animation performance",performance,statistics));
    }
    private void UpdateFrameStatus(){if(!IsVisible || WindowState==WindowState.Minimized)return;if(frameStatus.IsVisible)Motion.Text(frameStatus,Localization.Text(FrameTelemetry.Status));if((app.CurrentUpdate&RuntimeChange.Settings)!=0)Motion.Text(brightnessState,Localization.Text(app.BrightnessStatus));if((app.CurrentUpdate&(RuntimeChange.Media|RuntimeChange.Audio))!=0)RefreshLivePreviewData();if(IsVisible && WindowState!=WindowState.Minimized && (app.CurrentUpdate&(RuntimeChange.Clock|RuntimeChange.Audio|RuntimeChange.System|RuntimeChange.Countdown))!=0)foreach(var frame in previewFrames)frame(previewClock.Elapsed.TotalSeconds);SyncPreviewRendering();}
    private void Interactions()
    {
        var s=Draft;
        FloatingVisibilitySettings();
        HoverControls();InteractionFeatureControls();
        ComboBox Choice(string label,string[] labels,string[] values,string currentValue,Action<string> changed)
        {var box=new ComboBox{ItemTemplate=Localization.OptionTemplate};foreach(var item in labels)box.Items.Add(item);box.SelectedIndex=Math.Max(0,Array.IndexOf(values,currentValue));UI.Named(box,label);box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex>=0){changed(values[box.SelectedIndex]);Save();}};return box;}
        page.Children.Add(Section("Automatic activity",Check("Preview new tracks & sessions ending soon",s.SmartActivities,v=>s.SmartActivities=v),Check("Automatic browser media previews",s.BrowserMediaPreviews,v=>s.BrowserMediaPreviews=v),UI.Caption("Turn off to suppress automatic browser previews, including YouTube hover playback. Unknown Windows media identities are also suppressed. Manual island hover and playback controls still work.",11,UI.Muted),UI.Caption("Brief previews appear without taking focus or replacing an open panel.",12,UI.Muted)));
        var wheelStep=new StackPanel();AddSlider(wheelStep,"Volume step",s.VolumeStep,1,10,v=>s.VolumeStep=(int)v,"%");
        page.Children.Add(Section("Notch gestures",UI.Caption("Mouse wheel",12,UI.Muted),Choice("Wheel action",new[]{"Volume","Switch tabs","Off"},new[]{"volume","pages","none"},s.WheelAction,v=>s.WheelAction=v),UI.Caption("Middle click",12,UI.Muted),Choice("Middle-click action",new[]{"Play / pause","Mute microphone","Off"},new[]{"toggle","microphone","none"},s.MiddleAction,v=>s.MiddleAction=v),wheelStep));
        var modifier=Choice("Hotkey modifiers",new[]{"Ctrl+Alt","Ctrl+Shift","Alt+Shift"},new[]{"Ctrl+Alt","Ctrl+Shift","Alt+Shift"},s.HotkeyModifiers,v=>s.HotkeyModifiers=v);var keys=Enumerable.Range('A',26).Select(c=>((char)c).ToString()).ToArray();
        UpdateFrameStatus();page.Children.Add(Section("Global hotkey",Check("Enable open / close hotkey",s.HotkeyEnabled,v=>s.HotkeyEnabled=v),modifier,Choice("Hotkey key",keys,keys,s.HotkeyKey,v=>s.HotkeyKey=v),ShortcutPreview("Panel"),UI.Caption("Default: Ctrl+Alt+I. Use Ctrl+K for commands, Ctrl+Tab to switch tabs, and Esc to go back or close. Choose another hotkey if an app already uses it.",12,UI.Muted)));
        VisibilityControls();

    }
    private void ContentSettings()
    {
        var s=Draft;FeatureResourceSettings();var widgets=new StackPanel();
        widgets.Children.Add(Check("Show Status tab",s.StatusTabEnabled,v=>s.StatusTabEnabled=v));
        widgets.Children.Add(UI.Caption("Drag the grip to arrange your widgets. Switch any widget on or off.",11,UI.Muted));
        widgets.Children.Add(WidgetOrder(s.Widgets,"widgets",RefreshFeatureUsage));
        widgets.Children.Add(UI.Caption("Each tool has its own panel above. Enable and reorder Notes, Tasks, Shelf, Clipboard, Calendar, Keep awake and Clean links alongside your other widgets. Saved content is preserved.",11,UI.Muted));
        page.Children.Add(Section("Enabled widgets & order",widgets));
        page.Children.Add(Section("Quick access tiles",UI.Caption("Choose the tiles on Quick access. Drag the grip or press Alt+↑ / Alt+↓ to reorder. Turn every tile off to leave this page empty.",11,UI.Muted),LazyToolSettings("tools-context"),WidgetOrder(s.QuickAccessTiles,"quick-access")));
        page.Children.Add(Section("Function icons",FunctionIconEditor()));
        var focus=new StackPanel();AddSlider(focus,"Focus duration",s.FocusMinutes,1,240,v=>s.FocusMinutes=(int)v," min");AddSlider(focus,"Break duration",s.BreakMinutes,1,120,v=>s.BreakMinutes=(int)v," min");
        focus.Children.Add(UI.Caption("New durations apply to the next session.",11,UI.Muted));focus.Children.Add(FocusDimSettings());page.Children.Add(Section("Focus sessions",focus));
        var stopwatchPreview=UI.CaptionButton("Preview stopwatch",()=>
        {
            if(desktopPreviewRows.TryGetValue("Preview stopwatch",out var show))show();
        });
        // v3 row: the stopwatch shows in the wide preview above, so the page keeps one row with its button.
        stopwatchPreview.VerticalAlignment=VerticalAlignment.Center;
        page.Children.Add(Section("Stopwatch",RowFrame(RowLayout(RowHeading(RowBadge("Stopwatch",()=>Icons.Create("timer",16,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White)),RowTitle("Stopwatch"),
            "The stopwatch counts time during sleep and keeps its session after restart. Enable its widget to open it from the island."),stopwatchPreview))));
        HoverPageSettings();
        var temporaryExample=UI.Text("",11,SettingsTheme.Quiet);
        void TemporaryExample()=>temporaryExample.Text=Localization.Format("{0}:00 of temporary copies → removed from MayBi",ProductivityService.TemporaryMinutes(s.ClipboardTemporaryMinutes))
            +(s.ClipboardTemporaryClearOnLock?"\n"+Localization.Text("Locking Windows ends the countdown immediately."):"");
        var temporaryDuration=new ComboBox{ItemsSource=new[]{5,10,30}.Select(n=>Localization.Format("{0} min",n)).ToArray(),
            SelectedIndex=Array.IndexOf(new[]{5,10,30},ProductivityService.TemporaryMinutes(s.ClipboardTemporaryMinutes))};
        UI.LocalizedName(temporaryDuration,"Temporary clipboard duration");
        temporaryDuration.SelectionChanged+=(_,_)=>{if(temporaryDuration.SelectedIndex<0)return;s.ClipboardTemporaryMinutes=new[]{5,10,30}[temporaryDuration.SelectedIndex];TemporaryExample();Save();};
        TemporaryExample();
        // A quiet example line under the switch, where row names start, not a boxed card (mockup v3-1).
        temporaryExample.FontSize=12;temporaryExample.TextWrapping=TextWrapping.Wrap;
        var temporaryCard=new Border{Child=temporaryExample,Margin=new(RowTextInset+2,6,0,4)};
        page.Children.Add(Section("Clipboard history",Check("Save text & image history locally",s.ClipboardHistory,v=>s.ClipboardHistory=v),UI.Caption("Capture starts when enabled. Turning it off clears saved history and images. Pause and pin items in Tools → Clipboard.",12,UI.Muted),
            temporaryDuration,Check("End temporary clipboard on Windows lock",s.ClipboardTemporaryClearOnLock,v=>{s.ClipboardTemporaryClearOnLock=v;TemporaryExample();}),temporaryCard,
            UI.Caption("Start temporary mode from Clipboard. Protected clipboard formats are skipped. When it ends, Windows clipboard is cleared only if it still holds the last temporary copy.",11,UI.Muted)));
    }
    private void Move<T>(System.Collections.Generic.List<T> list,int index,int delta)
    {int to=index+delta;if(to<0 || to>=list.Count)return;(list[index],list[to])=(list[to],list[index]);Save();Navigate(current);}
    private void LaunchSettings()
    {
        var s=Draft;
        page.Children.Add(Section("Launch display",StyleChoice("Launch appearance",s.LaunchStyle,v=>s.LaunchStyle=v)));
        var shortcuts=new StackPanel();shortcuts.Children.Add(UI.CaptionButton("Add installed app",()=>new AppPicker(this,shortcut=>
        {
            if(s.Shortcuts.Count>=40){Accessibility.Announce(status,Localization.Text("You can add up to 40 shortcuts."));return;}
            s.Shortcuts.Add(shortcut);Save();Navigate(current);
        }).ShowDialog()));
        for(int i=0;i<s.Shortcuts.Count;i++)
        {
            var index=i;var shortcut=s.Shortcuts[i];
            var up=UI.CaptionButton("↑",()=>Move(s.Shortcuts,index,-1));UI.LocalizedName(up,"Move up");var down=UI.CaptionButton("↓",()=>Move(s.Shortcuts,index,1));UI.LocalizedName(down,"Move down");var buttons=UI.Row(up,down,UI.CaptionButton("Remove",()=> {s.Shortcuts.RemoveAt(index);Save();Navigate(current);}));
            ((Button)buttons.Children[0]).IsEnabled=i>0;((Button)buttons.Children[1]).IsEnabled=i<s.Shortcuts.Count-1;
            // Template v3: each shortcut is a row: icon, its name and target, then move and remove on the right.
            buttons.VerticalAlignment=VerticalAlignment.Center;foreach(var action in buttons.Children.OfType<Button>())action.Margin=new(4,0,0,0);
            var title=RowTitle(shortcut.Name);title.Text=shortcut.Name;
            var heading=RowHeading(RowBadge("Shortcuts",()=>Icons.Create("link",16,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White)),title,"");
            var target=UI.Text(shortcut.Target,12,SettingsTheme.Quiet);target.TextWrapping=TextWrapping.NoWrap;target.TextTrimming=TextTrimming.CharacterEllipsis;target.Margin=new(0,3,0,0);
            ((Panel)heading.Children[1]).Children.Add(target);
            shortcuts.Children.Add(RowFrame(RowLayout(heading,buttons)));
        }
        var name=UI.Input("Shortcut name","","e.g. Browser");var targetInput=UI.Input("Shortcut destination","","Application path, folder, or https:// URL");
        name.Width=300;name.Margin=new(0);targetInput.Width=300;targetInput.Margin=new(0);
        shortcuts.Children.Add(RowFrame(RowLayout(RowHeading(RowBadge("Shortcut name",()=>Icons.Create("notes",16,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White)),RowTitle("Shortcut name"),""),name)));
        shortcuts.Children.Add(RowFrame(RowLayout(RowHeading(RowBadge("Application, folder, or URL",()=>Icons.Create("folder",16,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White)),RowTitle("Application, folder, or URL"),""),targetInput)));
        shortcuts.Children.Add(new WrapPanel{Margin=new(RowTextInset+2,8,0,4),Children={UI.CaptionButton("Choose file",()=> {var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Applications & files|*.*"};if(dialog.ShowDialog(this)==true){targetInput.Text=dialog.FileName;if(string.IsNullOrWhiteSpace(name.Text))name.Text=System.IO.Path.GetFileNameWithoutExtension(dialog.FileName);}}),UI.CaptionButton("Choose folder",()=> {var dialog=new Microsoft.Win32.OpenFolderDialog();if(dialog.ShowDialog(this)==true){targetInput.Text=dialog.FolderName;if(string.IsNullOrWhiteSpace(name.Text))name.Text=System.IO.Path.GetFileName(dialog.FolderName);}})}});
        shortcuts.Children.Add(UI.CaptionButton("Add shortcut",()=>
        {
            if(string.IsNullOrWhiteSpace(name.Text) || string.IsNullOrWhiteSpace(targetInput.Text)){Accessibility.Announce(status,Localization.Text("Enter a name and destination first."));return;}
            if(s.Shortcuts.Count>=40){Accessibility.Announce(status,Localization.Text("You can add up to 40 shortcuts."));return;}
            s.Shortcuts.Add(new(){Name=name.Text.Trim(),Target=targetInput.Text.Trim()});Save();Navigate(current);
        },true));page.Children.Add(Section("Shortcuts",shortcuts));
    }
    private void MediaAppearanceSettings()
    {
        var s=Draft;
        var mediaIcon=new ComboBox(){ItemTemplate=Localization.OptionTemplate};mediaIcon.Items.Add("Waveform");mediaIcon.Items.Add("Album artwork");mediaIcon.Items.Add("None");mediaIcon.SelectedIndex=s.ClosedMediaIcon=="None"?2:s.ClosedMediaIcon=="Artwork"?1:0;UI.LocalizedName(mediaIcon,"Closed media icon");mediaIcon.SelectionChanged+=(_,_)=>{s.ClosedMediaIcon=mediaIcon.SelectedIndex==2?"None":mediaIcon.SelectedIndex==1?"Artwork":"Waveform";previewMode="Closed";previewContent="Music";Save();};

        // v3 row: the four modes sit in one segmented track on the right; the note under the name follows the choice.
        var choices=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=4};
        string[] ids={"Waveform","Lyrics","Title","None"};string[] labels={"Waveform","Live lyrics","Song title","None"};
        string[] hints={"Follow the music","One line, in sync","Keep it simple","Show idle or your timer"};
        var buttons=new System.Collections.Generic.List<Button>();
        var modeHint=UI.Caption("",12,SettingsTheme.Quiet);modeHint.Margin=new(0,3,0,0);
        void RefreshChoices()
        {
            for(int i=0;i<buttons.Count;i++)
            {
                bool selected=s.ClosedMediaContent==ids[i];
                buttons[i].SetResourceReference(Control.BackgroundProperty,selected?"SettingsChoiceSelected":"SettingsChoiceSurface");
                if(buttons[i].Content is TextBlock label)label.Foreground=selected?SettingsTheme.Bone:SettingsTheme.Quiet;
                AutomationProperties.SetItemStatus(buttons[i],selected?Localization.Text("Selected"):"");
                if(selected)modeHint.Text=Localization.Text(hints[i]);
            }
        }
        for(int i=0;i<ids.Length;i++)
        {
            int index=i;
            var button=UI.CaptionButton(labels[i],()=>{s.ClosedMediaContent=ids[index];RefreshChoices();previewMode="Closed";previewContent="Music";Save();});
            var text=UI.Caption(labels[i],12.5,SettingsTheme.Quiet);text.TextTrimming=TextTrimming.CharacterEllipsis;
            button.Content=text;button.HorizontalContentAlignment=HorizontalAlignment.Center;button.Padding=new(12,5,12,6);button.Margin=new(0,0,2,0);
            button.MinHeight=30;button.BorderThickness=new(0);button.Tag=new CornerRadius(15);
            choices.Children.Add(button);buttons.Add(button);
        }
        RefreshChoices();UI.LocalizedName(choices,"Closed media content");
        var track=new Border{Child=choices,CornerRadius=new(18),Padding=new(3,2,1,2),BorderThickness=new(1),VerticalAlignment=VerticalAlignment.Center};
        track.SetResourceReference(Border.BackgroundProperty,"SettingsChoiceSurface");track.SetResourceReference(Border.BorderBrushProperty,"SettingsChoiceBorder");
        var modeHeading=RowHeading(RowBadge("Closed media content"),RowTitle("Closed island shows"),"");
        ((Panel)modeHeading.Children[1]).Children.Add(modeHint);
        var modeRow=RowFrame(RowLayout(modeHeading,track));
        page.Children.Add(Section("Closed media display",modeRow,UI.Caption("Live lyrics switches to a waveform when lyrics are unavailable or during marked instrumental breaks. Track details are sent to LRCLIB while visible. None shows idle or your timer without stopping music.",12,UI.Muted),UI.Caption("Media icon",12,UI.Muted),mediaIcon));
    }
    private void DisplaySettings()
    {
        var s=Draft;
        var mode=new ComboBox{ItemsSource=new[]{"Primary","Selected","Follow cursor"},SelectedIndex=s.DisplayMode=="Follow"?2:s.DisplayMode=="Selected"?1:0,ItemTemplate=Localization.OptionTemplate};UI.LocalizedName(mode,"Display mode");
        mode.SelectionChanged+=(_,_)=>{s.DisplayMode=mode.SelectedIndex==2?"Follow":mode.SelectedIndex==1?"Selected":"Primary";Save();};
        var monitors=new ComboBox{ItemTemplate=Localization.OptionTemplate};var screens=Forms.Screen.AllScreens;
        monitors.Items.Add("Primary display (automatic)");foreach(var screen in screens) monitors.Items.Add(screen.DeviceName+" · "+screen.Bounds.Width+" × "+screen.Bounds.Height);
        monitors.SelectedIndex=Array.FindIndex(screens,m=>m.DeviceName==s.Monitor)+1;UI.LocalizedName(monitors,"Island display");
        monitors.SelectionChanged+=(_,_)=> {s.Monitor=monitors.SelectedIndex>0?screens[monitors.SelectedIndex-1].DeviceName:"";s.DisplayMode=monitors.SelectedIndex>0?"Selected":"Primary";mode.SelectedIndex=s.DisplayMode=="Selected"?1:0;Save();};
        var follow=new StackPanel();follow.Children.Add(Check("Slide smoothly between monitors",s.FollowMonitorAnimation,v=>s.FollowMonitorAnimation=v));AddSlider(follow,"Monitor slide duration",s.FollowMonitorDuration,180,700,v=>s.FollowMonitorDuration=v,"ms",10);
        page.Children.Add(Section("Display",mode,monitors,follow,UI.Text(s.Monitor.Length>0 && !screens.Any(screen=>screen.DeviceName==s.Monitor)?Localization.Text("Saved display unavailable: ")+s.Monitor+Localization.Text(" · using Primary fallback"):Localization.Text("Selected display is saved; cursor moves never rewrite this preference."),11,UI.Muted),UI.Caption("Primary uses the main display. Selected uses the display below, falling back to Primary if disconnected. Follow cursor slides after 250 ms on another display; it waits during interaction and manual hide. Detached previews stay where placed. Example: move to a second display, pause, then continue working.",11,UI.Muted)));
    }
}
