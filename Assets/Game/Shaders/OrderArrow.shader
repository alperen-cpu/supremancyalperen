Shader "Game/OrderArrow"
{
    // Sürüklenen emrin oku: renkler köşelerde, üstünde akan köşeli çizgiler.
    Properties
    {
        _Alpha ("Alpha", Range(0,1)) = 1
        _Shift ("How far the chevrons have run, points", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Alpha; float _Shift;
            CBUFFER_END
            // uv: points along the arrow, side from -1 to 1, strength of the chevrons
            struct V { float4 pos : SV_POSITION; float4 color : COLOR; float3 uv : TEXCOORD0; };
            V vert (float3 p : POSITION, float4 color : COLOR, float3 uv : TEXCOORD0)
            {
                V o; o.pos = TransformObjectToHClip(p); o.color = color; o.uv = uv; return o;
            }
            float4 frag (V i) : SV_Target
            {
                float4 c = i.color;
                float s = (i.uv.x + abs(i.uv.y) * 12 - _Shift) / 34, d = abs(frac(s) - .5) * 34, w = max(fwidth(i.uv.x), .5);
                c.rgb = lerp(c.rgb, 1, (1 - smoothstep(2.5 - w * .5, 2.5 + w * .5, d)) * .55 * i.uv.z);
                c.a *= _Alpha;
                return c;
            }
            ENDHLSL
        }
    }
}
