using System;
using System.Collections.Generic;

namespace MayBi;
internal static class DockAttentionTests
{
    internal static void Run(Action<string,Action> test)
    {
        void Assert(bool ok){if(!ok)throw new Exception("Dock notification invariant");}
        DockEntry[] entries=[
            new("name",new(){Name="Chat"},true,[]),
            new("path",new(){Name="Talk",Target=@"C:\Chat.exe"},true,[]),
            new("id",new(){Name="Other",AppId="Chat!App"},false,[new(new IntPtr(4),5,"","Other","","",false)])];
        var sender=new DockSender(new(1,"Chat!App",DateTimeOffset.UtcNow),"Chat",@"C:\Chat.exe");
        test("Dock sender ranking, own notifications and exact names",()=>
        {
            Assert(DockAttention.Match(sender,entries)==entries[2]);
            var plain=sender with{Identity=sender.Identity with{AppId=""}};
            Assert(DockAttention.Match(plain,entries)==entries[1]);
            var link=new DockEntry("link",new(){Name="Different",Target="chat.lnk"},true,[]);
            Assert(DockAttention.Match(plain,[entries[0],link],new Dictionary<string,string>{{"link",DockPinPolicy.Key(sender.Exe)}})==link);
            Assert(DockAttention.Match(plain with{Exe=""},entries)==entries[0]);
            Assert(DockAttention.Match(plain with{Exe="",Name="Cha"},entries)==null);
            Assert(DockAttention.Match(sender with{Name="MayBi"},entries)==null);
        });
        test("Dock counts follow permission, removal, foreground and overflow",()=>
        {
            var s=new Settings{ExternalNotifications=false};var read=new HashSet<ExternalNotificationIdentity>();
            Assert(DockAttention.Counts(s,[sender],entries,read,0).Count==0);
            s.ExternalNotifications=true;
            var second=sender with{Identity=sender.Identity with{Id=2}};
            Assert(DockAttention.Counts(s,[sender,second],entries,read,0)["id"]==2);
            Assert(DockAttention.Counts(s,[sender],entries,read,0)["id"]==1);
            Assert(DockAttention.Counts(s,[sender],entries,read,4).Count==0&&DockAttention.Counts(s,[sender],entries,read,0).Count==0);
            Assert(DockAttention.Label(100)=="99+"&&DockAttention.Label(99)=="99"&&DockAttention.Label(0)=="");
        });
        test("Desktop toast identities are resolved through their Start menu shortcut",()=>
        {
            var desktop=new DockSender(new(7,"Telegram.TelegramDesktop",DateTimeOffset.UtcNow),"Telegram Desktop");
            Assert(DockAttention.NeedsTarget(desktop)&&!DockAttention.NeedsTarget(sender)&&!DockAttention.NeedsTarget(desktop with{Exe=@"C:\Telegram.exe"}));
            Assert(!DockAttention.NeedsTarget(desktop with{Name="MayBi"})&&!DockAttention.NeedsTarget(desktop with{Identity=desktop.Identity with{AppId=@"..\other"}}));
            // Once the shortcut names the program, a pin with another name still gets the count.
            var pin=new DockEntry("pin",new(){Name="Telegram",Target="telegram.lnk"},true,[]);
            var resolved=desktop with{Exe=@"C:\Apps\Telegram.exe"};
            Assert(DockAttention.Match(desktop,[pin])==null&&DockAttention.Match(resolved,[pin],new Dictionary<string,string>{{"pin",DockPinPolicy.Key(resolved.Exe)}})==pin);
        });
        test("Dock hop respects games, full screen and motion",()=>Assert(DockAttention.Bounce(true,false,false,false)
            &&!DockAttention.Bounce(true,true,false,false)&&!DockAttention.Bounce(true,false,true,false)&&!DockAttention.Bounce(true,false,false,true)));
    }
}
