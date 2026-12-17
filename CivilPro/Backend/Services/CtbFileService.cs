using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using CivilPro.ThirdParty.AcadCtb;

namespace CivilPro.PlotStyles
{
    public static class CtbFileService
    {
        public static void Create(string output,IList<CtbStyle> styles,CancellationToken cancel,Action<string,int> progress)
        {
            if(string.IsNullOrWhiteSpace(output) || !string.Equals(Path.GetExtension(output),".ctb",StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Choose a new output file with the .ctb extension.");
            string target=Path.GetFullPath(output), folder=Path.GetDirectoryName(target);
            if(!Directory.Exists(folder)) throw new DirectoryNotFoundException("The output folder does not exist.");
            if(File.Exists(target) || Directory.Exists(target)) throw new IOException("The output already exists. Choose another name; existing CTBs are never overwritten.");
            cancel.ThrowIfCancellationRequested(); progress?.Invoke("Serializing 255 previewed ACI entries",1);
            byte[] bytes=AcadCtbCodec.Encode(styles);
            cancel.ThrowIfCancellationRequested(); progress?.Invoke("Verifying generated CTB and checksums",2);
            string body=AcadCtbCodec.DecodeAndValidate(bytes);
            if(body!=AcadCtbCodec.BuildBody(styles)) throw new InvalidDataException("Generated CTB differs from the reviewed standard.");
            string temp=Path.Combine(folder,".civilpro-ctb-"+Guid.NewGuid().ToString("N")+".tmp"); bool owned=false;
            try
            {
                cancel.ThrowIfCancellationRequested();
                using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) { owned=true; stream.Write(bytes,0,bytes.Length); stream.Flush(true); }
                progress?.Invoke("Verifying written CTB",3);
                if(AcadCtbCodec.DecodeAndValidate(File.ReadAllBytes(temp))!=body) throw new InvalidDataException("Written CTB verification failed.");
                cancel.ThrowIfCancellationRequested(); progress?.Invoke("Publishing new CTB (non-cancellable)",4);
                // No cancellation after this boundary. File.Move on Framework refuses an existing target.
                File.Move(temp,target); owned=false;
            }
            finally { if(owned && File.Exists(temp)) File.Delete(temp); }
        }
    }
}
