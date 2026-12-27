Shader "Hidden/Duel/RiceWave"
{
    Properties
    {
        _DuelCut ("Time, intensity, reveal", Vector) = (1, 0, 1, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment WaveFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _DuelCut;
            CBUFFER_END

            half4 WaveFragment(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 size = max(_ScreenParams.xy, 1);
                float2 scale = size / min(size.x, size.y);
                float2 viewport = max(abs(_BlitScaleBias.xy), .0001);
                float2 uv = DYNAMIC_SCALING_REMOVE_SCALEBIAS(i.texcoord);
                float2 p = (uv - .5) * scale;
                float r = length(p);
                float2 direction = p / max(.0001, r);
                float power = _DuelCut.y;
                float reveal = _DuelCut.z;
                float radius = .064 + (.86 - .28 * _DuelCut.x) * _DuelCut.x;
                float d = r - radius;
                float envelope = exp2(-112 * d * d);
                float slope = cos(d * 59) * envelope;
                float2 shifted = uv + direction * slope * power * (12.0 / 1080.0) / scale;
                float2 guard = .5 * abs(_BlitTexture_TexelSize.xy) / viewport;
                float2 sampleUV = DYNAMIC_SCALING_APPLY_SCALEBIAS(clamp(shifted, guard, 1 - guard));
                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, sampleUV);
                float exposure = smoothstep(0, 1, reveal * 1.55 - .54 * saturate(r));
                float crest = exp2(-364 * abs(d));
                float foam = exp2(-139 * abs(d + .033));
                float skim = .23 + .77 * saturate(.58 - dot(direction, float2(.42, .71)));
                half3 result = lerp(half3(.001, .006, .017), scene.rgb, exposure);
                result += half3(.163, .727, .98) * power * (crest * (.43 + skim) + .23 * foam + .069 * envelope);
                return half4(result, scene.a);
            }
            ENDHLSL
        }
    }
}
