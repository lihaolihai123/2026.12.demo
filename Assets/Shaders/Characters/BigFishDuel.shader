Shader "Characters/BigFish/Duel"
{
    Properties
    {
        [MainTexture] _BaseMap("Color", 2D) = "white" {}
        _Rim("Edge light", Range(0,1)) = 0.35
        _Shade("Shadow depth", Range(0,1)) = 0.56
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        Pass
        {
            Name "DuelForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Rim, _Shade;
            CBUFFER_END
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
            };
            Varyings vert(float4 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(position.xyz);
                o.normal = TransformObjectToWorldNormal(normal);
                o.uv = TRANSFORM_TEX(uv, _BaseMap);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                // Keep both fighters legible when the street has no directional light.
                half3 n = normalize(TransformWorldToViewDir(i.normal));
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half d = dot(n, normalize(half3(0.32, 0.78, 0.62)));
                half light = 0.46 * smoothstep(-0.18, 0.16, d) + 0.54 * saturate(d);
                half3 shade = lerp(half3(1.12, 1.04, 1.02), half3(0.18, 0.22, 0.50), (1-light)*_Shade);
                half rim = pow(1-saturate(abs(n.z)), 3) * saturate(n.y + 0.34);
                half3 color = albedo * shade + _Rim * rim * half3(0.24, 0.59, 1.0);
                return half4(color, 1);
            }
            ENDHLSL
        }
        UsePass "Characters/Cloude/Marigold/ShadowCaster"
        UsePass "Characters/Cloude/Marigold/DepthOnly"
        UsePass "Characters/Cloude/Marigold/DepthNormalsOnly"
    }
}
