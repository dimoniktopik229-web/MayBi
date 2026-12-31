using System;
using System.IO;

namespace MayBi;

// Opens a uniquely named temporary file. Some file-system filters answer every
// CREATE_NEW in a redirected data folder with "already exists" even though no
// file is there; the name is a fresh GUID, so plain Create is just as safe.
internal static class FreshTempFile
{
    internal static FileStream Open(string path,int bufferSize=4096,FileOptions options=FileOptions.None)
    {
        try{return new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,bufferSize,options);}
        catch(IOException) when(!File.Exists(path)&&!Directory.Exists(path))
        {return new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.None,bufferSize,options);}
    }
    // A file already there is replaced only by a complete new one. Tests open a stream that fails halfway.
    internal static void Replace(Stream content,string destination,Func<string,Stream>? open=null)
    {
        string temp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{using(var output=open==null?Open(temp,4096,FileOptions.WriteThrough):open(temp))content.CopyTo(output);File.Move(temp,destination,true);}
        catch{try{File.Delete(temp);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}throw;}
    }
}
