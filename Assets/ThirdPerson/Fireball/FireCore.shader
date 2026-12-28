// The solid burning ball: three flat colour bands with a flickering surface.
Shader "ThirdPerson/Fire Core"
{
    Properties
    {
        [HDR] _HotColor("Centre", Color) = (3.2,2.6,1.3,1)
        [HDR] _MidColor("Middle", Color) = (2.6,1.0,0.12,1)
        [HDR] _EdgeColor("Edge", Color) = (1.5,0.18,0.04,1)
        _Wobble("Flicker Amount", Range(0,0.4)) = 0.16
        _FlickerSpeed("Flicker Speed", Float) = 9
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _HotColor, _MidColor, _EdgeColor; float _Wobble, _FlickerSpeed;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; float3 ws : TEXCOORD1; float w : TEXCOORD2; };
            float wave(float3 p, float t) { return (sin(p.x*9+t) + sin(p.y*11-t*1.3) + sin(p.z*10+t*0.8+p.x*5)) / 3; }
            V vert(A v)
            {
                V o; o.w = wave(v.p.xyz * 1.6, _Time.y * _FlickerSpeed);
                o.ws = TransformObjectToWorld(v.p.xyz * (1 + o.w * _Wobble));
                o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(v.n); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float f = saturate(dot(normalize(i.n), GetWorldSpaceNormalizeViewDir(i.ws))) + i.w * 0.16;
                half3 c = lerp(_EdgeColor.rgb, _MidColor.rgb, smoothstep(0.36, 0.42, f));
                return half4(lerp(c, _HotColor.rgb, smoothstep(0.70, 0.76, f)), 1);
            }
            ENDHLSL
        }
    }
}
