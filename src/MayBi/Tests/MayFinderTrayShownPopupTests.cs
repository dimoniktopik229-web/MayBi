using System;

namespace MayBi;

internal static class MayFinderTrayShownPopupTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool pass){if(!pass)throw new Exception("Shown popup identity policy failed");}
        test("Tray Qt popup SHOW accepts the observed exact toolkit and owner thread only",()=>
        {
            Assert(MayFinderTrayShownPopupPolicy.Qt("Qt51519TrayIconMessageWindowClass","Qt51519QWindowPopupSaveBits",true,0x96000000));
            Assert(!MayFinderTrayShownPopupPolicy.Qt("Qt51519TrayIconMessageWindowClass","Qt51519QWindowPopupSaveBits",false,0x96000000));
            Assert(!MayFinderTrayShownPopupPolicy.Qt("Qt51519TrayIconMessageWindowClass","Qt6QWindowPopupSaveBits",true,0x96000000));
            Assert(!MayFinderTrayShownPopupPolicy.Qt("Qt51519TrayIconMessageWindowClass","Qt51519QWindowIcon",true,0x96000000));
            Assert(!MayFinderTrayShownPopupPolicy.Qt("Qt51519TrayIconMessageWindowClass","Qt51519QWindowPopupSaveBits",true,0xd6000000));
            Assert(!MayFinderTrayShownPopupPolicy.Qt("OtherTrayIconMessageWindowClass","OtherQWindowPopupSaveBits",true,0x96000000));
        });
        test("Tray Steam popup SHOW requires a verified child and exact same-thread SDL host",()=>
        {
            Assert(MayFinderTrayShownPopupPolicy.Steam("vguiPopupWindow","SDL_app",true,true,"SDL_app",0x06c00000,0x94ca0000));
            Assert(!MayFinderTrayShownPopupPolicy.Steam("vguiPopupWindow","SDL_app",false,true,"SDL_app",0x06c00000,0x94ca0000));
            Assert(!MayFinderTrayShownPopupPolicy.Steam("vguiPopupWindow","SDL_app",true,false,"SDL_app",0x06c00000,0x94ca0000));
            Assert(!MayFinderTrayShownPopupPolicy.Steam("vguiPopupWindow","SDL_app",true,true,"Other",0x06c00000,0x94ca0000));
            Assert(!MayFinderTrayShownPopupPolicy.Steam("vguiPopupWindow","SDL_app",true,true,"SDL_app",0x86c00000,0x94ca0000));
            Assert(!MayFinderTrayShownPopupPolicy.Steam("vguiPopupWindow","SDL_app",true,true,"SDL_app",0x16c00000,0x94ca0000));
            Assert(!MayFinderTrayShownPopupPolicy.Steam("vguiPopupWindow","SDL_app",true,true,"SDL_app",0x46c00000,0x94ca0000));
            Assert(!MayFinderTrayShownPopupPolicy.Steam("vguiPopupWindow","SDL_app",true,true,"SDL_app",0x06c00000,0x16cf0000));
            Assert(!MayFinderTrayShownPopupPolicy.Steam("Other","SDL_app",true,true,"SDL_app",0x06c00000,0x94ca0000));
        });
        test("Tray Steam child identity rejects siblings stale PID reuse and other executable paths",()=>
        {
            const string owner=@"C:\Synthetic\Steam\steam.exe",child=@"C:\Synthetic\Steam\bin\cef\cef.win64\steamwebhelper.exe";
            Assert(MayFinderTrayShownPopupPolicy.SteamChild(owner,child,42,42,100,101));
            Assert(!MayFinderTrayShownPopupPolicy.SteamChild(owner,child,42,43,100,101));
            Assert(!MayFinderTrayShownPopupPolicy.SteamChild(owner,child,42,42,100,99));
            Assert(!MayFinderTrayShownPopupPolicy.SteamChild(owner,child,42,42,0,101));
            Assert(!MayFinderTrayShownPopupPolicy.SteamChild(owner,@"C:\Unrelated\steamwebhelper.exe",42,42,100,101));
            Assert(!MayFinderTrayShownPopupPolicy.SteamChild(@"C:\Synthetic\Other.exe",child,42,42,100,101));
        });
        test("Tray popup SHOW freshness expires quickly before the first popup and stays bounded for submenus",()=>
        {
            Assert(MayFinderTrayShownPopupPolicy.Fresh(0,false)&&MayFinderTrayShownPopupPolicy.Fresh(1999,false));
            Assert(!MayFinderTrayShownPopupPolicy.Fresh(-1,false)&&!MayFinderTrayShownPopupPolicy.Fresh(2000,false));
            Assert(MayFinderTrayShownPopupPolicy.Fresh(31000,true)&&!MayFinderTrayShownPopupPolicy.Fresh(32000,true));
        });
    }
}
