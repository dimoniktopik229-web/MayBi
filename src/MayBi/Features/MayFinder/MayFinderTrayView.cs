using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// Only Explorer's actual notification registrations populate this view. The
// buttons forward the registered application's own actions through the backend.
internal sealed class MayFinderTrayView : StackPanel, IDisposable
{
    private readonly Func<Task<MayFinderTraySnapshot>> load;
    private readonly Func<MayFinderTrayItem,bool,Point,Task<bool>> invoke;
    private readonly Action completed;
    private readonly StackPanel rows=new();
    private readonly TextBlock status=UI.Text("",11,MayFinderAppearance.Muted);
    private readonly Button apps,system,refresh;
    private readonly Button windowsArea,restartExplorer;
    private readonly Border contextFailure=new(){CornerRadius=new(10),Padding=new(8),Margin=new(4,2,4,7)};
    private readonly Func<bool>? showWindowsArea;
    private IReadOnlyList<MayFinderTrayItem> items=Array.Empty<MayFinderTrayItem>();
    private bool systemSelected,disposed,busy,loaded;
    private int generation,statusGeneration;
    private string persistentStatus="";

    internal MayFinderTrayView(bool diagnostics,Action completed,Action<TrayContextTarget,Point>? contextReady=null,Func<bool>? showWindowsArea=null)
        : this(()=>diagnostics?Task.FromResult(DiagnosticSnapshot()):MayFinderTrayBackend.Load(false),
            (item,context,point)=>MayFinderTrayBackend.Invoke(item,context,point,diagnostics,target=>contextReady?.Invoke(target,point)),completed,diagnostics?null:showWindowsArea){}

    private static MayFinderTraySnapshot DiagnosticSnapshot()
    {
        // This branch is used only by the isolated diagnostic profile. These
        // generated assets identify fixtures, never installed applications.
        ImageSource Icon(string color)
        {
            var drawing=new DrawingGroup();
            drawing.Children.Add(new GeometryDrawing(UI.Brush(color),null,new EllipseGeometry(new Point(12,12),11,11)));
            drawing.Children.Add(new GeometryDrawing(Brushes.White,null,Geometry.Parse("M7,12 L12,5 17,12 12,19 Z")));
            var image=new DrawingImage(drawing);image.Freeze();return image;
        }
        return new(new MayFinderTrayItem[]{
            new("synthetic-a","Synthetic tray A","",Icon("#4B8BC7"),false,false,false),
            new("synthetic-b","Synthetic tray B · long title for layout verification","",Icon("#7883BB"),false,false,false),
            new("synthetic-c","Synthetic tray C","",Icon("#438F8D"),false,false,false),
            new("synthetic-system","Synthetic system icon","",Icon("#688AAB"),true,false,false)
        },"Synthetic tray icons. System actions are disabled.");
    }

    internal MayFinderTrayView(Func<Task<MayFinderTraySnapshot>> load,
        Func<MayFinderTrayItem,bool,Point,Task<bool>> invoke,Action completed,Func<bool>? showWindowsArea=null)
    {
        this.load=load;this.invoke=invoke;this.completed=completed;this.showWindowsArea=showWindowsArea;
        var tabs=new UniformGrid{Columns=2};
        apps=CaptionButton("Tray applications",()=>Select(false));
        system=CaptionButton("Tray system icons",()=>Select(true));
        apps.FontSize=system.FontSize=11;apps.MinHeight=system.MinHeight=27;
        tabs.Children.Add(apps);tabs.Children.Add(system);
        Children.Add(new Border{Background=MayFinderAppearance.Tile,CornerRadius=new(11),Padding=new(3),Margin=new(0,0,0,8),Child=tabs});
        Children.Add(rows);
        var footer=new Grid{Margin=new(1,8,0,0)};
        footer.ColumnDefinitions.Add(new());footer.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        status.TextWrapping=TextWrapping.Wrap;status.Margin=new(0,0,8,0);footer.Children.Add(status);
        AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
        refresh=CaptionButton("Refresh tray icons",()=>_ = Refresh());refresh.Width=27;refresh.Height=27;refresh.MinHeight=0;refresh.Padding=new(6);
        refresh.Content=Icons.Create("reset",14,MayFinderAppearance.Ink);refresh.ToolTip=Localization.Text("Refresh tray icons");
        Grid.SetColumn(refresh,1);footer.Children.Add(refresh);Children.Add(footer);
        windowsArea=CaptionButton("Show Windows taskbar",()=>
        {
            if(disposed||this.showWindowsArea==null)return;
            bool shown=false;try{shown=this.showWindowsArea();}catch{}
            SetStatus(shown?"Windows taskbar is visible. Open the icon menu in its notification area.":"Windows taskbar could not be shown. Use your taskbar recovery shortcut.");
            completed();
        });
        windowsArea.Visibility=Visibility.Collapsed;windowsArea.Margin=new(0,6,0,0);
        windowsArea.ToolTip=Localization.Text("Open the icon menu in Windows notification area. Hidden icons are under its arrow.");
        AutomationProperties.SetAutomationId(windowsArea,"ShowWindowsNotificationArea");
        var failureContent=new StackPanel();
        var failureText=UI.Caption("MayBi could not open this menu directly.",12,MayFinderAppearance.Ink);
        failureText.TextWrapping=TextWrapping.Wrap;
        // Icons registered before MayBi attached to Explorer cannot be captured.
        // Restarting Explorer makes every application register its icon again.
        restartExplorer=CaptionButton("Restart Windows Explorer",()=>
        {
            if(disposed)return;
            bool restarted=RestartExplorer();
            SetStatus(restarted?"Windows Explorer is restarting. Reopen this panel in a few seconds and try the menu again.":"Windows Explorer could not be restarted.");
            if(restarted)completed();
        });
        restartExplorer.Margin=new(0,6,0,0);
        restartExplorer.ToolTip=Localization.Text("Open application windows stay open. Every tray icon is registered again so its menu can open from here.");
        AutomationProperties.SetAutomationId(restartExplorer,"RestartExplorerForTrayMenus");
        failureContent.Children.Add(failureText);failureContent.Children.Add(restartExplorer);failureContent.Children.Add(windowsArea);
        contextFailure.Background=MayFinderAppearance.Tile;contextFailure.Child=failureContent;
        AutomationProperties.SetAutomationId(contextFailure,"TrayContextFailure");
        Select(false);
        Loaded+=OnLoaded;
    }

    // Only the current user's own shell is stopped; Windows starts it again.
    private static bool RestartExplorer()
    {
        try
        {
            string expected=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
            int session=System.Diagnostics.Process.GetCurrentProcess().SessionId;bool any=false;
            foreach(var process in System.Diagnostics.Process.GetProcessesByName("explorer"))
                using(process)
                {
                    if(process.SessionId!=session||!string.Equals(process.MainModule?.FileName,expected,StringComparison.OrdinalIgnoreCase))continue;
                    process.Kill();any=true;
                }
            return any;
        }
        catch(Exception ex)when(ex is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException or UnauthorizedAccessException){return false;}
    }

    private void OnLoaded(object sender,RoutedEventArgs e){Loaded-=OnLoaded;_ = Refresh();}
    internal async Task Refresh()
    {
        if(disposed||busy)return;
        busy=true;refresh.IsEnabled=false;int request=++generation;SetStatus(loaded?"Loading tray icons…":"");
        try
        {
            var snapshot=await load();
            if(disposed||request!=generation)return;
            items=snapshot.Items;loaded=true;
            // If Explorer has only system registrations, open that real category.
            if(!systemSelected && items.Count>0 && items.All(item=>item.IsSystem))systemSelected=true;
            Render();
            SetStatus(TrayCaptureBroker.ForeignOwner is {} owner?Localization.Format("Tray is used by another MayBi build: {0}",owner):snapshot.Status??"");
        }
        catch
        {
            if(disposed||request!=generation)return;
            loaded=true;items=Array.Empty<MayFinderTrayItem>();Render();SetStatus("Tray icons could not be read. Try refreshing.");
        }
        finally{if(!disposed && request==generation){busy=false;refresh.IsEnabled=true;}}
    }

    private void Select(bool selectSystem){systemSelected=selectSystem;Render();}
    private void Render()
    {
        var selectedFill=Accessibility.HighContrast?SystemColors.HighlightBrush:MayFinderAppearance.Ink;
        var selectedInk=Accessibility.HighContrast?SystemColors.HighlightTextBrush:MayFinderAppearance.Light?Brushes.White:UI.Brush("#17242B");
        apps.Background=systemSelected?Brushes.Transparent:selectedFill;
        system.Background=systemSelected?selectedFill:Brushes.Transparent;
        apps.Foreground=systemSelected?MayFinderAppearance.Ink:selectedInk;
        system.Foreground=systemSelected?selectedInk:MayFinderAppearance.Ink;
        MayFinderAppearance.Preserve(apps);MayFinderAppearance.Preserve(system);
        AutomationProperties.SetItemStatus(apps,Localization.Text(systemSelected?"Not selected":"Selected"));
        AutomationProperties.SetItemStatus(system,Localization.Text(systemSelected?"Selected":"Not selected"));
        rows.Children.Clear();
        foreach(var item in items.Where(item=>item.IsSystem==systemSelected))rows.Children.Add(Row(item));
        if(rows.Children.Count==0)
        {
            var empty=UI.Caption(!loaded?"Loading tray icons…":systemSelected?"No system tray icons":"No application tray icons",12,MayFinderAppearance.Muted);
            empty.TextAlignment=TextAlignment.Center;empty.Margin=new(8,24,8,24);rows.Children.Add(empty);
        }
        MayFinderAppearance.Apply(rows);
    }

    private FrameworkElement Row(MayFinderTrayItem item)
    {
        var row=new Grid{Margin=new(0,1,0,1),Background=Brushes.Transparent};
        row.Focusable=!item.CanInvoke;UI.Named(row,item.Title);AutomationProperties.SetAutomationId(row,"TrayRow:"+item.Id);
        string actionCaption=item.OpensApplication?"Open application":"Open tray icon";
        var content=new Grid();content.ColumnDefinitions.Add(new(){Width=new GridLength(23)});content.ColumnDefinitions.Add(new(){Width=new GridLength(9)});content.ColumnDefinitions.Add(new());
        UIElement picture=item.Icon is {} icon?new Image{Source=icon,Width=17,Height=17,Stretch=Stretch.Uniform,IsHitTestVisible=false}:Icons.Create("screen",15,MayFinderAppearance.Ink);
        var carrier=new Border{Width=23,Height=23,CornerRadius=new(7),Background=MayFinderAppearance.Tile,Child=picture,VerticalAlignment=VerticalAlignment.Center};
        content.Children.Add(carrier);
        var name=UI.Text(item.Title,12,MayFinderAppearance.Ink);name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.Margin=new(0);
        Grid.SetColumn(name,2);content.Children.Add(name);
        if(item.CanInvoke)
        {
            var open=CaptionButton(actionCaption,()=>{});open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            open.MinHeight=36;open.Padding=new(6,5,6,5);open.ToolTip=Localization.Text(actionCaption)+" · "+item.Title;UI.Named(open,Localization.Text(actionCaption)+" · "+item.Title);
            AutomationProperties.SetAutomationId(open,"TrayIcon:"+item.Id);open.Content=content;row.Children.Add(open);
            open.Click+=async(_,_)=>await Act(item,false,open);
        }
        else
        {
            // A registration remains fully readable when Explorer offers no
            // callable action; it must not masquerade as an active app launcher.
            var readOnly=new Border{Child=content,Padding=new(6,5,6,5),MinHeight=36,ToolTip=item.Title};
            UI.Named(readOnly,item.Title);AutomationProperties.SetAutomationId(readOnly,"TrayIcon:"+item.Id);row.Children.Add(readOnly);
        }
        row.MouseRightButtonUp+=async(_,e)=>{e.Handled=true;await Context(item,row,e.GetPosition(row));};
        row.PreviewKeyDown+=async(_,e)=>{if(e.Key==Key.Apps || e.Key==Key.F10 && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)){e.Handled=true;await Context(item,row);}};
        return row;
    }

    private async Task Context(MayFinderTrayItem item,FrameworkElement anchor,Point? pointer=null)
    {
        if(disposed||busy)return;
        await Act(item,true,anchor,pointer);
    }

    private async Task Act(MayFinderTrayItem item,bool context,FrameworkElement anchor,Point? pointer=null)
    {
        if(disposed||busy||!context&&!item.CanInvoke)return;
        // Coordinates belong to this MayBi row; the taskbar is never revealed or
        // clicked to obtain a native application context menu.
        if(!anchor.IsLoaded||PresentationSource.FromVisual(anchor)==null)return;
        var point=anchor.PointToScreen(new Point(anchor.ActualWidth/2,anchor.ActualHeight));
        if(context&&Window.GetWindow(this) is {} panel)
        {
            var bounds=MayFinderWindow.ScreenBounds(panel);
            var work=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)point.X,(int)point.Y)).WorkingArea;
            point=MayFinderTrayMenuPlacement.Anchor(bounds,anchor.PointToScreen(new Point()).Y,new Rect(work.X,work.Y,work.Width,work.Height));
        }
        busy=true;
        try
        {
            bool success=await invoke(item,context,point);
            if(disposed)return;
            if(success){ClearContextFailure();if(!context)completed();}
            else if(context)ShowContextFailure(anchor);
            else SetStatus("The tray icon is no longer available. Refresh and try again.");
        }
        catch{if(!disposed){if(context)ShowContextFailure(anchor);else SetStatus("The tray action could not be completed.");}}
        finally{busy=false;}
    }

    private void ClearContextFailure()
    {
        windowsArea.Visibility=Visibility.Collapsed;
        if(contextFailure.Parent is Panel parent)parent.Children.Remove(contextFailure);
    }
    private void ShowContextFailure(FrameworkElement anchor)
    {
        if(showWindowsArea==null){ShowTransientStatus("The application tray menu is unavailable.");return;}
        // The old footer was below the scroll viewport on a long tray.
        // Attach the fallback to this exact row, then reveal it if necessary.
        ClearContextFailure();
        int index=rows.Children.IndexOf(anchor);
        rows.Children.Insert(index>=0?index+1:0,contextFailure);
        windowsArea.Visibility=Visibility.Visible;
        MayFinderAppearance.Apply(contextFailure);
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>{
            if(!disposed&&contextFailure.IsLoaded&&contextFailure.Parent==rows)contextFailure.BringIntoView();
        }));
        SetStatus("");
    }
    private void SetStatus(string caption){++statusGeneration;persistentStatus=caption.Length==0?"":Localization.Text(caption);status.Text=persistentStatus;}
    private async void ShowTransientStatus(string caption)
    {
        int current=++statusGeneration;status.Text=Localization.Text(caption);
        await Task.Delay(2600);
        if(!disposed&&current==statusGeneration)status.Text=persistentStatus;
    }
    private static Button CaptionButton(string caption,Action action)
    {
        var button=UI.CaptionButton(caption,action);button.Background=Brushes.Transparent;button.Foreground=MayFinderAppearance.Ink;
        button.BorderThickness=new(0);button.Margin=new(0);button.Padding=new(6,4,6,4);button.Tag=new CornerRadius(8);return button;
    }
    public void Dispose(){disposed=true;++generation;Loaded-=OnLoaded;}
}
