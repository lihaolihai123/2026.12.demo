Shader "EF Studio/Soft Portrait"
{
 Properties {
    _BaseMap("Paint / base color",2D)="white"{}
    _MRO("Metal / reflection / AO / smoothness",2D)="white"{}
    _NormalGL("Linear normal (+Y)",2D)="bump"{}
    _Mask("Face SDF / embroidery / silk mask",2D)="black"{}
    _Fiber("Strand direction and detail",2D)="gray"{}
    _Silk("Silk distribution",2D)="black"{}
    _Crown("Crown flow",2D)="gray"{}
    _Mode("Surface ID", Float)=0
    _Tint("Linear tint",Vector)=(1,1,1,1)
    _Shade("Shadow tint",Vector)=(.55,.48,.65,1)
    _Packed("MRO multiplier",Vector)=(1,1,1,1)
    _Style("Normal / lift / PBR / rim",Vector)=(0,.1,.2,.05)
    _Extra("Dark value / fiber / silk gain / offset",Vector)=(1,.7,1,0)
    _Red("Thread R",Vector)=(1,1,1,1)
    _Green("Thread G",Vector)=(1,1,1,1)
    _Blue("Thread B",Vector)=(1,1,1,1)
    _Exposure("Exposure",Range(0,2))=1
    _Gloss("Hair sheen",Range(0,3))=1
    [HideInInspector]_DuelContact("Duel correction",Vector)=(0,0,0,0)
    [HideInInspector]_DuelDivider("Hem separation",Vector)=(0,0,0,0)
    [HideInInspector]_DuelNeck("Neck",Vector)=(0,0,0,0)
    [HideInInspector]_DuelChest("Chest",Vector)=(0,0,0,0)
    [HideInInspector]_DuelHip("Hip",Vector)=(0,0,0,0)
    [HideInInspector]_DuelThighL("ThighL",Vector)=(0,0,0,0)
    [HideInInspector]_DuelKneeL("KneeL",Vector)=(0,0,0,0)
    [HideInInspector]_DuelAnkleL("AnkleL",Vector)=(0,0,0,0)
    [HideInInspector]_DuelToeL("ToeL",Vector)=(0,0,0,0)
    [HideInInspector]_DuelThighR("ThighR",Vector)=(0,0,0,0)
    [HideInInspector]_DuelKneeR("KneeR",Vector)=(0,0,0,0)
    [HideInInspector]_DuelAnkleR("AnkleR",Vector)=(0,0,0,0)
    [HideInInspector]_DuelToeR("ToeR",Vector)=(0,0,0,0)
    [HideInInspector]_DuelArmL("ArmL",Vector)=(0,0,0,0)
    [HideInInspector]_DuelElbowL("ElbowL",Vector)=(0,0,0,0)
    [HideInInspector]_DuelHandL("HandL",Vector)=(0,0,0,0)
    [HideInInspector]_DuelArmR("ArmR",Vector)=(0,0,0,0)
    [HideInInspector]_DuelElbowR("ElbowR",Vector)=(0,0,0,0)
    [HideInInspector]_DuelHandR("HandR",Vector)=(0,0,0,0)
    [HideInInspector]_ClothFloor("Cloth contact plane",Vector)=(0,0,0,0)
    [HideInInspector]_Head("Head",Vector)=(0,1.5,0,0)
    [HideInInspector]_Front("Front",Vector)=(0,0,-1,0)
    [HideInInspector]_Up("Up",Vector)=(0,1,0,0)
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Cull Off
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint,_Shade,_Packed,_Style,_Extra,_Red,_Green,_Blue,_Head,_Front,_Up,_ClothFloor;
 float4 _DuelShell[5],_DuelOtherShell[5],_DuelRing[80],_DuelNormal[80];
 float4 _DuelRival[17],_DuelDivider,_DuelDrape,_DuelPivot,_DuelStrand;
 float4 _DuelContact,_DuelBody[17],_DuelKneeL,_DuelKneeR;
 float4 _DuelBelt; // cloth: cut + compression, spread, lift, band. Hair: arc, turn, unused, clearance.
 float _Mode,_Gloss,_Exposure;
 CBUFFER_END
 // Body landmarks are uploaded together in SheetRig.CaptureBody order.
 #define _DuelNeck _DuelBody[0]
 #define _DuelChest _DuelBody[1]
 #define _DuelHip _DuelBody[2]
 #define _DuelThighL _DuelBody[3]

 #define _DuelAnkleL _DuelBody[5]
 #define _DuelToeL _DuelBody[6]
 #define _DuelThighR _DuelBody[7]

 #define _DuelAnkleR _DuelBody[9]
 #define _DuelToeR _DuelBody[10]
 #define _DuelArmL _DuelBody[11]
 #define _DuelElbowL _DuelBody[12]
 #define _DuelHandL _DuelBody[13]
 #define _DuelArmR _DuelBody[14]
 #define _DuelElbowR _DuelBody[15]
 #define _DuelHandR _DuelBody[16]
 TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
 TEXTURE2D(_MRO); TEXTURE2D(_NormalGL); TEXTURE2D(_Mask);
 TEXTURE2D(_Silk); TEXTURE2D(_Crown); TEXTURE2D(_Fiber);
 #define READ(tex,coord) SAMPLE_TEXTURE2D(tex,sampler_BaseMap,coord)
 struct A {float4 p:POSITION;float3 n:NORMAL;float4 t:TANGENT;float4 col:COLOR;float2 uv:TEXCOORD0;float2 aux:TEXCOORD1;float2 rg:TEXCOORD2;float2 ba:TEXCOORD3;float4 cage:TEXCOORD4;};
 struct V {float4 clipPos:SV_POSITION;float3 pos:TEXCOORD0;float3 n:TEXCOORD1;float4 t:TEXCOORD2;float4 uv:TEXCOORD3;float4 neck:TEXCOORD4;float4 col:COLOR;};
 // Optional contact after skinning, including locks weighted partly to the
 // chest. The zero plane leaves other instances and normal poses unchanged.
 // The default material gate is zero. Only actors with an explicit SheetRig block participate.
 float3 duelPush(float3 p,float4 a,float4 b,float gap,float band){
    float3 axis=b.xyz-a.xyz;
    float t=saturate(dot(p-a.xyz,axis)/max(dot(axis,axis),1e-8));
    float3 delta=p-(a.xyz+t*axis);
    float r=lerp(a.w,b.w,t)+gap;
    float d2=dot(delta,delta);
    if(d2>=(r+band)*(r+band))return p;
    float d=sqrt(max(1e-10,d2));
    float3 radial=d2<1e-10?float3(1,0,0):delta/d;
    float depth=r+band-d;
    return p+radial*(band>0?depth*depth/max(band+depth,1e-8):depth);
 }
 float duelOverKnee(float3 p,float3 hip,float3 knee,float3 ankle){
     float activeLeg=smoothstep(-.26,-.04,knee.y-hip.y);
     float2 axis=knee.xz-hip.xz,d=p.xz-hip.xz;
     float u=saturate(dot(d,axis)/max(.0001,dot(axis,axis)));
     float high=smoothstep(0,.15,ankle.y-knee.y)*smoothstep(-.12,.06,ankle.y-hip.y);
     float weight=1-smoothstep(.24+.15*high,.52+.11*high,length(d-axis*u));
     float top=lerp(hip.y,knee.y,u)+.138+.06*high+clamp(ankle.y-knee.y,0,.25)*u*.42;
     float reach=smoothstep(.018,.116,length(axis));
     float dy=top-p.y;
     float lift=.5*(dy+sqrt(dy*dy+.0025));
     return activeLeg*weight*reach*smoothstep(-.108,.60-.18*high,u)*lift;
 }
 float duelShoulder(float3 d){
     return smoothstep(-.155,-.028,d.y)*(1-smoothstep(.005,.18,d.y))
            *(1-smoothstep(.045,.17,length(d.xz)));
 }
 float3 duelSurface(float3 p,float row){
    [branch] if(_DuelContact.x>=.5){
      bool locks=_DuelContact.x==2;
      float gap=_DuelContact.y;
      if(_DuelContact.x==1 && _DuelBelt.y>0){
          float influence=smoothstep(-.21,-.07,p.y-_DuelHip.y);
          p.xz+=(p.xz-_DuelHip.xz)*(_DuelBelt.y*influence);
      }
      [branch] if(locks){
          [branch] if(_DuelContact.w>.525)
              p.y+=.084*max(duelShoulder(p-_DuelArmL.xyz),duelShoulder(p-_DuelArmR.xyz));
          float lockArc=_DuelBelt.x;
          float fore=smoothstep(-.095,.108,dot(p-_DuelChest.xyz,_DuelStrand.xyz)*(1+.18*lockArc));
          float strandDrop=_DuelPivot.y-.0195*_DuelBelt.y-p.y;
          if(_DuelStrand.w>0){
              float3 d=p-_DuelPivot.xyz;
              float depth=strandDrop;
              [branch] if(lockArc!=0 || _DuelBelt.y>0){
                  float3 across=float3(-_DuelDrape.w,0,_DuelDrape.z);
                  float span=dot(_DuelChest.xyz-p,across);
                  float shoulderSlide=(1-fore)*lockArc*smoothstep(-.17,.225,span)*
                      (1-smoothstep(.06,.44,depth))*smoothstep(-.24,.025,depth);
                  float bend=_DuelBelt.y;
                  [branch] if(bend>0){
                      float3 heading=float3(_DuelDrape.z,0,_DuelDrape.w);
                      float3 upAxis=float3(0,1,0),sideAxis=cross(heading,upAxis);
                      float3 spin=(-.081*heading+.148*upAxis-.122*sideAxis)*bend;
                      float3 shift=(.049*heading+.004*upAxis-.005*sideAxis)*bend;
                      float3 pivotShift=(.068*heading+.0195*upAxis+.0035*sideAxis)*bend;
                      float lag=smoothstep(-.125,.14,-d.y-pivotShift.y);
                      float3 axis=cross(spin,p-_DuelChest.xyz);
                      p+=lag*(shift+axis+.5*cross(spin,axis));
                      d=p-_DuelPivot.xyz+(1-lag)*pivotShift;
                  }
                  float3 slide=(across*.128-float3(_DuelDrape.z*.047,.037,_DuelDrape.w*.047))*shoulderSlide;
                  p+=slide;
                  d+=slide;
              }
              float theta=_DuelStrand.w*fore*(1-smoothstep(-.252,.034,d.y-.09*lockArc));
              float2 dir=_DuelDrape.zw;
              float x=dot(d.xz,dir),s,c;
              sincos(theta,s,c);
              p.xz+=dir*((c-1)*x-s*d.y);
              p.y+=s*x+(c-1)*d.y;
              float brush=fore*smoothstep(-.10,.23,_DuelStrand.y)*smoothstep(.60,1.28,_DuelStrand.w)*
                  smoothstep(-.105,.015,depth)*(1-smoothstep(.04,.222,depth));
              p+=brush*float3(_DuelDrape.z*0.02,0.042,_DuelDrape.w*0.02);
          }
          float trail=(1-fore)*smoothstep(0,1.42,_DuelStrand.w);
          float sweep=trail*(1-smoothstep(-.46,-.01,p.y-_DuelPivot.y));
          p.xz-=_DuelDrape.zw*(.119+.075*lockArc)*sweep;
          float3 neckForward=float3(_DuelDrape.z,0,_DuelDrape.w);
          float3 neckSide=float3(-_DuelDrape.w,0,_DuelDrape.z);
          float3 rel=p-_DuelNeck.xyz;
          float nape=smoothstep(0,.165,_DuelPivot.w)*(1-fore)*smoothstep(-.02,.15,-dot(rel,neckForward))*
                     smoothstep(-.23,-.07,rel.y)*(1-smoothstep(.085,.2,rel.y));
          float height=rel.y+.025*smoothstep(-.1,.24,_DuelStrand.y);
          float settle=1-smoothstep(-.07,.18,_DuelStrand.y);
          float acrossNeck=dot(rel,neckSide)+.06*settle;
          float fringe=smoothstep(0,.25,_DuelStrand.w)*settle*(1-smoothstep(.075,.18,strandDrop))*
              smoothstep(-.01,.1,dot(rel,neckForward))*(1-smoothstep(.035,.14,abs(rel.y)));
          p+=fringe*neckForward*.020;
          float alongBack=dot(rel,neckForward)+.155;
          p-=neckForward*(nape*.34*alongBack/(1+5*abs(alongBack)));
          p.y-=nape*.39*height/(1+5*abs(height));
          p-=neckSide*(nape*(.32+.17*settle)*acrossNeck/(1+5*abs(acrossNeck)));
          // FitHair smooths the upper ring once per pose.
          float3 pivot=_DuelShell[0].xyz;
          float3 up=SafeNormalize(_DuelNeck.xyz-pivot);
          [unroll] for(int j=0;j<4;j++){
              float4 a=_DuelShell[j],b=_DuelShell[j+1];
              float cover=saturate((.12-dot(p-pivot,up))/.26);
              float fall=saturate(((a.w+b.w)*.5+.09-length(p-(a.xyz+b.xyz)*.5))/.11);
              p+=up*(cover*fall*(.067+_DuelBelt.w-.054*trail));
              p=duelPush(p,a,b,.012,.024);
          }
          [branch] if(_DuelDivider.w>.5){
              [unroll] for(int j=0;j<4;j++)
                  p=duelPush(p,_DuelOtherShell[j],_DuelOtherShell[j+1],.008,.035);
          }
          float stand=smoothstep(.14,.40,_DuelNeck.y-_DuelHip.y);
          float low=1-smoothstep(.23,.46,_DuelHip.y);
          float nearby=1-smoothstep(.22,.53,length(p.xz-_DuelHip.xz));
          p.y+=stand*low*nearby*max(0,_DuelHip.y+.185-p.y);
          float clearance=lerp(1,fore,_DuelPivot.w)*lerp(1,.15,smoothstep(.6,1.28,_DuelStrand.w));
          clearance*=1+.50*smoothstep(.08,.37,-_DuelStrand.y)*fore;
          p.y+=stand*clearance*max(duelOverKnee(p,_DuelThighL.xyz,_DuelKneeL.xyz,_DuelAnkleL.xyz),
                         duelOverKnee(p,_DuelThighR.xyz,_DuelKneeR.xyz,_DuelAnkleR.xyz));
      }
      float h=p.y-_DuelContact.z;
      float k=max(0,.034-h);
      float lift=k*k/(.034+k);
      float2 radial=p.xz-(locks?_Head.xz:_DuelHip.xz);
      p.xz+=radial*(_DuelContact.w*min(.18,lift)/sqrt(.005+dot(radial,radial)));
      p.y+=lift;
      [branch] if(_DuelDivider.w>.5){
          if(_DuelContact.x==1){
              float belt=smoothstep(-.06,.21,_DuelHip.y-p.y);
              float depth=(p.x-_DuelDivider.x)*_DuelDivider.y+.037-gap;
              float extent=max(0,depth+.020);
              depth=extent*extent/(extent+.020);
              float fold=clamp(depth,0,.29)*_DuelDivider.z*belt;
              p.x-=fold*_DuelDivider.y;
              p.z+=.46*fold*clamp((p.z-_DuelHip.z)*7,-1,1);
              float t=max(0,(p.x-_DuelDivider.x)*_DuelDivider.y+.036-gap+.036);
              float amount=t*t/(t+.036)*_DuelDrape.y*smoothstep(.1,.88,row);
              p.x-=amount*_DuelDivider.y;
              p.z+=.32*amount*clamp((p.z-_DuelHip.z)*6,-1,1);
          }
      }
      float freeCloth=_DuelContact.x==1?_DuelDrape.x:0;
      if(gap<.005)freeCloth=min(1,freeCloth*1.18);
      float band=(_DuelContact.x==1?_DuelBelt.w:_DuelContact.x==3?.024:.032)*(1-freeCloth);
      float cushion=_DuelContact.x!=1?0:gap>.010 && gap<.014?_DuelNormal[5].w:
                    gap>.018 && gap<.022?_DuelNormal[6].w:0;
      float firstBand=max(0,band+cushion), nextBand=max(0,cushion);
      float contactGap=_DuelContact.x==1?lerp(.004+.001*_DuelBelt.z,.001,freeCloth)+cushion:gap;
      [loop] for(int iteration=0;iteration<5;++iteration){
          float3 start=p;
          [branch] if(iteration<3 && _DuelDivider.w>.5 && abs(p.x-_DuelRival[2].x)<1.18){
              float margin=gap+.003;
              p=duelPush(p,_DuelRival[0],_DuelRival[1],margin,iteration==0?.021:0);
              p=duelPush(p,_DuelRival[1],_DuelRival[2],margin,iteration==0?.021:0);
              p=duelPush(p,_DuelRival[11],_DuelRival[12],margin,iteration==0?.021:0);
              p=duelPush(p,_DuelRival[12],_DuelRival[13],margin,iteration==0?.021:0);
              p=duelPush(p,_DuelRival[14],_DuelRival[15],margin,iteration==0?.021:0);
              p=duelPush(p,_DuelRival[15],_DuelRival[16],margin,iteration==0?.021:0);
              p=duelPush(p,_DuelRival[3],_DuelRival[4],margin,iteration==0?.021:0);
              p=duelPush(p,_DuelRival[4],_DuelRival[5],margin,iteration==0?.021:0);
              p=duelPush(p,_DuelRival[5],_DuelRival[6],margin,iteration==0?.021:0);
              p=duelPush(p,_DuelRival[7],_DuelRival[8],margin,iteration==0?.021:0);
              p=duelPush(p,_DuelRival[8],_DuelRival[9],margin,iteration==0?.021:0);
              p=duelPush(p,_DuelRival[9],_DuelRival[10],margin,iteration==0?.021:0);
          }
          float softness=iteration==0?firstBand:nextBand;
          if(locks)p=duelPush(p,_DuelNeck,_DuelChest,contactGap,softness);
          p=duelPush(p,_DuelChest,_DuelHip,contactGap,softness);
          p=duelPush(p,_DuelArmL,_DuelElbowL,contactGap,softness);
          p=duelPush(p,_DuelElbowL,_DuelHandL,contactGap,softness);
          p=duelPush(p,_DuelArmR,_DuelElbowR,contactGap,softness);
          p=duelPush(p,_DuelElbowR,_DuelHandR,contactGap,softness);
          p=duelPush(p,_DuelThighL,_DuelKneeL,contactGap,softness);
          p=duelPush(p,_DuelKneeL,_DuelAnkleL,contactGap,softness);
          p=duelPush(p,_DuelAnkleL,_DuelToeL,contactGap,softness);
          p=duelPush(p,_DuelThighR,_DuelKneeR,contactGap,softness);
          p=duelPush(p,_DuelKneeR,_DuelAnkleR,contactGap,softness);
          p=duelPush(p,_DuelAnkleR,_DuelToeR,contactGap,softness);
          p.y=max(p.y,_DuelContact.z);
          if(dot(p-start,p-start)<1e-9)break;
      }
    }
    return p;
 }
 float3 contactPosition(float3 local,float4 cage){
    float3 pos=TransformObjectToWorld(local);
    [branch] if(_DuelContact.x==1 && cage.w>0 && _DuelRing[0].w>.5){
        int column=(int)floor(cage.x);
        int row=min(3,(int)floor(cage.y));
        int a=(column&15)+16*row;
        int b=((column+1)&15)+16*row;
        float u=cage.x-column,v=cage.y-row;
        float3 surface=lerp(lerp(_DuelRing[a].xyz,_DuelRing[b].xyz,u),
             lerp(_DuelRing[a+16].xyz,_DuelRing[b+16].xyz,u),v);
        float3 n=lerp(lerp(_DuelNormal[a].xyz,_DuelNormal[b].xyz,u),
             lerp(_DuelNormal[a+16].xyz,_DuelNormal[b+16].xyz,u),v);
        n*=rsqrt(max(dot(n,n),1e-10));
        if(_DuelBelt.x>.5){
            // Decode the same free reverse faces and rolled trim as DressSurface.Evaluate.
            bool slip=_DuelContact.y<.005;
            float allowance=slip?floor(cage.w*.5):0;
            cage.w-=2*allowance;
            bool backLayer=cage.w>1.5;
            if(cage.w>3.5){
                cage.w-=4;
                backLayer=false;
                float crest=smoothstep(.55,.95,cage.y)*(1-smoothstep(1.06,1.45,cage.y));
                cage.z+=.002*_DuelNormal[3].w*crest;
            }
            else if(backLayer){
                cage.w-=2;
                if(_DuelContact.y>.018 && _DuelNormal[3].w>0){
                    float turn=smoothstep(.24,.62,cage.y)*(1-smoothstep(.92,1.32,cage.y));
                    cage.z-=.0022*_DuelNormal[3].w*turn;
                }
            }
            float pressure=_DuelBelt.x-1;
            float weight=smoothstep(.08,slip?.77-_DuelNormal[0].w*(.09+.095*pressure):.77,cage.y);
            float trim=.010*smoothstep(.009,.013,_DuelContact.y);
            float lining=.0102*(1-smoothstep(.38,.95,cage.y));
            float depth=cage.z+.28*clamp(cage.z,-.020,.018)+_DuelContact.y-.008-lining;
            depth+=clamp(_DuelContact.y-.004,0,.010);
            float3 skirt=lerp(pos+n*(trim-.002*pressure),surface+n*(depth-.006*pressure),weight);
            if(_DuelContact.y>.018){
                float spread=1-smoothstep(.35,.82,cage.y);
                skirt=lerp(pos+n*trim,surface+n*(depth-.006*pressure),smoothstep(.03,.69,cage.y))+n*(.012*spread);
                float rim=clamp(1.16*(cage.z-.057)+.003,-.0075,.013);
                float release=clamp((cage.z-.052)*1.05,-.007,.008);
                skirt+=n*(rim*weight*(_DuelBelt.y/.076)+(release+.0036*weight)*_DuelNormal[2].w);
                if(cage.x>8 && _DuelContact.y<.022 && _DuelNormal[3].w>0){
                    float turn=smoothstep(.5,1.15,cage.y)*(1-smoothstep(1.45,2,cage.y));
                    skirt+=(n*.004+float3(0,.002,0))*(turn*_DuelNormal[3].w);
                }
                if(_DuelContact.y<.022)
                    skirt=lerp(skirt,pos,(1-smoothstep(.02,.25,cage.y))*max(_DuelBelt.y/.076,_DuelNormal[3].w));
            }else if(slip){
                float fold=clamp(1.25*(cage.z+.005),-.012,0)*pressure*_DuelNormal[0].w;
                float tuck=clamp(.9*(cage.z+.012),-.005,0);
                float seam=clamp(.45*(cage.z+.012),-.002,.002);
                float crest=clamp((cage.z+.010)*.6,-.003,.003)-.002*weight;
                float back=(1-smoothstep(.45,1.15,abs(cage.x-8)))*(1-smoothstep(.58,1,cage.y));
                crest-=.002*back*smoothstep(-.006,0,cage.z);
                skirt+=n*(crest*_DuelNormal[3].w*(1-smoothstep(1.4,2.15,cage.y)));
                seam+=.003*(1-smoothstep(.60,1.05,cage.y));
                float gather=lerp(.46,.25,smoothstep(1.9,2.36,cage.y));
                float lip=1-smoothstep(0,.33,abs(cage.y-1.5));
                seam+=smoothstep(1.05,1.45,cage.y)*clamp(-gather*cage.z,-.003,.003)+.0003*lip;
                skirt+=n*(fold*weight*(1-smoothstep(1.60,2.20,cage.y))+tuck*_DuelNormal[2].w+seam*(_DuelBelt.y/.076));
                skirt-=n*(.011*smoothstep(2.65,3.30,cage.y)*pressure);
            }else if(_DuelContact.y<.014){
                float band=smoothstep(0,.12,cage.y)*(1-smoothstep(.25,.59,cage.y));
                if(_DuelContact.y>.010)
                    skirt+=n*(lerp(.006,-.002,smoothstep(.019,.0404,cage.z))*weight*_DuelNormal[2].w);
                else if(_DuelNormal[2].w>0)
                {
                    float relief=clamp((0.014-cage.z)*0.54,-0.002,0.0015);
                    skirt+=n*(relief*_DuelNormal[2].w*weight);
                    skirt.y-=0.002*_DuelNormal[2].w*smoothstep(.60,1.4,cage.y);
                }
                skirt+=n*((_DuelContact.y<.010?-.003:.0045)*_DuelNormal[1].w*band);
            }
            else skirt+=n*(.0028*_DuelNormal[2].w*smoothstep(.08,.58,cage.y));
            // Match the front-pleat slide in DressSurface.Evaluate.
            bool outer=_DuelContact.y>.018 && _DuelContact.y<.022 && cage.x>8 && _DuelNormal[7].w>0;
            [branch] if(_DuelNormal[2].w>0 && (_DuelContact.y<.014 || outer) && cage.y<1.92){
                float angle=min(cage.x,16-cage.x);
                float foldMask=smoothstep(.02,.21,cage.y)*(1-smoothstep(1.51,1.92,cage.y));
                foldMask*=(1-smoothstep(1.88,2.70,angle))*smoothstep(.45,1.15,angle);
                [branch] if(foldMask>0){
                    float3 delta=pos-surface,slide=delta-n*dot(delta,n);
                    int ca=a&15,cb=b&15;
                    float3 down=lerp(_DuelRing[ca+16].xyz-_DuelRing[ca].xyz,
                        _DuelRing[cb+16].xyz-_DuelRing[cb].xyz,u);
                    down*=rsqrt(max(dot(down,down),1e-10));
                    float3 move;
                    if(outer) move=n*.007-down*.006+float3(0,.007,0);
                    else if(_DuelContact.y>.010){
                        move=slide*(.24*weight);
                        move.y+=.008*(1-weight);
                    }else{
                        float lead=1-smoothstep(.55,1.48,cage.y);
                        move=down*(.013*lead)+slide*(.122*weight)-n*.0023;
                        if(slip){
                            move*=smoothstep(-.018,.002,cage.z);
                            move-=n*.0055;
                            move.y+=.007*(1-weight);
                            if(cage.x<8)move+=n*(.017*(1-weight));
                        }else move.y+=.0025*(1-weight);
                    }
                    skirt+=move*(foldMask*(outer?_DuelNormal[7].w:_DuelNormal[2].w));
                    if(_DuelNormal[4].w>0 && slip && cage.x<8){
                        move=down*.006-n*.010+float3(0,.019,0);
                        skirt+=move*(foldMask*_DuelNormal[4].w*(.5+.5*weight));
                    }
                    else if(_DuelNormal[7].w>0 && slip && cage.x>8){
                        move=-n*.008+down*.008-float3(0,1,0)*.006;
                        skirt+=move*(foldMask*_DuelNormal[7].w);
                    }
                    else if(_DuelNormal[3].w>0 && cage.x>8 && !slip && !outer){
                        float inset=smoothstep(.85,1.19,cage.y);
                        bool side=_DuelContact.y>.010;
                        if(backLayer && !side)
                            move=-(n*.004+float3(0,.005,0))*inset;
                        else{
                            float fan=side ? lerp(1.025,1.16,smoothstep(.35,1.2,cage.y)) : 1;
                            move=(n*.007+float3(0,.006,0)-down*.006)*fan;
                            move+=(n*.001+float3(0,.002,0)-down*.004)*(inset*(side?3.1:1));
                            if(backLayer)move+=(float3(0,.004,0)-n*.0065-down*.001)*(.5+.5*inset);
                        }
                        skirt+=move*(foldMask*_DuelNormal[3].w);
                        if(side && _DuelNormal[7].w>0){
                            move=backLayer ? n*.003-down*.003+float3(0,1,0)*.007 : n*.01-down*.006+float3(0,1,0)*.005;
                            skirt+=move*(foldMask*_DuelNormal[7].w);
                        }
                    }
                }
            }
            if(allowance>0 && _DuelNormal[2].w>0){
                float fade=smoothstep(0,.38,cage.y)*(1-smoothstep(1.95,2.52,cage.y));
                skirt-=n*(.001*allowance*_DuelNormal[2].w*fade);
            }
            float raised=cage.z*.88+_DuelContact.y-.008-.012*(1-smoothstep(.38,.95,cage.y));
            if(slip)raised+=clamp((cage.z+.009)*1.05,-.006,.003);
            else if(_DuelContact.y<.014)raised+=_DuelContact.y<.010?.001:.003;
            pos=lerp(skirt,lerp(pos,surface+n*raised,cage.w),_DuelBelt.z);
        }else{
            float open=-_DuelBelt.x*(.024+clamp(.82*cage.z,-.036,.008));
            if(_DuelContact.y>.010)
                open+=_DuelBelt.x*.036*smoothstep(.012,.044,cage.z);
            else
            {
                float hem=smoothstep(2,2.45,cage.y);
                float pleat=clamp((cage.z+0.03)*0.6,-0.016,0.016);
                open+=_DuelNormal[2].w*hem*pleat;
            }
            float attachment=_DuelContact.y>.010?cage.w*(1-.33*_DuelNormal[2].w):cage.w;
            pos=lerp(pos,surface+n*(cage.z*.88+_DuelContact.y-.008+open),attachment);
        }
    }
    float height=dot(float4(pos,1),_ClothFloor);
    float3 resolved=duelSurface(pos-_ClothFloor.xyz*min(0,height),cage.y);
    if(_DuelContact.x>=.5 && cage.w<0) resolved=lerp(resolved,pos,-cage.w*.96);
    return resolved;
 }
 V vert(A i){
    V o;o.pos=contactPosition(i.p.xyz,i.cage);o.clipPos=TransformWorldToHClip(o.pos);
    o.n=TransformObjectToWorldNormal(i.n);o.t=float4(TransformObjectToWorldDir(i.t.xyz),i.t.w*GetOddNegativeScale());
    o.uv=float4(i.uv,i.aux);o.neck=float4(i.rg,i.ba);o.col=i.col;return o;
 }
 ENDHLSL
 Pass {
 Name "SoftPortrait"
 Tags {"LightMode"="UniversalForwardOnly"}
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
 float3 neutral(float3 c){
    c=max(c,0);float x=min(c.r,min(c.g,c.b));c-=x<.08?x-6.25*x*x:.04;
    float p=max(c.r,max(c.g,c.b));if(p<.76)return c;
    float y=1-.0576/(p-.52);
    return lerp(c*y/p,y,1-rcp(1+.15*(p-y)));
 }
 float lobe(float a,float k){return pow(saturate(1-a*a),k);}
 float3 hairSpec(float3 n,float3 t,float3 v,float3 l,float3 p,float3 fiber,float detail,float smoothness,float power,float rim,float3 tint){
    float3 up=_Up.xyz,front=_Front.xyz;
    float crown=smoothstep(.013,.102,dot(p,up));
    float3 h0=p+.043*front-.095*up;
    float3 radial=SafeNormalize(h0-.09*dot(h0,front)*front-.14*dot(h0,up)*up);
    float3 axis=SafeNormalize(lerp(n,radial,crown*lerp(.995,.32,smoothstep(-.09,-.018,dot(h0,front)))*smoothstep(-.2,.48,dot(n,radial))));
    float3 vertical=up-axis*dot(up,axis), bit=SafeNormalize(cross(axis,t));
    if(dot(bit,vertical)<0)bit=-bit;
    float3 strand=SafeNormalize(lerp(bit,SafeNormalize(vertical),crown));
    float3 h=SafeNormalize(l+v);
    float nh=dot(axis,h), a=dot(strand,h)+.03*detail*(2*fiber.g-1);
    float fine=detail*(2*fiber.r-1),bright=detail*fiber.b,k=.8+.38*smoothness;
    float wide=lobe(a+.071*nh,k*31);
    float band=smoothstep(.18,.88,lobe(a-.048*nh+.027*fine,k*186));
    float glint=lobe(a-.098*nh+.046*fine,k*820)*bright;
    float second=lobe(a+.158*nh-.02*fine,k*255)*detail*(.8*fiber.b+.2);
    float shine=.62*wide+smoothstep(.55,.965,nh)*(band*(.92+.36*fine+.56*bright)+.34*second+1.13*glint);
    shine*=smoothstep(.32,.89,nh)*lerp(1.,smoothstep(.06,.34,length(vertical)),crown);
    return (shine*power*_Gloss+1.52*rim*(1-smoothstep(.085,.43,dot(n,v))))*smoothstep(-.14,.42,dot(axis,l))*tint;
 }
 float faceLight(float4 sdf,float3 l,float nl){
    float dx=dot(l,cross(_Front.xyz,_Up.xyz)),dy=dot(l,_Up.xyz);
    float threshold=atan2(abs(dx),dot(_Front.xyz,l))*.31830989;
    float m=lerp(sdf.g,sdf.r,smoothstep(-.04,.04,dx))-.04*sdf.a*max(dy,0);
    return lerp(smoothstep(.01,.5,nl),smoothstep(-.025,.025,m-threshold),sdf.b*(1-smoothstep(.92,.999,abs(dy))));
 }
 float4 frag(V i,FRONT_FACE_TYPE facing:FRONT_FACE_SEMANTIC):SV_Target{
    if(_Mode<0)discard;
    if(_Mode==9){
      float3 vs=TransformWorldToView(i.pos);
      float y=saturate(.5+.5*vs.y*abs(UNITY_MATRIX_P._m11)/max(.0001,-vs.z));
      float3 bg=lerp(float3(.64,.71,.75),float3(.021,.064,.102),y);
      float3 ray=i.pos-_WorldSpaceCameraPos;
      float3 ground=_WorldSpaceCameraPos+ray*(_WorldSpaceCameraPos.y/max(.0001,-ray.y));
      float2 q=float2(abs(ground.x)-.57,ground.z);
      float2 d=q/float2(.42,.50);
      float2 foot=float2(abs(q.x)-.095,q.y+.045)/float2(.10,.20);
      float contact=.17*exp(-dot(d,d))+.36*exp(-dot(foot,foot));
      return float4(bg*(1-contact),1);
    }
    float2 uv=i.uv.xy;
    bool amber=_Mode==4,hair=amber||_Mode==5,face=_Mode==2||_Mode==3;
    float4 mask=READ(_Mask,_Mode==2?i.uv.zw:(_Mode==6?i.neck.xy:uv));
    float3 col=READ(_BaseMap,amber?i.uv.zw:uv).rgb*_Tint.rgb;
    float4 m=READ(_MRO,uv)*_Packed;
    float3 shade=_Shade.rgb;
    float lift=_Style.y,rim=_Style.w;
    if(_Mode==1||_Mode==6)col=i.col.rgb;
    if(_Mode==1)col=lerp(lerp(lerp(col,_Red.rgb,mask.r),_Green.rgb,mask.g),_Blue.rgb,mask.b);
    if(_Mode==6){
      float f=(1-i.neck.z)*lerp(.27,.89,smoothstep(.032,.108,i.neck.y));
      col=lerp(col,lerp(float3(.831,.571,.497),float3(.956,.815,.768),f),i.neck.w);
      lift=lerp(lift,.82,i.neck.w);
    }
    if(_Mode==3)lift=lerp(.97,.73,smoothstep(.042,.16,distance(uv,float2(.502,.49))));
    float3 v=GetWorldSpaceNormalizeViewDir(i.pos);
    float3 n=normalize(i.n)*IS_FRONT_VFACE(facing,1.,-1.);
    float3 t=SafeNormalize(i.t.xyz);
    if(_Mode==7){
      float2 q=(frac(uv*float2(2,1))-float2(.505,.304))*float2(2.14,3.51);
      float ring=1-smoothstep(.022,.109,abs(length(q-float2(0,.045))-.77));
      float3 iris=col*lerp(1.05,.69,smoothstep(-.44,.26,q.y));
      iris+=float3(.185,.69,.92)*ring*(1-smoothstep(-.82,-.18,q.y))*(.29+.06*sin(47*atan2(q.y,q.x)));
      q.x+=dot(v,t)*.085;
      float cornea=length((q-float2(.48,.125))*float2(1.18,1.48));
      iris+=float3(.92,.97,1)*.55*((1-smoothstep(.051,.106,cornea))+.14*(1-smoothstep(.09,.36,cornea)));
      col=lerp(iris,col*(1+.45*smoothstep(.54,.89,col.r)),smoothstep(.96,1.06,q.y));
    }
    float3 bump=READ(_NormalGL,uv).xyz*2-1;
    float3 N=SafeNormalize(n+_Style.x*(t*bump.x+cross(n,t)*i.t.w*bump.y)*(hair||face?1:.48));
    Light key=GetMainLight(TransformWorldToShadowCoord(i.pos));
    float3 l=key.direction;
    float sh=key.shadowAttenuation;
    float3 fill=normalize(float3(.772,.352,-.528)),edge=normalize(float3(.722,.331,.61));
    float3 p=i.pos-_Head.xyz;
    float4 fib=READ(_Fiber,amber?i.uv.zw:uv);
    float power=0;
    if(amber){
      shade=lerp(float3(.788,.657,.648),float3(.922,.792,.752),fib.a);
      lift=lerp(.546,.714,fib.a);rim=lerp(.0105,.055,i.col.a);
      power=lerp(.051,.477,i.col.a);
    }else if(hair){
      power=mask.r*(READ(_Silk,uv).r*_Extra.z+_Extra.w);rim*=mask.g;
      if(_Extra.z==.57)fib.rgb=lerp(fib.rgb,READ(_Crown,uv).rgb,mask.b);
    }
    float nv=saturate(dot(n,v));
    float ao=hair?lerp(.3,1.,m.b)*lerp(.59,1.,smoothstep(.025,.272,nv)):m.b*lerp(.5,1.,smoothstep(.015,.162,nv));
    float3 toon=0,lit=0,spec=0;
    [unroll]for(int j=0;j<3;j++){
      float3 L=j==0?l:(j==1?fill:edge);
      float3 energy=j==0?key.color:(j==1?float3(.175,.216,.274):float3(.703,1.127,1.464));
      float vis=j==0?sh:1;
      // The rear light is occluded by the head and the crown at frontal angles.
      if(j==2)energy*=face||_Mode==7||_Mode==6||_Style.y>.60?.025:lerp(.16,.94,smoothstep(.0,.7,-dot(n,v)+.84));
      float nl=dot(N,L);
      float f=.33*smoothstep(0,.24,nl)+.67*smoothstep(.26,.41,nl);
      if(face)f=faceLight(mask,L,nl);
      if(_Mode==6)f=lerp(f,faceLight(mask,L,nl),i.neck.w*i.neck.z);
      if(hair){
        f=.33*smoothstep(-.018,amber?.313:.35,nl)+.67*smoothstep(amber?.134:.11,amber?.62:.64,nl);
        spec+=energy*lerp(vis,1.,.115)*hairSpec(N,t,v,L,p,fib.rgb,_Extra.y,m.a,power*m.g*(amber?.78:1.1),rim,amber?float3(1,.69,.46):float3(.52,.78,1));
      }else{
        spec+=energy*rim*(1-smoothstep(.085,.43,nv))*smoothstep(-.05,.55,nl)*m.g*vis;
      }
      toon+=energy*f*lerp(vis,1.,lift);
      float nh=saturate(dot(N,SafeNormalize(L+v)));
      lit+=energy*vis*(saturate(nl)*col*(1-m.r)+pow(nh,exp2(3+6*m.a))*m.g*lerp(.14,col,m.r)*2);
    }
    shade*=.9;
    if(face||_Mode==7||_Style.y>.60)toon=min(toon,1.05);
    float3 c=col*(shade*_Extra.x+(float3(1.025,1.04,1.067)-shade)*toon)+spec;
    c=lerp(c,lit+.23*col,saturate(_Style.z+.48*m.r));
    c+=m.r*col*(.12+.67*smoothstep(-.055,.15,dot(reflect(-v,N),float3(.22,.96,.05))));
    return float4(neutral(c*ao*_Exposure*(amber?.90:1.)),1);
 }
 ENDHLSL
 }
 Pass {
 Name "ShadowCaster"
 Tags {"LightMode"="ShadowCaster"}
 ColorMask 0
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex castVert
 #pragma fragment depth
 float3 _LightDirection;
 float4 castVert(A i):SV_POSITION {
   float3 pos=contactPosition(i.p.xyz,i.cage);
   return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(pos,TransformObjectToWorldNormal(i.n),_LightDirection)));
 }
 half4 depth():SV_Target{if(_Mode<0||_Mode==9)discard;return 0;}
 ENDHLSL
 }
 Pass {
 Name "DepthOnly"
 Tags {"LightMode"="DepthOnly"}
 ColorMask 0
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment depth
 half4 depth():SV_Target{if(_Mode<0)discard;return 0;}
 ENDHLSL
 }
 }
}
