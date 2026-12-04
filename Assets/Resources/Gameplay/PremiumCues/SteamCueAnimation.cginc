#ifndef MAGIC_STEAM_CUE_ANIMATION
#define MAGIC_STEAM_CUE_ANIMATION
   // Original asset pixel coordinates after DailyCueArt's tip-centered framing (2123 x 471).
   float2 UV(float2 p){return float2((p.x-23)/2123,(625-p.y)/471);}
   fixed4 Wheel(float2 p,float2 center,float radius,float angle,fixed4 original)
   {
    float2 d=p-center;
    float r=length(d),edge=1-smoothstep(radius-.8,radius+.8,r);
    if(edge<=0)return original;
    float q=r/radius;
    // Rebuild the wheel independently: the source contains a fixed rod through its hub.
    float lighting=saturate(.55-.28*d.y/radius-.13*d.x/radius);
    float3 brass=lerp(float3(.23,.12,.025),float3(.92,.67,.23),lighting);
    float3 metal=lerp(float3(.12,.13,.13),float3(.76,.73,.61),lighting);
    float3 c=float3(.018,.014,.012);
    float polar=atan2(d.y,d.x)-angle;
    float spoke=(1-smoothstep(.055,.12,abs(sin(polar*6))))*smoothstep(.16,.28,q)*(1-smoothstep(.79,.84,q));
    c=lerp(c,float3(.57,.035,.025)*( .75+.25*lighting),spoke);
    float redRim=smoothstep(.79,.82,q)*(1-smoothstep(.87,.89,q));
    c=lerp(c,float3(.48,.025,.015),redRim);
    c=lerp(c,brass,smoothstep(.88,.90,q));
    c=lerp(c,metal,smoothstep(.96,.98,q));
    float hub=1-smoothstep(.17,.2,q);
    c=lerp(c,metal,hub);
    c=lerp(c,brass,1-smoothstep(.10,.14,q));
    return lerp(original,fixed4(c,1),edge);
   }
   float CapsuleDistance(float2 p,float2 a,float2 b)
   {
    float t=saturate(dot(p-a,b-a)/max(dot(b-a,b-a),.001));
    return length(p-lerp(a,b,t));
   }
   float3 LinkBrass(float bevel,float shade)
   {
    return lerp(float3(.25,.115,.025),float3(.83,.49,.13),bevel)
        +float3(.23,.20,.12)*shade;
   }
   fixed4 Rod(float2 p,float2 a,float2 b,float width,fixed4 color)
   {
    float2 axis=normalize(b-a),normal=float2(-axis.y,axis.x);
    float dist=CapsuleDistance(p,a,b);
    float mask=1-smoothstep(width-.5,width+.5,dist);
    float bevel=1-smoothstep(width-1.5,width-.5,dist);
    float shade=saturate(.5-dot(p-a,normal)/(width*2));
    float3 brass=LinkBrass(bevel,shade);
    // Recessed longitudinal channel, leaving solid material around both eyes.
    float inset=min(16,length(b-a)*.3);
    float slotDistance=CapsuleDistance(p,a+axis*inset,b-axis*inset);
    float rim=1-smoothstep(width*.42,width*.42+.65,slotDistance);
    float slot=1-smoothstep(width*.27,width*.27+.55,slotDistance);
    brass=lerp(brass,float3(.95,.69,.3),rim);
    brass=lerp(brass,float3(.055,.043,.027),slot);
    return lerp(color,fixed4(brass,1),mask);
   }
   fixed4 Pin(float2 p,float2 center,float radius,float angle,fixed4 color)
   {
    float2 d=p-center;float r=length(d),q=r/radius;
    float mask=1-smoothstep(radius-.5,radius+.5,r);
    float shade=saturate(.5-d.y/(radius*2)-d.x/(radius*5));
    float3 c=LinkBrass(1-smoothstep(.82,.99,q),shade);
    // Concentric bearing collar and recessed steel hex fastener.
    c=lerp(c,float3(.96,.73,.36),smoothstep(.70,.75,q)*(1-smoothstep(.79,.84,q)));
    c=lerp(c,float3(.12,.085,.04),1-smoothstep(.57,.64,q));
    float polar=atan2(d.y,d.x)-angle;
    float hexRadius=cos(fmod(polar+6.2831853,1.04719755)-.52359878)*r;
    float bolt=1-smoothstep(radius*.40,radius*.46,hexRadius);
    float3 steel=lerp(float3(.27,.28,.29),float3(.88,.87,.8),shade);
    c=lerp(c,steel,bolt);
    c=lerp(c,steel*.65,1-smoothstep(radius*.28,radius*.32,hexRadius));
    return lerp(color,fixed4(c,1),mask);
   }
   fixed4 Rivet(float2 p,float2 center,fixed4 color)
   {
    float2 d=p-center;float r=length(d);
    float3 c=lerp(float3(.22,.1,.02),float3(.96,.73,.34),saturate(.65-d.y*.3));
    return lerp(color,fixed4(c,1),1-smoothstep(1.2,1.9,r));
   }
   fixed4 CouplingBeam(float2 p,float2 a,float2 b,fixed4 color)
   {
    color=Rod(p,a,b,5.5,color);
    float2 axis=normalize(b-a),normal=float2(-axis.y,axis.x);
    color=Rivet(p,a+axis*12+normal*3,color);
    color=Rivet(p,a+axis*12-normal*3,color);
    color=Rivet(p,b-axis*12+normal*3,color);
    return Rivet(p,b-axis*12-normal*3,color);
   }
   fixed4 SteamCueSample(float2 uv)
   {
    float2 p=float2(uv.x*2123+23,625-uv.y*471);
    fixed4 color=tex2D(_MainTex,uv);
    if(p.x>165 && p.x<535 && p.y>410)
    {
     // Erase the old painted coupling/connecting rods before drawing independent parts.
     // Wheel discs below replace the portions of that rod baked into their spokes and rims.
     if(p.x>242 && p.x<486 && p.y>450 && p.y<471)color=fixed4(0,0,0,0);
     // The locomotive faces left; negative rotation in image coordinates rolls it forward.
     float angle=-_SteamTime*1.9;
     color=Wheel(p,float2(200,475),28,angle*44/28,color);
     color=Wheel(p,float2(294,459),44,angle,color);
     color=Wheel(p,float2(386,459),44,angle,color);
     color=Wheel(p,float2(480,459),44,angle,color);
     float2 crank=float2(cos(angle),sin(angle))*22;
     float2 a=float2(294,459)+crank;
     float2 b=float2(386,459)+crank;
     float2 c=float2(480,459)+crank;
     // Separate rotating crank webs connect fixed axle hubs to eccentric pins.
     color=Rod(p,float2(294,459),a,5,color);
     color=Rod(p,float2(386,459),b,5,color);
     color=Rod(p,float2(480,459),c,5,color);
     color=Pin(p,float2(294,459),5,angle,color);
     color=Pin(p,float2(386,459),5,angle,color);
     color=Pin(p,float2(480,459),5,angle,color);
     // Rigid, horizontal coupling beam: all three pins share the same crank offset.
     color=CouplingBeam(p,a,b,color);
     color=CouplingBeam(p,b,c,color);
     // Slider-crank: the piston slides horizontally while the main rod pivots at the first crankpin.
     float sliderY=450;
     float2 slider=float2(a.x-sqrt(max(60*60-(a.y-sliderY)*(a.y-sliderY),0)),sliderY);
     color=Rod(p,float2(211,sliderY),slider,3,color);
     color=Rod(p,slider,a,4.5,color);
     // The crosshead slides on a horizontal guide, never rotating with the main rod.
     float2 block=abs(p-slider)-float2(7,6);
     float blockDistance=length(max(block,0))+min(max(block.x,block.y),0);
     color=lerp(color,fixed4(LinkBrass(1-smoothstep(-1.5,0,blockDistance),saturate(.5-(p.y-slider.y)/12)),1),1-smoothstep(-.5,.5,blockDistance));
     color=Pin(p,slider,4,0,color);
     color=Pin(p,a,10,angle,color);color=Pin(p,b,10,angle,color);color=Pin(p,c,10,angle,color);
    }
    if(p.x>95 && p.x<1000 && p.y<254)
    {
     // Lift briefly from the chimney, then trail behind the left-facing locomotive.
     float density=0,light=0;
     [unroll] for(int k=0;k<10;k++)
     {
      float age=frac(_SteamTime*.32+k/10.0);
      float lift=35*(1-exp(-age*14))+7*age;
      float2 center=float2(169+600*age,252-lift+sin(age*12+k*1.3)*5*age);
      float radius=8+18*age;
      float2 delta=(p-center)/float2(18+65*sqrt(age),radius);
      float cloud=exp(-dot(delta,delta)*2.5);
      float fade=smoothstep(0,.045,age)*(1-smoothstep(.45,1,age));
      float alpha=cloud*fade*.55;
      density=1-(1-density)*(1-alpha);
      light+=alpha*(.58+.13*sin(k+age*5));
     }
     density*=smoothstep(154,170,p.y)*(1-smoothstep(250,254,p.y));
     color=fixed4(.67,.66,.63,density);
     color.rgb+=min(light,.15);
    }
    return color;
   }
#endif
