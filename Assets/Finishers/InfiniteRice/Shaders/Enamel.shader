Shader "Infinite Rice/Salt and porcelain"
{
 Properties{_GrainNoise("Noise",2D)="gray"{}}
 SubShader{
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Cull Off
 HLSLINCLUDE
 #include "TideCommon.hlsl"
 #include "RiceWave.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 struct Vert{float4 p:POSITION;float3 n:NORMAL;float4 col:COLOR;float2 uv:TEXCOORD0;};
 struct Vary{float4 pos:SV_POSITION;float3 p:TEXCOORD0;float3 normal:TEXCOORD1;half3 c:COLOR;float2 uv:TEXCOORD2;float3 local:TEXCOORD3;};
 Vary mainVert(Vert v){
    v.p.xyz=RiceWave(v.p.xyz,v.uv);
    Vary o;
    if(v.uv.x==4||v.uv.x==6){
        float wave=sin(v.p.x*5+v.p.z*3+v.p.y*4+F*.063);
        v.p.xyz+=float3(.012,.004,.007)*wave;
    }
    if(v.uv.x==11)v.p.z+=sin(v.p.x*7+F*.32)*.068*v.uv.y;
    o.p=TransformObjectToWorld(v.p.xyz);
    o.pos=TransformWorldToHClip(o.p);o.normal=TransformObjectToWorldNormal(v.n);
    o.uv=v.uv;o.c=v.col.rgb;o.local=v.p.xyz;
    return o;
 }
 ENDHLSL
 Pass{
 Name "Forward"
 Tags{"LightMode"="UniversalForwardOnly"}
 HLSLPROGRAM
 #pragma vertex mainVert
 #pragma fragment shade
 #pragma target 3.5
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
 float4 shade(Vary i):SV_Target{
    float3 p=i.p-_IRRoot.xyz; float3 N=normalize(i.normal);
    float3 V=normalize(_WorldSpaceCameraPos-i.p);
    float3 base=i.c;
    float3 R=reflect(-V,N);
    float3 H=normalize(V+float3(.4,.74,-.56));
    float rim=pow(1-saturate(abs(dot(N,V))),3.);
    float d=length(_WorldSpaceCameraPos-i.p);
    Light sun=GetMainLight(TransformWorldToShadowCoord(i.p));
    float ns=dot(N,sun.direction);
    float nl=saturate(ns*.78+.34);
    float3 glint=normalize(float3(.48,.58,-.77));
    float gloss=saturate(dot(R,glint));
    float g=pow(gloss,65.)+pow(saturate(dot(R,sunDir())),46.);
    float sh=sun.shadowAttenuation;
    float sunlit=smoothstep(-.14,.43,ns);
    float3 ambient=lerp(float3(.26,.32,.51),float3(.45,.596,.76),smoothstep(-.9,1.,N.y));
    float3 soft=ambient*.84+float3(.77,.608,.398)*(.28*nl+.72*sunlit)*sh;
    float3 c=base*soft;
    float pos=length(p.xz);
    float3 reflection=lerp(float3(.22,.38,.54),float3(.84,.94,1.),smoothstep(-.02,.14,R.y));
    reflection*=1-.62*saturate(R.y);
    float ring=pulse(R.y-.246,.036)+.25*pulse(R.y-.37,.011);
    int mat=(int)(i.uv.x+.5);
    if(mat==0||mat==12||mat==5||mat==10){
        float2 plane=p.xz+float2(.27,1.42)*p.y;
        float rough=fbm2(plane*4.8);
        float veins=smoothstep(.47,.55,abs(sin(plane.x*1.36+plane.y*1.73+rough*5.2)));
        float dust=n2(plane*112.);
        c*=.84+.24*rough+.05*veins+.085*(dust-.5);
        float sheen=saturate(N.y)*(.18+.12*dust)*smoothstep(.50,1.,rough);
        c+=sheen*reflection+.14*rim*reflection;
        if(mat==5){c*=.55+.72*fbm2(plane*2);c=lerp(c,float3(.055,.19,.25),smoothstep(.8,3.4,-p.y));}
        if(SETNUM<.5&&N.y>.8&&p.y<.055){
            float canopy=fbm2(plane*4+F*.003);
            float shadow=smoothstep(.488,.605,canopy)*smoothstep(.4,2.2,pos);
            c=lerp(c,c*float3(.56,.71,.88),shadow*.7);
            c+=float3(.08,.076,.049)*smoothstep(.55,.72,canopy);
            float2 v=p.xz-_IRTouch.xz;
            float under=exp(-dot(v*float2(2.8,1.9),v*float2(2.8,1.9)));
            float tail=length(p.xz-_IRFluke.xz);
            c*=1-.36*under-.30*pulse(tail,.24)*saturate(1.1-_IRFluke.y);
            c+=float3(.09,.48,.68)*pulse(F-119,7)*pulse(tail,.62);
        }
    }else if(mat==1){
        float3 tint=lerp(float3(.55,.34,.16),float3(1.08,1.01,.97),smoothstep(-.37,.2,R.y));
        c=base*(.65*soft+.72*tint+.56*ring)+float3(1.85,1.2,.55)*g+rim*float3(.55,.34,.11);
    }else if(mat==2){
        float azure=smoothstep(-.93,.02,N.y);
        c=base*(soft*.73+.35*azure)+float3(.04,.097,.175)*reflection;
        c+=float3(.38,.62,.93)*(g*.87+.078*ring+.31*rim);
        float horizon=pulse(R.y-.01,.28)*saturate(.34+N.y);
        c+=horizon*float3(.035,.097,.16)+.43*pow(gloss,165);
        if(i.uv.y> -70)c+=float3(.029,.17,.38)*smoothstep(.5,.98,dot(-N,float3(0,1,0)))*smoothstep(288,303,F);
    }else if(mat==3){
        float y=saturate(i.uv.y*.5+.55);
        float up=dot(N,sunDir());
        float pearl=pow(saturate(dot(H,N)),19.);
        float3 warm=lerp(float3(.52,.36,.284),float3(1,.98,.9),y);
        c=base*(.48+.29*nl+.19*sunlit+.13*up)*(.66+.34*sh)*(.7+warm*.3);
        c+=base*(.25*rim+.33*pearl)*float3(1,.95,.72);
        c*=1.09;
        c+=float3(.24,.17,.043)*pulse(F-222,14)*saturate(up);
    }else if(mat==4||mat==6){
        c=base*(soft+.44*abs(ns)*float3(1.05,.91,.49));
        c+=float3(.21,.25,.053)*saturate(N.y)*rim*.52;
        if(mat==6)c+=base*.3;
        if(d>25)c*=.62+.57*fbm2(p.xz*1.32+p.y*1.7);
    }else if(mat==8){
        c=base*(1.82+.24*sin(F*.26))+rim*.67;
    }else if(mat==11){
        float caustics=pow(.5+.5*sin(n3(i.local*16+F*.03)*12),7.);
        c=base*(.85+.21*nl)+float3(.26,1.3,1.8)*(rim+.34*caustics);
    }
    if(SETNUM>.5&&SETNUM<1.5){
        float dark=smoothstep(143.,154.,F)*(1-smoothstep(163.,170.,F));
        c*=lerp(1.,float3(.42,.57,.87),dark);
        c+=rim*float3(.11,.38,.52)*dark;
    }
    if(SETNUM>1.5){
        // The sea is drawn by the sky pass, which cannot depth-test debris.
        if(i.uv.y< -90)clip(p.y+3.16);
        if(i.uv.y< -70 || (mat==5 && p.y<0)){
            float warning=(1-smoothstep(_RiceClock.z-.44,_RiceClock.z+.62,pos))*smoothstep(288,291,F);
            float load=smoothstep(329.,339.,F);
            float contact=1-smoothstep(3.04,4.25,pos);
            float softBowl=1-smoothstep(3.2,8.6,length(p.xz+float2(.71,-.83)));
            float nearFoot=1-smoothstep(.02,1.65,_IRBowl.y);
            float occlusion=max(lerp(.87*warning,.57*softBowl,load),.98*contact*nearFoot);
            c*=lerp(1.,float3(.18,.34,.55),occlusion);
        }
        if(mat==12){
            float a=atan2(p.z,p.x);
            float lines=abs(sin(a*13+.34*sin(pos*4)+.65*n2(p.xz*2)));
            float spread=saturate(3.17+(F-334.)*1.17-pos);
            float crack=(1-smoothstep(.022,.089,lines))*smoothstep(334,336,F)*spread;
            c*=1-crack*.86;
            c+=crack*float3(.38,.85,1.42)*(1-smoothstep(342,355,F));
            c*=1-.46*(1-smoothstep(-.11,.15,p.y))*smoothstep(335,350,F);
        }
    }
    float fog=smoothstep(23.,123.,d);
    c=lerp(c,float3(.268,.532,.796),fog*.89);
    c+=impact*float3(.05,.111,.157);
    return float4(softClip(c),1);
 }
 ENDHLSL
 }
 Pass{
 Tags{"LightMode"="ShadowCaster"}
 ColorMask 0
 HLSLPROGRAM
 #pragma vertex cast
 #pragma fragment frag
 float3 _LightDirection;
 float4 cast(Vert i):SV_POSITION{
   i.p.xyz=RiceWave(i.p.xyz,i.uv);
   float3 p=TransformObjectToWorld(i.p.xyz);
   float3 n=TransformObjectToWorldNormal(i.n);
   return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p,n,_LightDirection)));
 }
 half4 frag():SV_Target{return 0;}
 ENDHLSL
 }
 }
}
