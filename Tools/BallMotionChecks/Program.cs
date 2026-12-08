using System;
using System.Collections.Generic;
using Assets.Scripts.Often;

static class Program
{
    static int checks;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }
    static float[] State(double t, int balls = 4)
    {
        var state = new float[balls*13];
        for (int b = 0; b < balls; b++) { state[b*13] = (float)t + b*10; state[b*13+6] = 1; state[b*13+7] = 1; }
        return state;
    }
    static void Main()
    {
        foreach (int balls in new[] {3,4})
        {
            var buffer = new BallMotionBuffer();
            Check(buffer.Sample(.01) == null, "Empty buffer produced a pose");
            Check(!buffer.Add(double.NaN, State(0,balls)), "Accepted invalid timestamp");
            var invalid=State(0,balls);invalid[0]=float.PositiveInfinity;
            Check(!buffer.Add(0,invalid), "Accepted invalid position");
            buffer.Add(0,State(0,balls));buffer.Add(.1,State(.1,balls));
            Check(buffer.Sample(.016)[0]==0, "Played without initial jitter buffer");
            buffer.Add(.2,State(.2,balls));buffer.Add(.15,State(.15,balls));
            buffer.Add(.2,State(.2,balls));
            Check(buffer.Count==4,"Overlap/duplicate packet created duplicate samples");
            double last=-1;
            for(int i=0;i<50;i++)
            {
                var pose=buffer.Sample(.016);
                Check(pose[0]>=last && pose[0]<=.20001,"Moved backwards or extrapolated beyond received path");last=pose[0];
                for(int b=1;b<balls;b++)Check(Math.Abs(pose[b*13]-pose[0]-10*b)<.00001,"Balls use different clocks");
            }
            Check(!buffer.Add(.05,State(.05,balls)), "Late historical packet rewound presentation");
            buffer.Add(.2,State(.2,balls),true);var final=buffer.Sample(.016);
            Check(buffer.Complete && final[0]==.2f,"Final pose was not exact");
            Check(!buffer.Add(.3,State(.3,balls)),"Motion continued after reliable terminal sample");
            buffer.Clear();buffer.Add(0,State(0,balls));buffer.Add(.2,State(.2,balls));buffer.Sample(.016);
            buffer.Add(5,State(5,balls),true);
            Check(buffer.Sample(.016)[0]==5 && buffer.Complete,"Prolonged outage invented a path or delayed turn completion");
            buffer.Clear();Check(buffer.Count==0 && !buffer.Complete,"New shot inherited old completion");
            buffer.Add(1,State(1,balls),true);Check(buffer.Sample(.016)[0]==1 && buffer.Complete,"All motion packets lost: final pose recovery failed");

            // 100Hz physics, ~30Hz overlapping packets, 15–95ms delivery jitter,
            // every seventh packet dropped. Reliable final arrives independently.
            var deliveries=new List<(double at,int tick)>();var random=new Random(47);
            for(int tick=0;tick<=500;tick+=3) if(tick/3%7!=4) deliveries.Add((tick*.01+.015+random.NextDouble()*.08,tick));
            deliveries.Sort((a,b)=>a.at.CompareTo(b.at));
            buffer.Clear();int cursor=0,lastPacket=-1;float previous=-1;int holds=0,maxHolds=0;bool ended=false;
            for(int render=0;render<360;render++)
            {
                double now=render/60.0;
                while(cursor<deliveries.Count&&deliveries[cursor].at<=now)
                {
                    int tick=deliveries[cursor++].tick;
                    if(tick<=lastPacket)continue;lastPacket=tick;
                    for(int k=Math.Max(0,tick-3);k<=tick;k++)buffer.Add(k*.01,State(k*.01,balls));
                }
                if(!ended&&now>=5.12){buffer.Add(5,State(5,balls),true);ended=true;}
                var pose=buffer.Sample(1.0/60);
                if(pose==null)continue;
                Check(pose[0]+.00001>=previous,"Jitter/reordering rewound the ball");
                if(now>.4&&now<4.9){holds=pose[0]==previous?holds+1:0;maxHolds=Math.Max(maxHolds,holds);}
                previous=pose[0];
            }
            Check(maxHolds<=1,"Playback visibly stalled under simulated jitter/loss");
            Check(buffer.Complete&&previous==5,"Reliable final did not settle all balls exactly");
            Console.WriteLine(balls+" balls: jitter/loss maximum repeated render frames="+maxHolds);
        }
        var qa=State(0);var qb=State(1);for(int q=0;q<4;q++)qb[q*13+6]=-1;
        var output=new float[qa.Length];BallMotionBuffer.Interpolate(qa,qb,.5f,output);
        Check(output[0]==.5f&&Math.Abs(output[6])==1,"Quaternion sign change collapsed rotation");
        Console.WriteLine("PASS "+checks+" motion checks");
    }
}
