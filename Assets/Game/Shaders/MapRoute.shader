Shader "Game/MapRoute"
{
    // Şerit hedeften orduya doğru kurulur: s.w hedefe kalan yoldur, oklar hedefe akar.
    Properties
    {
        _Color ("Band", Color) = (.95,.74,.25,1)
        _Bright ("Chevrons", Color) = (1,.95,.75,1)
        _Pixels ("Half width, pixels of a screen 1000 wide", Float) = 11
        _World ("Half width, world", Float) = .05
        _Alpha ("Opacity", Range(0,1)) = 1
        _Speed ("Chevrons per second", Float) = .9
        _Gap ("Free space before the target, half widths", Float) = 1.5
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
                float4 _Color; float4 _Bright; float _Pixels; float _World; float _Alpha; float _Speed; float _Gap;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float3 s : TEXCOORD0; };
            V vert (float3 p : POSITION, float4 s : TEXCOORD0)
            {
                V o; float3 w = TransformObjectToWorld(p);
                float unit = 2 * unity_OrthoParams.y / _ScreenParams.y, half_ = max(_World, _Pixels * unit * min(_ScreenParams.x, _ScreenParams.y) / 1000);
                w.xy += s.xy * half_;
                o.s = float3(s.w / half_, s.z, half_ / unit); o.pos = TransformWorldToHClip(w); return o;
            }
            float cover (float d, float aa) { return 1 - smoothstep(-aa, aa, d); }
            float4 frag (V i) : SV_Target
            {
                // Bütün ölçüler şeridin yarı genişliği cinsinden.
                float aa = 1 / i.s.z, v = abs(i.s.y), x = i.s.x - _Gap;
                const float head = 1.9, body = .46, edge = .12;
                // Ok başı: ucu hedefte, dibi gövdeden geniş üçgen.
                float tip = max((v - x / head * .84) * .86, x - head);
                float shaft = max(v - body, head - .1 - x);
                float d = min(tip, shaft);
                float dark = cover(d - edge, aa), fill = cover(d, aa);

                float shade = lerp(1.12, .72, smoothstep(0, body, v));
                float3 c = _Color.rgb * (x < head ? 1.05 : shade);
                float run = (x - v * 1.1) / 2.6 + _Time.y * _Speed;
                float w = abs(frac(run) - .5) * 2.6 - .3;
                c = lerp(c, _Bright.rgb, cover(w, aa) * step(head, x) * .95);
                return float4(lerp(float3(.05, .04, .03), c, fill), (dark * .75 * (1 - fill) + fill) * _Alpha);
            }
            ENDHLSL
        }
    }
}
