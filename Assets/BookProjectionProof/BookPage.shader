Shader "Hidden/BookProjectionLab/Page"
{
    HLSLINCLUDE
    #include "UnityCG.cginc"
    sampler2D _ColorTex,_RangeTex;
    float4 _Pixel;
    float4x4 _StageVP, _StageView;
    float2 sampleValue(float2 uv){
        float3 c=tex2D(_ColorTex,uv).rgb;
        float z=tex2D(_RangeTex,uv).r;
        return float2(dot(sqrt(max(c,0)),float3(.26,.61,.13)),z);
    }
    float2 gradAt(float2 uv,float2 p){
        float2 a=sampleValue(uv-float2(p.x,0)), b=sampleValue(uv+float2(p.x,0));
        float2 c=sampleValue(uv-float2(0,p.y)), d=sampleValue(uv+float2(0,p.y));
        return sqrt((a-b)*(a-b)+(c-d)*(c-d));
    }
    float linework(float2 uv){
        float2 s=gradAt(uv,_Pixel.xy*1.02);
        float2 w=gradAt(uv,_Pixel.xy*2.7);
        float edges=.70*smoothstep(.086,.31,s.x)+.30*smoothstep(.14,.37,w.x);
        float depth=smoothstep(.028,.17,s.y)*smoothstep(.016,.12,w.y);
        return saturate(max(edges,depth*.93));
    }
    float grain(float2 p){return frac(52.982*frac(dot(p,float2(.06711,.005837))));}
    ENDHLSL
    SubShader {
        Cull Off
        Pass {
            Name "Range"
            ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vs
            #pragma fragment ps
            sampler2D _AlphaBook;
            float _AlphaClipBook;
            struct V { float4 clip:SV_POSITION; float z:TEXCOORD0; float2 uv:TEXCOORD1; };
            V vs(float4 p:POSITION,float2 uv:TEXCOORD0){
                float4 w=mul(unity_ObjectToWorld,p);V v;v.uv=uv;
                v.clip=mul(_StageVP,w); v.z=-mul(_StageView,w).z;
                return v;
            }
            float4 ps(V v):SV_Target {clip(tex2Dbias(_AlphaBook,float4(v.uv,0,-.48)).a-_AlphaClipBook);return 6/(v.z+4);}
            ENDHLSL
        }
        Pass {
            Name "Ink"
            ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment ink
            float4 ink(v2f_img v):SV_Target{
                float2 uv=v.uv;
                float e=linework(uv);
                float l=sampleValue(uv).x;
                float3 base=float3(.94,.818,.628)*(.94+.05*l+.031*grain(v.pos.xy));
                float3 dark=float3(.012,.018,.03);
                return float4(lerp(base,dark,1-pow(1-e,2.45)),1);
            }
            ENDHLSL
        }
    }
}
