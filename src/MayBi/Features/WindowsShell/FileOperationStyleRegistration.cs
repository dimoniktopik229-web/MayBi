using System;
using System.IO;
using Microsoft.Win32;

namespace MayBi;

internal static class FileOperationStyleRegistration
{
    internal const string RegistryPath = @"Software\MayBi\WindowsIntegration";
    internal const string RegistryValue = "FileOperationStyleEnabled";

    internal static void Sync(bool enabled) => Persist(enabled, () => { });

    internal static void Persist(bool enabled, Action save)
    {
        using var key = enabled
            ? Registry.CurrentUser.CreateSubKey(RegistryPath)
            : Registry.CurrentUser.OpenSubKey(RegistryPath, writable: true);
        if (key == null)
        {
            if (enabled) throw new IOException("MayFiles operation style registration is unavailable.");
            save();
            return;
        }

        bool Read() => key.GetValue(RegistryValue) switch
        {
            null => false,
            int value => value == 1,
            // A foreign or damaged value must not block applying every other setting.
            _ => false
        };

        void Write(bool state)
        {
            if (state) key.SetValue(RegistryValue, 1, RegistryValueKind.DWord);
            else key.DeleteValue(RegistryValue, throwOnMissingValue: false);
        }

        Commit(enabled, Read, Write, save);
    }

    internal static void Commit(bool enabled, Func<bool> read, Action<bool> write, Action save)
    {
        bool previous = read();
        bool change = previous != enabled;
        if (change) write(enabled);
        try
        {
            save();
        }
        catch (Exception error)
        {
            try
            {
                if (change && read() == enabled) write(previous);
            }
            catch (Exception rollback)
            {
                throw new AggregateException(error, rollback);
            }
            throw;
        }
    }
}
