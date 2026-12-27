using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class StartIconDiagnostics
{
    private static bool OnlyIconPixels(CornerStartWindow menu,string style)
    {
        var icon=Diagnostics.Descendants(menu).OfType<FrameworkElement>()
            .Single(element=>AutomationProperties.GetAutomationId(element)=="MayBiStartIcon:"+style);
        var bounds=new Rect(icon.TranslatePoint(new Point(),menu),icon.RenderSize);
        // Leave one DIP for antialiasing at a fractional monitor position.
        bounds.Inflate(1,1);
        int width=Math.Max(1,(int)Math.Ceiling(menu.ActualWidth)),height=Math.Max(1,(int)Math.Ceiling(menu.ActualHeight));
        var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);image.Render(menu);
        var pixels=new byte[width*height*4];image.CopyPixels(pixels,width*4,0);
        bool hasIcon=false;
        for(int y=0;y<height;y++)for(int x=0;x<width;x++)
        {
            if(pixels[(y*width+x)*4+3]==0)continue;
            if(!bounds.Contains(new Point(x+.5,y+.5)))return false;
            hasIcon=true;
        }
        return hasIcon;
    }

    private static async Task CheckSpark(App app,CornerStartWindow menu,Button trigger,string directory,Action<string,bool> check)
    {
        var preferences=app.Settings;
        var original=(preferences.StartMenuCorner,preferences.ReduceMotion,preferences.AnimationMs);
        var backdrop=UI.Brush("#59616D");

        CornerStartSpark? FindSpark()=>Diagnostics.Descendants(menu).OfType<CornerStartSpark>().SingleOrDefault();
        static bool NeutralFeet(CornerStartSpark spark)=>Math.Abs(spark.LeftFootSwing)<.1&&Math.Abs(spark.RightFootSwing)<.1;
        static bool NeutralFace(CornerStartSpark spark)=>Math.Abs(spark.HeadTurn)<.1&&Math.Abs(spark.LookOffset)<.1;
        Point Center(FrameworkElement element)=>element.TranslatePoint(new Point(element.ActualWidth/2,element.ActualHeight/2),menu);
        bool Visible(CornerStartSpark spark)
        {
            if(!spark.IsVisible||spark.ActualWidth<=0||spark.ActualHeight<=0)return false;
            for(DependencyObject? parent=spark;parent!=null;parent=VisualTreeHelper.GetParent(parent))
                if(parent is UIElement element&&element.Opacity<.5)return false;
            return menu.Contour.FillContains(Center(spark));
        }
        void Configure(string corner,bool reduced)
        {
            preferences.StartMenuCorner=corner;
            preferences.ReduceMotion=reduced;
            Motion.Configure(preferences);
            menu.ApplySettings();
            menu.UpdateLayout();
        }

        try
        {
            preferences.AnimationMs=300;
            Configure("TopLeft",false);
            var spark=FindSpark();
            check("Spark's collapsed trigger renders the pet in the upper left",
                spark!=null&&Visible(spark)&&NeutralFace(spark)&&NeutralFeet(spark)
                &&Center(spark).X<menu.ActualWidth/4&&Center(spark).Y<menu.ActualHeight/4);
            if(spark==null)return;

            check("Spark launcher can be clicked on the actual character",menu.DropReceivesInput(Center(spark)));
            var closedRegion=MayFinderGlass.Inspect(menu);
            check("The native Start window keeps the upper-left Spark and leaves the closed menu area out",
                closedRegion.Valid&&!closedRegion.TopLeft&&!closedRegion.Center&&
                !menu.DropReceivesInput(new Point(1,1)));
            StartVisualDiagnostics.Save(menu,Path.Combine(directory,"start-spark-top-left-closed.png"),backdrop:backdrop);

            if(Motion.Enabled)
            {
                menu.Hover(true);
                bool moving=await WaitFor(()=>spark.LeftFootSwing*spark.RightFootSwing < -1);
                check("Hover swings Spark's feet in opposite phases while the head stays at rest",moving&&NeutralFace(spark));
                StartVisualDiagnostics.Save(menu,Path.Combine(directory,"start-spark-top-left-hover.png"),backdrop:backdrop);
                menu.Hover(false);
                check("Leaving Spark cancels the swing and returns both feet to rest",await WaitFor(()=>NeutralFeet(spark)));
            }
            else
            {
                menu.Hover(true);
                await Task.Delay(120);
                check("Spark respects the system animation setting on hover",NeutralFeet(spark));
                menu.Hover(false);
            }

            menu.Open(false);
            bool opened=await WaitFor(()=>menu.RevealProgress==1&&spark.HeadTurn>2&&spark.LookOffset>2);
            await Task.Delay(50);
            menu.UpdateLayout();
            check("Opening to the right turns Spark's head and gaze without hiding or replacing it",
                opened&&menu.IsOpen&&ReferenceEquals(FindSpark(),spark)&&Visible(spark)&&Center(spark).X<Center(menu.SearchBox).X);
            var close=Diagnostics.Descendants(menu).OfType<Button>()
                .Single(button=>AutomationProperties.GetName(button)==Localization.Text("Collapse Start"));
            check("Spark leaves the open menu header inside the window",
                close.TranslatePoint(new Point(),menu).Y>=0);
            StartVisualDiagnostics.Save(menu,Path.Combine(directory,"start-spark-top-left-open.png"),backdrop:backdrop);
            check("Spark remains a real trigger next to the open menu",menu.DropReceivesInput(Center(spark)));
            var openRegion=MayFinderGlass.Inspect(menu);
            check("The native Start window includes both Spark and the open panel",
                openRegion.Valid&&!openRegion.TopLeft&&openRegion.Center);

            trigger.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("A second click closes Start and returns Spark to the relaxed pose",
                await WaitFor(()=>!menu.IsOpen&&menu.RevealProgress<.01&&NeutralFace(spark)&&NeutralFeet(spark)));

            Configure("TopRight",true);
            var mirrored=FindSpark();
            check("Spark is also visible with reduced motion before opening",mirrored!=null&&Visible(mirrored)&&NeutralFace(mirrored));
            var mirroredRegion=MayFinderGlass.Inspect(menu);
            check("The native Spark region follows the upper-right corner",
                mirroredRegion.Valid&&!mirroredRegion.TopRight&&!mirroredRegion.Center&&
                !menu.DropReceivesInput(new Point(menu.Width-1,1)));
            if(mirrored==null)return;

            menu.Hover(true);
            await Task.Delay(120);
            check("Reduced motion keeps Spark's feet still on hover",NeutralFeet(mirrored));
            menu.Open(false);
            menu.UpdateLayout();
            check("The right-corner Spark immediately looks left toward its open menu in reduced motion",
                menu.IsOpen&&menu.RevealProgress==1&&mirrored.HeadTurn < -2&&mirrored.LookOffset < -2&&NeutralFeet(mirrored)
                &&Visible(mirrored)&&Center(mirrored).X>Center(menu.SearchBox).X);
            StartVisualDiagnostics.Save(menu,Path.Combine(directory,"start-spark-top-right-open-reduced-motion.png"),backdrop:backdrop);
            menu.Collapse();
            check("Closing Start immediately resets Spark in reduced motion",NeutralFace(mirrored)&&NeutralFeet(mirrored));
        }
        finally
        {
            menu.Hover(false);
            menu.Collapse();
            (preferences.StartMenuCorner,preferences.ReduceMotion,preferences.AnimationMs)=original;
            Motion.Configure(preferences);
            menu.ApplySettings();
        }

        static async Task<bool> WaitFor(Func<bool> ready)
        {
            var timeout=System.Diagnostics.Stopwatch.StartNew();
            while(!ready()&&timeout.ElapsedMilliseconds<1500)
                await Task.Delay(25);
            return ready();
        }
    }

    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Start icon fixtures require an isolated profile.");
        var preferences=app.Settings;
        var previous=(preferences.StartMenuEnabled,preferences.ReduceMotion,preferences.StartMenuIconStyle,preferences.SettingsShowAll,preferences.StartMenuCorner);
        preferences.StartMenuEnabled=true;preferences.StartMenuCorner="TopLeft";preferences.ReduceMotion=true;preferences.SettingsShowAll=true;app.ChangeSettings();
        var window=new SettingsWindow(app){Width=1120,Height=850,ShowActivated=false};
        var menu=new CornerStartWindow(app,true);
        static bool Has(DependencyObject parent,string id)=>Diagnostics.Descendants(parent).OfType<FrameworkElement>()
            .Any(element=>AutomationProperties.GetAutomationId(element)==id&&element.IsVisible);
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Button Action(string id)=>Diagnostics.Descendants(window).OfType<Button>().First(button=>UI.Identity(button)==id);
        Button Tile(string id)=>SettingsWindow.SettingTree(window).OfType<Button>().First(tile=>tile.IsVisible&&UI.Identity(tile)==id);
        bool Chosen(string id)=>AutomationProperties.GetItemStatus(Tile(id)).Length>0;
        string[] characters=["StartCharacter.Island","StartCharacter.Own","StartIconOption.Concept10","StartCharacter.Windows"];
        // The three Windows colors appear once the Windows icon is chosen.
        async Task Choose(string style)
        {
            bool windows=style.StartsWith("Windows",StringComparison.Ordinal);
            Click(Tile(windows?"StartCharacter.Windows":style==CornerStartIcon.SparkStyle?"StartCharacter.Own":"StartIconOption."+style));
            await Task.Delay(70);window.UpdateLayout();
            if(!windows)return;
            Click(Tile("StartIconOption."+style));await Task.Delay(70);window.UpdateLayout();
        }
        async Task OpenChoice()
        {
            window.OpenSettingsSearchResult(new("Start icon","StartPet","Start mascot","Start icon",""));
            await Task.Delay(120);window.UpdateLayout();
        }
        try
        {
            window.Show();await OpenChoice();
            check("Start shows four characters for its corner",characters.All(id=>Tile(id).IsVisible)&&characters.Count(Chosen)==1);
            await Choose("WindowsBlue");
            check("The Windows icon offers its three colors",new[]{"WindowsBlue","WindowsGray","WindowsGlass"}.All(style=>Tile("StartIconOption."+style).IsVisible));
            check("Changing the Start icon does not apply a draft immediately",preferences.StartMenuIconStyle==previous.StartMenuIconStyle);
            Click(Action("Discard changes"));await OpenChoice();
            check("Discard restores the applied Start icon",!Chosen("StartCharacter.Windows")||previous.StartMenuIconStyle.StartsWith("Windows",StringComparison.Ordinal));
            menu.Show();
            foreach(string style in CornerStartIcon.Styles)
            {
                await Choose(style);
                await Task.Delay(120);window.UpdateLayout();
                check("The draft scene uses the chosen Start icon: "+style,Has(window,"MayBiStartIcon:"+style));
                StartVisualDiagnostics.Save(window,Path.Combine(directory,"start-icon-settings-"+style+".png"));
                Click(Action("Apply changes"));await Task.Delay(100);menu.ApplySettings();menu.UpdateLayout();
                var trigger=Diagnostics.Descendants(menu).OfType<Button>().First(button=>UI.Identity(button)=="Open MayBi Start");
                check("Apply saves and renders the chosen icon on the collapsed Start corner: "+style,
                    app.Store.Load<Settings>("settings").StartMenuIconStyle==style&&!menu.IsOpen&&Has(trigger,"MayBiStartIcon:"+style));
                foreach(string corner in CornerStartLayout.Corners)
                {
                    preferences.StartMenuCorner=corner;menu.ApplySettings();menu.UpdateLayout();
                    string fixture=style+"-"+corner;
                    check("Collapsed Start paints only its own icon, with no corner backing: "+fixture,OnlyIconPixels(menu,style));
                    var hitPoint=new Point(CornerStartLayout.Left(corner)?25:menu.Width-25,CornerStartLayout.Top(corner)?25:menu.Height-25);
                    check("Unbacked Start keeps its shaped click target: "+fixture,
                        menu.DropReceivesInput(hitPoint)&&!menu.Contour.FillContains(new Point(menu.Width/2,menu.Height/2)));
                    StartVisualDiagnostics.Save(menu,Path.Combine(directory,"start-icon-corner-"+fixture+".png"));
                    menu.Hover(true);menu.UpdateLayout();
                    check("Hover keeps the collapsed Start backing transparent: "+fixture,OnlyIconPixels(menu,style));
                    menu.Hover(false);menu.UpdateLayout();
                }
                preferences.StartMenuCorner="TopLeft";menu.ApplySettings();menu.UpdateLayout();
                StartVisualDiagnostics.Save(menu,Path.Combine(directory,"start-icon-corner-"+style+".png"));
                Click(trigger);menu.UpdateLayout();
                check("The unbacked Start icon still opens the full surface: "+style,
                    menu.IsOpen&&menu.RevealProgress==1&&Diagnostics.Descendants(menu).OfType<System.Windows.Shapes.Path>().Any(path=>path.IsVisible&&path.Opacity==1&&path.Fill!=null));
                menu.Collapse();menu.UpdateLayout();
                check("Collapsing Start removes the backing again: "+style,!menu.IsOpen&&OnlyIconPixels(menu,style));
                if(style=="Spark")await CheckSpark(app,menu,trigger,directory,check);
                await OpenChoice();
            }
            menu.Open(false);await Task.Delay(110);menu.UpdateLayout();
            var header=Diagnostics.Descendants(menu).OfType<Button>().First(button=>UI.Identity(button)=="Talk to the drop");
            check("Expanded Start header keeps its original branding",
                menu.IsOpen&&header.IsVisible&&CornerStartIcon.Styles.All(style=>!Has(header,"MayBiStartIcon:"+style)));
            var iconSize=new Size(54,54);
            double galleryWidth=CornerStartIcon.Styles.Length*165;
            var grid=new UniformGrid{Rows=1,Columns=CornerStartIcon.Styles.Length,Width=galleryWidth,Height=130,Background=UI.Brush("#1A1C20")};
            foreach(string style in CornerStartIcon.Styles)
            {
                var sample=preferences.CopyForPreview();sample.StartMenuIconStyle=style;
                var glyph=CornerStartIcon.Create(sample,iconSize.Width,System.Windows.Media.Brushes.White);
                var caption=UI.Caption(style switch
                {
                    "Spark"=>"Spark","Concept10"=>"MayBi · concept 10","WindowsBlue"=>"Windows · blue",
                    "WindowsGray"=>"Windows · gray",_=>"Windows · glass"
                },13,System.Windows.Media.Brushes.White);
                caption.HorizontalAlignment=HorizontalAlignment.Center;caption.Margin=new(0,13,0,0);
                grid.Children.Add(new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={glyph,caption}});
            }
            grid.Measure(new Size(galleryWidth,130));grid.Arrange(new Rect(0,0,galleryWidth,130));grid.UpdateLayout();
            StartVisualDiagnostics.Save(grid,Path.Combine(directory,"start-icons.png"));
        }
        finally
        {
            menu.DisposeMenu();window.Close();
            (preferences.StartMenuEnabled,preferences.ReduceMotion,preferences.StartMenuIconStyle,preferences.SettingsShowAll,preferences.StartMenuCorner)=previous;
            app.ChangeSettings();
        }
    }
}
