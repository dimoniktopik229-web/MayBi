$ErrorActionPreference='Continue'
Add-Type -TypeDefinition @'
using System;using System.Text;using System.Linq;using System.Xml;using System.IO;using System.Collections.Generic;using System.Diagnostics;using System.Runtime.InteropServices;
public static class Look{
 [DllImport("shlwapi.dll",CharSet=CharSet.Unicode)]static extern int SHLoadIndirectString(string s,StringBuilder o,int n,IntPtr r);
 static string Get(string s){if(string.IsNullOrEmpty(s))return "";var b=new StringBuilder(2048);int h=SHLoadIndirectString(s,b,b.Capacity,IntPtr.Zero);return h==0?b.ToString():"";}
 public static void Run(){
  var all=new Dictionary<string,string[]>();
  foreach(var f in Directory.GetFiles(Environment.ExpandEnvironmentVariables(@"%windir%\ImmersiveControlPanel\Settings"),"AllSystemSettings*.xml")){
   var w=Stopwatch.StartNew();var x=new XmlDocument();x.Load(f);int read=(int)w.ElapsedMilliseconds;w.Restart();int n=0,named=0,keys=0,added=0;
   foreach(XmlElement e in x.DocumentElement.ChildNodes.OfType<XmlElement>()){n++;
    string id=e["Filename"].InnerText;var info=e["SettingInformation"];string d=Get(info["Description"]==null?"":info["Description"].InnerText),k=Get(info["HighKeywords"]==null?"":info["HighKeywords"].InnerText);
    if(d.Length>0)named++;if(k.Length>0)keys++;
    var p=e.SelectSingleNode("SettingIdentity/SettingPaths/Path");string page=p==null||p["PageID"]==null?"":p["PageID"].InnerText,pol=p==null||p["PolicyIds"]==null?"":p["PolicyIds"].InnerText,group=p==null||p["GroupID"]==null?"":p["GroupID"].InnerText,set=p==null||p["SettingID"]==null?"":p["SettingID"].InnerText;
    if(!all.ContainsKey(id)){added++;all[id]=new[]{d,pol,page,group,set,k,e.OuterXml.Contains("DeepLink")?"DEEP":""};}}
   Console.WriteLine("FILE "+Path.GetFileName(f)+" read "+read+" ms, "+n+" entries, named "+named+", with words "+keys+", strings "+w.ElapsedMilliseconds+" ms, new "+added);}
  Console.WriteLine("NO POLICY "+all.Count(a=>a.Value[1]==""));
  foreach(var a in all.OrderBy(a=>a.Value[1]))Console.WriteLine("S|"+a.Key+"|"+string.Join("|",a.Value.Select(v=>v.Length>90?v.Substring(0,90):v)));
 }}
'@ -ReferencedAssemblies System.Xml,System.Core
[Look]::Run()
"POLICY"; Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer' -ErrorAction SilentlyContinue | Out-String
"INDEX"; try{ Set-Service WSearch -StartupType Manual; $w=[Diagnostics.Stopwatch]::StartNew(); Start-Service WSearch; "service started in $($w.ElapsedMilliseconds) ms"; Set-Content "$env:USERPROFILE\Documents\maybi probe report.txt" 'hello'
 for($i=0;$i -lt 12;$i++){ Start-Sleep 5; try { $c=New-Object -ComObject ADODB.Connection; $q=[Diagnostics.Stopwatch]::StartNew(); $c.Open("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';"); $r=$c.Execute("SELECT TOP 8 System.ItemPathDisplay,System.DateModified FROM SYSTEMINDEX WHERE scope='file:' AND System.FileName LIKE '%maybi%' ORDER BY System.DateModified DESC"); $k=0; while(-not $r.EOF){ $k++; if($k -le 3){"  found "+$r.Fields.Item(0).Value}; $r.MoveNext() }; $c.Close(); "after $($i*5+5)s: $k in $($q.ElapsedMilliseconds) ms"; if($k){break} } catch { "  $($_.Exception.Message)" } } } catch { "SERVICE ERROR $($_.Exception.Message)" }
