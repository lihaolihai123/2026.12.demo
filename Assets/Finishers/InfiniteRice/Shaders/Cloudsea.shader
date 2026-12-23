Shader "Infinite Rice/Cloud sea"
{
 Properties { _GrainNoise("Noise",2D)="gray"{} }
 SubShader{
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+420"}
 Pass{
   Cull Off ZWrite Off
   HLSLPROGRAM
   #pragma target 4.5
   #pragma vertex vert
   #pragma fragment frag
   #include "TideCommon.hlsl"
   struct Vary{float4 pos:SV_POSITION;float3 ray:TEXCOORD0;};
   Vary vert(float4 v:POSITION){
     Vary o;
     float3 pos=TransformObjectToWorld(v.xyz);
     o.pos=TransformWorldToHClip(pos);
     o.ray=pos-_WorldSpaceCameraPos;
     return o;
   }
   float density(float3 p,float plane,float amp,float swirl){
       float y=(p.y-plane)/amp;
       float r=length(p.xz);
       float2 xz=p.xz;
       if(swirl>.001){
           xz=spun(xz,swirl*(1.12*log(.3+r)-F*.034));
           float a=atan2(xz.y,xz.x);
           y-=.28*swirl*sin(6*a-r*.25+F*.03);
       }
       float3 z=float3(xz.x+F*.009,p.y*1.14,xz.y)*(.46/amp);
       float f=n3(z)*.62+n3(z*2.51)*.254+n3(z*5.85)*.122;
       float edge=1-abs(y);
       return saturate((f-(SETNUM>.5&&SETNUM<1.5&&plane<35?.616:.722)+.294*edge)*4.6)*smoothstep(-.32,.4,edge);
   }
   float3 cumulus(float3 eye,float3 ray,float3 back,float plane,float amp,float swirl,float clear,float2 uv,float dark){
       float im=1/(max(abs(ray.y),.032)*(ray.y>0?1:-1));
       float t=(plane-eye.y)*im;
       float halfspan=abs(amp*im)*1.21;
       float first=max(0,t-halfspan),last=min(t+halfspan,147.);
       if(last<=first)return back;
       float dt=(last-first)/17.;
       float dist=first+dt*(.35+.28*hash12(floor(uv)));
       float3 sum=0;float tr=1;
       [loop] for(int j=0;j<17;j++){
          float3 p=eye+ray*dist;
          float gap=SETNUM<.5?1.:smoothstep(clear*.44,clear+.09,length(p.xz));
          float d=density(p,plane,amp,swirl)*gap;
          if(d>.007){
             float h=saturate(.47+.56*(p.y-plane)/amp);
             float light=saturate(.68+.85*(d-density(p+sunDir()*.345*amp,plane,amp,swirl)));
             float3 cloud=lerp(float3(.082,.197,.446),float3(1.24,1.13,1.062),saturate(.68*h+.29*light+.16*(1-d)));
             cloud+=float3(.26,.207,.155)*light*light*h;
             cloud*=lerp(1.,float3(.2,.29,.54),dark);
             float a=1-exp(-d*dt*1.91/amp);
             sum+=cloud*tr*a;tr*=1-a;
             if(tr<.01)break;
          }
          dist+=dt;
       }
       return lerp(back*tr+sum,back,smoothstep(32.,146.,first)*.86);
   }
   float3 sea(float3 v,float3 p,float t,float3 sky){
       float2 uv=p.xz;
       float2 at=uv*float2(.55,3.5);
       float wave=fbm2(at+F*float2(.06,-.052))+.32*fbm2(uv*float2(1.46,7.3)-F*.035);
       float3 ocean=lerp(float3(.008,.104,.30),float3(.012,.455,.535),saturate((wave-.32)*1.25));
       float d=length(uv);
       float foam=(.5+.5*cos(d*5+wave*6.-.128*F));
       float coast=lerp(6.,14.45,step(1.5,SETNUM));
       float island=pulse(d-coast,3.4);
       ocean=lerp(ocean,float3(.11,.84,.86),.65*island);
       float sharp=smoothstep(.92,1.04,wave);
       ocean+=float3(.63,.94,1.)*(island*foam*.45+sharp*.55);
       float3 l=sunDir();
       float glitter=saturate(dot(reflect(v,normalize(float3(.045*(wave-.5),1,.27*(wave-.5)))),l));
       ocean+=float3(2,1.62,.97)*pow(glitter,55.)*smoothstep(.57,.79,wave);
       if(SETNUM>1.5){
           float rr=F-334;
           float radial=d-wave*1.27;
           float dissipation=1.-smoothstep(20.,55.,rr);
           float crest=pulse(radial-rr*1.03,1.02);
           float wash=pulse(radial-rr*.81,.76)+.43*pulse(radial-rr*.63,.62);
           float breakup=.36+.64*smoothstep(.34,.95,wave);
           ocean+=foamWhite()*(dissipation*breakup*(.86*crest+.55*wash)+
                island*saturate(rr*.22)*foam*(.53+.47*dissipation));
       }
       return lerp(ocean,float3(.30,.608,.806),smoothstep(36.,166.,t));
   }
   float4 frag(Vary i):SV_Target{
      float3 dir=normalize(i.ray);
      float3 eye=_WorldSpaceCameraPos-_IRRoot.xyz;
      float sun=saturate(dot(sunDir(),dir));
      float u=saturate(dir.y);
      float3 sky=lerp(float3(.54,.793,1.02),float3(.029,.316,.768),smoothstep(-.025,.23,u));
      sky=lerp(sky,float3(.012,.075,.35),smoothstep(.28,1.,u));
      sky+=float3(1.2,1.02,.64)*(.18*pow(sun,12)+.88*pow(sun,90)+3.*pow(sun,1500)+2.*smoothstep(.9995,.99986,sun));
      float2 farUV=dir.xz/(.12+abs(dir.y));
      float strata=fbm2(farUV*float2(5,9)+float2(F*.005,0));
      float haze=smoothstep(.563,.764,strata)*smoothstep(.02,.16,dir.y);
      sky=lerp(sky,float3(.975,.99,1.08),haze*.64);
      float3 c=sky;
      if(SETNUM<.5||SETNUM>1.5){
          float h=SETNUM>.5?-3.16:-1.26;
          if(dir.y<-.001&&eye.y>h)c=sea(dir,eye+dir*((h-eye.y)/dir.y),(h-eye.y)/dir.y,sky);
          else if(dir.y>.006)c=cumulus(eye,dir,sky,17,5.2,0.,SETNUM>1.5?8.:1.,i.pos.xy,0.);
      }else{
          float dark=smoothstep(142.,155.,F)*(1-smoothstep(164.,174.,F));
          float swirl=smoothstep(179.,191.,F)*(1-smoothstep(213.,228.,F));
          float gap=lerp(.6,1.25,smoothstep(165,173,F))+swirl*.18;
          float3 back=lerp(float3(.104,.341,.76),float3(.42,.695,.921),smoothstep(-.93,-.065,dir.y));
          c=lerp(back,sky,smoothstep(-.054,.08,dir.y));
          c*=lerp(1.,float3(.18,.24,.58),dark);
          if(F<144&&dir.y<-.001){
              float d=(-6.-eye.y)/dir.y;
              float3 ocean=sea(dir,eye+dir*d,d,sky);
              c=lerp(ocean,c,smoothstep(139.,144.,F)*smoothstep(15.,23.,d));
          }
          float3 cloudEye=eye;
          if(F<172){
             // Along the tunnel, streaks vanish behind the off-axis vessel.
             float3 target=_IRBowl.xyz-eye-float3(0,.146*_IRBowl.w,0);
             float follow=step(156.999,F)*(1.-step(167.999,F));
             float2 ray=dir.xz-dir.y*target.xz*follow/max(.08,target.y);
             float a=atan2(ray.y,ray.x);
             float streak=smoothstep(.39,.84,fbm2(float2(a*9.,dir.y*2.4+F*.112)))*smoothstep(.003,.11,length(ray));
             c+=float3(.09,.195,.37)*streak*dark*(1.-smoothstep(166.,172.,F));
          }
          c=cumulus(cloudEye,dir,c,28.7,3.08,swirl,gap,i.pos.xy,dark);
          if(F>=165.){
             float open=smoothstep(168.,174.,F);
             float3 high=cumulus(eye,dir,c,43.,1.84,0.,7.6,i.pos.xy,.26*dark);
             c=lerp(c,high,open);
             // Let the break in the cloud reveal the silhouette before the sun
             // reaches the rim. Avoid a full-field white blink on the camera cut.
             float exitLight=smoothstep(164.,168.,F)*(1.-step(167.999,F));
             c+=float3(.024,.041,.066)*exitLight;
             float3 dim=lerp(float3(.43,.52,.72),float3(.78,.84,.94),smoothstep(168.,175.,F));
             c*=lerp(float3(1.,1.,1.),dim,step(167.999,F)*(1.-smoothstep(211.,224.,F)));
             c+=float3(.042,.029,.016)*pulse(F-171.,2.85);
          }
      }
      c+=impact*float3(.07,.139,.194);
      return float4(softClip(c),1);
   }
   ENDHLSL
 }
 }
}
