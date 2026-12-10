using System;
using System.IO;
using System.Text;
using Assets.Scripts.Prack.BackSys.GameData;

namespace Assets.Scripts.Often
{
    // Cue-only deep copy: no account IDs, messages or character data in shot files.
    public static class ReplayCueSnapshot
    {
        public static MatchEquipmentProfile Copy(MatchEquipmentProfile p)
        {
            if(p==null)return new MatchEquipmentProfile();
            var a=p.Ability;
            return new MatchEquipmentProfile{CueId=p.CueId,CueVisual=p.CueVisual??"",Power=p.Power,FollowThrough=p.FollowThrough,Tip=p.Tip,ShotSeconds=p.ShotSeconds,Guide=p.Guide,CueTimeMin=p.CueTimeMin,CueTimeMax=p.CueTimeMax,
                Ability=a==null?null:new CueAbilitySettings{Grade=a.Grade,Initial=(int[])a.Initial.Clone(),Maximum=(int[])a.Maximum.Clone(),Reach=a.Reach}};
        }
        public static MatchEquipmentProfile Resolve(MatchEquipmentProfile missionOverride,MatchEquipmentProfile recorded)=>Copy(missionOverride??recorded);
        static void Validate(MatchEquipmentProfile p)
        {
            if(p.CueId<0||p.CueTimeMin<1||p.CueTimeMax<p.CueTimeMin||p.CueTimeMax>300||p.Guide<0||p.Guide>100)throw new InvalidDataException("Invalid recorded cue");
            if(p.Ability!=null){if(!p.Ability.Valid()||p.Power<0||p.Power>100||p.FollowThrough<0||p.FollowThrough>100||p.Tip<0||p.Tip>100||p.ShotSeconds<0||p.ShotSeconds>100)throw new InvalidDataException("Invalid recorded cue levels");}
            else if(p.Power< -40||p.Power>20||p.FollowThrough< -100||p.FollowThrough>100||p.Tip< -10||p.Tip>10||p.ShotSeconds< -5||p.ShotSeconds>5)throw new InvalidDataException("Invalid legacy cue");
        }
        public static void Write(BinaryWriter writer,MatchEquipmentProfile profile)
        {
            var p=Copy(profile);Validate(p);byte[] visual=Encoding.UTF8.GetBytes(p.CueVisual);if(visual.Length>1024)throw new InvalidDataException("Cue visual too long");
            writer.Write(1);writer.Write(p.CueId);writer.Write(visual.Length);writer.Write(visual);
            foreach(int n in new[]{p.Power,p.FollowThrough,p.Tip,p.ShotSeconds,p.Guide,p.CueTimeMin,p.CueTimeMax})writer.Write(n);
            writer.Write(p.Ability!=null);if(p.Ability==null)return;
            writer.Write((byte)p.Ability.Grade[0]);writer.Write(p.Ability.Reach);writer.Write(p.Ability.Initial.Length);
            foreach(int n in p.Ability.Initial)writer.Write(n);foreach(int n in p.Ability.Maximum)writer.Write(n);
        }
        public static MatchEquipmentProfile Read(BinaryReader reader)
        {
            if(reader.ReadInt32()!=1)throw new InvalidDataException("Unsupported cue metadata");
            var p=new MatchEquipmentProfile{CueId=reader.ReadInt64()};int length=reader.ReadInt32();if(length<0||length>1024)throw new InvalidDataException("Invalid cue visual length");
            var visual=reader.ReadBytes(length);if(visual.Length!=length)throw new EndOfStreamException();p.CueVisual=Encoding.UTF8.GetString(visual);
            p.Power=reader.ReadInt32();p.FollowThrough=reader.ReadInt32();p.Tip=reader.ReadInt32();p.ShotSeconds=reader.ReadInt32();p.Guide=reader.ReadInt32();p.CueTimeMin=reader.ReadInt32();p.CueTimeMax=reader.ReadInt32();
            if(reader.ReadBoolean()){
                string grade=((char)reader.ReadByte()).ToString();int reach=reader.ReadInt32(),count=reader.ReadInt32();if(count!=4&&count!=5)throw new InvalidDataException("Invalid cue stat count");
                var a=new CueAbilitySettings{Grade=grade,Reach=reach,Initial=new int[count],Maximum=new int[count]};
                for(int i=0;i<count;i++)a.Initial[i]=reader.ReadInt32();for(int i=0;i<count;i++)a.Maximum[i]=reader.ReadInt32();p.Ability=a;
            }
            Validate(p);return p;
        }
    }
}
