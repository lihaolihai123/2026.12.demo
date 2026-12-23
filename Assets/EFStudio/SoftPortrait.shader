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
 float _Mode,_Gloss,_Exposure;
 CBUFFER_END
 TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
 TEXTURE2D(_MRO); TEXTURE2D(_NormalGL); TEXTURE2D(_Mask);
 TEXTURE2D(_Silk); TEXTURE2D(_Crown); TEXTURE2D(_Fiber);
 #define READ(tex,coord) SAMPLE_TEXTURE2D(tex,sampler_BaseMap,coord)
 struct A {float4 p:POSITION;float3 n:NORMAL;float4 t:TANGENT;float4 col:COLOR;float2 uv:TEXCOORD0;float2 aux:TEXCOORD1;float2 rg:TEXCOORD2;float2 ba:TEXCOORD3;};
 struct V {float4 clipPos:SV_POSITION;float3 pos:TEXCOORD0;float3 n:TEXCOORD1;float4 t:TEXCOORD2;float4 uv:TEXCOORD3;float4 neck:TEXCOORD4;float4 col:COLOR;};
 // Optional contact after skinning, including locks weighted partly to the
 // chest. The zero plane leaves other instances and normal poses unchanged.
 float3 contactPosition(float3 local){
    float3 pos=TransformObjectToWorld(local);
    float height=dot(float4(pos,1),_ClothFloor);
    return pos-_ClothFloor.xyz*min(0,height);
 }
 V vert(A i){
    V o;o.pos=contactPosition(i.p.xyz);o.clipPos=TransformWorldToHClip(o.pos);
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
 #pragma vertex castVert
 #pragma fragment depth
 float3 _LightDirection;
 float4 castVert(A i):SV_POSITION {
   float3 pos=contactPosition(i.p.xyz);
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
 #pragma vertex vert
 #pragma fragment depth
 half4 depth():SV_Target{if(_Mode<0)discard;return 0;}
 ENDHLSL
 }
 }
}
