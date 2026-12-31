Shader "Game/MapSea"
{
    // Deniz: kıyıda açık, açıkta koyu; yakında dalga ve köpük. Resimler: Tools/MapBake/deniz.py
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One Zero
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Night.hlsl"
            float4 _MapSquare;   // resimlerin haritada kapladığı yer: sol alt köşe, en ve boy
            TEXTURE2D(_SeaShore); SAMPLER(sampler_SeaShore); // kıyıya uzaklık
            TEXTURE2D(_SeaWave); SAMPLER(sampler_SeaWave);   // gürültü, eğimi, dört katlı gürültü
            struct V { float4 pos : SV_POSITION; float2 w : TEXCOORD0; };
            V vert (float3 p : POSITION)
            {
                V o; float3 w = TransformObjectToWorld(p); o.w = w.xy; o.pos = TransformWorldToHClip(w); return o;
            }
            float soft (float2 p) { return SAMPLE_TEXTURE2D(_SeaWave, sampler_SeaWave, p / 16).a; }
            // Yükseklik ve eğim, bir yöne uzamış dalgalar için.
            float3 wave (float2 q, float2 u, float2 v, float2 drift)
            {
                float3 n = SAMPLE_TEXTURE2D(_SeaWave, sampler_SeaWave, (float2(dot(q, u), dot(q, v)) + drift) / 64).rgb;
                n.yz = (n.yz - .5) * 4;
                return float3(n.x, u * n.y + v * n.z);
            }
            float3 swell (float2 q)
            {
                float t = _Time.y;
                return wave(q, float2(1.344, 2.912), float2(.819, -.378), float2(-t * .35, 0)) * .65
                    + wave(q, float2(-1.625, 6.305), float2(2.037, .525), float2(31 - t * .6, 31)) * .35;
            }
            float4 frag (V i) : SV_Target
            {
                float t = _Time.y, size = unity_OrthoParams.y, pixel = 2 * size / _ScreenParams.y;
                float close = 1 - smoothstep(3.5, 11, size);
                float d = SAMPLE_TEXTURE2D(_SeaShore, sampler_SeaShore, (i.w - _MapSquare.xy) / _MapSquare.zw).r;
                d = .6 * d / (1 - d);

                float big = soft(i.w * .33 + 3), mid = soft(i.w * 1.3);
                float deep = saturate(1 - exp(-d * (.55 + .7 * big) * .95));
                float3 c = lerp(float3(.235, .470, .500), float3(.125, .315, .405), smoothstep(0, .34, deep));
                c = lerp(c, float3(.070, .180, .275), smoothstep(.25, .72, deep));
                c = lerp(c, float3(.042, .108, .185), smoothstep(.66, 1, deep));
                c = lerp(dot(c, float3(.3, .59, .11)).xxx, c, .84) * .93;
                c *= 1 + (big - .47) * .42 + (mid - .47) * .16;

                float2 p = i.w * 4.2, bend = .35 * float2(soft(p * .9 + t * .05), soft(p * .9 + 9 - t * .04));
                float light = dot(swell(p + bend).yz, float2(-.6, .8));
                c *= 1 + light * .12 * lerp(.25, 1, close);
                if (close > 0)
                {
                    c += float3(.55, .68, .72) * pow(saturate(light * .62), 3) * .16 * close * smoothstep(.1, .6, d);
                    float caps = smoothstep(.70, .82, swell(p * 1.7 + 40 + bend).x) * smoothstep(.40, .58, soft(i.w * .8 + 20 + t * .02)) * smoothstep(.5, 1.2, d);
                    c += caps * close * .13;
                }
                float jag = soft(i.w * 6 + t * .06) - .47, unit = max(.03, 1.6 * pixel);
                float foam = .8 * (1 - smoothstep(unit * .6, unit * 2, d + jag * .05));
                float run = frac(d / .17 + t * .1 + jag * 1.1);
                foam += .42 * smoothstep(.62, .8, run) * (1 - smoothstep(.8, .92, run)) * (1 - smoothstep(.1, .42, d)) * smoothstep(.36, .56, soft(i.w * 4 + 5)) * close;
                c = saturate(lerp(c, float3(.80, .88, .88), saturate(foam) * lerp(.25, .75, close)));
            #ifndef UNITY_COLORSPACE_GAMMA
                c = c * (c * (c * .305306011 + .682171111) + .012522878);
            #endif
                return float4(c * nightColor(i.w), 1);
            }
            ENDHLSL
        }
    }
}
