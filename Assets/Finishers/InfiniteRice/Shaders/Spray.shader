Shader "Infinite Rice/Wake"
{
 Properties{_GrainNoise("Noise",2D)="gray"{}}
 SubShader{
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+18" "RenderType"="Transparent"}
 Pass{
  ZWrite Off Blend One OneMinusSrcAlpha Cull Off
  HLSLPROGRAM
  #pragma vertex vtx
  #pragma fragment px
  #pragma target 3.5
  #include "TideCommon.hlsl"
  struct App{float4 p:POSITION;float4 c:COLOR;float3 coord:NORMAL;};
  struct Vary{float4 pos:SV_POSITION;float4 c:COLOR;float3 coord:TEXCOORD0;};
  Vary vtx(App i){
      Vary o;o.pos=TransformObjectToHClip(i.p.xyz);o.c=i.c;o.coord=i.coord;return o;
  }
  float4 px(Vary i):SV_Target{
      float2 z=i.coord.xy;
      float r=length(z),e=saturate(1-r*r);
      float a=0,k=1;float3 c=i.c.rgb;
      if(i.coord.z<.5){
         a=e*e*e*.5; k=.68;
      }else if(i.coord.z<1.5){
         a=smoothstep(.95,.47,r);
         float h=pow(saturate(dot(normalize(float3(z,sqrt(e))),normalize(float3(.33,.57,.89)))),23.);
         c=c*(.694+.32*z.y)+h*.75;
      }else if(i.coord.z<2.5){
         float2 q=z*1.5+F*float2(.012,.026);
         float g=fbm2(q*2.32);
         a=saturate(1-r+g*.86-.43)*e*.53;
         c*=.75+g*.55;
      }else if(i.coord.z<3.5){
         float2 q=abs(z);
         a=e*(exp2(-q.x*50.-q.y*3.)+exp2(-q.y*55.-q.x*3.)+.5*e*e);
         k=.62;c*=1.33;
      }else if(i.coord.z<4.5){
         float x=abs(z.x);float b=n2(z*float2(3,20)-float2(0,F*.21));
         a=smoothstep(1.,.51,x)*(.66+.34*b); c*=.84+.43*pow(1-x,6);k=.92;
      }else{
         float b=fbm2(float2(z.x*3,z.y*16-F*.38));
         a=smoothstep(1.,.28,abs(z.x)+.48*(b-.5))*(.52+b*.53);
         c=lerp(c,float3(1.16,1.46,1.65),smoothstep(.44,.89,b)*.61);k=.92;
      }
      a=saturate(a*i.c.a*.8);
      return float4(c*a,saturate(a*k));
  }
  ENDHLSL
 }
 }
}
