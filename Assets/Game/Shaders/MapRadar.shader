Shader "Game/MapRadar"
{
    // Seçili hava üssünün radarı: menzil halkaları, derece çizgileri ve dönen tarama ışını. Dörtgen -1..1, kenarı menzil.
    Properties
    {
        _Color ("Phosphor", Color) = (.45,1,.62,1)
        _Radius ("Radius, world", Float) = 8
        _Turn ("Turns per second", Float) = .22
        _Clock ("Clock", Float) = 0
        _Open ("Opening", Range(0,1)) = 1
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
                float4 _Color; float _Radius; float _Turn; float _Clock; float _Open;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };
            V vert (float3 p : POSITION)
            {
                V o; o.p = p.xy * 1.06;
                o.pos = TransformWorldToHClip(TransformObjectToWorld(float3(p.xy * 1.06 * _Radius, p.z))); return o;
            }
            float band (float d, float w, float aa) { return 1 - smoothstep(w, w + aa, abs(d)); }
            float4 frag (V i) : SV_Target
            {
                float px = 2 * unity_OrthoParams.y / _ScreenParams.y / _Radius;
                px *= min(_ScreenParams.x, _ScreenParams.y) / 1000;
                float r = length(i.p) / max(_Open, .001);
                clip(1.06 - r);
                float inside = 1 - smoothstep(1 - px, 1, r);
                float angle = atan2(i.p.y, i.p.x);

                // Tarama: ışın saat yönünde döner, arkasında sönen iz bırakır.
                float behind = frac((angle + _Clock * _Turn * TWO_PI) / TWO_PI);
                float trail = pow(saturate(1 - behind * 3.2), 2.2);
                float beam = saturate(1 - behind * TWO_PI * r / (3 * px));

                float ring = 0;
                for (int k = 1; k < 4; k++) ring = max(ring, band(r - k * .25, .5 * px, px) * .42);
                float cross_ = min(abs(i.p.x), abs(i.p.y));
                ring = max(ring, band(cross_, .4 * px, px) * .26 * step(.03, r));
                float rim = band(r - 1, 1.5 * px, px);
                float deg = angle * 180 / PI;
                float small_ = band((frac(deg / 5 + .5) - .5) * 5 * PI / 180 * r, .6 * px, px) * step(.978, r);
                float large = band((frac(deg / 30 + .5) - .5) * 30 * PI / 180 * r, 1.1 * px, px) * step(.945, r);
                float tick = max(small_ * .7, large) * step(r, 1);

                float light = max(max(ring * inside, rim), tick);
                float a = .13 * inside * smoothstep(.1, 1, r) + trail * .30 * inside;
                float3 c = lerp(_Color.rgb * .28, _Color.rgb * .8, saturate(trail * 1.2));
                c = lerp(c, _Color.rgb, light);
                a = max(a, light * .9);
                c = lerp(c, lerp(_Color.rgb, 1, .45), beam * inside);
                a = max(a, beam * .85 * inside);
                return float4(c, a * smoothstep(0, .3, _Open));
            }
            ENDHLSL
        }
    }
}
