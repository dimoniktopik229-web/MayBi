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
        test("Dock hop respects games, full screen and motion",()=>Assert(DockAttention.Bounce(true,false,false,false)
            &&!DockAttention.Bounce(true,true,false,false)&&!DockAttention.Bounce(true,false,true,false)&&!DockAttention.Bounce(true,false,false,true)));
    }
}
