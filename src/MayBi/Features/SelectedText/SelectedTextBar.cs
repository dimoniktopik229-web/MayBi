using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Drawing=System.Drawing;
using Forms=System.Windows.Forms;

namespace MayBi;

// The buttons over text selected in another program and the translation under it (approved mockup mk42-sel).
// Neither window ever takes the focus, so the selection stays where it is.
internal sealed class SelectedTextBar:IDisposable
{
    private readonly App app;
    private readonly SelectedTextService service;
    private Pane? bar,card;
    private Button? translate;
    private SelectedText? selection;
    private int turn;

    internal SelectedTextBar(App app,SelectedTextService service)
    {
        this.app=app;this.service=service;service.Selected+=Show;service.Dismissed+=Hide;
    }
    public void Dispose(){service.Selected-=Show;service.Dismissed-=Hide;Hide();}

    private void Show(SelectedText selected)
    {
        Hide();selection=selected;
        var parts=Buttons(new SelectedTextLook(),()=>Copy(selected),()=>_=Translate(selected),()=>{if(!service.FindOnWeb(selected))Message(Localization.Text("The browser did not open."));},()=>_=Ask(selected));
        translate=parts.Translate;
        bar=new Pane(parts.View,Localization.Text("Selected text"));bar.Present(size=>Place(selected.FirstLine,selected.LastLine,size,false,Screen(selected).WorkingArea,Px(12,selected)));
    }
    private void Hide(){turn++;selection=null;translate=null;bar?.Close();bar=null;card?.Close();card=null;}

    private void Copy(SelectedText selected)
    {
        if(SelectedTextService.Copy(selected.Text))service.Dismiss();else Message(Localization.Text("Another program is using the clipboard. Try again."));
    }
    private async Task Ask(SelectedText selected)
    {
        try{if(!await service.AskMayAi(selected)&&ReferenceEquals(selection,selected))Present(Connect(new(),Setup));}
        catch(Exception error){app.Store.Log(error);}
    }
    private async Task Translate(SelectedText selected)
    {
        // A second press puts the translation away.
        if(card!=null){turn++;CloseCard();return;}
        int mine=++turn;
        try
        {
            string model=SelectedTextTranslator.Model(app.Assistant.Options) is {} provider?AssistantLook.Model(provider):"";
            if(model.Length>0)Present(Waiting(new(),model));
            var result=await service.Translate(selected);
            if(mine!=turn||!ReferenceEquals(selection,selected))return;
            switch(result.Status)
            {
                case SelectedTextTranslationStatus.NoModel:Present(Connect(new(),Setup));break;
                case SelectedTextTranslationStatus.Ready:
                    Present(Translation(new(),result,model,selected.CanReplace?()=>_=Replace(selected,result.Text):null,()=>{if(SelectedTextService.Copy(result.Text))service.Dismiss();else Message(Localization.Text("Another program is using the clipboard. Try again."));}));break;
                case SelectedTextTranslationStatus.TooLong:Message(Localization.Text("The text is too long to translate."));break;
                case SelectedTextTranslationStatus.Failed:Message(Localization.Text("The translation did not work.")+(result.Error.Length>0?"\n"+Localization.Text(result.Error):""));break;
            }
        }
        // The text itself is never written to the log, so only the kind of the error is.
        catch(Exception error){app.Store.Log(new InvalidOperationException("Selected text translation: "+error.GetType().Name));if(mine==turn)CloseCard();}
    }
    private async Task Replace(SelectedText selected,string text)
    {
        try
        {
            var status=await service.Replace(selected,text);if(status is SelectedTextReplaceStatus.Done or SelectedTextReplaceStatus.SelectionChanged||!ReferenceEquals(selection,selected))return;
            Message(Localization.Text(status switch
            {
                SelectedTextReplaceStatus.NotEditable=>"This text cannot be changed here.",
                SelectedTextReplaceStatus.ClipboardBusy=>"Another program is using the clipboard. Try again.",
                _=>"The program did not take the text. Copy the translation and paste it yourself."
            }));
        }
        catch(Exception error){app.Store.Log(error);}
    }
    private void Setup(){service.Dismiss();app.ShowAssistantProviders();}
    private void Message(string text)=>Present(Note(new(),text));

    private void Present(FrameworkElement view)
    {
        if(selection is not {} selected)return;
        CloseCard();if(translate!=null)new SelectedTextLook().Choose(translate,true);
        card=new Pane(view,Localization.Text("Translation"));var over=bar?.Bounds??Drawing.Rectangle.Empty;
        card.Present(size=>
        {
            var place=Place(selected.FirstLine,selected.LastLine,size,true,Screen(selected).WorkingArea,Px(18,selected));
            // Never over the buttons.
            if(over.Width>0&&new Drawing.Rectangle(place,size).IntersectsWith(over))place.Y=place.Y<over.Top?over.Top-size.Height-Px(6,selected):over.Bottom+Px(6,selected);
            return place;
        });
    }
    private void CloseCard(){card?.Close();card=null;if(translate!=null)new SelectedTextLook().Choose(translate,false);}

    private static Forms.Screen Screen(SelectedText selected)=>selected.FirstLine.IsEmpty?Forms.Screen.FromPoint(Forms.Control.MousePosition):Forms.Screen.FromRectangle(selected.FirstLine);
    private static int Px(double size,SelectedText selected)=>(int)Math.Round(size*Native.Scale(Screen(selected)));
    // In pixels. The buttons stand above the first line and the translation under the last one; each changes sides at the
    // edge of the display. A program that does not say where the text is gets them at the pointer.
    internal static Drawing.Point Place(Drawing.Rectangle first,Drawing.Rectangle last,Drawing.Size size,bool under,Drawing.Rectangle screen,int gap)
    {
        if(first.IsEmpty){var pointer=Forms.Control.MousePosition;first=last=new(pointer.X,pointer.Y-gap,1,gap*2);}
        int above=first.Top-gap-size.Height,below=last.Bottom+gap;
        int y=under?below+size.Height<=screen.Bottom?below:above:above>=screen.Top?above:below;
        var line=under?Drawing.Rectangle.Union(first,last):first;
        int x=line.Left+(line.Width-size.Width)/2;
        return new(Math.Clamp(x,screen.Left+gap/2,Math.Max(screen.Left+gap/2,screen.Right-size.Width-gap/2)),Math.Clamp(y,screen.Top,Math.Max(screen.Top,screen.Bottom-size.Height)));
    }

    // ---------- the parts, also drawn for review without any selection ----------
    internal static (FrameworkElement View,Button Translate) Buttons(SelectedTextLook look,Action copy,Action translate,Action find,Action ask)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        row.Children.Add(look.Word("Copy",StartLineIcons.Fixed("ai-copy",15,look.Ink),copy));
        var translation=look.Word("Translate",StartLineIcons.Fixed("text-translate",15,look.Ink),translate);row.Children.Add(translation);
        row.Children.Add(look.Word("Find",StartLineIcons.Fixed("text-search",15,look.Ink),find));
        row.Children.Add(look.Word(AssistantChatPresentation.AssistantName,NoticeAvatar.CreatePet(21),ask));
        for(int i=1;i<row.Children.Count;i++)((Button)row.Children[i]).Margin=new(2.5,0,0,0);
        return(look.Surface(row,23,new(5)),translation);
    }
    internal static FrameworkElement Translation(SelectedTextLook look,SelectedTextTranslation result,string model,Action? replace,Action copy)
    {
        var body=Card(look,Direction(look,result),model);
        body.Children.Add(Words(look,result.Text));
        var actions=Actions();
        if(replace!=null)actions.Children.Add(look.Pill("Replace in the text",replace,true));
        actions.Children.Add(look.Pill("Copy translation",copy,replace==null));body.Children.Add(actions);return look.Surface(body,20,new(18,14,18,16));
    }
    internal static FrameworkElement Waiting(SelectedTextLook look,string model)=>look.Surface(Card(look,look.Small(Localization.Text("Translating…")),model),20,new(18,14,18,15));
    internal static FrameworkElement Note(SelectedTextLook look,string text){var words=Words(look,text);words.Margin=new(0);return look.Surface(new StackPanel{Width=SelectedTextLook.CardWidth,Children={words}},20,new(18,14,18,15));}
    internal static FrameworkElement Connect(SelectedTextLook look,Action open)
    {
        var title=UI.Text(Localization.Text("Connect a model first"),15,look.Ink);title.FontWeight=FontWeights.Bold;title.VerticalAlignment=VerticalAlignment.Center;title.Margin=new(11,0,0,0);
        var body=new StackPanel{Width=SelectedTextLook.CardWidth,Children={new StackPanel{Orientation=Orientation.Horizontal,Children={NoticeAvatar.CreatePet(34),title}},Words(look,Localization.Text("The model from May Ai translates. Only the selected text is sent to it."))}};
        var actions=Actions();actions.Children.Add(look.Pill("Open setup",open,true));body.Children.Add(actions);return look.Surface(body,20,new(18,14,18,16));
    }
    private static StackPanel Card(SelectedTextLook look,FrameworkElement left,string model)
    {
        var head=new DockPanel();var name=look.Small(model);name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;name.MaxWidth=SelectedTextLook.CardWidth*.55;DockPanel.SetDock(name,Dock.Right);head.Children.Add(name);head.Children.Add(left);
        return new StackPanel{Width=SelectedTextLook.CardWidth,Children={head}};
    }
    private static FrameworkElement Direction(SelectedTextLook look,SelectedTextTranslation result)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        if(result.From.Length>0){row.Children.Add(look.Small(SelectedTextLanguage.Caption(result.From)));var arrow=StartLineIcons.Fixed("text-arrow",12,look.Muted);arrow.Margin=new(7,0,7,0);row.Children.Add(arrow);}
        row.Children.Add(look.Small(SelectedTextLanguage.Caption(result.To)));return row;
    }
    private static FrameworkElement Words(SelectedTextLook look,string text)
    {
        var words=UI.Text(text,14.5,look.Ink);words.FontWeight=FontWeights.Medium;words.TextWrapping=TextWrapping.Wrap;words.LineHeight=21.5*Accessibility.TextScale;
        return new ScrollViewer{Content=words,MaxHeight=260,Margin=new(0,8,0,0),VerticalScrollBarVisibility=text.Length>600?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};
    }
    private static StackPanel Actions()=>new(){Orientation=Orientation.Horizontal,Margin=new(0,12,0,0)};

    // A window that is seen and clicked but never becomes the active one.
    private sealed class Pane:Window
    {
        private IntPtr handle;
        private Func<Drawing.Size,Drawing.Point>? place;
        internal Drawing.Rectangle Bounds {get;private set;}
        internal Pane(FrameworkElement view,string title)
        {
            Title="MayBi · "+title;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;Focusable=false;
            SizeToContent=SizeToContent.WidthAndHeight;WindowStartupLocation=WindowStartupLocation.Manual;Left=Top=-32000;UseLayoutRounding=true;Content=view;ThemeInk.SetTone(this,Tone.Fixed);
            SourceInitialized+=(_,_)=>{handle=new WindowInteropHelper(this).Handle;SetWindowLong(handle,-20,GetWindowLong(handle,-20)|0x08000000|0x80);HwndSource.FromHwnd(handle)?.AddHook(Hook);};
            DpiChanged+=(_,_)=>Dispatcher.BeginInvoke(new Action(Apply));SizeChanged+=(_,_)=>Apply();
        }
        // WM_MOUSEACTIVATE: take the click, leave the focus in the program with the text.
        private static IntPtr Hook(IntPtr window,int message,IntPtr wide,IntPtr data,ref bool handled){if(message!=0x21)return IntPtr.Zero;handled=true;return new(3);}
        internal void Present(Func<Drawing.Size,Drawing.Point> where)
        {
            place=where;var view=(FrameworkElement)Content;if(Motion.Enabled)view.Opacity=0;
            Show();Apply();Motion.Fade(view,1,120);
        }
        private void Apply()
        {
            if(handle==IntPtr.Zero||place==null||Content is not FrameworkElement view)return;
            double scale=VisualTreeHelper.GetDpi(this).DpiScaleX;
            // The soft shadow lies around the pane and does not count for its place.
            var room=view.Margin;var size=new Drawing.Size((int)Math.Ceiling(view.ActualWidth*scale),(int)Math.Ceiling(view.ActualHeight*scale));
            var at=place(size);Bounds=new(at,size);
            SetWindowPos(handle,new IntPtr(-1),at.X-(int)Math.Round(room.Left*scale),at.Y-(int)Math.Round(room.Top*scale),0,0,0x0011);
        }
        [DllImport("user32.dll")]private static extern int GetWindowLong(IntPtr window,int index);
        [DllImport("user32.dll")]private static extern int SetWindowLong(IntPtr window,int index,int value);
        [DllImport("user32.dll")]private static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
    }
}

// Colours follow the chosen MayBi theme; the pane is almost solid, because it lies on somebody else's page.
internal sealed class SelectedTextLook
{
    internal const double CardWidth=524;
    private static readonly Thickness Shadow=new(26,16,26,34);
    private readonly MayFinderAppearance.Palette palette=MayFinderAppearance.Live;
    private readonly SolidColorBrush accent=StartCards.Accent();
    internal Brush Ink=>palette.Ink;
    internal Brush Muted=>StartCards.Muted(palette);

    internal FrameworkElement Surface(UIElement content,double radius,Thickness padding)
    {
        bool contrast=Accessibility.HighContrast;Color fill=palette.Light?UI.Brush("#F7FAF9F6").Color:UI.Brush("#F5221E1C").Color;
        if(!palette.Light&&MayFinderAppearance.EffectiveStyle=="Glass")fill=GlassTransparency.Tone(fill);
        var pane=new Border{Child=content,CornerRadius=new(radius),Padding=padding,Margin=Shadow,BorderThickness=new(1),BorderBrush=contrast?SystemColors.WindowTextBrush:UI.Brush(palette.Light?"#1C000000":"#22FFFFFF"),
            Background=contrast?SystemColors.WindowBrush:new SolidColorBrush(fill),Effect=contrast?null:new DropShadowEffect{BlurRadius=28,ShadowDepth=9,Direction=270,Opacity=palette.Light?.28:.46}};
        TextElement.SetFontFamily(pane,StartCards.Font);TextOptions.SetTextFormattingMode(pane,TextFormattingMode.Ideal);MayFinderAppearance.Preserve(pane);return pane;
    }
    internal TextBlock Small(string text){var words=UI.Text(text,12,Muted);words.FontWeight=FontWeights.Medium;words.VerticalAlignment=VerticalAlignment.Center;return words;}
    internal Button Word(string name,FrameworkElement icon,Action action)
    {
        var words=UI.Text(Localization.Text(name),13,Ink);words.FontWeight=FontWeights.Bold;words.TextWrapping=TextWrapping.NoWrap;words.Margin=new(7,0,0,0);words.VerticalAlignment=VerticalAlignment.Center;
        return Flat(name,new StackPanel{Orientation=Orientation.Horizontal,Children={icon,words}},action,35,13);
    }
    internal Button Pill(string name,Action action,bool primary)
    {
        var words=UI.Text(Localization.Text(name),13,primary?StartCards.OnAccent():Ink);words.FontWeight=FontWeights.Bold;words.TextWrapping=TextWrapping.NoWrap;
        var button=Flat(name,words,action,34,16);button.Background=primary?accent:StartCards.Raised(palette);button.Margin=new(0,0,8,0);return button;
    }
    // The translation belongs to this button while it is open.
    internal void Choose(Button button,bool on)
    {
        button.Background=on?accent:Brushes.Transparent;var ink=on?StartCards.OnAccent():Ink;
        if(button.Content is StackPanel row){((TextBlock)row.Children[1]).Foreground=ink;row.Children.RemoveAt(0);row.Children.Insert(0,StartLineIcons.Fixed("text-translate",15,ink));}
        AutomationProperties.SetItemStatus(button,on?"open":"");
    }
    private static Button Flat(string name,UIElement content,Action action,double height,double side)
    {
        height*=Accessibility.TextScale;var button=UI.CaptionButton(name,action);button.Content=content;button.Height=height;button.MinHeight=button.MinWidth=0;button.Padding=new(side,0,side,0);button.Margin=new(0);button.Tag=new CornerRadius(height/2);
        button.BorderThickness=new(0);button.Background=Brushes.Transparent;button.Focusable=false;button.HorizontalContentAlignment=HorizontalAlignment.Center;button.VerticalContentAlignment=VerticalAlignment.Center;return button;
    }
}
