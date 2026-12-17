Shader "Characters/Bloomers"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Sheen ("Satin sheen", Range(0,0.35)) = 0.095
        _Smoothness ("Smoothness", Range(0,1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Sheen;
            half _Smoothness;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Satin"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Input
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
            };
            struct Surface
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 base : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Surface vert(Input input)
            {
                Surface o;
                o.clip = TransformObjectToHClip(input.position.xyz);
                o.world = TransformObjectToWorld(input.position.xyz);
                o.normal = TransformObjectToWorldNormal(input.normal);
                // Blender writes the corner colours in sRGB to this FBX.
                o.base = input.color.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    o.base = SRGBToLinear(o.base);
                #endif
                o.base *= _BaseColor.rgb;
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 frag(Surface i) : SV_Target
            {
                half3 N = normalize(i.normal);
                half3 V = GetWorldSpaceNormalizeViewDir(i.world);
                N = dot(N,V)<0 ? -N : N;
                #ifdef _MAIN_LIGHT_SHADOWS_SCREEN
                    float4 sc = ComputeScreenPos(TransformWorldToHClip(i.world));
                #else
                    float4 sc = TransformWorldToShadowCoord(i.world);
                #endif
                Light key = GetMainLight(sc);
                half3 direct = key.color * key.distanceAttenuation * key.shadowAttenuation;
                half3 bounce = max(SampleSH(N),half3(0.14,0.15,0.21));
                half wrap = saturate(0.12h + 0.88h * dot(N,key.direction));
                half3 halfDir = SafeNormalize(key.direction + V);
                half shine = pow(saturate(dot(N,halfDir)),exp2(3.5h + _Smoothness * 4));
                half edge = pow(1 - saturate(dot(N,V)),3);
                half3 color = i.base * (bounce * 0.78h + direct * wrap);
                color += direct * _Sheen * (shine + 0.30h * edge * wrap) * lerp(half3(0.65,0.74,0.93),i.base,0.4h);
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
