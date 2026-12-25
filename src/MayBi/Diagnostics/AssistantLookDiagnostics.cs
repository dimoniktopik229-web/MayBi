using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// The chat of the approved mockup mk42-ai as the app draws it. No provider is called.
// profile: --diagnostics <dir> --isolated-diagnostics --assistant-look-only
internal static class AssistantLookDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        var ai=app.Assistant;var backdrop=new LinearGradientBrush(Color.FromRgb(0x8C,0x6E,0x5B),Color.FromRgb(0x4A,0x30,0x28),90);backdrop.Freeze();
        var provider=new AssistantProvider{Name="Ollama",Model="Llama 3.2",BaseUrl="http://localhost:11434/v1/",Vision=true};
        ai.Options.Providers.Add(provider);ai.Options.SelectedProvider=provider.Id;ai.Options.Enabled=true;ai.SaveOptions();
        app.Settings.PetSparkAccessories=true;app.Settings.PetSparkAccessoryMode="Manual";app.Settings.PetSparkAccessory="NewYear";
        void State(AssistantState state){typeof(AssistantRuntime).GetField("state",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(ai,state);typeof(AssistantRuntime).GetMethod("Notify",BindingFlags.Instance|BindingFlags.NonPublic,Type.EmptyTypes)!.Invoke(ai,null);}
        async Task Picture(string name,bool talk,string draft)
        {
            var window=new AssistantWindow(app){ShowActivated=false};window.Show();await Task.Delay(700);
            try
            {
                window.Chat.Editor.Text=draft;await Task.Delay(400);
                if(talk)check("The chat shows both sides and the dots: "+name,Diagnostics.Descendants(window).OfType<AssistantOrb>().Count()>=3);
                check("Nothing in the chat is cut at the sides: "+name,Diagnostics.Descendants(window).OfType<Button>().Where(button=>button.IsVisible).All(button=>{var place=button.TransformToAncestor(window).TransformBounds(new Rect(button.RenderSize));return place.Left>=0&&place.Right<=window.ActualWidth+.5;}));
                StartVisualDiagnostics.Save(window,Path.Combine(directory,name+".png"),2,backdrop);
            }
            finally{window.Close();}
        }
        string style=app.Settings.MayFinderStyle;
        foreach(string look in new[]{"Glass","Dark","Light"})
        {
            app.Settings.MayFinderStyle=look;app.ChangeSettings();ai.Conversation.Clear();State(AssistantState.Idle);
            await Picture("may-ai-empty-"+look.ToLowerInvariant(),false,"Привет");
            ai.Conversation.Record("user","Как освободить место на диске D?");
            ai.Conversation.Record("assistant","Начни с самого большого:\n1. Загрузки, 18 ГБ старых файлов\n2. Кэш обоев, 6 ГБ\n3. Корзина, 1,2 ГБ");
            typeof(AssistantConversation).GetMethod("Add",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(ai.Conversation,[new AssistantMessage("user","А где это снято?",Attachments:[new("Фото.png","image/png","data:image/png;base64,"+Convert.ToBase64String(Photo()))])]);
            State(AssistantState.Thinking);
            await Picture("may-ai-chat-"+look.ToLowerInvariant(),true,"");
        }
        ai.Conversation.Clear();State(AssistantState.Idle);app.Settings.MayFinderStyle=style;app.ChangeSettings();
    }
    private static byte[] Photo()
    {
        var visual=new DrawingVisual();
        using(var drawing=visual.RenderOpen())
        {
            drawing.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x5E,0x9B,0xE0),Color.FromRgb(0xF2,0xB4,0x9E),90),null,new Rect(0,0,920,300));
            drawing.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0xD8,0x9C,0xA0),Color.FromRgb(0x3A,0x4A,0x6A),90),null,new Rect(0,300,920,196));
            drawing.DrawRectangle(UI.Brush("#22301F"),null,new Rect(0,262,920,44));
        }
        var image=new RenderTargetBitmap(920,496,96,96,PixelFormats.Pbgra32);image.Render(visual);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using var stream=new MemoryStream();png.Save(stream);return stream.ToArray();
    }
}
