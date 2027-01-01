using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

namespace MayBi;

// The first opening of a panel waits until its code is compiled. Here it is compiled ahead, on a quiet thread of its own.
internal static class CodeAhead
{
    private static readonly string[] Parts=["MayFinder","MayDock","TrayMenu","QuickFind","RunDialog","DockTile","DockIcon","DockMenu","DockGlass","StartCompanion","StartCards","UI","Icons","MenuShadow","ContextMenu","DesktopContextMenu","GlassTransparency","Island","Overlay"];
    internal static (int Methods,int Failed,double Ms) Run()
    {
        var clock=Stopwatch.StartNew();int done=0,failed=0;
        foreach(var type in typeof(CodeAhead).Assembly.GetTypes())
        {
            if(type.ContainsGenericParameters||type.FullName is not {} name||!name.StartsWith("MayBi.",StringComparison.Ordinal)||!Parts.Any(part=>name.AsSpan(6).StartsWith(part)))continue;
            if(name.Contains("Diagnostic")||name.Contains("Tests"))continue;
            const BindingFlags own=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly;
            foreach(var method in type.GetMethods(own).Cast<MethodBase>().Concat(type.GetConstructors(own)))
            {
                if(method.IsAbstract||method.ContainsGenericParameters||(method.Attributes&MethodAttributes.PinvokeImpl)!=0||method.GetMethodBody()==null)continue;
                try{RuntimeHelpers.PrepareMethod(method.MethodHandle);done++;}catch(Exception){failed++;}
            }
        }
        return(done,failed,clock.Elapsed.TotalMilliseconds);
    }
}
