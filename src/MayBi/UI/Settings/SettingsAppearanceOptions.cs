using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

namespace MayBi;

// Decoration only: values, ordering, selection handlers and the native ComboBox
// keyboard/popup remain owned by the existing setting. IDs never use translations.
internal static class AppearanceOptions
{
    internal static void Decorate(ComboBox combo,string settingId,Settings? draft=null,
        IReadOnlyList<string>? optionIds=null,Func<object,string>? caption=null)
    {
        var id=Canonical(settingId);
        var identity=new OptionConverter(combo,id,draft,optionIds,caption);
        var row=new FrameworkElementFactory(typeof(DockPanel),"OptionRow");
        row.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        var art=new FrameworkElementFactory(typeof(AppearanceOptionThumbnail), "PreviewArtwork");
        art.SetValue(DockPanel.DockProperty,Dock.Left);
        art.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,10,0));
        if(id is "character" or "mood")art.SetValue(FrameworkElement.WidthProperty,46d);
        art.SetBinding(AppearanceOptionThumbnail.OptionProperty,new Binding{Converter=identity});
        row.AppendChild(art);
        var text=new FrameworkElementFactory(typeof(TextBlock),"OptionCaption");
        text.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        text.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
        text.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);
        text.SetValue(FrameworkElement.MaxWidthProperty,210d);
        text.SetBinding(TextBlock.TextProperty,new Binding{Converter=identity,ConverterParameter="caption"});
        row.AppendChild(text);
        var template=new DataTemplate{VisualTree=row};
        var closedSelection=new DataTrigger
        {
            Binding=new Binding
            {
                RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(ComboBoxItem),1),
                FallbackValue=null
            },Value=null
        };
        closedSelection.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Collapsed,"PreviewArtwork"));
        if(id is not ("style" or "palette"))
        {
            closedSelection.Setters.Add(new Setter(TextBlock.TextWrappingProperty,TextWrapping.NoWrap,"OptionCaption"));
            closedSelection.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis,"OptionCaption"));
        }
        closedSelection.Setters.Add(new Setter(TextBlock.FontWeightProperty,FontWeights.Normal,"OptionCaption"));
        template.Triggers.Add(closedSelection);
        combo.ItemTemplate=template;
        foreach(var item in combo.Items.OfType<ComboBoxItem>())item.ContentTemplate=template;
        var basedOn=combo.ItemContainerStyle??SettingsChoiceMenu.ItemStyle;
        var style=new Style(typeof(ComboBoxItem),basedOn);
        style.Setters.Add(new Setter(AutomationProperties.AutomationIdProperty,new Binding{Converter=identity,ConverterParameter="automation"}));
        style.Setters.Add(new Setter(AutomationProperties.NameProperty,new Binding{Converter=identity,ConverterParameter="caption"}));
        combo.ItemContainerStyle=style;
        combo.MaxDropDownHeight=340;
        combo.DropDownOpened+=(_,_)=>Refresh(combo);
    }

    internal static void Refresh(ComboBox combo)
    {
        static void Visit(DependencyObject node)
        {
            if(node is AppearanceOptionThumbnail art)art.InvalidateVisual();
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)Visit(VisualTreeHelper.GetChild(node,i));
        }
        Visit(combo);
        if(combo.Template?.FindName("PART_Popup",combo) is Popup {Child: {} child})Visit(child);
    }

    private static string Canonical(string id)=>id switch
    {"theme"=>"style","glassPalette"=>"palette","islandShape"=>"shape","settingsMaterial"=>"material","appearancePack"=>"pack","petCharacter"=>"character","petMood"=>"mood","navigationStyle"=>"panelDots","timerAppearance"=>"timerLook",_=>id};
    private static string[] Ids(string id)=>id switch
    {
        "style"=>["Glass","Dark","Light","System"],"palette"=>["Neutral","Original","Warm","Custom","Wallpaper"],
        "shape"=>["Mac","iPhone"],"contrast"=>["Off","Auto","Strong","Manual"],
        "material"=>SettingsBackdrop.Choices,"character"=>PetCharacters.Ids,"mood"=>["Calm","Happy"],
        "panelDots"=>["Dots","Bars","Icons","IconsLabels"],"timerLook"=>["Auto","Liquid","Spring","Quiet"],_=>[]
    };
    internal sealed record Option(string SettingId,string ValueId,object Value,Settings? Draft,int Position);
    private sealed class OptionConverter(ComboBox combo,string id,Settings? draft,IReadOnlyList<string>? ids,Func<object,string>? caption):IValueConverter
    {
        public object Convert(object value,Type type,object parameter,CultureInfo culture)
        {
            object? raw=value is ComboBoxItem item?item.Content:value;
            // Template teardown can temporarily clear or disconnect the content presenter.
            if(raw==null||ReferenceEquals(raw,DependencyProperty.UnsetValue)||ReferenceEquals(raw,BindingOperations.DisconnectedSource))
                return DependencyProperty.UnsetValue;
            if(parameter as string=="caption")
                return caption?.Invoke(raw)??(raw is AppearancePack pack?pack.Name:Localization.Text(raw.ToString()??""));
            int index=combo.Items.IndexOf(value);
            var container=value as ComboBoxItem??combo.Items.OfType<ComboBoxItem>().FirstOrDefault(item=>Equals(item.Content,raw));
            if(index<0&&container!=null)index=combo.Items.IndexOf(container);
            var keys=ids??Ids(id);
            string key=index>=0&&index<keys.Count?keys[index]:container?.Tag is {} tag?tag.ToString()??"":raw is AppearancePack p?p.Id:"option-"+index.ToString(CultureInfo.InvariantCulture);
            if(parameter as string=="automation")
            {
                var modelId=id.StartsWith("ambient-",StringComparison.Ordinal)?id[8..]:id.StartsWith("geometry-",StringComparison.Ordinal)?id[9..]:id;
                return "AppearanceOption."+modelId+"."+key;
            }
            return new Option(id,key,raw,draft,index);
        }
        public object ConvertBack(object value,Type type,object parameter,CultureInfo culture)=>Binding.DoNothing;
    }
}

// Draw the component that changes at menu scale, with static character portraits.
internal sealed class AppearanceOptionThumbnail:FrameworkElement
{
    private AssistantOrb? petPortrait;
    internal static readonly DependencyProperty OptionProperty=DependencyProperty.Register(nameof(Option),typeof(AppearanceOptions.Option),typeof(AppearanceOptionThumbnail),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender));
    internal AppearanceOptions.Option? Option {get=>(AppearanceOptions.Option?)GetValue(OptionProperty);set=>SetValue(OptionProperty,value);}
    public AppearanceOptionThumbnail(){Width=64;Height=38;IsHitTestVisible=false;Focusable=false;RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);}
    private static SolidColorBrush Paint(string color)=>UI.Brush(color);
    private static Pen Line(string color,double width=1)=>new(Paint(color),width);
    private static void Box(DrawingContext dc,string color,double x,double y,double w,double h,double radius=3,string? rim=null)
        =>dc.DrawRoundedRectangle(Paint(color),rim==null?null:Line(rim,.7),new Rect(x,y,w,h),radius,radius);
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);if(Option is not {} option)return;
        if(option.SettingId=="shape")
        {
            Monitor(dc,option.ValueId=="Mac"?"notch":"capsule");
            return;
        }
        if(option.SettingId=="character")
        {
            PetPortrait(dc,option);
            return;
        }
        if(option.SettingId=="mood")
        {
            PetExpression(dc,option.ValueId);
            return;
        }
        dc.PushClip(new RectangleGeometry(new Rect(0,0,64,38),6,6));
        dc.DrawRectangle(new LinearGradientBrush(Paint("#555352").Color,Paint("#29282A").Color,120),null,new Rect(0,0,64,38));
        switch(option.SettingId)
        {
            case "style":
                if(option.ValueId=="System"){ThemeMenu(dc,"Light",3,8,27,22);ThemeMenu(dc,"Dark",34,8,27,22);}
                else ThemeMenu(dc,option.ValueId,8,4,48,30);
                break;
            case "palette":
                string palette=Palette(option.ValueId,option.Draft?.GlassTintColor);
                Box(dc,palette,7,6,50,26,6,"#AEC1C5");Box(dc,"#4DFFFFFF",11,9,42,3,1);Box(dc,"#55FFFFFF",13,18,22,2,1);Box(dc,"#55FFFFFF",13,24,35,2,1);
                break;
            case "contrast":Contrast(dc,option);break;
            case "material":
                Window(dc,option.ValueId switch{"Native Acrylic"=>"#922B3A42","Native Mica"=>"#DA43535B","Simulated glass"=>"#C0273237",_=>"#272D30"},8,5,48,29,false);
                if(option.ValueId=="Native Acrylic")for(int i=0;i<3;i++)Box(dc,"#1BFFFFFF",10+i*8,7,15,25,7);
                break;
            case "pack":Pack(dc,option);break;
            case "panelDots":Navigation(dc,option.ValueId);break;
            case "timerLook":Timer(dc,option.ValueId);break;
            case "sparkAccessory":SparkAccessoryArt.DrawIcon(dc,option.ValueId,new Rect(7,3,50,32));break;
            case "sparkAccessoryMode":
                if(option.ValueId=="Manual")SparkAccessoryArt.DrawIcon(dc,"Crown",new Rect(14,6,36,26));
                else foreach(var (id,x) in new[]{("NewYear",2d),("Flower",23d),("Straw",42d)})SparkAccessoryArt.DrawIcon(dc,id,new Rect(x,8,20,22));
                break;
            case "ambient-scope":case "ambient-source":case "ambient-palette":case "ambient-direction":case "ambient-response":case "ambient-motion":
                AmbientOption(dc,option);break;
            case "geometry-edge":case "geometry-clock":case "geometry-monitor":case "geometry-display":case "geometry-feedback":case "geometry-performance":
                GeometrySettingsArtwork.DrawChoice(dc,option);break;
            case "desktop-dock":case "desktop-stage":case "desktop-start":
                Monitor(dc,option.SettingId,option.ValueId);break;
            case "desktop-display":
                Display(dc,option);break;
            case "desktop-visibility":
                Monitor(dc,"desktop-dock","Bottom");
                Box(dc,option.ValueId=="Always"?"#6B8A94":option.ValueId=="Hover"?"#4F616A":"#9AA8AD",14,8,36,13,2);
                if(option.ValueId=="Smart")Box(dc,"#CACABD",25,20,14,4,2);
                break;
            case "dock-indicator":
                Indicator(dc,option.ValueId);break;
            case "finder-content":
                Capsule(dc,option);break;
            case "wallpaper-placement":
                Wallpaper(dc,option.ValueId);break;
            case "notification-transition":
                var offset=option.ValueId=="Lift"?-4:option.ValueId=="Soft scale"?4:0;
                Box(dc,option.ValueId=="Fade"?"#748A9294":"#C0343D41",8+offset,11,48-offset*2,17-offset,5,"#B9C6C8");
                Box(dc,"#E9E8E4",16,18,31,1.6,1);
                break;
        }
        dc.Pop();dc.DrawRoundedRectangle(null,Line("#77716C",.7),new Rect(.4,.4,63.2,37.2),6,6);
    }
    private static void Monitor(DrawingContext dc,string kind,string edge="")
    {
        Box(dc,"#A29E94",29,27,6,8,1);
        Box(dc,"#D0C9BA",23,34,18,1.5,.6);
        Box(dc,"#6C716E",2,3,60,25,2,"#D9D1C1");
        var screen=new Rect(4,5,56,21);
        dc.DrawRoundedRectangle(new LinearGradientBrush(Paint("#455C6B").Color,Paint("#25353A").Color,64),null,screen,1,1);
        dc.DrawGeometry(Paint("#3CA3AFB5"),null,Geometry.Parse("M4,5 H35 L4,25 Z"));
        switch(kind)
        {
            case "notch":
                dc.DrawGeometry(Paint("#3B3F3E"),Line("#BDB5A2",.6),Geometry.Parse("M23,4.6 H41 V6 Q41,10 37,10 H27 Q23,10 23,6 Z"));
                Box(dc,"#D7D0BD",30,7,4,.8,.4);
                break;
            case "capsule":
                Box(dc,"#333837",23,10,18,5,2.5,"#BDB5A2");
                Box(dc,"#D7D0BD",30,12,4,.8,.4);
                break;
            case "desktop-start":
                Box(dc,"#E5DDD0",edge.EndsWith("Left",StringComparison.OrdinalIgnoreCase)?5:52,
                    edge.StartsWith("Top",StringComparison.OrdinalIgnoreCase)?5:20,7,5,1.5);
                break;
            case "desktop-stage":
                for(int i=0;i<3;i++)Box(dc,"#E5DDD0",edge=="Left"?5:54,7+i*6,5,4,1);
                break;
            case "desktop-dock":
                if(edge is "Left" or "Right")Box(dc,"#E5DDD0",edge=="Left"?5:55,8,4,14,1.5);
                else Box(dc,"#E5DDD0",21,edge=="Top"?5:22,22,3,1.3);
                break;
        }
    }
    private static void ThemeMenu(DrawingContext dc,string mode,double x,double y,double w,double h)
    {
        bool light=mode=="Light";
        var top=Paint(mode switch{"Glass"=>"#96908A","Light"=>"#F7F4EE",_=>"#595656"}).Color;
        var bottom=Paint(mode switch{"Glass"=>"#484440","Light"=>"#DAD4CA",_=>"#1B1B1D"}).Color;
        dc.DrawRoundedRectangle(new LinearGradientBrush(top,bottom,122),Line(light?"#A49C92":"#A19A91",.7),new Rect(x,y,w,h),3,3);
        Box(dc,light?"#FCFAF6":"#AE222020",x+3,y+3,w-6,h-6,2);
        Box(dc,light?"#D7D0C7":"#67645F",x+5,y+5,w-10,2,1);
        Box(dc,light?"#F8F5EF":"#C3111112",x+w*.42,y+h*.32,w*.47,h*.53,2,light?"#CBC5BC":"#76736C");
        for(int i=0;i<3;i++)Box(dc,light?"#79746E":"#C3BDB5",x+w*.48,y+h*.43+i*h*.105,w*.25,1,0);
    }
    private static void Display(DrawingContext dc,AppearanceOptions.Option option)
    {
        for(int i=0;i<2;i++)
        {
            var x=3+i*30;
            bool selected=i==Math.Min(1,option.Position);
            Box(dc,selected?"#87989D":"#546775",x,9,27,17,2,selected?"#EFE4D6":"#AFB9B9");
            Box(dc,selected?"#EFE4D6":"#A4ABAC",x+11,27,5,4,1);
        }
    }
    private static void Indicator(DrawingContext dc,string style)
    {
        Box(dc,"#C02A2B2B",7,8,50,23,6,"#9D9C96");
        for(int i=0;i<3;i++)Box(dc,"#D7D0C6",13+15*i,11,9,9,3);
        switch(style)
        {
            case "Line":Box(dc,"#EBE8DC",24,24,17,2,1);break;
            case "Dot":dc.DrawEllipse(Paint("#EBE8DC"),null,new Point(32,25),1.8,1.8);break;
            case "Square":Box(dc,"#EBE8DC",30,23,4,4,0);break;
            case "Count":for(int i=0;i<3;i++)Box(dc,"#EBE8DC",27+4*i,24,2,2,1);break;
            case "Halo":dc.DrawRoundedRectangle(null,Line("#D6B778",1.6),new Rect(26,9,12,13),4,4);break;
        }
    }
    private void Capsule(DrawingContext dc,AppearanceOptions.Option option)
    {
        if(option.ValueId=="Hidden")return;
        Box(dc,"#C925292B",4,10,56,17,7,"#9D9B93");
        string text=option.ValueId switch
        {
            "Network"=>"↓ 4.2 MB/s","Volume"=>"♪  80%","Focus"=>"25:00","Timer"=>"02:48","Battery"=>"▰  74%",
            "Weather"=>"☀  22°","Media"=>"♫","Downloads"=>"↓  65%",_=>Localization.Text(option.Value?.ToString()??"")
        };
        var line=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),7,Paint("#ECE8E0"),VisualTreeHelper.GetDpi(this).PixelsPerDip)
        {MaxTextWidth=49,Trimming=TextTrimming.CharacterEllipsis};
        dc.DrawText(line,new Point(8,14));
    }
    private static void Wallpaper(DrawingContext dc,string mode)
    {
        var bounds=new Rect(7,7,50,24);
        Box(dc,"#1B2429",7,7,50,24,2,"#C6C9BC");
        dc.PushClip(new RectangleGeometry(bounds,2,2));
        if(mode=="Tile")
        {
            for(int x=8;x<57;x+=11)for(int y=8;y<30;y+=7)Box(dc,"#68858D",x,y,10,6,1);
        }
        else
        {
            double w=mode=="Center"?24:mode=="Fit"?37:50,h=mode=="Center"?13:mode=="Fill"?30:22;
            dc.DrawRoundedRectangle(new LinearGradientBrush(Paint("#96A9AA").Color,Paint("#476771").Color,68),null,new Rect(32-w/2,19-h/2,w,h),2,2);
        }
        dc.Pop();
    }
    private static string Palette(string id,string? tint)=>id switch{"Warm"=>"#CC756650","Original"=>"#C53D5B75","Custom"=>tint??"#909090","Wallpaper"=>"#C5"+WallpaperTint.Hex[3..],_=>"#C54B5659"};
    private static void AmbientOption(DrawingContext dc,AppearanceOptions.Option option)
    {
        Box(dc,"#DA18242C",6,6,52,26,6,"#B6CED5");
        string value=option.ValueId;
        switch(option.SettingId)
        {
            case "ambient-scope":
                for(int i=0;i<3;i++)Box(dc,value=="All widgets"||(value=="Music only"?i==0:i==1)?"#ADCDB7":"#465666",11+i*15,14,12,10,3);
                return;
            case "ambient-response":
                var amplitudes=value switch {"Off"=>new[]{2,2,2,2,2},"Soft"=>new[]{4,8,14,8,4},"Punchy"=>new[]{3,16,2,14,4},_=>new[]{5,13,8,12,5}};
                for(int i=0;i<amplitudes.Length;i++)Box(dc,"#C4E5B8",15+i*8,19-amplitudes[i]/2d,3,amplitudes[i],1);
                return;
            case "ambient-motion":
                if(value!="Still")Box(dc,"#346475",value=="Drift"?10:13,9,value=="Drift"?33:38,19,6,"#7C9DAC");
                Box(dc,"#A6649698",value=="Drift"?23:17,12,30,14,6,"#ADC8BA");
                return;
        }
        var frame=new Rect(10,10,44,18);
        if(option.SettingId=="ambient-direction")
        {
            Color color=Paint("#B5DBB3").Color, clear=Color.FromArgb(0,color.R,color.G,color.B);
            Brush glow=value=="Surround"?new RadialGradientBrush(clear,color){RadiusX=.59,RadiusY=.71}:
                new LinearGradientBrush(clear,color,value switch{"Top"=>270,"Left"=>180,"Right"=>0,_=>90});
            dc.DrawRoundedRectangle(glow,null,frame,5,5);
            return;
        }
        string first=value switch{"Accent color"=>ThemePalette.Hex(ThemeSurface.Island, option.Draft),"Custom color" or "Custom blend"=>option.Draft?.AmbientCustomColor??"#7AA8DC",_=>"#799BD9"};
        string second=value switch{"Custom blend"=>option.Draft?.AmbientSecondaryColor??"#CB72D9","Album cover" or "Cover blend"=>"#AC7FBA",_=>first};
        dc.DrawRoundedRectangle(new LinearGradientBrush(Paint(first).Color,Paint(second).Color,0),null,frame,5,5);
    }
    private static void Window(DrawingContext dc,string fill,double x,double y,double w,double h,bool light)
    {
        Box(dc,fill,x,y,w,h,3,"#B7C7CC");string ink=light?"#6B7A81":"#ABC0C8";
        Box(dc,ink,x+4,y+4,w-8,2,1);Box(dc,"#446E8189",x+3,y+9,w*.22,h-12,1);
        Box(dc,ink,x+w*.34,y+10,w*.55,4,1);Box(dc,ink,x+w*.34,y+17,w*.55,Math.Max(2,h-21),1);
    }
    private static void Contrast(DrawingContext dc,AppearanceOptions.Option option)
    {
        Box(dc,"#D1DFDD",0,0,32,38,0);Box(dc,"#172A35",32,0,32,38,0);
        double opacity=option.ValueId switch{"Off"=>.28,"Strong"=>.94,"Manual"=>option.Draft?.ManualContrastOpacity??.75,_=>.82};
        for(int i=0;i<2;i++)
        {
            double a=option.ValueId=="Auto"&&i==1?.58:opacity;
            Box(dc,Color.FromArgb((byte)(255*a),17,25,30).ToString(),3+i*32,12,26,14,5);
            Box(dc,"#E7EEEE",7+i*32,18,18,2,1);
        }
    }
    private static void Pack(DrawingContext dc,AppearanceOptions.Option option)
    {
        var p=option.Value as AppearancePack;
        string style=p?.Style??"Glass";string fill=style=="Light"?"#E4EAEB":style=="Dark"?"#202326":Palette(p?.Palette??"Neutral",p?.Tint);
        Window(dc,fill,9,4,46,26,style=="Light");
        Box(dc,"#C527343A",20,31,25,6,3,"#9BAEB5");
        string accent=p==null?"#D9E6E8":ThemePalette.Hex(ThemeSurface.Dock,AppearancePackPolicy.PreviewPalette(p));
        for(int i=0;i<3;i++)Box(dc,accent,24+i*6,33,4,3,p?.IconShape=="Square"?0:1);
    }
    private void PetPortrait(DrawingContext dc,AppearanceOptions.Option option)
    {
        var draft=option.Draft;
        string character=option.ValueId;
        bool isSpark=character=="Spark";
        PetPreferenceProfile? profile=null;
        draft?.PetProfiles?.TryGetValue(character,out profile);
        bool current=character==draft?.PetCharacter;
        if(petPortrait==null)
        {
            // Draw with the real renderer. The detached preview never loads or animates.
            const double size=36;
            petPortrait=new AssistantOrb
            {
                PreviewSettings=new Settings(),PreviewMode=true,ReduceMotion=true,
                Width=size,Height=size,Presentation=PetPresentation.FullCharacter
            };
            petPortrait.Measure(new Size(size,size));
            petPortrait.Arrange(new Rect(0,0,size,size));
        }
        var preview=petPortrait.PreviewSettings!;
        preview.PetBodyColor=current?draft!.PetBodyColor:profile?.BodyColor??"#23262D";
        preview.PetEditorHat=current?draft!.PetEditorHat:profile?.Hat==true;
        preview.PetEditorMood=current?draft!.PetEditorMood:profile?.Mood??"Calm";
        petPortrait.Character=character;
        petPortrait.Presentation=isSpark?PetPresentation.IslandHead:PetPresentation.FullCharacter;
        if(isSpark&&!Accessibility.HighContrast)
        {
            bool light=MayFinderAppearance.Light;
            Box(dc,light?"#E0DAD0":"#655D55",(ActualWidth-38)/2,2,38,34,7,light?"#C9C0B3":"#82766B");
        }
        dc.PushTransform(new TranslateTransform((ActualWidth-petPortrait.Width)/2,(ActualHeight-petPortrait.Height)/2+(isSpark?5:0)));
        petPortrait.DrawCharacter(dc,false);
        dc.Pop();
    }
    private void PetExpression(DrawingContext dc,string mood)
    {
        var ink=TryFindResource("SettingsChoiceText") as Brush??SettingsTheme.Bone;
        var stroke=new Pen(ink,1.6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        dc.PushTransform(new TranslateTransform((ActualWidth-32)/2,(ActualHeight-32)/2));
        dc.DrawEllipse(null,stroke,new Point(16,16),14,14);
        switch(mood)
        {
            case "Happy":
                dc.DrawGeometry(null,stroke,Geometry.Parse("M8,14 Q11,9 14,14 M18,14 Q21,9 24,14 M10,19 Q16,29 22,19"));
                break;
            case "Curious":
                dc.DrawGeometry(null,stroke,Geometry.Parse("M7,12 Q10,8 14,10 M18,11 Q21,10 24,12"));
                dc.DrawEllipse(ink,null,new Point(11,15),1.7,2.5);
                dc.DrawEllipse(ink,null,new Point(21,15),1.5,1.5);
                dc.DrawEllipse(null,stroke,new Point(16,22),2.4,2.8);
                break;
            default:
                dc.DrawLine(stroke,new Point(10,12),new Point(10,16));
                dc.DrawLine(stroke,new Point(22,12),new Point(22,16));
                dc.DrawLine(stroke,new Point(13,22),new Point(19,22));
                break;
        }
        dc.Pop();
    }
    private static void Navigation(DrawingContext dc,string mode)
    {
        Box(dc,"#18242B",5,7,54,24,8,"#859BA4");
        for(int i=0;i<3;i++)
        {
            double x=15+i*16;string ink=i==0?"#D2ECA7":"#9BAFB7";
            if(mode=="Dots")dc.DrawEllipse(Paint(ink),null,new Point(x,19),2.1,2.1);
            else if(mode=="Bars")Box(dc,ink,x-4,18,8,2,1);
            else
            {
                if(i==0){Box(dc,ink,x-3,14,2,8,1);Box(dc,ink,x+1,12,2,10,1);}
                else if(i==1){dc.DrawEllipse(null,Line(ink),new Point(x,17),3,3);Box(dc,ink,x-4,22,8,1,0);}
                else {Box(dc,ink,x-3,14,6,6,1);Box(dc,"#18242B",x-2,15,4,4,0);}
                if(mode is "IconsLabels" or "Text")Box(dc,ink,x-5,25,10,1,0);
            }
        }
    }
    private void Timer(DrawingContext dc,string mode)
    {
        if(mode=="Auto")
        {
            var outline=Line("#B4CCD0",.8);outline.DashStyle=DashStyles.Dash;dc.DrawRoundedRectangle(null,outline,new Rect(8,9,48,21),11,11);
            dc.DrawEllipse(Paint("#D5F3A4"),null,new Point(55,9),2.5,2.5);
        }
        if(mode=="Spring")
        {
            dc.DrawRoundedRectangle(null,Line("#71938E",.8),new Rect(8,11,48,16),8,8);
            dc.DrawGeometry(null,Line("#C3DF9F",.8),Geometry.Parse("M7,16 L5,18 L7,20 M57,16 L59,18 L57,20"));
        }
        double h=mode=="Quiet"?15:17;double y=(38-h)/2;
        Box(dc,mode=="Liquid"?"#C9435E64":"#E3223035",12,y,40,h,h/2,mode=="Quiet"?"#8CA0A5":"#D0E6E7");
        if(mode=="Liquid")Box(dc,"#82BAC8CD",16,y+2,32,2,1);
        var text=new FormattedText("04:59",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Consolas"),8,Paint("#F1F7F3"),VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(text,new Point(32-text.Width/2,19-text.Height/2));
    }
}
