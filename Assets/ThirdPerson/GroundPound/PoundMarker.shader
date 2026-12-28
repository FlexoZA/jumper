// The landing circle of a ground pound: a ring, turning dashes, and a disc that fills up until he comes down.
Shader "ThirdPerson/Pound Marker"
{
    Properties
    {
        [HDR] _Color("Colour", Color) = (1,0.35,0.05,1)
        [HDR] _HotColor("Colour when it is about to land", Color) = (1.6,0.9,0.3,1)
        _Progress("Progress", Range(0,1)) = 0
        _Locked("Locked", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -2, -2
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _HotColor;
                float _Progress, _Locked;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.cs = TransformObjectToHClip(v.p.xyz); o.uv = v.uv * 2 - 1; return o; }
            float band(float r, float at, float w) { float f = fwidth(r); return smoothstep(at - w - f, at - w, r) * (1 - smoothstep(at + w, at + w + f, r)); }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv), turn = atan2(i.uv.y, i.uv.x) / 6.2832 + _Time.y * lerp(0.12, 0.6, _Locked);
                float dash = step(0.45, frac(turn * 16));
                float a = band(r, 0.965, 0.022);                                       // outer ring
                a = max(a, band(r, 0.86, 0.022) * dash * 0.9);                         // turning dashes
                a = max(a, band(r, 0.09, 0.02));                                       // the middle
                a = max(a, step(r, 0.035));
                a = max(a, step(r, 0.99) * 0.16);
                a = max(a, step(r, _Progress * 0.97) * 0.38);                          // fills up
                float blink = _Locked * (0.5 + 0.5 * sin(_Time.y * 45));
                a = max(a, step(r, 0.99) * 0.5 * blink);
                clip(a - 0.01);
                return half4(lerp(_Color.rgb, _HotColor.rgb, saturate(blink + band(r, 0.965, 0.022) * 0.4)), a);
            }
            ENDHLSL
        }
    }
}
