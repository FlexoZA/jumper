// Smoke, dust and falling ash. The colour comes from the Particle System.
Shader "City/Smoke"
{
    Properties { [MainTexture] _BaseMap("Puff", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
            CBUFFER_END
            struct A { float4 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };
            V vert(A v) { V o; o.cs = TransformObjectToHClip(v.p.xyz); o.c = v.c; o.uv = v.uv; o.fog = ComputeFogFactor(o.cs.z); return o; }
            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                return half4(MixFog(t.rgb * i.c.rgb, i.fog), t.a * i.c.a);
            }
            ENDHLSL
        }
    }
}
