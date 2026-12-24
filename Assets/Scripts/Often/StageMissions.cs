using System;
using System.Collections.Generic;
using Assets.Scripts.Exert.BackSys;
using UnityEngine;

namespace Assets.Scripts.Often
{
    public static class StageMissions
    {
        public const int OrderedCushionLimit = 3;
        // Object contacts keep their place in the sequence; only later rails are optional.
        public static string RequiredOrder(string order)
        {
            var result=new System.Text.StringBuilder();int rails=0;
            foreach(char contact in order)
                if(contact=='O' || ++rails<=OrderedCushionLimit)result.Append(contact);
            return result.ToString();
        }
        [Serializable] public sealed class Mission
        {
            public string id, reference;
            [NonSerialized] public byte[] userReplay;
            public int episode, originalSlot;
            public int[] contactFrames;
            public int[] objectBalls;
            public int FirstObject => objectBalls[0];
            public int SecondObject => Array.Find(objectBalls, id => id != FirstObject);
            // With three opening banks, either object may be contacted first.
            public bool AllowsObjectSwap => order != null && order.IndexOf('O') >= OrderedCushionLimit;
            public string source, order;
            public int balls, cue, first, scoreFrame;
            public int replaySlot;
            public bool mirrorX, mirrorZ;
            public Vector2[] layout, route;
            public Assets.Scripts.Prack.BackSys.GameData.MatchEquipmentProfile cueEquipment;
            public Assets.Scripts.Prack.BackSys.GameData.MatchEquipmentProfile ResolveCueEquipment(Assets.Scripts.Prack.BackSys.GameData.MatchEquipmentProfile recorded)=>ReplayCueSnapshot.Resolve(cueEquipment,recorded);
        }
        public sealed class Shot
        {
            readonly Mission mission;
            readonly string requiredOrder;
            int cursor, cushions, objectCursor, firstObject = -1;
            bool followsDemo = true;
            public bool Decided { get; private set; }
            public bool Fouled { get; private set; }
            public bool Scored { get; private set; }
            public int Cushions => cushions;
            public bool RouteMatched => Scored && followsDemo && cursor == requiredOrder.Length
                && mission.objectBalls != null && objectCursor == mission.objectBalls.Length;
            public bool Passed => Decided && RouteMatched;

            public Shot(Mission mission) { this.mission = mission; requiredOrder=RequiredOrder(mission.order); }
            public void Finish() => Decided = true;
            void MatchContact(char contact)
            {
                followsDemo &= cursor < requiredOrder.Length && requiredOrder[cursor] == contact;
                cursor++;
            }
            public void Rail(char side)
            {
                if (Decided || Scored) return;
                cushions++;
                if(cushions<=OrderedCushionLimit)MatchContact(side);
            }
            public void Ball(int id)
            {
                if (Decided || id == mission.cue || id < 0 || id >= mission.balls) return;
                // After the second red the route is fixed, but a cue-to-cue foul
                // can still invalidate the shot until all balls stop.
                if (mission.balls == 4 && id < 2)
                {
                    Fouled = true;
                    Scored = false;
                    Decided = true;
                    return;
                }
                if (Scored) return;
                MatchContact('O');
                int expectedId = -1;
                if(mission.objectBalls != null && objectCursor < mission.objectBalls.Length) {
                    expectedId=mission.objectBalls[objectCursor];
                    int openingObject=firstObject<0?id:firstObject;
                    if(mission.AllowsObjectSwap && openingObject==mission.SecondObject)
                        expectedId=expectedId==mission.FirstObject?mission.SecondObject:mission.FirstObject;
                }
                followsDemo &= mission.objectBalls != null && objectCursor < mission.objectBalls.Length
                    && expectedId == id;
                objectCursor++;
                if (firstObject == -1) { firstObject = id; return; }
                if (id == firstObject) return;
                Decided = mission.balls != 4;
                Scored = mission.balls == 4 || cushions >= 3;
            }
        }
        [Serializable] sealed class Catalog { public Mission[] missions; }
        public struct DemoCushion
        {
            public int frame, number;
            public char side;
        }
        // Route vertices are the recorded contacts, not evenly timed animation targets.
        // Resolve them against the cropped/mirrored cue-ball frames once per stage.
        public static DemoCushion[] FindDemoCushions(Mission mission, IReadOnlyList<Vector2> cuePositions)
        {
            if(mission.route==null || mission.route.Length!=mission.order.Length+1 || cuePositions.Count<2)
                throw new System.IO.InvalidDataException("Missing stage contact route");
            var events=new List<DemoCushion>();
            if(mission.contactFrames!=null && mission.contactFrames.Length==mission.order.Length) {
                int last=-1;
                for(int i=0;i<mission.contactFrames.Length;i++) {
                    int frame=mission.contactFrames[i]-mission.first;
                    if(frame<last || frame<0 || frame>=cuePositions.Count || (cuePositions[frame]-mission.route[i+1]).sqrMagnitude>.00001f)
                        throw new System.IO.InvalidDataException("Invalid stage contact frame");
                    last=frame;
                    if(mission.order[i]!='O' && events.Count<OrderedCushionLimit)events.Add(new DemoCushion{frame=frame,side=mission.order[i],number=events.Count+1});
                }
                return events.ToArray();
            }
            int previous=0;
            for(int contact=0;contact<mission.order.Length;contact++)
            {
                int nearest=-1;float distance=float.MaxValue;
                for(int f=previous+1;f<cuePositions.Count;f++)
                {
                    float d=(cuePositions[f]-mission.route[contact+1]).sqrMagnitude;
                    if(d<distance){distance=d;nearest=f;}
                }
                if(nearest<0 || distance>.0025f)
                    throw new System.IO.InvalidDataException("Stage contact does not match recorded trajectory");
                previous=nearest;
                char side=mission.order[contact];
                if(side!='O' && events.Count<OrderedCushionLimit)events.Add(new DemoCushion {frame=nearest,side=side,number=events.Count+1});
            }
            return events.ToArray();
        }
        public enum Course { Training, Normal, User }
        static readonly Catalog[] catalogs=new Catalog[3];
        public static bool IsUser => SelectedCourse==Course.User;
        static string seriesTitle;
        public static Assets.Scripts.Prack.BackSys.GameData.MissionSeries CurrentSeries { get; private set; }
        public static void UseSeries(Assets.Scripts.Prack.BackSys.GameData.MissionSeries series)
        {
            var items=series.Missions.ConvertAll(entry=>{
                var a=entry.Analysis;
                Vector2 Position(int frame,int ball){
                    var p=a.Motion[frame,ball];
                    return new Vector2((p.x+1.304f)/2.606f,(.473f-p.z)/1.265f);
                }
                var layout=new Vector2[a.Balls];
                for(int i=0;i<a.Balls;i++)layout[i]=Position(0,i);
                var route=a.Frames.ConvertAll(f=>Position(f,a.Cue));
                route.Insert(0,layout[a.Cue]);
                return new Mission{id=series.Id+"-"+entry.Id,reference=entry.Title,userReplay=a.Bytes,
                    balls=a.Balls,cue=a.Cue,order=a.Order,scoreFrame=a.Score,objectBalls=a.Objects.ToArray(),
                    contactFrames=a.Frames.ToArray(),layout=layout,route=route.ToArray()};
            });
            catalogs[(int)Course.User]=new Catalog{missions=items.ToArray()};
            // Keep only the fields used for attempts, not the base64 copies and decoded frame arrays.
            CurrentSeries=new Assets.Scripts.Prack.BackSys.GameData.MissionSeries{
                Id=series.Id,Owner=series.Owner,Revision=series.Revision,Public=series.Public,
                Missions=series.Missions.ConvertAll(m=>new Assets.Scripts.Prack.BackSys.GameData.SeriesEntry{Id=m.Id})
            };
            seriesTitle=series.Title;
            Select(Course.User);
        }
        public static Course SelectedCourse { get; private set; } = Course.Normal;
        public static bool IsTraining => SelectedCourse==Course.Training;
        public static string CourseName => IsUser?seriesTitle:IsTraining?"훈련":"일반";
        static Catalog ActiveCatalog => CatalogFor(SelectedCourse);
        static Catalog CatalogFor(Course course) {
            int index=(int)course;
            if(catalogs[index]==null)catalogs[index]=JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("StageCourses/"+(course==Course.Training?"training":"normal")).text);
            return catalogs[index];
        }
        internal static IEnumerable<string> ProgressKeys() {
            foreach (Course course in new[] { Course.Training, Course.Normal })
                foreach (var mission in CatalogFor(course).missions)
                    yield return course+"."+mission.id;
        }
        public static int Count => ActiveCatalog.missions.Length;
        public const int Chances = 6;
        public static int Current { get; private set; } = 1;
        public static void Select(Course course) {
            if(course!=Course.User){catalogs[(int)Course.User]=null;CurrentSeries=null;}
            SelectedCourse=course;Current=1;
        }
        public static Mission Get(int stage) => ActiveCatalog.missions[stage-1];
        // Stable recording identity keeps stars attached to the same shot after insertions.
        internal static string ProgressPrefix => "StageMissions.v2." + GameApiClient.UserId + ".";
        static string Key(int stage) => ProgressPrefix + SelectedCourse + "." + Get(stage).id;
        public static Assets.Scripts.Prack.BackSys.GameData.MatchEquipmentProfile CreateCue() =>
            new Assets.Scripts.Prack.BackSys.GameData.MatchEquipmentProfile {
                CueVisual="",Power=100,FollowThrough=100,Tip=100,ShotSeconds=100,Guide=20,
                Ability=new Assets.Scripts.Prack.BackSys.GameData.CueAbilitySettings{Grade="A"}
            };
        // One saved integer keeps best stars (half-star units) and spent attempts together.
        public static int Best(int stage) => PlayerPrefs.GetInt(Key(stage)) / 10;
        public static int Spent(int stage) => PlayerPrefs.GetInt(Key(stage)) % 10;
        public static bool Open(int stage) => stage >= 1 && stage <= Count && (stage == 1 || Best(stage)>0 || Best(stage-1)>0);
        public static void Enter(int stage)
        {
            if (!Open(stage)) return;
            Current = stage;
            PracticeSceneFlow.Enter(PracticeSceneFlow.Mode.Stage);
        }
        static void Save(int best,int spent)
        {
            PlayerPrefs.SetInt(Key(Current),best*10+spent);
            PlayerPrefs.Save();
            if(!IsUser)StageSync.Changed(SelectedCourse+"."+Get(Current).id);
        }
        public static int BeginAttempt()
        {
            int left=Chances-Spent(Current);
            if (left>0) Save(Best(Current),Spent(Current)+1);
            return left;
        }
        public static void Win(int halfStars) => Save(Mathf.Max(Best(Current),halfStars),0);
        public static void Refill() => Save(Best(Current),0);
        public static string Stars(int halfStars) => (halfStars/2f).ToString("0.#");
    }
}
