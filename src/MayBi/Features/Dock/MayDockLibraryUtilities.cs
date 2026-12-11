using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MayBi;

// Start Menu folders often carry uninstallers, help files, licences and
// website links next to the real application. They are useful once in a
// while, so All hides them while browsing and search still finds them.
internal static class MayDockLibraryUtilities
{
    private static readonly Regex UtilityName=new(
        @"^(?:uninstall|удалить|удаление)\b|\b(?:uninstall(?:er)?|uninst|help|tutorials?|documentation|docs|manual|user guide|getting started|read ?me|licen[cs]e|eula|release notes|change ?log|what'?s new|web ?site|home ?page|on the web|online support|support center|faq|справка|руководство|документация|сайт|лицензия|удаление)\b",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled);
    private static readonly string[] DocumentExtensions=[".chm",".hlp",".pdf",".txt",".rtf",".htm",".html",".md",".log"];
    private static readonly string[] UninstallerFiles=["unins000","unins001","uninstall","uninst","uninstaller"];

    internal static bool IsUtility(Shortcut item)
    {
        // Store apps are always real applications, even one called Get Help.
        if(item.AppId!=null)return false;
        string name=item.Name??"";
        if(UtilityName.IsMatch(name))return true;
        string target=item.Target??"";
        string extension=Path.GetExtension(target);
        if(DocumentExtensions.Contains(extension,StringComparer.OrdinalIgnoreCase))return true;
        return extension.Equals(".exe",StringComparison.OrdinalIgnoreCase)&&UninstallerFiles.Contains(Path.GetFileNameWithoutExtension(target),StringComparer.OrdinalIgnoreCase);
    }
}
