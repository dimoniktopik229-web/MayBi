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
        var row=new FrameworkElementFactory(typeof(DockPanel));
        row.SetValue(FrameworkElement.MinHeightProperty,38d);
        row.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        var check=new FrameworkElementFactory(typeof(TextBlock));
        check.SetValue(DockPanel.DockProperty,Dock.Right);
        check.SetValue(TextBlock.TextProperty,"✓");
        check.SetValue(FrameworkElement.WidthProperty,16d);
        check.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        check.SetValue(FrameworkElement.MarginProperty,new Thickness(7,0,0,0));
        check.SetBinding(UIElement.VisibilityProperty,new Binding(nameof(ComboBoxItem.IsSelected))
        {RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(ComboBoxItem),1),Converter=new BooleanToVisibilityConverter(),FallbackValue=Visibility.Collapsed});
        row.AppendChild(check);
        var art=new FrameworkElementFactory(typeof(AppearanceOptionThumbnail), "PreviewArtwork");
        art.SetValue(FrameworkElement.LayoutTransformProperty,new ScaleTransform(.74,.74));
        art.SetValue(DockPanel.DockProperty,Dock.Left);
        art.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,10,0));
        art.SetBinding(AppearanceOptionThumbnail.OptionProperty,new Binding{Converter=identity});
        row.AppendChild(art);
        var text=new FrameworkElementFactory(typeof(TextBlock));
        text.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        text.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
        text.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
        text.SetValue(FrameworkElement.MaxWidthProperty,210d);
        text.SetBinding(TextBlock.TextProperty,new Binding{Converter=identity,ConverterParameter="caption"});
        row.AppendChild(text);
        var template=new DataTemplate{VisualTree=row};
        var dropdown=new DataTrigger
        {
            Binding=new Binding(nameof(ComboBoxItem.IsEnabled))
            {
                RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(ComboBoxItem),1),
                FallbackValue=false
            },
            Value=true
        };
        dropdown.Setters.Add(new Setter(FrameworkElement.LayoutTransformProperty,Transform.Identity,"PreviewArtwork"));
        template.Triggers.Add(dropdown);
        combo.ItemTemplate=template;
        var basedOn=combo.ItemContainerStyle??combo.TryFindResource(typeof(ComboBoxItem)) as Style;
        var style=new Style(typeof(ComboBoxItem),basedOn);
        style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(7,5,7,5)));
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));
        style.Setters.Add(new Setter(AutomationProperties.AutomationIdProperty,new Binding{Converter=identity,ConverterParameter="automation"}));
        style.Setters.Add(new Setter(AutomationProperties.NameProperty,new Binding{Converter=identity,ConverterParameter="caption"}));
        combo.ItemContainerStyle=style;
        combo.MinHeight=Math.Max(combo.MinHeight,50);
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
            object raw=value is ComboBoxItem item?item.Content:value;
            string label=caption?.Invoke(raw)??(raw is AppearancePack pack?pack.Name:Localization.Text(raw?.ToString()??""));
            if(parameter as string=="caption")return label;
            int index=combo.Items.IndexOf(value);var keys=ids??Ids(id);
            string key=value is ComboBoxItem {Tag: {} tag}?tag.ToString()??"":index>=0&&index<keys.Count?keys[index]:raw is AppearancePack p?p.Id:"option-"+index.ToString(CultureInfo.InvariantCulture);
            if(parameter as string=="automation")
            {
                var modelId=id.StartsWith("ambient-",StringComparison.Ordinal)?id[8..]:id.StartsWith("geometry-",StringComparison.Ordinal)?id[9..]:id;
                return "AppearanceOption."+modelId+"."+key;
            }
            return new Option(id,key,raw!,draft,index);
        }
        public object ConvertBack(object value,Type type,object parameter,CultureInfo culture)=>Binding.DoNothing;
    }
}

// Retained vector drawings, without timers, HWNDs, screenshots or live user data.
// Each option shows the component/result that actually changes, at menu scale.
internal sealed class AppearanceOptionThumbnail:FrameworkElement
{
    internal static readonly DependencyProperty OptionProperty=DependencyProperty.Register(nameof(Option),typeof(AppearanceOptions.Option),typeof(AppearanceOptionThumbnail),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender));
    internal AppearanceOptions.Option? Option {get=>(AppearanceOptions.Option?)GetValue(OptionProperty);set=>SetValue(OptionProperty,value);}
    public AppearanceOptionThumbnail(){Width=64;Height=38;IsHitTestVisible=false;Focusable=false;}
    private static SolidColorBrush Paint(string color)=>UI.Brush(color);
    private static Pen Line(string color,double width=1)=>new(Paint(color),width);
    private static void Box(DrawingContext dc,string color,double x,double y,double w,double h,double radius=3,string? rim=null)
        =>dc.DrawRoundedRectangle(Paint(color),rim==null?null:Line(rim,.7),new Rect(x,y,w,h),radius,radius);
    private static void Path(DrawingContext dc,string data,string fill)=>dc.DrawGeometry(Paint(fill),null,Geometry.Parse(data));
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);if(Option is not {} option)return;
        dc.PushClip(new RectangleGeometry(new Rect(0,0,64,38),6,6));
        dc.DrawRectangle(new LinearGradientBrush(Paint("#A2B7BB").Color,Paint("#18313C").Color,90),null,new Rect(0,0,64,38));
        Path(dc,"M0,25 L12,13 L24,25 L39,9 L57,25 L64,21 L64,38 L0,38Z","#49636B");
        Path(dc,"M0,31 L19,25 L39,31 L64,23 L64,38 L0,38Z","#213E48");
        switch(option.SettingId)
        {
            case "style":
                if(option.ValueId=="System"){Window(dc,"#252A2D",5,6,36,25,false);Window(dc,"#E6EAEB",27,13,33,22,true);}
                else Window(dc,option.ValueId=="Light"?"#E6EAEB":option.ValueId=="Dark"?"#202326":"#B2435358",9,5,46,29,option.ValueId=="Light");
                break;
            case "palette":
                string palette=Palette(option.ValueId,option.Draft?.GlassTintColor);
                Box(dc,palette,7,6,50,26,6,"#AEC1C5");Box(dc,"#4DFFFFFF",11,9,42,3,1);Box(dc,"#55FFFFFF",13,18,22,2,1);Box(dc,"#55FFFFFF",13,24,35,2,1);
                break;
            case "shape":
                Box(dc,"#18282D",4,3,56,32,2,"#8EA4AB");
                if(option.ValueId=="Mac"){Path(dc,"M15,3 L49,3 L49,9 Q49,13 44,13 L20,13 Q15,13 15,9Z","#080E12");}
                else Box(dc,"#080E12",16,7,32,9,5);
                Box(dc,"#B7C8CD",29,9,6,1,1);break;
            case "contrast":Contrast(dc,option);break;
            case "material":
                Window(dc,option.ValueId switch{"Native Acrylic"=>"#922B3A42","Native Mica"=>"#DA43535B","Simulated glass"=>"#C0273237",_=>"#272D30"},8,5,48,29,false);
                if(option.ValueId=="Native Acrylic")for(int i=0;i<3;i++)Box(dc,"#1BFFFFFF",10+i*8,7,15,25,7);
                break;
            case "pack":Pack(dc,option);break;
            case "character":case "mood":Pet(dc,option);break;
            case "panelDots":Navigation(dc,option.ValueId);break;
            case "timerLook":Timer(dc,option.ValueId);break;
            case "ambient-scope":case "ambient-source":case "ambient-palette":case "ambient-direction":case "ambient-response":case "ambient-motion":
                AmbientOption(dc,option);break;
            case "geometry-edge":case "geometry-clock":case "geometry-monitor":case "geometry-display":case "geometry-feedback":case "geometry-performance":
                GeometrySettingsArtwork.DrawChoice(dc,option);break;
        }
        dc.Pop();dc.DrawRoundedRectangle(null,Line("#71848B",.7),new Rect(.4,.4,63.2,37.2),6,6);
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
        string first=value switch{"Accent color"=>option.Draft?.Accent??"#DDE9CB","Custom color" or "Custom blend"=>option.Draft?.AmbientCustomColor??"#7AA8DC",_=>"#799BD9"};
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
        for(int i=0;i<3;i++)Box(dc,p?.Accent??"#D9E6E8",24+i*6,33,4,3,p?.IconShape=="Square"?0:1);
    }
    private static void Pet(DrawingContext dc,AppearanceOptions.Option option)
    {
        string character=option.SettingId=="character"?option.ValueId:option.Draft?.PetCharacter??"Orb";
        bool happy=(option.SettingId=="mood"?option.ValueId:option.Draft?.PetEditorMood)=="Happy";
        dc.PushTransform(new TranslateTransform(16,3));dc.PushTransform(new ScaleTransform(.32,.32));
        var fill=new LinearGradientBrush(Paint("#91A6B0").Color,Paint(option.Draft?.PetBodyColor??"#23262D").Color,65);
        dc.DrawGeometry(fill,Line("#C3D1D6",2.2),PetCharacters.ShapeFor(character));
        if(happy)
        {
            dc.DrawGeometry(null,Line("#F1F8F4",4),Geometry.Parse("M40,55 Q46,40 52,55 M61,55 Q67,40 73,55"));
            dc.DrawGeometry(null,Line("#F1F8F4",2.5),Geometry.Parse("M42,68 Q52,79 62,68"));
        }
        else {Box(dc,"#F1F8F4",43,44,6,17,3);Box(dc,"#F1F8F4",62,44,6,17,3);}
        dc.Pop();dc.Pop();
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
