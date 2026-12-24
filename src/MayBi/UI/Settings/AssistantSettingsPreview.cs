using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// One scene per group of AI settings: connection, chat, listening, speaking, wake word and live voice.
// The setting being edited is outlined in the accent colour and shows its current value.
internal static class AssistantSettingsPreview
{
    private enum Scene{Connection,Chat,Listening,Speaking,Wake,Live}

    private static bool Is(string key,params string[] ids)=>ids.Any(id=>key==id||key==Localization.Text(id));

    private static Scene SceneFor(string key)
    {
        if(Is(key,"Wake phrase","Wake recognition language","Wake word activation confidence","Enable wake word on this PC"))return Scene.Wake;
        if(Is(key,"Realtime model","Realtime WebSocket URL","Voice name","Voice protocol","Voice provider"))return Scene.Live;
        if(Is(key,"Input microphone","ASR server type","Listening model","Listening model format","Local ASR URL","Local ASR model",
            "Installed listening pack","Select a listening model","Speech threshold · lower for a quiet microphone","Pause before sending · milliseconds",
            "Voice processing location"))return Scene.Listening;
        if(Is(key,"Text-to-speech engine","Local TTS URL","Local TTS model","Local TTS voice","Speaking voice","Speaker ID","Installed speaking pack",
            "Select a speaking model","Speaking model format","Language for spoken replies","Let me interrupt MayBi while it speaks (use headphones)"))return Scene.Speaking;
        if(Is(key,"Assistant instructions","Conversation language · must match your models","Image input","Image replies",
            "Performance preference","Hardware template"))return Scene.Chat;
        return Scene.Connection;
    }

    internal static FrameworkElement Create(string key,FrameworkElement source,Settings s)
    {
        var palette=MayFinderAppearance.For(s);
        Brush ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:palette.Ink;
        Brush quiet=Accessibility.HighContrast?SystemColors.WindowTextBrush:palette.Muted;
        Brush accent=Accessibility.HighContrast?SystemColors.HighlightBrush:ThemePalette.AccentBrush(ThemeSurface.Settings, s);
        string value=Value(key,source);
        var ctx=new Ctx(ink,quiet,accent,palette.Line,key,value);

        var orb=new AssistantOrb{PreviewSettings=s,Character=s.PetCharacter,PreviewMode=true,Width=42,Height=42,ReduceMotion=true,VerticalAlignment=VerticalAlignment.Center};
        var header=new DockPanel{Margin=new(0,0,0,10)};
        orb.Margin=new(0,0,10,0);header.Children.Add(orb);
        var status=Chip(ctx,SceneTitle(SceneFor(key)),false);DockPanel.SetDock(status,Dock.Right);header.Children.Insert(0,status);
        var title=UI.Caption("May Ai",14,ink);title.FontWeight=FontWeights.SemiBold;title.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(title);

        FrameworkElement body=SceneFor(key) switch
        {
            Scene.Wake=>Wake(ctx,source),
            Scene.Live=>Live(ctx),
            Scene.Listening=>Listening(ctx,source),
            Scene.Speaking=>Speaking(ctx,source),
            Scene.Chat=>Chat(ctx,source),
            _=>Connection(ctx,source)
        };
        var root=new StackPanel{Children={header,body}};
        var frame=palette.Card(root,15);frame.Padding=new(14,12,14,14);
        ThemeInk.SetTone(frame,Accessibility.HighContrast?Tone.Fixed:palette.Light?Tone.Light:Tone.Dark);
        return frame;
    }

    private sealed record Ctx(Brush Ink,Brush Quiet,Brush Accent,Brush Line,string Key,string Value);

    private static string SceneTitle(Scene scene)=>Localization.Text(scene switch
    {
        Scene.Wake=>"Wake word",Scene.Live=>"Live voice",Scene.Listening=>"Speech recognition",
        Scene.Speaking=>"Voice replies",Scene.Chat=>"Chat",_=>"Connection"
    });

    private static string Value(string key,FrameworkElement source)
    {
        if(Is(key,"API key","API_SERVER_KEY · from Hermes, not the underlying LLM provider"))
            return source is TextBox {Text.Length:>0} or PasswordBox {Password.Length:>0}?"••••••••••":Localization.Text("Empty");
        // Endpoints stay private: the preview says a value is set, never which server.
        if(Is(key,"API base URL","Hermes API address","Local ASR URL","Local TTS URL","Realtime WebSocket URL")&&source is TextBox endpoint)
            return Localization.Text(endpoint.Text.Trim().Length>0?"Value entered":"Empty");
        return source switch
        {
            TextBox box=>box.Text.Trim().Length>0?Shorten(box.Text.Trim(),46):Localization.Text("Empty"),
            ComboBox {SelectedItem:AssistantProvider provider}=>provider.Name,
            _=>SettingEffectPreview.SelectedValue(source)
        };
    }

    private static string Shorten(string text,int max)=>text.Length<=max?text:text[..(max-1)]+"…";

    // A labelled box; the one matching the edited setting is outlined and shows the live value.
    private static Border Node(Ctx ctx,string label,string sample,params string[] keys)
    {
        bool active=keys.Any(k=>Is(ctx.Key,k));
        var caption=UI.Caption(label,10,ctx.Quiet);
        // A blank choice still shows a believable example rather than an empty box.
        string shown=active&&!string.IsNullOrWhiteSpace(ctx.Value)&&ctx.Value!=Localization.Text("Empty")?ctx.Value:sample;
        if(active&&shown==sample&&keys.Any(k=>k.Contains("key",StringComparison.OrdinalIgnoreCase)||k.Contains("KEY",StringComparison.Ordinal)))shown=Localization.Text("Empty");
        var text=UI.Text(shown,12,ctx.Ink);text.TextTrimming=TextTrimming.CharacterEllipsis;text.Margin=new(0,3,0,0);
        if(active)text.FontWeight=FontWeights.SemiBold;
        return new Border
        {
            Child=new StackPanel{Children={caption,text}},Padding=new(10,7,10,8),CornerRadius=new(10),
            BorderBrush=active?ctx.Accent:ctx.Line,BorderThickness=new(active?1.6:.7),
            Background=new SolidColorBrush(Color.FromArgb(active?(byte)38:(byte)18,255,255,255))
        };
    }

    private static Border Chip(Ctx ctx,string text,bool active)=>new()
    {
        Child=UI.Text(text,11,active?ctx.Ink:ctx.Quiet),Padding=new(9,3,9,4),CornerRadius=new(10),VerticalAlignment=VerticalAlignment.Center,
        BorderBrush=active?ctx.Accent:ctx.Line,BorderThickness=new(.8),Background=new SolidColorBrush(Color.FromArgb(20,255,255,255))
    };

    private static UIElement Arrow(Ctx ctx,string? label=null)
    {
        var panel=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(6,0,6,0)};
        if(label!=null){var l=UI.Text(label,9,ctx.Quiet);l.HorizontalAlignment=HorizontalAlignment.Center;panel.Children.Add(l);}
        var a=UI.Text("→",15,ctx.Quiet);a.HorizontalAlignment=HorizontalAlignment.Center;panel.Children.Add(a);
        return panel;
    }

    private static Grid Row(params UIElement[] cells)
    {
        var grid=new Grid();
        for(int i=0;i<cells.Length;i++)
        {
            grid.ColumnDefinitions.Add(new(){Width=cells[i] is Border?new GridLength(1,GridUnitType.Star):GridLength.Auto});
            Grid.SetColumn(cells[i],i);grid.Children.Add(cells[i]);
        }
        return grid;
    }

    private static Border Bubble(Ctx ctx,UIElement content,bool mine,bool active=false)=>new()
    {
        Child=content,Padding=new(11,7,11,8),Margin=new(mine?60:0,0,mine?0:60,6),MaxWidth=380,
        HorizontalAlignment=mine?HorizontalAlignment.Right:HorizontalAlignment.Left,
        CornerRadius=mine?new(12,12,3,12):new(12,12,12,3),
        Background=mine?new SolidColorBrush(Color.FromArgb(46,255,255,255)):new SolidColorBrush(Color.FromArgb(22,255,255,255)),
        BorderBrush=active?ctx.Accent:ctx.Line,BorderThickness=new(active?1.6:.6)
    };

    private static TextBlock Line(Ctx ctx,string text,double size=12)
    {
        var t=UI.Text(text,size,ctx.Ink);t.TextWrapping=TextWrapping.Wrap;return t;
    }

    private static FrameworkElement Wave(Ctx ctx,int bars,double height,double? threshold=null,bool accent=false,int seed=3)
    {
        var canvas=new Canvas{Height=height,Width=bars*6,ClipToBounds=true};
        for(int i=0;i<bars;i++)
        {
            double v=.25+.75*Math.Abs(Math.Sin(i*.55+seed)*Math.Cos(i*.21+seed*.7));
            var bar=new Rectangle{Width=3,Height=Math.Max(2,v*height),RadiusX=1.5,RadiusY=1.5,Fill=accent?ctx.Accent:ctx.Ink,Opacity=accent?.95:.7};
            Canvas.SetLeft(bar,i*6);Canvas.SetTop(bar,(height-bar.Height)/2);canvas.Children.Add(bar);
        }
        if(threshold is double t)
        {
            double y=height/2-t*height/2;
            foreach(double line in new[]{y,height-y})
            {
                var mark=new Rectangle{Width=bars*6,Height=1,Fill=ctx.Accent,Opacity=.9};Canvas.SetTop(mark,line);canvas.Children.Add(mark);
            }
        }
        return canvas;
    }

    private static FrameworkElement Connection(Ctx ctx,FrameworkElement source)
    {
        var row=Row(
            Node(ctx,Localization.Text("App"),"MayBi"),
            Arrow(ctx,Is(ctx.Key,"Chat API protocol")?ctx.Value:"HTTPS"),
            Node(ctx,Localization.Text("Provider"),"OpenRouter","Chat provider","Saved AI providers","Provider name","API base URL","Hermes API address",
                "Optional Hermes profile name","3 · Check the server and choose its advertised agent"),
            Arrow(ctx),
            Node(ctx,Localization.Text("Model"),"gpt-4.1-mini","Chat model"));
        var key=Node(ctx,Localization.Text("Access key"),"••••••••••","API key","API_SERVER_KEY · from Hermes, not the underlying LLM provider");
        key.Margin=new(0,8,0,0);
        var hint=UI.Caption(Is(ctx.Key,"Chat API protocol")?"Requests use this protocol.":"Chat uses this connection after you apply.",11,ctx.Quiet);
        hint.Margin=new(0,8,0,0);hint.TextWrapping=TextWrapping.Wrap;
        return new StackPanel{Children={row,key,hint}};
    }

    private static FrameworkElement Chat(Ctx ctx,FrameworkElement source)
    {
        var panel=new StackPanel();
        bool on=source is ToggleButton {IsChecked:true};
        if(Is(ctx.Key,"Assistant instructions"))
        {
            var note=Bubble(ctx,new StackPanel{Children={UI.Caption("Instructions",10,ctx.Quiet),Line(ctx,ctx.Value,11)}},false,true);
            note.HorizontalAlignment=HorizontalAlignment.Stretch;note.Margin=new(0,0,0,8);note.MaxWidth=double.PositiveInfinity;panel.Children.Add(note);
        }
        var question=new StackPanel();
        if(Is(ctx.Key,"Image input")&&on)question.Children.Add(Thumbnail(ctx));
        question.Children.Add(Line(ctx,Localization.Text(Is(ctx.Key,"Image input")?"What is in this picture?":"Plan a quiet evening for me")));
        panel.Children.Add(Bubble(ctx,question,true,Is(ctx.Key,"Image input")));
        var answer=new StackPanel();
        string reply=Is(ctx.Key,"Image input")
            ?(on?"A misty forest at dawn.":"I can only read text — images are not sent.")
            :Is(ctx.Key,"Image replies")
                ?(on?"Here is a sketch of the idea:":"Image replies are off, so I describe it in words.")
                :"Tea at 19:00, a short walk, then music and reading.";
        answer.Children.Add(Line(ctx,Localization.Text(reply)));
        if(Is(ctx.Key,"Image replies")&&on){var t=Thumbnail(ctx);t.Margin=new(0,6,0,0);answer.Children.Add(t);}
        if(Is(ctx.Key,"Conversation language · must match your models","Performance preference","Hardware template"))
        {
            var chip=Chip(ctx,ctx.Value,true);chip.HorizontalAlignment=HorizontalAlignment.Left;chip.Margin=new(0,6,0,0);answer.Children.Add(chip);
        }
        panel.Children.Add(Bubble(ctx,answer,false,Is(ctx.Key,"Image replies","Conversation language · must match your models","Performance preference","Hardware template")));
        return panel;
    }

    private static Border Thumbnail(Ctx ctx)=>new()
    {
        Width=96,Height=56,CornerRadius=new(7),Margin=new(0,0,0,6),HorizontalAlignment=HorizontalAlignment.Left,
        Background=new LinearGradientBrush(Color.FromRgb(58,66,96),Color.FromRgb(150,160,196),75),
        Child=new Path{Data=Geometry.Parse("M0,56 L30,24 L52,44 L70,30 L96,52 L96,56 Z"),Fill=new SolidColorBrush(Color.FromArgb(170,20,26,40))}
    };

    private static FrameworkElement Listening(Ctx ctx,FrameworkElement source)
    {
        double? threshold=Is(ctx.Key,"Speech threshold · lower for a quiet microphone")&&source is Slider s
            ?Math.Clamp((s.Value-s.Minimum)/Math.Max(.0001,s.Maximum-s.Minimum),.05,.95):null;
        var mic=Node(ctx,Localization.Text("Microphone"),Localization.Text("Default microphone"),"Input microphone","Voice processing location");
        var wave=new Border{Child=Wave(ctx,24,34,threshold,threshold!=null),Padding=new(8,4,8,4),VerticalAlignment=VerticalAlignment.Center};
        var model=Node(ctx,Localization.Text("Speech to text"),"Whisper small","ASR server type","Listening model","Listening model format","Local ASR URL",
            "Local ASR model","Installed listening pack","Select a listening model");
        var row=Row(mic,Arrow(ctx),wave,Arrow(ctx),model);
        var transcript=new StackPanel{Children={Line(ctx,Localization.Text("What's the weather tomorrow?"))}};
        if(Is(ctx.Key,"Pause before sending · milliseconds"))
        {
            var wait=Chip(ctx,Localization.Format("Sends after {0} ms of silence",source is Slider pause?Math.Round(pause.Value).ToString(System.Globalization.CultureInfo.CurrentCulture):ctx.Value),true);wait.Margin=new(0,6,0,0);wait.HorizontalAlignment=HorizontalAlignment.Left;
            transcript.Children.Add(wait);
        }
        var bubble=Bubble(ctx,transcript,true,Is(ctx.Key,"Pause before sending · milliseconds"));bubble.Margin=new(60,10,0,0);
        return new StackPanel{Children={row,bubble}};
    }

    private static FrameworkElement Speaking(Ctx ctx,FrameworkElement source)
    {
        var reply=new StackPanel{Children={Line(ctx,Localization.Text("Tomorrow will be cloudy, around 4 degrees."))}};
        var wave=Wave(ctx,30,22,null,true,7);((FrameworkElement)wave).Margin=new(0,7,0,0);reply.Children.Add(wave);
        var panel=new StackPanel();
        panel.Children.Add(Bubble(ctx,reply,false));
        if(Is(ctx.Key,"Let me interrupt MayBi while it speaks (use headphones)"))
        {
            bool on=source is ToggleButton {IsChecked:true};
            panel.Children.Add(Bubble(ctx,Line(ctx,Localization.Text(on?"Stop — thanks!":"(waits until the reply ends)")),true,true));
        }
        var voice=Row(
            Node(ctx,Localization.Text("Engine"),"Piper","Text-to-speech engine","Local TTS URL","Local TTS model","Installed speaking pack","Select a speaking model","Speaking model format"),
            Arrow(ctx),
            Node(ctx,Localization.Text("Voice"),"Irina","Speaking voice","Local TTS voice","Speaker ID","Language for spoken replies"));
        voice.Margin=new(0,4,0,0);panel.Children.Add(voice);
        return panel;
    }

    private static FrameworkElement Wake(Ctx ctx,FrameworkElement source)
    {
        string phrase=Is(ctx.Key,"Wake phrase")?ctx.Value:Localization.Text("Hey May Ai");
        var said=Bubble(ctx,new StackPanel{Children={UI.Caption("You say",10,ctx.Quiet),Line(ctx,"«"+phrase+"»",15)}},true,Is(ctx.Key,"Wake phrase","Wake recognition language"));
        double level=.78,need=.6;
        if(source is Slider s)need=Math.Clamp((s.Value-s.Minimum)/Math.Max(.0001,s.Maximum-s.Minimum),0,1);
        var meter=new Grid{Height=8,Margin=new(0,8,0,4)};
        meter.Children.Add(new Border{CornerRadius=new(4),Background=new SolidColorBrush(Color.FromArgb(40,255,255,255))});
        meter.Children.Add(new Border{CornerRadius=new(4),Background=ctx.Accent,HorizontalAlignment=HorizontalAlignment.Left,Width=0,Tag=level});
        var marker=new Rectangle{Width=2,Fill=ctx.Ink,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(0,-3,0,-3)};meter.Children.Add(marker);
        meter.SizeChanged+=(_,_)=>
        {
            ((Border)meter.Children[1]).Width=meter.ActualWidth*level;
            marker.Margin=new(meter.ActualWidth*need-1,-3,0,-3);
        };
        bool opens=level>=need;
        var caption=UI.Caption(Localization.Format("Heard with {0}% confidence, needs {1}%",Math.Round(level*100),Math.Round(need*100)),11,ctx.Quiet);
        var result=Chip(ctx,Localization.Text(opens?"Voice opens":"Ignored — not confident enough"),true);
        result.HorizontalAlignment=HorizontalAlignment.Left;result.Margin=new(0,6,0,0);
        if(Is(ctx.Key,"Wake recognition language")&&!string.IsNullOrWhiteSpace(ctx.Value)){var lang=Chip(ctx,ctx.Value,true);lang.HorizontalAlignment=HorizontalAlignment.Right;said.Margin=new(60,0,0,4);
            return new StackPanel{Children={said,lang,meter,caption,result}};}
        return new StackPanel{Children={said,meter,caption,result}};
    }

    private static FrameworkElement Live(Ctx ctx)
    {
        var you=new StackPanel{Children={UI.Caption("You",10,ctx.Quiet),Wave(ctx,18,22,null,false,2)}};
        var reply=new StackPanel{Children={UI.Caption("May Ai",10,ctx.Quiet),Wave(ctx,18,22,null,true,9)}};
        var talk=Row(new Border{Child=you,Padding=new(10,6,10,6)},Arrow(ctx,"⇄"),new Border{Child=reply,Padding=new(10,6,10,6)});
        var link=Row(
            Node(ctx,Localization.Text("Live connection"),"wss://…/realtime","Realtime WebSocket URL","Voice protocol","Voice provider"),
            Arrow(ctx),
            Node(ctx,Localization.Text("Model"),"gpt-realtime","Realtime model"),
            Arrow(ctx),
            Node(ctx,Localization.Text("Voice"),"alloy","Voice name"));
        link.Margin=new(0,8,0,0);
        return new StackPanel{Children={talk,link}};
    }
}
