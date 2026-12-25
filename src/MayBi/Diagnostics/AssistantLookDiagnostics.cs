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
        var ai=app.Assistant;app.Settings.UiLanguage="ru";Localization.Configure(app.Settings);
        var screen=System.Windows.Forms.Screen.PrimaryScreen!.Bounds;var monitor=new Rect(screen.X,screen.Y,screen.Width,screen.Height);var desktop=Lake(screen.Width,screen.Height);
        // The part of the desktop picture that lies behind the window.
        Brush Behind(Window window)
        {
            var a=window.PointToScreen(new Point(0,0));var b=window.PointToScreen(new Point(window.ActualWidth,window.ActualHeight));
            return new ImageBrush(desktop){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(a.X-monitor.X,a.Y-monitor.Y,b.X-a.X,b.Y-a.Y),Stretch=Stretch.Fill};
        }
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
                StartVisualDiagnostics.Save(window,Path.Combine(directory,name+".png"),2,Behind(window));
            }
            finally{window.Close();}
        }
        string style=app.Settings.MayFinderStyle;
        foreach(string look in new[]{"Glass","Dark","Light"})
        {
            // Dark: the same frame without the lens, as over another program.
            app.Settings.MayFinderStyle=look;app.Settings.LiquidGlass=look!="Dark";app.ChangeSettings();LiquidGlass.Pin(desktop,null,monitor);ai.Conversation.Clear();State(AssistantState.Idle);
            await Picture("may-ai-empty-"+look.ToLowerInvariant(),false,"Привет");
            ai.Conversation.Record("user","Как освободить место на диске D?");
            ai.Conversation.Record("assistant","Начни с самого большого:\n1. Загрузки, 18 ГБ старых файлов\n2. Кэш обоев, 6 ГБ\n3. Корзина, 1,2 ГБ");
            typeof(AssistantConversation).GetMethod("Add",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(ai.Conversation,[new AssistantMessage("user","А где это снято?",Attachments:[new("Фото.png","image/png","data:image/png;base64,"+Convert.ToBase64String(Photo()))])]);
            State(AssistantState.Thinking);
            await Picture("may-ai-chat-"+look.ToLowerInvariant(),true,"");
        }
        ai.Conversation.Clear();State(AssistantState.Idle);app.Settings.MayFinderStyle=style;app.Settings.LiquidGlass=false;LiquidGlass.Pin(null,null,monitor);app.ChangeSettings();
    }
    // An evening lake with a shore, reeds and light on the water: enough lines to see where the lens bends them.
    internal static BitmapSource Lake(int width,int height)
    {
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(width/1920d,height/1080d));
            Brush Down(string from,string to)=>new LinearGradientBrush((Color)ColorConverter.ConvertFromString(from),(Color)ColorConverter.ConvertFromString(to),90);
            dc.DrawRectangle(Down("#6E7FA8","#F0A987"),null,new Rect(0,0,1920,560));dc.DrawRectangle(Down("#D98F78","#2F3A58"),null,new Rect(0,555,1920,525));
            dc.DrawEllipse(UI.Brush("#FFE2B8"),null,new(1180,430),58,58);
            void Hills(double top,string color,int seed)
            {
                var shape=new StreamGeometry();using(var draw=shape.Open()){draw.BeginFigure(new(0,560),true,true);for(int x=0;x<=1920;x+=24)draw.LineTo(new(x,top+46*Math.Sin(x*.0043+seed)+17*Math.Sin(x*.017+seed*2)),true,true);draw.LineTo(new(1920,560),true,true);}
                dc.DrawGeometry(UI.Brush(color),null,shape);
            }
            Hills(420,"#7C6682",1);Hills(480,"#4A4258",3);Hills(520,"#28293A",5);
            var random=new Random(7);
            for(int i=0;i<260;i++){double y=575+random.NextDouble()*500,x=random.NextDouble()*1920;dc.DrawLine(new Pen(UI.Brush(i%3==0?"#66FFD9B0":"#33FFFFFF"),1.5+y/700),new(x,y),new(x+30+random.NextDouble()*110,y));}
            for(int i=0;i<70;i++){double x=random.NextDouble()*1920,h=60+random.NextDouble()*150;dc.DrawLine(new Pen(UI.Brush("#D8161B26"),3),new(x,1080),new(x+random.NextDouble()*26-13,1080-h));}
        }
        var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);image.Render(visual);image.Freeze();return image;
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
