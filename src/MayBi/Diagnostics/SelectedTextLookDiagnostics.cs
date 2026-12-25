using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// The buttons over selected text and the four cards under it, as in the approved mockup mk42-sel. Nothing is selected and no provider is called.
// profile: --diagnostics <dir> --isolated-diagnostics --selected-text-look-only
internal static class SelectedTextLookDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        app.Settings.PetSparkAccessories=false;string style=app.Settings.MayFinderStyle;
        var page=new SolidColorBrush(Color.FromRgb(0xFA,0xFA,0xFA));page.Freeze();
        var read=new SelectedTextTranslation(SelectedTextTranslationStatus.Ready,"На рассвете вода так спокойна, что кажется, будто гора стоит дважды.","English","Russian","llama3.2",true);
        var write=new SelectedTextTranslation(SelectedTextTranslationStatus.Ready,"Shall we go to the lake on Saturday? I'll bring a tent and a camera.","Russian","English","llama3.2",true);
        string model=AssistantLook.Model(new AssistantProvider{Name="Ollama",Model="Llama 3.2",BaseUrl="http://localhost:11434/v1/"});
        foreach(string theme in new[]{"Glass","Dark","Light"})
        {
            app.Settings.MayFinderStyle=theme;app.ChangeSettings();
            async Task Picture(string name,Func<SelectedTextLook,FrameworkElement?> card)
            {
                var look=new SelectedTextLook();var buttons=SelectedTextBar.Buttons(look,()=>{},()=>{},()=>{},()=>{});buttons.View.HorizontalAlignment=HorizontalAlignment.Right;
                var body=new StackPanel{Children={buttons.View}};if(card(look) is {} under){look.Choose(buttons.Translate,true);body.Children.Add(under);}
                var window=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,ShowActivated=false,ShowInTaskbar=false,Background=page,Content=body,Left=20,Top=20};
                ThemeInk.SetTone(window,Tone.Fixed);window.Show();await Task.Delay(500);
                try
                {
                    string file="selected-text-"+name+"-"+theme.ToLowerInvariant();
                    check("Every button fits its words: "+file,Diagnostics.Descendants(window).OfType<Button>().All(button=>button.ActualWidth>0&&Diagnostics.Descendants(button).OfType<TextBlock>().All(words=>words.DesiredSize.Width<=button.ActualWidth)));
                    check("The buttons never take the focus: "+file,Diagnostics.Descendants(window).OfType<Button>().All(button=>!button.Focusable));
                    StartVisualDiagnostics.Save(window,Path.Combine(directory,file+".png"),2,page);
                }
                finally{window.Close();}
            }
            await Picture("buttons",_=>null);
            await Picture("reading",look=>SelectedTextBar.Translation(look,read,model,null,()=>{}));
            await Picture("writing",look=>SelectedTextBar.Translation(look,write,model,()=>{},()=>{}));
            await Picture("no-model",look=>SelectedTextBar.Connect(look,()=>{}));
            if(theme!="Glass")continue;
            await Picture("waiting",look=>SelectedTextBar.Waiting(look,model));
            await Picture("note",look=>SelectedTextBar.Note(look,Localization.Text("The program did not take the text. Copy the translation and paste it yourself.")));
        }
        app.Settings.MayFinderStyle=style;app.ChangeSettings();
    }
}
