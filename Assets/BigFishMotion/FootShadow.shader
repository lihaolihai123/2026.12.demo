Shader "BigFish/Preview Foot Shadow"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent"}
        Pass
        {
            ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Out { float4 clip : SV_POSITION; float3 pos : TEXCOORD0; };
            float4 _Left, _Right, _Back;
            float _Grounded;
            Out Vert(float4 p : POSITION) {
                Out o;
                o.pos=TransformObjectToWorld(p.xyz);
                o.clip=TransformWorldToHClip(o.pos);
                return o;
            }
            half Foot(float3 foot,float2 p) {
                float h=max(foot.y-.033,0);
                float2 d=(p-foot.xz)/(float2(.135,.113)+h*.35);
                return .66*exp(-1.56*dot(d,d)-13*h);
            }
            half4 Frag(Out i) : SV_Target {
                float2 p=i.pos.xz;
                float2 d=(p-(_Left.xz+_Right.xz)*.5)/float2(.47,.28);
                float soft=.36*exp(-dot(d,d)-max(0,(_Left.y+_Right.y)*1.8));
                // Extend the contact shadow under the torso as the shoulders settle.
                float2 segment=_Back.zw-_Back.xy;
                float2 relative=p-_Back.xy;
                float projection=saturate(dot(segment,relative)/max(.0001,dot(segment,segment)));
                float2 offset=relative-segment*projection;
                float back=.66*_Grounded*exp(-dot(offset,offset)*21);
                half a=Foot(_Left.xyz,p)+Foot(_Right.xyz,p)+soft+back;
                return half4(.049,.024,.061,saturate(a));
            }
            ENDHLSL
        }
    }
}
