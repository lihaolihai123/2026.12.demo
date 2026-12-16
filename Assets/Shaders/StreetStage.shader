Shader "Cloude/Street Stage"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _MainTex ("Stage image", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                float4 _Feet, _RingStrength;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 world : TEXCOORD1;
            };

            Varyings Vert(float3 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 pos = TransformObjectToWorld(vertex);
                if (unity_OrthoParams.w > 0)
                {
                    // The quad is centered on the camera. Scale uniformly to fill the viewport.
                    float3 center = TransformObjectToWorld(float3(0,0,0));
                    float2 view = 2 * unity_OrthoParams.xy;
                    float aspect = _MainTex_TexelSize.z / _MainTex_TexelSize.w;
                    float height = max(view.y, view.x / aspect);
                    // The road occupies the bottom 36% of the artwork. Leave space above the feet.
                    height = max(height, (view.y * .5 - center.y) / .31);
                    float margin = (height - view.y) * .5;
                    center.y += clamp(.28 * height - center.y, -margin, margin);
                    pos = center + float3((uv - .5) * float2(aspect, 1) * height, 0);
                }
                o.positionCS = TransformWorldToHClip(pos);
                o.world = pos.xy;
                o.uv = uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                // Keep the team markers at world height zero even when a fighter jumps.
                [unroll] for (int n = 0; n < 2; n++)
                {
                    if (_RingStrength[n] <= 0) continue;
                    float2 foot = n == 0 ? _Feet.xy : _Feet.zw;
                    float r = length(float2(i.world.x - foot.x, i.world.y * 5.4));
                    float edge = max(fwidth(r), .001);
                    float ring = 1 - smoothstep(.009, .009 + edge, abs(r - .42));
                    half3 team = n == 0 ? half3(1,.34,.045) : half3(.04,.68,1);
                    color *= 1 - .88 * exp(-r * r * 6) / (1 + foot.y);
                    color += team * (.84 * ring + .10 * exp(-r * 3)) * _RingStrength[n];
                }
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}

