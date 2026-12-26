using System;
using System.Collections.Generic;
using System.IO;

namespace Assets.Scripts.Prack.BackSys.GameData
{
    [Serializable] public class SeriesEntry
    {
        public string Id="", Title="", Data="";
#if UNITY_5_3_OR_NEWER
        [NonSerialized] public UserMissionReplay Analysis;
#endif
    }
    // Normalized x/y pairs, with the origin at the top left of the playing surface.
    [Serializable] public class SeriesCover
    {
        public float[] Layout=Array.Empty<float>(), Route=Array.Empty<float>();
    }
    [Serializable] public class MissionSeries
    {
        public string Id="", Title="", Author="", Owner="";
        public bool Official, Public, PublishedBefore, Hidden, Recommended, ConfirmReset;
        public int Count, Revision, ConfirmFee, Players, Completes, Votes, Played, Weekly, Rank, CreatorRank;
        public long PublishedAt;
        public SeriesCover Cover=new SeriesCover();
        public string[] OrderIds=Array.Empty<string>();
        public List<SeriesEntry> Missions=new List<SeriesEntry>();
    }
    [Serializable] public class SeriesPage
    {
        public MissionSeries[] Items=Array.Empty<MissionSeries>();
        public SeriesBlock[] Blocked=Array.Empty<SeriesBlock>();
        public int Games, CreatorRank, Slots;
        public bool Linked, Restricted, PublishedToday, DailyLimitExempt, SlotLimitExempt;
        public long Coins;
    }
    [Serializable] public class SeriesBlock { public string Id="", Author=""; }
    [Serializable] public class SeriesAction
    {
        public string Entry="", Ticket="", Reason="";
        public int Revision;
        public bool Value;
    }
    public static class SeriesRules
    {
        public const int Fee=10000, MinGames=20, MinMissions=5, VoteAfter=3;
        public static readonly string[] Grades={"일반","브론즈","실버","골드","다이아","명예의 전당"};
        public static readonly string[] Creators={"일반 제작자","우수 제작자","인기 제작자","마스터 제작자","전설의 제작자"};
        public static readonly int[] Slots={3,5,10,20,30};
        public static readonly int[] Players={0,10,30,100,300,1000}, Votes={0,3,10,30,100,300};
        public static int Grade(int players,int votes){
            for(int i=Grades.Length-1;i>0;i--)if(players>=Players[i]&&votes>=Votes[i])return i;
            return 0;
        }
        public static readonly string[] Reasons={"부적절한 제목","반복 등록·도배","미션 오류","광고·홍보"};
    }
    [Serializable] public class SeriesOrder { public string[] Ids=Array.Empty<string>(); }

    // Same contact rules as Tools/export_stage_modes.py. Keep only individual shot motion;
    // equipment snapshots and presentation streams must never enter a public mission.
    public sealed class UserMissionReplay
    {
        public struct Ball { public float x,z,v,w; }
        public int Balls,Cue,Score;
        public float Step;
        public string Order="";
        public readonly List<int> Frames=new List<int>(), Objects=new List<int>();
        public Ball[,] Motion=new Ball[0,0];
        public byte[] Bytes=Array.Empty<byte>();
        const string Invalid="개별 리플레이 형식을 확인해 주세요";
        static void Check(bool ok) { if(!ok)throw new InvalidDataException(Invalid); }
        static float Number(BinaryReader r) {
            float n=r.ReadSingle();Check(Math.Abs(n)<100000);return n;
        }
        static void Rotation(BinaryReader r) {
            float n=0;
            for(int i=0;i<4;i++){float v=Number(r);n+=v*v;}
            Check(n>=.9f && n<=1.1f);
        }
        public SeriesCover Cover()
        {
            var cover=new SeriesCover{Layout=new float[2*Balls],Route=new float[2*(Frames.Count+1)]};
            void Point(float[] pairs,int i,Ball b){
                pairs[i*2]=(b.x+1.304f)/2.606f;
                pairs[i*2+1]=(.473f-b.z)/1.265f;
            }
            for(int i=0;i<Balls;i++)Point(cover.Layout,i,Motion[0,i]);
            Point(cover.Route,0,Motion[0,Cue]);
            for(int i=0;i<Frames.Count;i++)Point(cover.Route,i+1,Motion[Frames[i],Cue]);
            return cover;
        }
        // A missed shot is still a selectable replay. This preview never authorizes registration.
        public static SeriesCover Preview(byte[] data)=>Read(data,true,true).Cover();
        public static UserMissionReplay Analyze(byte[] data,bool local=false)=>Read(data,local,false);
        static UserMissionReplay Read(byte[] data,bool local,bool preview)
        {
            Check(data.Length<=4000000 && data.Length>=24);
            using(var r=new BinaryReader(new MemoryStream(data,false))) {
                Check(r.ReadInt32()==0x4D525031);
                int version=r.ReadInt32();
                Check(version==1||version==2||version==3||(local&&version==6));
                var a=new UserMissionReplay{Balls=r.ReadInt32(),Cue=r.ReadInt32(),Step=Number(r),Bytes=data};
                int count=r.ReadInt32();
                Check((a.Balls==3||a.Balls==4)&&a.Cue>=0&&a.Cue<2&&a.Step>0&&a.Step<=1&&count>=2&&count<=25000);
                if(version>=2&&r.ReadBoolean()){
                    float p=Number(r),f=Number(r),x=Number(r),y=Number(r);
                    Check(p>=0&&p<=1&&f>=0&&f<=1&&x*x+y*y<=371*371);Rotation(r);
                }
                if(version==6){
                    int pos=(int)r.BaseStream.Position;
                    r.BaseStream.Position+=12;
                    int length=r.ReadInt32();Check(length>=0&&length<data.Length);
                    r.BaseStream.Position+=length+28;
                    if(r.ReadBoolean()){
                        r.BaseStream.Position+=5;
                        int levels=r.ReadInt32();Check(levels>=0&&levels<=1000);
                        r.BaseStream.Position+=levels*8;
                    }
                    int end=(int)r.BaseStream.Position;Check(end<data.Length);
                    if(!preview){
                        a.Bytes=new byte[pos+data.Length-end];
                        Array.Copy(data,a.Bytes,pos);a.Bytes[4]=3;
                        Array.Copy(data,end,a.Bytes,pos,data.Length-end);
                    }
                }
                Check(data.Length-r.BaseStream.Position==count*(4+a.Balls*52+(version>=3?54:0)));
                a.Motion=new Ball[count,a.Balls];
                for(int i=0;i<count;i++){
                    Check(Math.Abs(Number(r)-i*a.Step)<=.01f);
                    for(int j=0;j<a.Balls;j++){
                        float x=Number(r),y=Number(r),z=Number(r);
                        Check(Math.Abs(x)<1.45f&&Math.Abs(z)<1&&Math.Abs(y)<10);
                        Rotation(r);
                        float v=Number(r);Number(r);
                        a.Motion[i,j]=new Ball{x=x,z=z,v=v,w=Number(r)};
                        for(int k=0;k<3;k++)Number(r);
                    }
                    if(version>=3){r.ReadBoolean();r.ReadBoolean();for(int k=0;k<13;k++)Number(r);}
                    if(i>0&&(a.Score==0||a.Balls==4)){
                        try{a.Contact(i);}
                        catch(InvalidDataException) when(preview){return a;}
                        if(preview&&a.Score>0)return a;
                    }
                }
                if(!preview&&a.Score==0)throw new InvalidDataException("두 적구 득점 미확인");
                return a;
            }
        }
        readonly Dictionary<int,int> last=new Dictionary<int,int>();
        int rails;
        void Add(int frame,char side,int id=-1){
            int key=id<0?side:id;
            if(last.TryGetValue(key,out int prior)&&frame-prior<=3)return;
            Check(Order.Length<128);
            last[key]=frame;Frames.Add(frame);Order+=side;
            if(side!='O'){rails++;return;}
            if(Balls==4&&id<2)throw new InvalidDataException("상대 수구 접촉");
            Objects.Add(id);
            if(id==Objects[0])return;
            if(Balls==3&&rails<3)throw new InvalidDataException("3쿠션 미달");
            Score=frame;
        }
        void Rail(int f,float x,float y,float v,float w,float low,float high,char l,char h){
            if(v*w>=0||Math.Abs(v-w)<=.025)return;
            float predicted=x+v*Step;
            if(v<0&&Math.Min(x,Math.Min(y,predicted))<low+.006)Add(f,l);
            if(v>0&&Math.Max(x,Math.Max(y,predicted))>high-.006)Add(f,h);
        }
        static double Length(double x,double y)=>Math.Sqrt(x*x+y*y);
        static double Distance(double x,double z,double dx,double dz,double max){
            double n=dx*dx+dz*dz,t=n==0?0:Math.Max(0,Math.Min(max,-(x*dx+z*dz)/n));
            return Length(x+t*dx,z+t*dz);
        }
        void Contact(int f){
            Ball a=Motion[f-1,Cue],b=Motion[f,Cue];
            // Keep the scoring route fixed, but a later contact with the other cue still fouls.
            if(Score==0){
                Rail(f,a.x,b.x,a.v,b.v,-1.304f,1.302f,'L','R');
                Rail(f,a.z,b.z,a.w,b.w,-.792f,.473f,'B','T');
            }
            for(int j=0;j<Balls;j++){
                if(j==Cue)continue;
                if(Score!=0&&(Balls!=4||j>=2))continue;
                Ball c=Motion[f-1,j],d=Motion[f,j];
                double dv=Length(d.v-c.v,d.w-c.w),cv=Length(b.v-a.v,b.w-a.w);
                if(!(Length(c.v,c.w)<.00001&&dv>.00001&&cv>.001)&&(dv<.012||cv<.012))continue;
                double x=a.x-c.x,z=a.z-c.z;
                if(Math.Min(Distance(x,z,b.x-d.x-x,b.z-d.z-z,1),
                    Distance(x,z,(a.v-c.v)*Step,(a.w-c.w)*Step,1.2))<.0595)Add(f,'O',j);
            }
        }
    }
}
