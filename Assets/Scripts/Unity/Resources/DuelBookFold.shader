Shader "Hidden/Duel/BookFold"
{
    Properties
    {
        [PerRendererData] _MainTex ("Book", 2D) = "black" {}
        _DuelCut ("Time, intensity, reveal", Vector) = (1, 0, 1, 0)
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
                // Distances are measured in short-edge units inside the
                // 16:9 book surface, independent of screen letterboxing.
                const float2 scale = float2(16.0 / 9.0, 1);
                const float2 n = float2(.96152, -.27472);
                float2 p = (i.uv - .5) * scale;
                float progress = _DuelCut.x;
                float power = _DuelCut.y;
                float reveal = _DuelCut.z;
                float d = dot(p, n) + .145 * (1 - reveal);
                float ridge = abs(d);
                float fold = sign(d) * exp2(-9.0 * ridge);
                float2 uv = i.uv + n * fold * (8.0 / 1080.0) * power / scale;
                float2 guard = .5 * abs(_MainTex_TexelSize.xy);
                half3 page = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, clamp(uv, guard, 1 - guard)).rgb;
                float penumbra = exp2(-24 * ridge) * power;
                page *= 1 - penumbra * (d > 0 ? .12 : .57);
                float aa = max(fwidth(d), .0007);
                float opening = 1 - smoothstep(1.22 * reveal - .088, 1.22 * reveal + .015, ridge);
                // A fine gilt spine and a second ragged ink edge recede into the image.
                float seam = 1 - smoothstep(.0014, .0023 + aa, ridge);
                float rim = exp2(-97 * abs(ridge - 1.19 * reveal)) * (1 - reveal);
                float grain = frac(sin(dot(floor(p * 420), float2(41.21, 78.43))) * 437.2);
                float pigment = exp2(-62 * abs(ridge - 1.15 * reveal)) * grain;
                half3 ink = half3(.002, .006, .019) * (.38 + progress * .62);
                half3 gold = half3(1, .692, .235);
                half3 result = lerp(ink, page, opening);
                result *= 1 - .47 * pigment * (1 - reveal);
                result += gold * ((seam + .12 * penumbra) * power + .19 * rim);
                return half4(result, 1);
            }
            ENDHLSL
        }
    }
}
