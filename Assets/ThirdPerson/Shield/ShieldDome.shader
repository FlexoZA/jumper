// The shield: a clear dome with a honeycomb pattern, a bright edge, ripples where it is hit, and cracks of red as it weakens.
Shader "ThirdPerson/Shield Dome"
{
    Properties
    {
        [HDR] _Color("Colour", Color) = (0.15,0.75,1.3,1)
        [HDR] _HurtColor("Colour when nearly broken", Color) = (1.5,0.25,0.3,1)
        _Cells("Size of the pattern (more is smaller)", Range(2,20)) = 9
        _Fill("How visible the middle is", Range(0,0.5)) = 0.07
        [HideInInspector] _Damage("Damage", Range(0,1)) = 0
        [HideInInspector] _Fade("Fade", Range(0,1)) = 1
        [HideInInspector] _Hit0("Hit", Vector) = (0,1,0,10)
        [HideInInspector] _Hit1("Hit", Vector) = (0,1,0,10)
        [HideInInspector] _Hit2("Hit", Vector) = (0,1,0,10)
        [HideInInspector] _Hit3("Hit", Vector) = (0,1,0,10)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" }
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
                half4 _Color, _HurtColor;
                float4 _Hit0, _Hit1, _Hit2, _Hit3;
                float _Cells, _Fill, _Damage, _Fade;
            CBUFFER_END
            struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; float3 ws : TEXCOORD1; };
            V vert(float4 p : POSITION) { V o; o.ws = TransformObjectToWorld(p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = p.xyz; return o; }

            // Distance to the edge of a honeycomb cell: 0 on the edge, and a random number for each cell.
            float2 honeycomb(float2 p)
            {
                const float2 s = float2(1, 1.7320508);
                float4 c = floor(float4(p, p - float2(0.5, 1)) / s.xyxy) + 0.5;
                float4 h = float4(p - c.xy * s, p - (c.zw + 0.5) * s);
                bool first = dot(h.xy, h.xy) < dot(h.zw, h.zw);
                float2 q = abs(first ? h.xy : h.zw), id = first ? c.xy : c.zw + 0.5;
                return float2(0.5 - max(dot(q, s * 0.5), q.x), frac(sin(dot(id, float2(12.9898, 78.233))) * 43758.5453));
            }
            float ripple(float4 hit, float3 n)
            {
                float away = acos(clamp(dot(n, hit.xyz), -1, 1));
                float ring = smoothstep(0.16, 0.0, abs(away - hit.w * 3.2)) * saturate(1 - hit.w * 1.6);
                return ring + smoothstep(0.45, 0.0, away) * saturate(1 - hit.w * 4) * 0.8;
            }
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 view = GetWorldSpaceNormalizeViewDir(i.ws);
                // Flattened from below, so the cells keep their shape all over the dome.
                float2 hex = honeycomb(n.xz / (1.02 + n.y) * _Cells);
                float line1 = smoothstep(0.07, 0.03, hex.x);
                float edge = pow(1 - abs(dot(n, view)), 3);
                float shimmer = smoothstep(0.82, 1, sin(hex.y * 6.2832 + _Time.y * 1.7)) * 0.10;
                float hit = ripple(_Hit0, n) + ripple(_Hit1, n) + ripple(_Hit2, n) + ripple(_Hit3, n);
                float foot = smoothstep(0.10, 0.0, abs(n.y)) * 0.55;               // bright where it meets the ground
                float cracked = step(1 - _Damage * 0.55, hex.y) * 0.3;             // cells that are giving way
                half3 color = lerp(_Color.rgb, _HurtColor.rgb, saturate(_Damage * _Damage * 0.8 + cracked));
                float a = _Fill + shimmer + cracked + line1 * (0.13 + 0.3 * edge) + edge * 0.55 + foot + hit * (0.35 + 0.5 * line1);
                return half4(color * (1 + hit * 0.8), saturate(a) * _Fade);
            }
            ENDHLSL
        }
    }
}
