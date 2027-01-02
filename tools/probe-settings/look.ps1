Add-Type -TypeDefinition @'
using System;using System.Text;using System.Linq;using System.Xml;using System.IO;using System.Collections.Generic;using System.Runtime.InteropServices;
public static class Look{
 [DllImport("shlwapi.dll",CharSet=CharSet.Unicode)]static extern int SHLoadIndirectString(string s,StringBuilder o,int n,IntPtr r);
 static string One(string s){if(string.IsNullOrEmpty(s))return "";var b=new StringBuilder(4096);int h=SHLoadIndirectString(s,b,b.Capacity,IntPtr.Zero);return h==0?b.ToString():"";}
 static string Get(string s){if(s.StartsWith("@@"))return string.Join(";",s.Split(new[]{'@'},StringSplitOptions.RemoveEmptyEntries).Select(p=>One("@"+p)));return One(s);}
 static string T(XmlElement e,string p){var n=e.SelectSingleNode(p);return n==null?"":n.InnerText;}
 public static void Run(){
  var f=Directory.GetFiles(Environment.ExpandEnvironmentVariables(@"%windir%\ImmersiveControlPanel\Settings"),"AllSystemSettings*.xml")[0];
  var x=new XmlDocument();x.Load(f);
  foreach(XmlElement e in x.DocumentElement.ChildNodes.OfType<XmlElement>())
   Console.WriteLine("D\t"+string.Join("\t",new[]{T(e,"Filename"),T(e,".//PageID"),T(e,".//GroupID"),T(e,".//SettingID"),T(e,".//PolicyIds"),T(e,".//HostID"),T(e,".//Condition"),T(e,".//DeepLink"),Get(T(e,".//Description")),Get(T(e,".//HighKeywords"))+";"+Get(T(e,".//Keywords"))}.Select(v=>v.Replace("\t"," ").Replace("\n"," ").Replace("\r",""))));
 }}
'@ -ReferencedAssemblies System.Xml,System.Core
[Console]::OutputEncoding=[Text.Encoding]::UTF8
[Look]::Run()
