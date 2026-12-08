using System;
using UnityEngine;
using Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital;
class Program
{
    static int checks;
    static void Check(bool ok,string label) { checks++; if(!ok)throw new Exception(label); }
    static bool Bits(float a,float b)=>BitConverter.SingleToInt32Bits(a)==BitConverter.SingleToInt32Bits(b);
    static float Energy(Vector3 v,Vector3 w,float r)=>v.sqrMagnitude+.4f*r*r*w.sqrMagnitude;
    static (Vector3 end,float roll) Sim(Vector3 v,Vector3 w,float persistence,bool verify=true)
    {
        const float dt=.0025f,r=.0285f;
        var settings=new ClothPhysicsSettings();var p=Vector3.zero;float roll=-1;
        for(int i=0;i<1200;i++) {
            float energy=Energy(v,w,r);
            FollowThroughProfile.ApplyPersistence(v,ref w,r,dt,persistence,settings.stopSpeed);
            ClothPhysics.Step(ref v,ref w,r,dt,settings);p+=v*dt;
            if(verify)Check(float.IsFinite(p.x)&&Energy(v,w,r)<=energy+1e-4f,"finite dissipative trajectory");
            if(roll<0&&(v+Vector3.Cross(w,Vector3.down*r)).magnitude<.0001f)roll=(i+1)*dt;
        }
        return(p,roll);
    }
    static void Main()
    {
        foreach(float power in new[]{0f,.01f,.1f,.4f,.639f,.92f,1f,1.3f})
        foreach(float angle in new[]{0f,5f,15f,30f,45f})
        foreach(float tip in new[]{0f,.5f,1f})
        foreach(float follow in new[]{0f,.2f,1f}) {
            float oldLever=power<=0?0:.46f*.4f*1.5f/power;
            float oldPersistence=Mathf.Lerp(.36f,.92f,Mathf.Clamp01(power));
            Check(Bits(oldLever,FollowThroughProfile.SpinLeverScale(power,angle)),"ordinary impulse unchanged");
            Check(Bits(oldPersistence,FollowThroughProfile.Persistence(power,tip,follow,angle)),"ordinary damping unchanged");
        }
        foreach(float a in new[]{45f,45.001f,50f,60f,70f,74.999f,75f,80f}) {
            Check(FollowThroughProfile.SpinLeverScale(0,a)==0,"zero stroke");
            float left=FollowThroughProfile.SpinLeverScale(.64f,a-.001f),right=FollowThroughProfile.SpinLeverScale(.64f,a+.001f);
            Check(MathF.Abs(left-right)<.0001f,"smooth elevation transition");
        }
        float previous=0;
        foreach(float power in new[]{.01f,.1f,.4f,.64f,.92f,1f}) {
            float torque=power*FollowThroughProfile.SpinLeverScale(power,80);
            Check(torque>previous,"masse torque increases with power"); previous=torque;
            Check(MathF.Abs(torque/power-.8f)<1e-6f,"fixed bounded masse lever");
        }
        // Recorded first-moving-frame vectors. No ball/rail contacts are simulated here.
        var slots=new[]{(7,.650277f,new Vector3(-.565f,0,.405f),new Vector3(50.45f,-17.28f,-97.33f)),
                        (8,.639f,new Vector3(-.552f,0,.356f),new Vector3(51f,-16.86f,-97.10f)),
                        (10,.919642f,new Vector3(-.8f,0,.509f),new Vector3(51.17f,-16.88f,-97.25f))};
        foreach(var (slot,power,v,w) in slots) {
            var old=Sim(v,w,FollowThroughProfile.Persistence(power,1,.2f));
            float ratio=FollowThroughProfile.SpinLeverScale(power,80)/FollowThroughProfile.SpinLeverScale(power);
            var now=Sim(v,w*ratio,FollowThroughProfile.Persistence(power,1,.2f,80));
            Check(now.roll>old.roll*1.4f,"longer natural sliding/curve phase");
            Check(now.roll>0&&now.roll<2,"eventual transition to rolling");
            // Reflection across X: angular velocity is an axial vector.
            var mirrored=Sim(new Vector3(-v.x,v.y,v.z),new Vector3(w.x,-w.y,-w.z)*ratio,1,false);
            Check((mirrored.end-new Vector3(-now.end.x,now.end.y,now.end.z)).magnitude<.0001f,"left/right symmetry");
            Console.WriteLine($"slot {slot}: spin x{ratio:F2}; free-cloth sliding {old.roll:F3}s -> {now.roll:F3}s");
        }
        // Draw gating: centre/top/soft shots and masse remain exactly unchanged.
        foreach(float power in new[]{0f,.2f,.4f,.69f,1f})
        foreach(float height in new[]{-.9f,-.5f,0f,.9f})
        foreach(float angle in new[]{0f,30f,45f,80f}) {
            var direction=new Vector3(0,-MathF.Sin(angle*MathF.PI/180),MathF.Cos(angle*MathF.PI/180));
            var up=Vector3.Cross(direction,Vector3.right);
            var offset=up*(height*.0285f)+Vector3.right*.005f;var original=offset;
            float persistence=.6f;
            FollowThroughProfile.AdjustPowerDraw(ref offset,ref persistence,direction,.0285f,power);
            if(power<=.4f || height>=-.65f || angle>=45f)
                Check(offset==original && Bits(persistence,.6f),"ordinary/masse draw gate unchanged");
            Check(Bits(offset.x,original.x),"side-tip lever unchanged");
        }
        // Reachable UI lower tip must receive the full deep-draw profile.
        var reachableTip=Vector3.down*(.70f*.0285f);float reachablePersistence=.6f;
        FollowThroughProfile.AdjustPowerDraw(ref reachableTip,ref reachablePersistence,Vector3.forward,.0285f,.7f);
        Check(MathF.Abs(reachableTip.y-(-.70f*.0285f*1.75f))<1e-6f,"reachable UI deep draw gain");
        Check(reachablePersistence==1,"reachable UI deep draw persistence");
        var normal=Vector3.forward;
        const float radius=.0285f;
        foreach(float speed in new[]{.1f,.5f,1f,3f}) {
            var incoming=new Vector3(.4f,0,-speed);
            var rolling=Vector3.Cross(Vector3.up,incoming)/radius;
            var native=rolling*.3f;var result=native;
            FollowThroughProfile.PreserveRailOverspin(ref result,new Vector3(.3f,0,speed*.9f),incoming,rolling,normal,radius);
            Check(result==native,"ordinary rolling rail unchanged");
        }
        var rng=new System.Random(11);
        for(int i=0;i<1000;i++) {
            float speed=.1f+(float)rng.NextDouble()*3;
            var incoming=new Vector3(-1,0,-speed);
            var before=new Vector3(-speed/radius*(1+(float)rng.NextDouble()*5),-30,-20);
            var outgoing=new Vector3(-.9f,0,speed*.9f);var spin=before*.25f;var native=spin;
            FollowThroughProfile.PreserveRailOverspin(ref spin,outgoing,incoming,before,normal,radius);
            Check(Energy(outgoing,spin,radius)<=Energy(incoming,before,radius)+.0001f,"rail energy bounded");
            Check(spin.x>=before.x-.0001f && spin.x<=native.x+.0001f,"only retained incoming spin");
            Check(spin.y==native.y && spin.z==native.z,"unrelated spin components unchanged");
        }
        // Isolated rail fixture: enough stored draw must bend back without a scripted kick.
        var railV=new Vector3(-.9f,0,.72f);var railW=new Vector3(-20,-40,-30);
        FollowThroughProfile.PreserveRailOverspin(ref railW,railV,new Vector3(-1,0,-.8f),
            new Vector3(-150,-40,-30),normal,radius);
        Check(railV.z==.72f,"no added linear kick");
        float z=0;bool returned=false;var cloth=new ClothPhysicsSettings();
        for(int i=0;i<800;i++) {
            FollowThroughProfile.ApplyPersistence(railV,ref railW,radius,.0025f,1,cloth.stopSpeed);
            ClothPhysics.Step(ref railV,ref railW,radius,.0025f,cloth);z+=railV.z*.0025f;
            if(z<0) { returned=true;break; }
        }
        Check(returned,"cloth returns overspin ball to same rail");
        Console.WriteLine("Draw/rail checks: ordinary gates, energy, component preservation and natural rail return PASS.");
        Console.WriteLine($"PASS: {checks} checks. Fixed gravity; ball collisions and Unity visuals require play-mode validation.");
    }
}
namespace Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital
{
    public partial class PhysicsMng { public bool useCalibratedPhysics=true; public bool UsesPracticePhysics=>true; }
}


