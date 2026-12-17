using System;
using System.IO;
using System.Text;

namespace CivilPro.Revizto
{
    public static class ClashMappingStore
    {
        public static ClashMapping Load(string path)
        {
            var info=new FileInfo(path);if(!info.Exists||info.Length>8*1024*1024)throw new IOException("Select a CivilPro mapping JSON smaller than 8 MB.");
            var mapping=ReviztoJson.Serializer().Deserialize<ClashMapping>(File.ReadAllText(path));ClashMatchPolicy.Validate(mapping);return mapping;
        }
        public static void Save(string path,ClashMapping mapping)
        {
            ClashMatchPolicy.Validate(mapping);path=Path.GetFullPath(path);
            if(!string.Equals(Path.GetExtension(path),".json",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Save mappings as a JSON sidecar, not a DWG.");
            string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(temporary,ReviztoJson.Serializer().Serialize(mapping),new UTF8Encoding(false));
                if(File.Exists(path))File.Replace(temporary,path,path+"."+Guid.NewGuid().ToString("N")+".bak");else File.Move(temporary,path);
            }
            finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
    }
}
