using System;
using System.IO;

namespace MayBi;

internal static class StartFilePath
{
    internal static string PowerShellLiteral(string path)=>"'"+path.Replace("'","''",StringComparison.Ordinal)+"'";

    internal static string? FileLink(string path)
    {
        if(!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\?\",StringComparison.Ordinal)
            ||path.StartsWith(@"\\.\",StringComparison.Ordinal))return null;
        return Uri.TryCreate(path,UriKind.Absolute,out var uri)&&uri.IsFile?uri.AbsoluteUri:null;
    }
}
