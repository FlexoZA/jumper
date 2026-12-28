// A glowing line: white in the middle, coloured at the sides.
Shader "ThirdPerson/Lightning"
{
    Properties
    {
        [HDR] _CoreColor("Middle", Color) = (3,2.8,3.4,1)
        [HDR] _GlowColor("Glow", Color) = (0.32,0.16,2.6,1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor, _GlowColor;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.cs = TransformObjectToHClip(v.p.xyz); o.uv = v.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float d = abs(i.uv.y * 2 - 1);
                float core = 1 - smoothstep(0.24, 0.34, d);
                float band = 1 - smoothstep(0.50, 0.58, d);
                float a = max(band * 0.95, (1 - d) * (1 - d) * 0.9);
                return half4(lerp(_GlowColor.rgb, _CoreColor.rgb, core), a);
            }
            ENDHLSL
        }
    }
}
