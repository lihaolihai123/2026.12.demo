Shader "Hidden/Duel/Strokes"
{
    SubShader
    {
        Tags { "Queue"="Transparent+90" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 tint : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float4 position : POSITION, half4 tint : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position.xyz);
                o.tint = tint;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    o.tint.rgb = SRGBToLinear(o.tint.rgb);
                #endif
                o.uv = uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv;
                float edge = clamp(fwidth(p.y), 0.09, 0.9);
                half coverage = 1.0 - smoothstep(1.0 - edge, 1.0, abs(p.y));
                if (p.x > 1.0)
                {
                    p.x -= 3.0;
                    float glow = saturate(1.0 - dot(p, p));
                    coverage = glow * glow * glow;
                }
                return half4(i.tint.rgb, coverage * i.tint.a);
            }
            ENDHLSL
        }
    }
}
