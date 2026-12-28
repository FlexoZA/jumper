// Painted anime sky: clean blue gradient, big white clouds around the horizon and a sea of clouds below.
Shader "ThirdPerson/Anime Sky"
{
    Properties
    {
        [Header(Sky)]
        _TopColor("Top", Color) = (0.09,0.30,0.78,1)
        _MiddleColor("Middle", Color) = (0.28,0.62,0.95,1)
        _HorizonColor("Horizon", Color) = (0.80,0.93,1,1)
        [Header(Clouds)]
        [NoScaleOffset] _Ring("Clouds around the horizon", 2D) = "black" {}
        [NoScaleOffset] _Sea("Clouds below", 2D) = "black" {}
        [HDR] _CloudLight("Bright side", Color) = (1.12,1.11,1.08,1)
        _CloudMiddle("Middle tone", Color) = (0.84,0.91,1,1)
        _CloudShade("Shaded side", Color) = (0.60,0.73,0.93,1)
        _Speed("Drift (degrees per second)", Range(0,2)) = 0.12
        _Streaks("Thin high clouds", Range(0,1)) = 0.09
        [Header(Sun)]
        [HDR] _SunColor("Sun", Color) = (3,2.8,2.3,1)
        _SunSize("Sun size (degrees)", Range(0.5,10)) = 2.6
        _SunGlow("Glow around the sun", Range(0,1)) = 0.45
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Ring); SAMPLER(sampler_Ring); TEXTURE2D(_Sea); SAMPLER(sampler_Sea);
            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor, _MiddleColor, _HorizonColor, _CloudLight, _CloudMiddle, _CloudShade, _SunColor;
                float _Speed, _Streaks, _SunSize, _SunGlow;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings vert(float4 v : POSITION) { Varyings o; o.positionCS = TransformObjectToHClip(v.xyz); o.dir = v.xyz; return o; }

            // Three flat tones with narrow edges, like paint.
            half3 Paint(half s)
            {
                half3 c = lerp(_CloudShade.rgb, _CloudMiddle.rgb, smoothstep(0.36, 0.42, s));
                return lerp(c, _CloudLight.rgb, smoothstep(0.55, 0.61, s));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = max(d.y, 0);
                half3 sky = lerp(_HorizonColor.rgb, _MiddleColor.rgb, smoothstep(0.0, 0.30, up));
                sky = lerp(sky, _TopColor.rgb, smoothstep(0.18, 0.95, up));

                float3 sun = _MainLightPosition.xyz;
                float a = acos(clamp(dot(d, sun), -1, 1)) * 57.29578;
                half glow = _SunGlow * (exp(-a * 0.09) * 0.7 + exp(-a * 0.35) * 0.6);
                sky = lerp(sky, _SunColor.rgb * 0.36, saturate(glow));
                sky = lerp(sky, _SunColor.rgb, smoothstep(_SunSize + 0.25, _SunSize - 0.25, a));

                float drift = _Time.y * _Speed / 360.0;
                if (d.y > 0.02)
                {
                    float2 p = d.xz / (d.y + 0.25);
                    half thin = SAMPLE_TEXTURE2D_LOD(_Sea, sampler_Sea, p * 0.45 + drift * 2, 0).b;
                    sky = lerp(sky, _CloudLight.rgb, thin * _Streaks * smoothstep(0.12, 0.4, d.y) * step(_SunSize, a));
                }

                // Clouds around the horizon. The seam behind the viewer needs its own derivatives.
                float angle = atan2(d.x, d.z) / 6.2831853;
                float2 uv = float2(angle + drift, (asin(clamp(d.y, -1, 1)) * 57.29578 + 10) / 60);
                float u2 = frac(angle);
                float2 dx = ddx(uv), dy = ddy(uv);
                dx.x = abs(ddx(u2)) < abs(dx.x) ? ddx(u2) : dx.x;
                dy.x = abs(ddy(u2)) < abs(dy.x) ? ddy(u2) : dy.x;
                half4 ring = SAMPLE_TEXTURE2D_GRAD(_Ring, sampler_Ring, float2(uv.x, saturate(uv.y)), dx, dy);
                half cover = smoothstep(0.35, 0.65, ring.g) * step(0.0, uv.y) * step(uv.y, 0.995);
                half3 cloud = lerp(Paint(ring.r), _HorizonColor.rgb, 0.75 * smoothstep(0.16, -0.02, d.y));
                half3 c = lerp(sky, cloud, cover);

                // Sea of clouds, far below the arena.
                if (d.y < 0)
                {
                    float2 p = d.xz / max(-d.y, 0.02) * 0.28 + float2(drift * 6, 0);
                    half3 sea = SAMPLE_TEXTURE2D(_Sea, sampler_Sea, p).rgb;
                    half3 deep = lerp(_MiddleColor.rgb, _TopColor.rgb, 0.25);
                    half3 below = lerp(deep, lerp(Paint(sea.r), deep, 0.12), smoothstep(0.35, 0.65, sea.g));
                    c = lerp(c, below, smoothstep(0.03, 0.22, -d.y));
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
