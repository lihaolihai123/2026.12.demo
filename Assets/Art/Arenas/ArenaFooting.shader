Shader "Cloude/Arena Footing"
{
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Feet, _RingStrength;
            CBUFFER_END
            struct Varyings { float4 positionCS:SV_POSITION; float2 ground:TEXCOORD0; };
            Varyings Vert(float3 positionOS:POSITION)
            {
                Varyings o;
                float3 world=TransformObjectToWorld(positionOS);
                o.positionCS=TransformWorldToHClip(world);
                o.ground=world.xz;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half4 result=0;
                [unroll] for (int n=0;n<2;n++)
                {
                    float2 foot=n==0 ? _Feet.xy : _Feet.zw;
                    float r=length(i.ground-float2(foot.x,0));
                    float edge=max(fwidth(r),.002);
                    float mark=1-smoothstep(.010,.010+edge,abs(r-.42));
                    half3 team=n==0 ? half3(1,.39,.045) : half3(.025,.63,1);
                    result.rgb+=team*(.95*mark+.084*exp(-r*r*9))*_RingStrength[n];
                    float rim=1-smoothstep(.018,.026+edge,abs(r-.42));
                    result.a+=max(.76*rim,.7*exp(-r*r*8)/(1+foot.y))*saturate(_RingStrength[n]);
                }
                return half4(result.rgb,saturate(result.a));
            }
            ENDHLSL
        }
    }
}
