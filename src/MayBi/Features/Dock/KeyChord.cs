using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace MayBi;

// A shortcut written as text ("Ctrl+Alt+K"), pressed through the keyboard stream.
internal static class KeyChord
{
    private static readonly (string Name,ushort Key)[] modifiers=[("Ctrl",0x11),("Alt",0x12),("Shift",0x10),("Win",0x5B)];
    private static readonly Dictionary<string,ushort> named=new(StringComparer.OrdinalIgnoreCase)
    {
        ["Esc"]=0x1B,["Tab"]=0x09,["Space"]=0x20,["Enter"]=0x0D,["Backspace"]=0x08,["Delete"]=0x2E,["Insert"]=0x2D,["Home"]=0x24,["End"]=0x23,["PageUp"]=0x21,["PageDown"]=0x22,
        ["Left"]=0x25,["Up"]=0x26,["Right"]=0x27,["Down"]=0x28,["PrintScreen"]=0x2C,["Pause"]=0x13
    };
    // The keys in the order they go down, or null when the text is not one shortcut.
    internal static ushort[]? Parse(string? text)
    {
        var parts=(text??"").Split('+',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);if(parts.Length is 0 or >5)return null;
        var held=new List<ushort>();ushort last=0;
        foreach(string part in parts)
        {
            var modifier=modifiers.FirstOrDefault(m=>m.Name.Equals(part,StringComparison.OrdinalIgnoreCase));
            if(modifier.Name!=null){if(last!=0||held.Contains(modifier.Key))return null;held.Add(modifier.Key);continue;}
            if(last!=0||(last=Code(part))==0)return null;
        }
        return last==0?null:[..held,last];
    }
    private static ushort Code(string name)
    {
        if(named.TryGetValue(name,out ushort key))return key;
        if(name.Length==1&&char.ToUpperInvariant(name[0]) is >='A' and <='Z' or >='0' and <='9')return char.ToUpperInvariant(name[0]);
        return name.Length is 2 or 3&&name[0] is 'F' or 'f'&&int.TryParse(name.AsSpan(1),out int number)&&number is >=1 and <=24?(ushort)(0x6F+number):(ushort)0;
    }
    internal static string? Clean(string? text)
    {
        if(Parse(text) is not {} keys)return null;
        string Name(ushort key)=>modifiers.FirstOrDefault(m=>m.Key==key).Name??named.FirstOrDefault(n=>n.Value==key).Key??(key is >=0x70 and <=0x87?"F"+(key-0x6F):((char)key).ToString());
        return string.Join('+',keys.Select(Name));
    }
    private static readonly ushort[] held=[0xA0,0xA1,0xA2,0xA3,0xA4,0xA5,0x5B,0x5C];
    private static bool Extended(ushort key)=>key is 0x5B or 0x5C or 0xA3 or 0xA5 or 0x2E or 0x2D or 0x24 or 0x23 or 0x21 or 0x22 or 0x25 or 0x26 or 0x27 or 0x28 or 0x2C or 0xB3;
    internal static void Press(params ushort[] keys)
    {
        // Keys the person still holds would join the shortcut (Ctrl+Win+D is another command than Win+D): they go up first.
        // One call keeps the events together: a key pressed at the same moment cannot land between them.
        var events=held.Where(key=>(GetAsyncKeyState(key)&0x8000)!=0).Select(key=>Event(key,true))
            .Concat(keys.Select(key=>Event(key,false))).Concat(keys.Reverse().Select(key=>Event(key,true))).ToArray();
        SendInput((uint)events.Length,events,Marshal.SizeOf<Input>());
    }
    private static Input Event(ushort key,bool up)=>new(){Type=1,Data=new Union{Keyboard=new(){Key=key,Flags=(up?2u:0u)|(Extended(key)?1u:0u)}}};
    [DllImport("user32.dll")]private static extern short GetAsyncKeyState(int key);
    [StructLayout(LayoutKind.Sequential)]private struct KeyboardInput{public ushort Key,Scan;public uint Flags,Time;public UIntPtr Extra;}
    [StructLayout(LayoutKind.Sequential)]private struct MouseInput{public int X,Y;public uint Data,Flags,Time;public UIntPtr Extra;}
    [StructLayout(LayoutKind.Explicit)]private struct Union{[FieldOffset(0)]public KeyboardInput Keyboard;[FieldOffset(0)]public MouseInput Mouse;}
    [StructLayout(LayoutKind.Sequential)]private struct Input{public uint Type;public Union Data;}
    [DllImport("user32.dll",SetLastError=true)]private static extern uint SendInput(uint count,Input[] inputs,int size);
}
