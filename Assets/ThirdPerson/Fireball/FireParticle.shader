// Glowing flame puffs, sparks and shock rings. The shape is drawn by the shader, so no texture is needed.
Shader "ThirdPerson/Fire Particle"
{
    Properties
    {
        _Brightness("Brightness", Range(0,6)) = 2
        _Edge("Edge Softness", Range(0.02,1)) = 0.35
        [Enum(Glow,1,Solid,10)] _Blend("Glow or Solid", Float) = 1
        _Ragged("Ragged flame edge", Range(0,1)) = 0
        _Hollow("Ring (0 = solid, 0.95 = thin ring)", Range(0,0.95)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha [_Blend]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Brightness, _Edge, _Hollow, _Blend, _Ragged;
            CBUFFER_END
            struct A { float4 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.cs = TransformObjectToHClip(v.p.xyz); o.c = v.c; o.uv = v.uv * 2 - 1; return o; }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv);
                float turn = atan2(i.uv.y, i.uv.x);
                float tongues = abs(sin(turn * 2.5 + 0.6 + _Time.y * 3)) * 0.55 + abs(sin(turn * 4.5 - _Time.y * 5)) * 0.45;
                r += _Ragged * tongues * r;
                float a = 1 - smoothstep(1 - _Edge, 1, r);
                a *= _Hollow > 0.001 ? smoothstep(_Hollow - _Edge, _Hollow, r) : 1;
                return half4(i.c.rgb * _Brightness, i.c.a * a);
            }
            ENDHLSL
        }
    }
}
