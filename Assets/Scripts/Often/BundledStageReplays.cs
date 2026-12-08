using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Assets.Scripts.Often
{
    // Installation copies only unused slots. Local recordings and later edits always win.
    public static class BundledStageReplays
    {
        [Serializable] public sealed class Entry { public int slot;public string title,sha256; }
        [Serializable] public sealed class Catalog { public string revision;public Entry[] entries; }
        public static int Install(string directory,Catalog catalog,Func<int,byte[]> read)
        {
            if(catalog==null||string.IsNullOrEmpty(catalog.revision)||catalog.entries==null)throw new InvalidDataException("Missing stage replay catalog");
            string marker=Path.Combine(directory,".shared-stage-imported");
            if(File.Exists(marker)&&File.ReadAllText(marker)==catalog.revision)return 0;
            var files=new Dictionary<int,byte[]>();
            // Validate every resource before writing any slot or completion marker.
            foreach(var entry in catalog.entries){
                if(entry==null||entry.slot<1||entry.slot>100||files.ContainsKey(entry.slot))throw new InvalidDataException("Invalid stage replay slot");
                byte[] data=read(entry.slot);string hash;
                using(var sha=SHA256.Create())hash=data==null?"":BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
                if(hash!=entry.sha256)throw new InvalidDataException("Stage replay checksum mismatch: "+entry.slot);
                files.Add(entry.slot,data);
            }
            Directory.CreateDirectory(directory);int imported=0;
            foreach(var entry in catalog.entries){
                string path=Path.Combine(directory,$"slot{entry.slot:00}.bin");
                string title=Path.Combine(directory,$"slot{entry.slot:00}.title.txt");
                if(File.Exists(path)||File.Exists(title))continue;
                string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{File.WriteAllBytes(temp,files[entry.slot]);File.Move(temp,path);}
                finally{if(File.Exists(temp))File.Delete(temp);}
                // Never overwrite a title created by another writer during installation.
                using(var stream=new FileStream(title,FileMode.CreateNew,FileAccess.Write))
                using(var writer=new StreamWriter(stream,new UTF8Encoding(false)))writer.Write(entry.title??"");
                imported++;
            }
            File.WriteAllText(marker,catalog.revision);return imported;
        }
    }
}
