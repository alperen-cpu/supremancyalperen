Shader "Game/MenuMap"
{
    // Giriş ekranındaki eğik harita. Çizgi kalınlıkları 900 piksel yüksekliğindeki ekrana göredir, uzakta incelmez.
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Edge ("Color at the outer edge", Color) = (1,1,1,1)
        _Pixels ("Half width, pixels", Float) = 0
        _Vertex ("Use vertex colors", Range(0,1)) = 0
        [Enum(Line,0,Light,1,Dash,2,Shadow,3)] _Mode ("Mode", Float) = 0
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
                float4 _Color; float4 _Edge; float _Pixels; float _Vertex; float _Mode;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float2 s : TEXCOORD0; float4 c : COLOR; };
            // s.xy kenara doğru yön, s.zw desenin kendi ölçüsü.
            V vert (float3 p : POSITION, float4 s : TEXCOORD0, float4 c : COLOR)
            {
                V o; float3 w = TransformObjectToWorld(p);
                float depth = TransformWorldToHClip(w).w;
                float unit = 2 * depth / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y) * min(_ScreenParams.x, _ScreenParams.y) / 900;
                w.xy += s.xy * _Pixels * unit;
                o.s = s.zw; o.c = lerp(1, c, _Vertex); o.pos = TransformWorldToHClip(w); return o;
            }
            float4 frag (V i) : SV_Target
            {
                float4 c = _Color * i.c;
                if (_Mode < .5)
                {
                    float d = saturate(abs(i.s.x));
                    return lerp(c, _Edge * i.c, d * (2 - d));
                }
                if (_Mode < 1.5)
                {
                    float r = length(i.s), glow = saturate(1 - r);
                    c.a *= saturate(glow * glow * .55 + 1 - smoothstep(.16, .26, r));
                    return c;
                }
                if (_Mode < 2.5)
                {
                    // Ok başında s.y eksidir, orası kesiksizdir.
                    float run = frac((i.s.y + _Time.y * .55) / .66), aa = fwidth(i.s.y) / .66;
                    c.a *= i.s.y < 0 ? 1 : smoothstep(0, aa, run) * (1 - smoothstep(.6, .6 + aa, run));
                    return c;
                }
                c.a *= saturate((1 - length(i.s)) * 3);
                return c;
            }
            ENDHLSL
        }
    }
}
