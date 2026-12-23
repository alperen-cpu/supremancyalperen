Shader "Game/MapFill"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Noise ("Terrain strength", Range(0,1)) = 0.12
        _Stripe ("Stripe color", Color) = (1,1,1,1)
        _StripeAmount ("Stripe amount", Range(0,1)) = 0
        [IntRange] _Ref ("Stencil", Range(0,255)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            Stencil { Ref [_Ref] Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color; float4 _Stripe; float _Noise; float _StripeAmount; float _Ref;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float2 w : TEXCOORD0; };
            V vert (float3 p : POSITION)
            {
                V o; float3 w = TransformObjectToWorld(p); o.w = w.xy; o.pos = TransformWorldToHClip(w); return o;
            }
            float hash (float2 p) { p = frac(p * float2(.1031, .1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float noise (float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1,0)), f.x), lerp(hash(i + float2(0,1)), hash(i + 1), f.x), f.y);
            }
            float4 frag (V i) : SV_Target
            {
                float4 c = _Color;
                if (_StripeAmount > 0)
                {
                    float t = (i.w.x + i.w.y) / .42, w = _StripeAmount * .42, aa = fwidth(t);
                    float d = abs(frac(t) - .5) - w * .5;
                    c.rgb = lerp(c.rgb, _Stripe.rgb, 1 - smoothstep(-aa, aa, d));
                }
                if (_Noise > 0)
                {
                    float2 p = i.w + 100;
                    float n = noise(p * 1.3) * .5 + noise(p * 3.7) * .3 + noise(p * 11) * .2;
                    c.rgb *= 1 + (n - .5) * 2 * _Noise;
                }
                return c;
            }
            ENDHLSL
        }
    }
}
