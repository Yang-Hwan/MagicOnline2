using System;
using System.Collections.Generic;
using System.IO;

namespace Assets.Scripts.Often
{
    public static class ReplaySlotDeletion
    {
        // Remove only this slot from the list. Keep both files together in a local backup.
        public static string Delete(string directory,int slot,int count)
        {
            if(count<1||count>100||slot<0||slot>=count)throw new ArgumentOutOfRangeException(nameof(slot));
            ReplaySlotOrder.Recover(directory);
            string stem=$"slot{slot+1:00}";
            var sources=new List<string>();
            foreach(string ext in new[]{".bin",".title.txt"}){string path=Path.Combine(directory,stem+ext);if(File.Exists(path))sources.Add(path);}
            if(sources.Count==0)return null;
            string backup=Path.Combine(directory,".deleted-slots",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(backup);var moved=new List<string>();
            try{
                foreach(string source in sources){File.Move(source,Path.Combine(backup,Path.GetFileName(source)));moved.Add(source);}
                return backup;
            }catch{
                for(int i=moved.Count-1;i>=0;i--)File.Move(Path.Combine(backup,Path.GetFileName(moved[i])),moved[i]);
                throw;
            }
        }
    }
}
