Shader "Game/MapTrade"
{
    // Ticaret yolu: koyu zemin üstünde akan altın çizgiler; _Cut'tan ötesi kırmızı ve durgun. s.w yolun başından uzaklıktır.
    Properties
    {
        _Color ("Dashes", Color) = (.98,.77,.3,1)
        _Red ("Dashes behind the cut", Color) = (.95,.27,.18,1)
        _Pixels ("Half width of the strip, pixels of a screen 1000 wide", Float) = 14
        _Alpha ("Opacity", Range(0,1)) = 1
        _Flow ("Pixels the dashes have moved", Float) = 0
        _Cut ("Where it is closed, world", Float) = 100000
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
                float4 _Color; float4 _Red; float _Pixels; float _Alpha; float _Flow; float _Cut;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float4 s : TEXCOORD0; };
            V vert (float3 p : POSITION, float4 s : TEXCOORD0)
            {
                V o; float3 w = TransformObjectToWorld(p);
                // Binde bir ekran genişliği, dünya birimi olarak.
                float unit = 2 * unity_OrthoParams.y / _ScreenParams.y * min(_ScreenParams.x, _ScreenParams.y) / 1000;
                w.xy += s.xy * _Pixels * unit;
                o.s = float4(s.w / unit, s.z * _Pixels, s.w, 1000 / min(_ScreenParams.x, _ScreenParams.y));
                o.pos = TransformWorldToHClip(w); return o;
            }
            float4 frag (V i) : SV_Target
            {
                float v = abs(i.s.y), aa = i.s.w * .7, closed = step(_Cut, i.s.z);
                float dash = lerp(23, 14, closed), step_ = lerp(38, 33, closed), half_ = 3.1;
                float x = abs(frac((i.s.x - _Flow * (1 - closed)) / step_) - .5) * step_;
                float d = length(float2(max(0, x - dash * .5 + half_), v)) - half_;
                float fill = 1 - smoothstep(-aa, aa, d), dark = (1 - smoothstep(6 - aa, 6 + aa, v)) * .58, glow = exp(-max(0, d) * .32) * .3 * (1 - smoothstep(9, _Pixels, v));
                float3 c = lerp(_Color.rgb, _Red.rgb, closed);
                float under = max(dark, glow);
                float3 below = lerp(float3(.03, .04, .05), c, glow / max(.001, dark + glow));
                return float4(lerp(below, c, fill), max(under, fill) * _Alpha);
            }
            ENDHLSL
        }
    }
}
