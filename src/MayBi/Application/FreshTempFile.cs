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
}
