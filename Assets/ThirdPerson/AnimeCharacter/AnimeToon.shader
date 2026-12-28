// Anime-style shading: two flat tones instead of a smooth gradient, a rim light, and an ink outline.
Shader "ThirdPerson/Anime Toon"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        [NoScaleOffset][MainTexture] _DecalMap("Face Drawing (alpha = where it shows)", 2D) = "black" {}
        _ShadeColor("Shadow Tint", Color) = (0.68,0.62,0.80,1)
        _ShadeEdge("Shadow Position", Range(-1,1)) = 0.05
        _ShadeSoftness("Shadow Softness", Range(0.001,0.5)) = 0.03
        _RimStrength("Rim Light", Range(0,1)) = 0.25
        _ShineStrength("Hair Shine", Range(0,1)) = 0
        _OutlineColor("Outline Tint", Color) = (0.25,0.18,0.28,1)
        _OutlineWidth("Outline Width (mm)", Range(0,8)) = 2.2
        [HideInInspector] _Flash("Hit Flash (set by the Health script)", Color) = (1,1,1,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _ShadeColor, _OutlineColor, _Flash;
            float _ShadeEdge, _ShadeSoftness, _RimStrength, _ShineStrength, _OutlineWidth;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_DecalMap); SAMPLER(sampler_DecalMap);
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; float fog : TEXCOORD3; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS + n * 0.02);
                Light light = GetMainLight(shadowCoord);

                half4 decal = SAMPLE_TEXTURE2D(_DecalMap, sampler_DecalMap, i.uv);
                half3 color = lerp(_BaseColor.rgb, decal.rgb, decal.a);

                float ndl = dot(n, light.direction);
                float lit = smoothstep(_ShadeEdge - _ShadeSoftness, _ShadeEdge + _ShadeSoftness, ndl);
                lit *= smoothstep(0.3, 0.7, light.shadowAttenuation);

                // Hair shine: a band that stays at a fixed height on the head's curve.
                float band = smoothstep(0.045, 0.0, abs(dot(n, normalize(view + float3(0, 1.1, 0))) - 0.93));
                color += color * band * _ShineStrength * 2.0 * (0.35 + 0.65 * lit);

                half3 tone = lerp(_ShadeColor.rgb, half3(1,1,1), lit);
                float rim = smoothstep(0.68, 0.74, 1.0 - saturate(dot(n, view))) * saturate(ndl + 0.4);
                half3 lightColor = min(light.color, 1.15) * 0.82 + SampleSH(float3(0,1,0)) * 0.25;
                half3 result = color * tone * lightColor + rim * _RimStrength * light.color * color;
                result = lerp(result, _Flash.rgb, _Flash.a);
                return half4(MixFog(result, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            struct Varyings { float4 positionCS : SV_POSITION; float fog : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                // Slightly wider with distance so the line stays visible.
                float width = _OutlineWidth * 0.001 * clamp(distance(p, _WorldSpaceCameraPos) * 0.45, 0.35, 3.0);
                // Pushed slightly away from the camera, so the line only shows around edges and never through the surface.
                float3 away = normalize(p - _WorldSpaceCameraPos) * 0.012;
                o.positionCS = TransformWorldToHClip(p + n * width + away);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(MixFog(_BaseColor.rgb * _OutlineColor.rgb, i.fog), 1); }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, _LightDirection)));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(Attributes v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformObjectToHClip(v.positionOS.xyz); }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; UNITY_SETUP_INSTANCE_ID(v); o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
