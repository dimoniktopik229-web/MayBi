using System;

namespace MayBi;

internal interface IStartupRegistration
{
    void Validate(bool enabled,string mode);
    object Capture();
    void Change(bool enabled,string mode);
    void Restore(object snapshot);
}

internal static class StartupTransition
{
    internal static string Normalize(string? mode)=>mode is "Registry" or "Service" ? mode : "StartupFolder";
    internal static void Apply(IStartupRegistration registration,bool enabled,string mode,Action persist)
    {
        mode=Normalize(mode);
        // Reject missing prerequisites before a rollback could create or rewrite
        // registrations even though the requested change never started.
        registration.Validate(enabled,mode);
        object snapshot=registration.Capture();
        try{registration.Change(enabled,mode);persist();}
        catch(Exception failure)
        {
            try{registration.Restore(snapshot);}
            catch(Exception rollback){throw new AggregateException("Startup registration failed and could not be fully restored.",failure,rollback);}
            throw;
        }
    }
}
