Shader "Hidden/Duel/RiceWave"
{
    Properties
    {
        _DuelCut ("Pivot, slope, strength", Vector) = (0.5, 0.5, 0, 0)
        _DuelShape ("Phase, spread, facing", Vector) = (0, 0, 1, 0)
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
            float4 _DuelShape;
            CBUFFER_END

            half4 WaveFragment(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = DYNAMIC_SCALING_REMOVE_SCALEBIAS(i.texcoord);
                // The overlay is bottom-left based, independent of the graphics API.
                #if UNITY_UV_STARTS_AT_TOP
                    float y = 1 - uv.y;
                    const float dy = -1;
                #else
                    float y = uv.y;
                    const float dy = 1;
                #endif
                float dx = uv.x - _DuelCut.x;
                float x = dx * _DuelShape.z;
                float phase = _DuelShape.x;
                float swell = .068 * sin(8.1*x - phase) + .027 * sin(18*x + 1.3*phase);
                float centre = _DuelCut.y + dx * _DuelCut.z + swell;
                float d = y - centre;
                float depth = _DuelShape.y - abs(d);
                // Displace only a thin band behind each crest, never the whole face.
                float power = _DuelCut.w;
                float slope = cos(61 * depth) * exp2(-284 * depth * depth) * power;
                float shortSide = min(_ScreenParams.x, _ScreenParams.y);
                float delta = sign(d) * slope * (12.0 / 1080.0) * shortSide / max(1, _ScreenParams.y);
                float2 shifted = uv + float2(0, dy * delta);
                float2 guard = .5 * abs(_BlitTexture_TexelSize.xy) / max(abs(_BlitScaleBias.xy), .0001);
                float2 sampleUV = DYNAMIC_SCALING_APPLY_SCALEBIAS(clamp(shifted, guard, 1 - guard));
                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, sampleUV);
                float glint = exp2(-135 * abs(depth - .014)) + .47 * exp2(-153 * abs(depth - .037));
                scene.rgb += half3(.09, .56, .77) * glint * power;
                return scene;
            }
            ENDHLSL
        }
    }
}
