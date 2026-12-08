// Independent event times have bounded jitter: consecutive gaps are 1.25 +/- .55 seconds.
// No alternating switch or shared trigger; the two channels can overlap naturally.
void PulsarEvent(float clock,float channel,out float seed,out float age)
{
    float phase=.5+channel*.11;
    float slot=floor((clock-phase)/1.25);
    float latest=-100;
    seed=0;
    [unroll] for(int candidate=-1;candidate<=1;candidate++)
    {
        float index=slot+candidate;
        float id=index*197+channel*631+41;
        float start=floor((phase+index*1.25+(OlympianHash(id+7)*2-1)*.275)*60)/60;
        if(index>=0 && start<=clock && start>latest){latest=start;seed=id;}
    }
    age=clock-latest;
}
// Stable angular geometry per discharge: it grows for three 60 Hz ticks, then vanishes.
float2 PulsarBoltPoint(float2 a,float2 b,float u,float seed)
{
    float2 axis=b-a;
    float2 normal=float2(-axis.y,axis.x)/max(length(axis),.001);
    float cell=u*11,index=floor(cell);
    float zig=lerp(OlympianHash(index+seed),OlympianHash(index+1+seed),frac(cell))-.5;
    float fineCell=u*29,fineIndex=floor(fineCell);
    float fine=lerp(OlympianHash(fineIndex+seed+719),OlympianHash(fineIndex+1+seed+719),frac(fineCell))-.5;
    return a+axis*u+normal*(zig*.045+fine*.012)*min(1,length(axis)/.14)*sin(saturate(u)*3.14159265);
}
float PulsarBoltStroke(float2 p,float2 a,float2 b,float reach,float seed,float width)
{
    float2 axis=b-a;
    float u=dot(p-a,axis)/max(dot(axis,axis),.00001);
    float distance=length(p-PulsarBoltPoint(a,b,u,seed));
    return exp(-pow(distance/width,2))*step(0,u)*step(u,reach)*step(u,1);
}
// Original shop art faces left; gameplay and replay face the striking tip right.
fixed4 PulsarElectricity(float2 uv)
{
    if(_PulsarReverse>.5)uv.x=1-uv.x;
    fixed4 art=tex2D(_MainTex,uv);
    // Interior only: preserve the end collars, metal housing and glass boundary.
    float2 q=(uv-float2(.790,.5))/float2(.062,.180);
    float rounded=max(abs(q.x)-.86,0)/.14;
    float shape=length(float2(rounded,q.y));
    float mask=(1-smoothstep(.88,1,shape))*(1-smoothstep(.97,1,abs(q.x)))*art.a;
    // A narrow reflection packet rides the OUTER upper/lower glass rim, moving both ways.
    float surfaceX=.790-.060*cos(_VioletTime*1.9634954); // 3.2-second round trip, eased at each end.
    float rim=exp(-pow((abs(q.y)-1.02)/.16,2));
    float glassWindow=smoothstep(.720,.733,uv.x)*(1-smoothstep(.847,.860,uv.x));
    float packet=exp(-pow((uv.x-surfaceX)/.0085,2));
    float glint=exp(-pow((uv.x-surfaceX)/.0025,2));
    float3 surfaceLight=(float3(.12,.62,1)*packet*.62+float3(.7,.88,1)*glint*.7)*rim*glassWindow*art.a;
    if(mask<=0){art.rgb+=surfaceLight;return art;}
    float across=saturate((uv.x-.730)/.12);
    float3 quiet=float3(.014,.018,.046)+float3(.012,.016,.035)*(1-abs(q.y));
    // Retain a restrained longitudinal glass reflection without retaining painted bolts.
    quiet+=float3(.035,.038,.065)*exp(-pow((q.y-.72)/.075,2));
    float3 light=0;
    float blueField=0,redField=0;
    float2 position=float2(across,q.y*.14);
    [unroll] for(int channel=0;channel<2;channel++)
    {
        float seed,age;
        PulsarEvent(floor(_VioletTime*60+.001)/60,channel,seed,age);
        float frame=floor(age*60+.01);
        float enabled=step(0,frame)*(1-step(3,frame));
        float reach=frame<1?.20:frame<2?.55:1;
        float eventField=0;
        float3 tint=channel==0?float3(.015,.30,1):float3(1,.018,.025);
        // Two independent main trunks per color share the same three-frame event.
        [unroll] for(int trunk=0;trunk<2;trunk++)
        {
            float boltSeed=seed+trunk*997;
            float side=OlympianHash(boltSeed+53)>.5?1:-1;
            float2 source=float2(channel==0?.025:.975,(OlympianHash(boltSeed+73)-.5)*.045);
            float2 wall=float2(.18+OlympianHash(boltSeed+97)*.64,side*(.085+OlympianHash(boltSeed+101)*.02));
            float2 rebound=float2(.18+OlympianHash(boltSeed+131)*.64,-side*(.065+OlympianHash(boltSeed+151)*.035));
            float count=1+floor(OlympianHash(boltSeed+179)*3);
            [unroll] for(int segment=0;segment<2;segment++)
            {
                float2 a=segment==0?source:wall,b=segment==0?wall:rebound;
                float localReach=saturate(reach*2-segment);
                float core=PulsarBoltStroke(position,a,b,localReach,boltSeed+segment*83,.0055);
                float halo=PulsarBoltStroke(position,a,b,localReach,boltSeed+segment*83,.014);
                light+=(lerp(tint,float3(1,1,1),.48)*core+tint*halo*.4)*enabled;
                eventField=max(eventField,halo*enabled);
                [unroll] for(int branch=0;branch<3;branch++)
                {
                    float id=boltSeed+branch*137;
                    float chosenSegment=step(.5,OlympianHash(id+17));
                    float attach=.2+OlympianHash(id+37)*.6;
                    float2 branchStart=PulsarBoltPoint(a,b,attach,boltSeed+segment*83);
                    float angle=OlympianHash(id+59)*6.2831853;
                    float2 end=branchStart+float2(cos(angle),sin(angle))*(.045+OlympianHash(id+79)*.035);
                    float gate=step(branch+.5,count)*(1-step(.5,abs(chosenSegment-segment)))*step(attach,localReach);
                    float branchCore=PulsarBoltStroke(position,branchStart,end,1,id+113,.0022);
                    float branchHalo=PulsarBoltStroke(position,branchStart,end,1,id+113,.008);
                    light+=(lerp(tint,float3(1,1,1),.4)*branchCore+tint*branchHalo*.25)*gate*enabled;
                }
            }
            // A pinprick flashes wherever this event hits the glass wall, never a fixed center.
            float hit=step(.5,reach)*exp(-pow(length(position-wall)/.008,2));
            hit+=step(.99,reach)*exp(-pow(length(position-rebound)/.008,2));
            light+=lerp(tint,float3(1,1,1),.6)*hit*enabled;
        }
        if(channel==0)blueField=eventField;else redField=eventField;
    }
    // A local white spark appears only where independent blue/red discharges actually intersect.
    light+=float3(1,.86,1)*pow(saturate(min(blueField,redField)),.6)*1.2;
    return fixed4(lerp(art.rgb,quiet+light,mask)+surfaceLight,art.a);
}
