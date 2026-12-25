Shader "Game/MapWire"
{
    Properties
    {
        _Steel ("Steel", Color) = (.80,.79,.74,1)
        _Outline ("Outline", Color) = (.05,.04,.04,1)
        _Post ("Post", Color) = (.36,.25,.17,1)
        _Far ("Far line", Color) = (.72,.13,.08,1)
        _World ("Half width, world", Float) = .085
        _Pixels ("Minimum half width, pixels", Float) = 3
        _Period ("Barb spacing, world", Float) = .3
        [HideInInspector] _Wave ("Wave", Vector) = (0,0,0,0)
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
            #pragma multi_compile_local_fragment _ _WAVE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Wave.hlsl"
            #include "Night.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Steel; float4 _Outline; float4 _Post; float4 _Far; float _World; float _Pixels; float _Period; float4 _Wave;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float3 s : TEXCOORD0; float2 w : TEXCOORD1; };
            V vert (float3 p : POSITION, float4 s : TEXCOORD0)
            {
                V o; float3 w = TransformObjectToWorld(p);
                float unit = 2 * unity_OrthoParams.y / _ScreenParams.y, half_ = max(_World, _Pixels * unit);
                w.xy += s.xy * half_;
                o.s = float3(s.w, s.z, half_); o.w = w.xy; o.pos = TransformWorldToHClip(w); return o;
            }
            float4 over (float4 under, float3 c, float a) { return float4(lerp(under.rgb, c, a), max(under.a, a)); }
            float4 frag (V i) : SV_Target
            {
            #if _WAVE
                clip(waveEdge(i.w, _Wave) * _Wave.w);
            #endif
                float unit = 2 * unity_OrthoParams.y / _ScreenParams.y;
                float aa = unit / i.s.z, v = i.s.y, x = i.s.x / _Period;
                float near_ = saturate((_Period / unit - 9) / 7);

                float wave = .34 * sin(TWO_PI * x), slope = .34 * TWO_PI * i.s.z / _Period * cos(TWO_PI * x);
                float strand = min(abs(v - wave), abs(v + wave)) / sqrt(1 + slope * slope);
                float bx = (frac(x + .25) - .5) * _Period / i.s.z;
                float barb = min(abs(v - 1.7 * bx), abs(v + 1.7 * bx)) / 1.97;
                barb = max(barb, abs(v) - .82);
                float d = min(strand, barb) - .075;
                float px = (frac(x / 6 + .5) - .5) * 6 * _Period / i.s.z;
                float post = max(abs(px) - .17, abs(v) - .93);

                float4 c = float4(_Outline.rgb, 0);
                c = over(c, _Outline.rgb, 1 - smoothstep(-aa, aa, post - .09));
                c = over(c, _Post.rgb, 1 - smoothstep(-aa, aa, post));
                c = over(c, _Outline.rgb, 1 - smoothstep(-aa, aa, d - .11));
                c = over(c, _Steel.rgb, 1 - smoothstep(-aa, aa, d));
                float line_ = 1 - smoothstep(.45 - aa, .45 + aa, abs(v));
                c = lerp(float4(_Far.rgb, _Far.a * line_), c, near_);
                c.rgb *= nightColor(i.w);
                return c;
            }
            ENDHLSL
        }
    }
}
