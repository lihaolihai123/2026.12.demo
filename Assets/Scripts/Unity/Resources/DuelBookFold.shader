Shader "Hidden/Duel/BookFold"
{
    Properties
    {
        [PerRendererData] _MainTex ("Book", 2D) = "black" {}
        _DuelCut ("Pivot, slope, strength", Vector) = (0.5, 0.5, 0, 0)
        _DuelShape ("Picture coverage and opening", Vector) = (1, 1, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PaperVertex
            #pragma fragment PaperFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            CBUFFER_START(UnityPerMaterial)
            float4 _DuelCut;
            float4 _DuelShape;
            CBUFFER_END

            struct PaperVaryings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            PaperVaryings PaperVertex(float4 position : POSITION, float2 uv : TEXCOORD0)
            {
                PaperVaryings o;
                o.position = TransformObjectToHClip(position.xyz);
                o.uv = uv;
                return o;
            }
            half4 PaperFragment(PaperVaryings i) : SV_Target
            {
                // The geometry covers everything outside the opening. Only
                // bend the paper along its moving crease inside the fitted film.
                float2 fit = max(_DuelShape.xy, .0001);
                float2 pivot = .5 + (_DuelCut.xy - .5) / fit;
                float strength = _DuelCut.w;
                const float2 scale = float2(16.0 / 9.0, 1);
                float2 n = normalize(float2(1, -_DuelCut.z * scale.x * fit.y / fit.x));
                float d = dot((i.uv - pivot) * scale, n);
                // Follow the two moving gold edges in viewport space. Keep
                // the exposed writing still after the paper has rolled past.
                float front = _DuelShape.z * scale.x * n.x / fit.x;
                float ridge = abs(front - abs(d));
                float curl = exp2(-22 * ridge) * strength;
                float side = smoothstep(-.018, .018, d) * 2 - 1;
                float2 shifted = i.uv + n * (side * curl * (8.0 / 1080.0)) / scale;
                float2 guard = .5 * abs(_MainTex_TexelSize.xy);
                half3 page = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, clamp(shifted, guard, 1 - guard)).rgb;
                // Recede before the spark reaches the finger; preserve the line drawing.
                float sheen = curl * strength;
                float filament = 1 - smoothstep(.0007, .0014 + fwidth(d), ridge);
                page *= 1 - sheen * (.20 - .12 * side);
                page += half3(1, .63, .19) * (filament * .53 + .065) * sheen;
                return half4(page, 1);
            }
            ENDHLSL
        }
    }
}
