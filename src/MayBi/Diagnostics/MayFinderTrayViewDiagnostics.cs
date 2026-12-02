using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

internal static class MayFinderTrayViewDiagnostics
{
    internal static async Task Run(Action<string,bool> check,string? directory=null)
    {
        if(!Array.Exists(Environment.GetCommandLineArgs(),argument=>argument=="--isolated-diagnostics"))
            throw new InvalidOperationException("Tray view checks require isolated synthetic diagnostics.");
        var picture=new DrawingImage(new GeometryDrawing(Brushes.SteelBlue,null,new EllipseGeometry(new Point(10,10),9,9)));picture.Freeze();
        var app=new MayFinderTrayItem("fixture-app","Synthetic application fixture","",picture,false,true,true);
        var fallback=new MayFinderTrayItem("fixture-fallback","Synthetic app activation fixture","",picture,false,true,false){OpensApplication=true};
        var system=new MayFinderTrayItem("fixture-system","Synthetic system fixture","",picture,true,false,false);
        var snapshot=new MayFinderTraySnapshot(new[]{app,fallback,system},null);
        int primary=0,context=0,appActivation=0,completed=0,windowsAreaRequests=0;bool correctIdentity=true,validAnchor=true,lateContextAvailable=false;
        Point? lastContextPoint=null;
        var routing=new List<object>();
        var host=new StableWindow{Title="MayBi synthetic tray checks",Left=-32000,Top=-32000,Width=314,SizeToContent=SizeToContent.Height,ShowInTaskbar=false,ShowActivated=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize};
        using var view=new MayFinderTrayView(()=>Task.FromResult(snapshot),(item,isContext,point)=>
        {
            if(isContext&&(ReferenceEquals(item,system)||ReferenceEquals(item,fallback)&&!lateContextAvailable))return Task.FromResult(false);
            correctIdentity&=ReferenceEquals(item,app)||ReferenceEquals(item,fallback);validAnchor&=double.IsFinite(point.X)&&double.IsFinite(point.Y);
            if(isContext)context++;else if(ReferenceEquals(item,fallback))appActivation++;else primary++;
            if(isContext)lastContextPoint=point;
            routing.Add(new{stage="callback",id=item.Id,isContext,point,primary,context,appActivation,completed});return Task.FromResult(true);
        },()=>{completed++;host.Hide();},()=>{windowsAreaRequests++;return true;});
        host.Content=MayFinderAppearance.Card(view,22);
        async Task Settle()
        {
            host.UpdateLayout();
            // Show/UpdateLayout do not pump WPF's deferred Loaded events. Wait
            // below Render and Loaded priority after every subtree replacement
            // before sending a gesture to the actual hosted fixture control.
            await host.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            host.UpdateLayout();
        }
        void Record(string stage,FrameworkElement anchor)
        {
            bool connected=PresentationSource.FromVisual(anchor)!=null;
            Point? screen=anchor.IsLoaded&&connected?anchor.PointToScreen(new Point(anchor.ActualWidth/2,anchor.ActualHeight)):null;
            routing.Add(new{stage,hostVisible=host.IsVisible,anchor=AutomationProperties.GetAutomationId(anchor),anchor.IsLoaded,anchor.IsVisible,connected,anchor.ActualWidth,anchor.ActualHeight,screen,primary,context,appActivation,completed,correctIdentity,validAnchor});
        }
        try
        {
            var work=new Rect(0,0,1920,1080);var menuSize=new Size(240,300);
            check("Tray menu placement uses the free side and clamps both axes to the monitor work area",
                MayFinderTrayMenuPlacement.Position(new Rect(100,100,314,500),menuSize,140,work)==new Point(420,140)&&
                MayFinderTrayMenuPlacement.Position(new Rect(1600,100,314,500),menuSize,1000,work)==new Point(1354,780)&&
                MayFinderTrayMenuPlacement.Position(new Rect(-1820,100,314,500),menuSize,140,new Rect(-1920,0,1920,1080))==new Point(-1500,140)&&
                MayFinderTrayMenuPlacement.Position(new Rect(20,20,100,100),new Size(500,500),20,new Rect(0,0,200,200))==new Point(0,0));
            MayFinderAppearance.Apply(view);host.Show();await Settle();await view.Refresh();await Settle();
            using(var process=System.Diagnostics.Process.GetCurrentProcess())
            {
                var owner=new TrayOwnerStamp((uint)Environment.ProcessId,process.StartTime.ToUniversalTime().ToFileTimeUtc());
                var target=new TrayContextTarget(new WindowInteropHelper(host).Handle,42,0x8001,0,owner,1,1);
                var panel=MayFinderWindow.ScreenBounds(host);
                check("Tray menu engagement rejects a recycled owner lifetime before watching native events",
                    MayFinderTrayMenuSession.Start(target with{Process=owner with{Created=owner.Created+1}},panel,new Point(),work)==null);
                using var session=MayFinderTrayMenuSession.Start(target,panel,new Point(),work);
                check("Tray menu engagement preserves only its exact live synthetic owner and releases it on disposal",
                    session!=null&&session.OwnsForeground(target.Owner)&&!session.OwnsForeground(IntPtr.Zero));
                session?.Dispose();
                check("Tray menu engagement cannot suppress normal foreground dismissal after disposal",session?.OwnsForeground(target.Owner)==false);
            }
            Button Find(string id)=>Diagnostics.Descendants(view).OfType<Button>().Single(button=>AutomationProperties.GetAutomationId(button)==id);
            Grid Row(MayFinderTrayItem item)=>Diagnostics.Descendants(view).OfType<Grid>().Single(row=>AutomationProperties.GetAutomationId(row)=="TrayRow:"+item.Id);
            Point RightClick(FrameworkElement element)
            {
                var gesture=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){RoutedEvent=UIElement.MouseRightButtonUpEvent};
                var row=element.PointToScreen(new Point());
                var work=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)row.X,(int)row.Y)).WorkingArea;
                var expected=MayFinderTrayMenuPlacement.Anchor(MayFinderWindow.ScreenBounds(host),row.Y,new Rect(work.X,work.Y,work.Width,work.Height));
                element.RaiseEvent(gesture);return expected;
            }
            bool VisibleTitle(string title)=>Diagnostics.Descendants(view).OfType<TextBlock>().Any(text=>text.Text==title);
            check("Own tray renders only injected real-category records without an installed app substitute",VisibleTitle(app.Title)&&!VisibleTitle(system.Title));
            var primaryButton=Find("TrayIcon:"+app.Id);Record("before-primary",primaryButton);
            primaryButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Record("after-primary",primaryButton);
            check("Own tray primary action dismisses its actual host",completed==1&&!host.IsVisible);host.Show();await Settle();
            var nativeRow=Row(app);Record("before-native-context",nativeRow);
            var expectedMouse=RightClick(nativeRow);Record("after-native-context",nativeRow);
            routing.Add(new{stage="expected-mouse-context",point=expectedMouse});
            check("Own tray forwards primary and context gestures to the exact registered item",primary==1&&context==1&&completed==1&&correctIdentity&&host.IsVisible&&validAnchor);
            check("Own tray anchors context beside its panel without moving the cursor",lastContextPoint==expectedMouse&&double.IsFinite(expectedMouse.X)&&double.IsFinite(expectedMouse.Y));
            var expectedKeyboard=expectedMouse;
            routing.Add(new{stage="expected-keyboard-context",point=expectedKeyboard});
            nativeRow.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(nativeRow)!,Environment.TickCount,Key.Apps){RoutedEvent=UIElement.PreviewKeyDownEvent});
            Record("after-native-keyboard-context",nativeRow);
            check("Own tray Apps key invokes the same native application menu as right click at the row anchor",context==2&&primary==1&&completed==1&&correctIdentity&&lastContextPoint==expectedKeyboard);
            check("Own tray contains no ellipsis buttons or fabricated local application menus",!Diagnostics.Descendants(view).OfType<Button>().Any(button=>AutomationProperties.GetAutomationId(button).StartsWith("TrayMenu:",StringComparison.Ordinal)||AutomationProperties.GetAutomationId(button).StartsWith("TrayApplicationAction:",StringComparison.Ordinal)));
            var fallbackRow=Row(fallback);RightClick(fallbackRow);Record("after-unsupported-app-context",fallbackRow);await Settle();
            check("Own tray never substitutes app activation for an unavailable native context menu",appActivation==0&&context==2&&completed==1&&!Diagnostics.Descendants(view).OfType<Button>().Any(button=>AutomationProperties.GetAutomationId(button).StartsWith("TrayApplicationAction:",StringComparison.Ordinal)));
            var windowsArea=Find("ShowWindowsNotificationArea");
            var banner=Diagnostics.Descendants(view).OfType<Border>().SingleOrDefault(element=>AutomationProperties.GetAutomationId(element)=="TrayContextFailure");
            check("Unavailable tray menu is reported beside its selected row instead of below the scroll viewport",banner is FrameworkElement placed&&placed.Parent is Panel list&&list.Children.IndexOf(placed)==list.Children.IndexOf(fallbackRow)+1);
            check("Own tray failed right click offers original Windows notification area without automatically acting on the shell",windowsArea.Visibility==Visibility.Visible&&windowsAreaRequests==0&&appActivation==0);
            windowsArea.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Own tray original notification area fallback acts only on its explicitly labelled button and dismisses its host",windowsAreaRequests==1&&context==2&&appActivation==0&&completed==2&&!host.IsVisible);
            // Continue independent application-action checks from the same fixture.
            completed--;host.Show();await Settle();
            var activation=Find("TrayIcon:"+fallback.Id);
            Record("before-app-activation",activation);activation.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Record("after-app-activation",activation);
            check("Own tray primary fallback invokes only its honest application activation action",appActivation==1&&context==2&&completed==2&&correctIdentity);
            check("Own tray app activation dismisses the host while repeated context gestures keep it open",completed==2&&!host.IsVisible);host.Show();await Settle();
            lateContextAvailable=true;RightClick(fallbackRow);
            check("Own tray rechecks a context captured after the panel loaded even when its old capability is false",!fallback.CanContext&&context==3&&appActivation==1&&completed==2);
            check("Own tray a successful native menu hides the Windows notification area fallback",windowsArea.Visibility==Visibility.Collapsed&&windowsAreaRequests==1);
            fallbackRow.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(fallbackRow)!,Environment.TickCount,Key.Apps){RoutedEvent=UIElement.PreviewKeyDownEvent});
            check("Own tray Apps key uses the same fresh context lookup as right click",context==4&&appActivation==1&&completed==2&&host.IsVisible);
            Find("Tray system icons").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Settle();
            check("Own tray switches to actual system records",VisibleTitle(system.Title)&&!VisibleTitle(app.Title)&&!VisibleTitle(fallback.Title));
            var unsupported=Row(system);
            Record("before-unsupported",unsupported);RightClick(unsupported);Record("after-unsupported",unsupported);
            check("Own tray exposes read-only registrations without sending unsupported actions",primary==1&&context==4&&appActivation==1&&completed==2&&!Diagnostics.Descendants(view).OfType<Button>().Any(button=>AutomationProperties.GetAutomationId(button)=="TrayIcon:"+system.Id));
            var pending=new TaskCompletionSource<MayFinderTraySnapshot>();
            using var abandoned=new MayFinderTrayView(()=>pending.Task,(_,_,_)=>throw new InvalidOperationException("Disposed tray must never invoke."),()=>{});
            var loading=abandoned.Refresh();abandoned.Dispose();pending.SetResult(snapshot);await loading;
            check("Own tray ignores an asynchronous snapshot after navigation disposes the view",!Diagnostics.Descendants(abandoned).OfType<TextBlock>().Any(text=>text.Text==app.Title));
        }
        finally
        {
            host.Close();
            if(directory!=null)File.WriteAllText(Path.Combine(directory,"tray-view-routing.json"),JsonSerializer.Serialize(routing,new JsonSerializerOptions{WriteIndented=true}));
        }
    }
}
