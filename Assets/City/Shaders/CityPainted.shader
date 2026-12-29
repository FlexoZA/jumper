// Painted look for the destroyed city: a light texture tinted by the colours in the model,
// two soft tones of light like the characters have, dirt near the ground, and stains.
Shader "City/Painted"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        [NoScaleOffset][MainTexture] _BaseMap("Texture", 2D) = "white" {}
        _Metres("Size of the texture in metres", Float) = 4
        _ShadeColor("Shadow Tint", Color) = (0.60,0.58,0.78,1)
        _ShadeSoftness("Shadow Softness", Range(0.01,1)) = 0.30
        _Dirt("Dirt near the ground", Range(0,1)) = 0.35
        _DirtColor("Dirt Color", Color) = (0.62,0.52,0.44,1)
        _Stains("Stains", Range(0,1)) = 0.16
        _Sheen("Sky Reflection", Range(0,1)) = 0
        [Toggle(_CUTOUT)] _Cutout("See-through where the texture is", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _ShadeColor, _DirtColor;
            float _Metres, _ShadeSoftness, _Dirt, _Stains, _Sheen, _Cutout;
        CBUFFER_END
        // uv1.x is the height above the bottom of the model in metres, uv1.y is its own random number.
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _CUTOUT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float4 uv : TEXCOORD2; half4 color : COLOR; float fog : TEXCOORD3; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = float4(v.uv / _Metres + v.uv1.y * 7.31, v.uv1);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Blobs(float3 p)
            {
                float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy);
                #if defined(_CUTOUT)
                clip(tex.a - 0.5);
                #endif
                float3 n = normalize(i.normalWS);
                half3 color = tex.rgb * _BaseColor.rgb * i.color.rgb;

                float blobs = Blobs(i.positionWS * float3(0.45, 0.16, 0.45)) * 0.65 + Blobs(i.positionWS * 1.7) * 0.35;
                color *= 1 - _Stains * smoothstep(0.52, 0.62, blobs);
                half dirt = _Dirt * smoothstep(1.6, 0.0, i.uv.z + (blobs - 0.5) * 2.2) * step(abs(n.y), 0.6);
                color = lerp(color, color * _DirtColor.rgb, dirt);

                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS + n * 0.02));
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                half ao = i.color.a;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                ao *= SampleAmbientOcclusion(screen);
                #endif

                float ndl = dot(n, light.direction);
                half lit = smoothstep(0.02, 0.02 + _ShadeSoftness, ndl) * (0.86 + 0.14 * saturate(ndl)) * light.shadowAttenuation;
                half3 ambient = SampleSH(n);
                half3 tone = lerp(_ShadeColor.rgb * (0.22 + ambient * 0.80), light.color * 0.80 + ambient * 0.22, lit);
                half3 result = color * tone * lerp(1, ao, lerp(0.95, 0.45, lit));

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = screen;
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light extra = GetAdditionalLight(lightIndex, i.positionWS);
                    result += color * extra.color * extra.distanceAttenuation * (0.25 + 0.75 * saturate(dot(n, extra.direction)));
                LIGHT_LOOP_END
                #endif

                float edge = pow(1 - saturate(dot(n, view)), 3);
                result = lerp(result, unity_FogColor.rgb * (0.55 + 0.45 * lit), _Sheen * (0.25 + 0.75 * edge) * (1 - 0.8 * abs(n.y)));
                return half4(MixFog(result, i.fog), 1);
            }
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
            #pragma multi_compile_instancing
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
            #pragma multi_compile_instancing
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
            #pragma multi_compile_instancing
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; UNITY_SETUP_INSTANCE_ID(v); o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
