Shader "Characters/Cloude/Marigold"
{
 Properties
 {
  _Iris ("Amber iris", 2D) = "white" {}
  [NoScaleOffset] _Face ("Claude face", 2D) = "white" {}
  [NoScaleOffset] _FaceGlow ("Claude eye detail", 2D) = "black" {}
  _Ear ("Ear tint", 2D) = "white" {}
  [NoScaleOffset] _Stitch1 ("Embroidery / skirt", 2D) = "black" {}
  [NoScaleOffset] _Stitch2 ("Embroidery / gathered silk", 2D) = "black" {}
  [NoScaleOffset] _Stitch3 ("Embroidery / trim", 2D) = "black" {}
  _Key ("Light", Range(0.4,1.6)) = 1.0
  _Rim ("Edge light", Range(0,1)) = 0.34
  _Shade ("Shadow depth", Range(0,1)) = 0.64
  _Threads ("Embroidery", Range(0,1)) = 1
 }
 SubShader
 {
  Tags {"RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
  Cull Off
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
  CBUFFER_START(UnityPerMaterial)
   float _Key, _Rim, _Shade, _Threads;
  CBUFFER_END
  ENDHLSL

  Pass
  {
   Name "CloudeForward"
   Tags { "LightMode"="UniversalForwardOnly" }
   ZWrite On
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   TEXTURE2D(_Face); SAMPLER(sampler_Face);
   TEXTURE2D(_FaceGlow); SAMPLER(sampler_FaceGlow);
   TEXTURE2D(_Iris); SAMPLER(sampler_Iris);
   TEXTURE2D(_Ear); SAMPLER(sampler_Ear);
   TEXTURE2D(_Stitch1); SAMPLER(sampler_Stitch1);
   TEXTURE2D(_Stitch2); SAMPLER(sampler_Stitch2);
   TEXTURE2D(_Stitch3); SAMPLER(sampler_Stitch3);
   struct appdata {
    float4 vertex:POSITION;
    float3 normal:NORMAL;
    float2 uv:TEXCOORD0;
    float2 surface:TEXCOORD1;
    float4 color:COLOR;
   };
   struct v2f {
    float4 vertex:SV_POSITION;
    float2 uv:TEXCOORD0;
    float3 normal:TEXCOORD1;
    float3 world:TEXCOORD2;
    half2 surface:TEXCOORD3;
    half3 color:COLOR0;
   };
   v2f vert(appdata v)
   {
    v2f o;
    o.vertex=TransformObjectToHClip(v.vertex.xyz);
    o.world=TransformObjectToWorld(v.vertex.xyz);
    o.normal=TransformObjectToWorldNormal(v.normal);
    o.uv=v.uv; o.surface=v.surface;
    o.color=SRGBToLinear(v.color.rgb);
    return o;
   }
   half3 sourceColor(half3 c)
   {
    #ifdef UNITY_COLORSPACE_GAMMA
     return SRGBToLinear(c);
    #else
     return c;
    #endif
   }
   half3 stitch(half3 c,half3 w,half id)
   {
    half3 a=half3(.6724,.3564,.2051),b=half3(.3864,.1413,.0704),d=half3(1,.9473,.8469);
    if (id>5.5) { a=half3(.1356,.0356,.0168);d=half3(.3185,.0823,.016); }
    else if(id>4.5){ a=half3(.9131,.4125,.0908);b=half3(1,.7529,.3515);d=half3(.5029,.063,.016); }
    else if(id>3.5){ a=half3(1,.7529,.3515);b=half3(.9131,.4125,.0908);d=half3(.5029,.063,.016); }
    else if(id>2.5){ a=half3(.7084,.1878,.0382);b=half3(1,.4735,.1384); }
    else if(id>1.5){ a=half3(.9131,.4125,.0908);b=half3(1,.6584,.2423);d=half3(.013,.006,.0065); }
    return lerp(lerp(lerp(c,a,w.r),b,w.g),d,w.b);
   }
   half4 frag (v2f i):SV_Target
   {
    half id=i.surface.x,tag=i.surface.y;
    half3 c=i.color;
    float2 du=ddx(i.uv), dv=ddy(i.uv);
    half embroidery=0;
    half3 eyeGlow=0;
    // Negative UV1.x identifies the PMX head atlas. Keep garment and body shading intact.
    if(id<-.5)
    {
     c=sourceColor(SAMPLE_TEXTURE2D_GRAD(_Face,sampler_Face,i.uv,du,dv).rgb);
     eyeGlow=sourceColor(SAMPLE_TEXTURE2D_GRAD(_FaceGlow,sampler_FaceGlow,i.uv,du,dv).rgb);
    }
    else if(id>2.5)
    {
     half3 mask;
     if(id>4.5)mask=SAMPLE_TEXTURE2D_GRAD(_Stitch3,sampler_Stitch3,i.uv,du,dv).rgb;
     else if(id>3.5)mask=SAMPLE_TEXTURE2D_GRAD(_Stitch2,sampler_Stitch2,i.uv,du,dv).rgb;
     else mask=SAMPLE_TEXTURE2D_GRAD(_Stitch1,sampler_Stitch1,i.uv,du,dv).rgb;
     mask*=_Threads;
     c=stitch(c,mask,tag);
     embroidery=max(mask.r,max(mask.g,mask.b));
    }
    else if(id>1.5)
    {
     half g=sourceColor(SAMPLE_TEXTURE2D_GRAD(_Ear,sampler_Ear,i.uv,du,dv).rgb).g;
     c=lerp(c,half3(.68,.258,.162),saturate((.84-g)*1.45)*.53);
     c=lerp(c,half3(.527,.12,.056),saturate((.58-g)*2.6)*.47);
    }
    else if(id>.5) c=sourceColor(SAMPLE_TEXTURE2D_GRAD(_Iris,sampler_Iris,i.uv,du,dv).rgb);
    half3 n=normalize(i.normal);
    half3 v=normalize(lerp(_WorldSpaceCameraPos.xyz-i.world,(float3)UNITY_MATRIX_V[2].xyz,unity_OrthoParams.w));
    n=dot(n,v)<0?-n:n;
    half3 right=normalize(UNITY_MATRIX_V[0].xyz);
    half3 key=normalize(half3(0,.91,.12)+.68*v-.62*right);
    half3 halfdir=normalize(v+key);
    half d=dot(n,key);
    half facing=saturate(dot(v,n));
    half light=smoothstep(-.12,.28,d)*.36+saturate(.11+.89*d)*.64;
    half shade=_Shade*(1-light);
    half3 warm=half3(1.034,1.007,.984);
    half3 tint=lerp(warm,half3(.426,.354,.465),shade*1.27);
    half isSkin=(abs(tag-9.)<.1 && id<.5)?1:0;
    half isEye=(tag>9.5 || (id>.5 && id<1.5))?1:0;
    isEye=max(isEye,saturate(max(eyeGlow.r,max(eyeGlow.g,eyeGlow.b))*5));
    half metal=(abs(tag-8.)<.1 && id<.5)?1:0;
    half silk=(abs(tag-7.)<.1 && id<.5)?1:0;
    tint=lerp(tint, half3(1.025,.985,.965),.28*isSkin+.80*isEye);
    half up=saturate(n.y*.5+.5);
    half rim=pow(1-facing,3.2)*smoothstep(.15,1.,up+dot(n,right)*.38);
    half spec=pow(saturate(dot(n,halfdir)),lerp(38.,86.,metal));
    half3 gloss=lerp(half3(1,.906,.78),saturate(c*1.4+.16),.5);
    half3 lit=c*tint*(.879+.119*up)*_Key;
    lit+=spec*(.016+silk*.079+metal*.57+embroidery*.18)*gloss*(1-isEye);
    if(id<-.5) lit=lerp(lit,c*half3(1.0,.978,.970)*_Key,.56*smoothstep(.12,.70,facing));
    lit+=.18*eyeGlow;
    lit+=rim*_Rim*(half3(.76,.70,.59)+c*.26)*(1.-.67*isSkin-.82*isEye);
    #ifdef UNITY_COLORSPACE_GAMMA
     lit=LinearToSRGB(lit);
    #endif
    return half4(lit,1);
   }
   ENDHLSL
  }

  Pass
  {
   Name "ShadowCaster"
   Tags { "LightMode"="ShadowCaster" }
   ZWrite On
   ColorMask 0
   HLSLPROGRAM
   #pragma vertex ShadowPassVertex
   #pragma fragment ShadowPassFragment
   #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
   #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
   ENDHLSL
  }

  Pass
  {
   Name "DepthOnly"
   Tags { "LightMode"="DepthOnly" }
   ZWrite On
   ColorMask R
   HLSLPROGRAM
   #pragma vertex DepthOnlyVertex
   #pragma fragment DepthOnlyFragment
   #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
   ENDHLSL
  }

  Pass
  {
   Name "DepthNormalsOnly"
   Tags { "LightMode"="DepthNormalsOnly" }
   ZWrite On
   HLSLPROGRAM
   #pragma vertex DepthNormalsVertex
   #pragma fragment DepthNormalsFragment
   #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
   #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
   ENDHLSL
  }
 }
 Fallback Off
}
