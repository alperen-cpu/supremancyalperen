Shader "Game/MapLand"
{
    // Gerçek arazi: dağ, orman, çöl, yakında tarla ve ağaç. Ülkenin rengi üstüne karışır. Resimler: Tools/MapBake/arazi.py
    Properties
    {
        _Color ("Country", Color) = (1,1,1,1)
        _Stripe ("Stripe color", Color) = (1,1,1,1)
        _StripeAmount ("Stripe amount", Range(0,1)) = 0
        _Known ("Seen clearly", Range(0,1)) = 1
        [IntRange] _Ref ("Stencil", Range(0,255)) = 0
        [HideInInspector] _Wave ("Wave", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            // Saydamlık sıfır yazılır: sınır boyundaki renk (MapEdge, MapTint) orada birikir.
            Blend One Zero
            ZWrite Off ZTest Always Cull Off
            Stencil { Ref [_Ref] Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local_fragment _ _WAVE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Wave.hlsl"
            #include "Night.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color; float4 _Stripe; float _StripeAmount; float _Known; float _Ref; float4 _Wave;
            CBUFFER_END
            // Renkler ekrandaki değerleriyle saklanır ve öyle karışır.
            float4 _MapSquare;   // resimlerin haritada kapladığı yer: sol alt köşe, en ve boy
            TEXTURE2D(_Terrain); SAMPLER(sampler_Terrain);   // renk; saydamlıkta yamaçların gölgesi
            TEXTURE2D(_Cover); SAMPLER(sampler_Cover);       // orman, tarla, kum
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);       // pütür, sırt, ağaç, iri leke
            TEXTURE2D(_Fields); SAMPLER(sampler_Fields);
            struct V { float4 pos : SV_POSITION; float2 w : TEXCOORD0; nointerpolation half3 color : TEXCOORD1; nointerpolation half3 stripe : TEXCOORD2; nointerpolation float3 view : TEXCOORD3; };
            half3 screen (half3 c)
            {
            #ifndef UNITY_COLORSPACE_GAMMA
                c = LinearToSRGB(c);
            #endif
                return c;
            }
            V vert (float3 p : POSITION)
            {
                V o; float3 w = TransformObjectToWorld(p); o.w = w.xy; o.pos = TransformWorldToHClip(w);
                o.color = screen(_Color.rgb); o.stripe = screen(_Stripe.rgb);
                // Bir noktanın boyu, ekran 900 nokta yüksekmiş gibi; yakınlık; dokuların inceliği.
                float unit = 2 * unity_OrthoParams.y / 900, pixel = 2 * unity_OrthoParams.y / _ScreenParams.y;
                o.view = float3(smoothstep(.016, .006, unit), smoothstep(.0085, .004, unit), max(0, log2(pixel * 256) - .3));
                return o;
            }
            half4 frag (V i) : SV_Target
            {
            #if _WAVE
                clip(waveEdge(i.w, _Wave) * _Wave.w);
            #endif
                half near = i.view.x;
                float2 s = (i.w - _MapSquare.xy) / _MapSquare.zw;
                half4 grain = 0;
                [branch] if (near > 0)
                {
                    grain = SAMPLE_TEXTURE2D_LOD(_Grain, sampler_Grain, i.w * .25, i.view.z);
                    // Resmin iri kareleri yakında görünmesin.
                    s += (half2(SAMPLE_TEXTURE2D_LOD(_Grain, sampler_Grain, i.w * .05, 0).r, SAMPLE_TEXTURE2D_LOD(_Grain, sampler_Grain, i.w * .05 + .37, 0).r) - .5) * (.075 / _MapSquare.zw * near);
                }
                half4 t = SAMPLE_TEXTURE2D(_Terrain, sampler_Terrain, s);
                half3 z = t.rgb;
                half slope = (t.a - .5) * .5, relief = 1 + clamp(slope * lerp(5.2, 2.7, near), -.55, lerp(.6, .34, near));
                [branch] if (near > 0)
                {
                    half3 cover = SAMPLE_TEXTURE2D_LOD(_Cover, sampler_Cover, s, 0).rgb;
                    half cliff = SAMPLE_TEXTURE2D_LOD(_Grain, sampler_Grain, i.w * .113, max(0, i.view.z - 1.1)).g - .5;
                    relief *= 1 + cliff * near * (.18 + .82 * smoothstep(.03, .12, abs(slope)));
                    half trees = cover.r * smoothstep(.35, .6, grain.a + cover.r * .35) * (1 - smoothstep(.25, .6, cover.g));
                    z = lerp(z, half3(.155, .228, .108) * grain.b * 2, trees * near * .92);
                    // Yan yana duran tarlalar haritanın eksenlerine değil birbirine bakar.
                    half3 fields = SAMPLE_TEXTURE2D_LOD(_Fields, sampler_Fields, float2(dot(i.w, float2(.906, .423)), dot(i.w, float2(-.423, .906))) * .25, i.view.z).rgb;
                    half sown = smoothstep(.22, .5, cover.g + (grain.a - .5) * .35) * (1 - smoothstep(.10, .22, abs(slope) * 2));
                    z = lerp(z, fields, sown * near * .82);
                    z *= 1 + sin(dot(i.w, float2(27.2, 51)) + grain.a * 24) * .035 * cover.b * near * (1 - sown);
                    z *= 1 + (grain.r - .5) * .32 * near;
                }
                z *= relief;
                half3 own = i.color;
                half share = lerp(.50, .17, near);
                if (_StripeAmount > 0)
                {
                    float x = (i.w.x + i.w.y) / .42, wide = _StripeAmount * .42, soft = fwidth(x);
                    own = lerp(own, i.stripe, 1 - smoothstep(-soft, soft, abs(frac(x) - .5) - wide * .5));
                    share = lerp(share, max(share, .46), saturate(_StripeAmount * 4));
                }
                half light = dot(z, half3(.3, .59, .11));
                half3 clear = lerp(z, own * (.78 + .86 * light) * lerp(1, relief, .6), share);
                half3 dim = lerp(lerp(light.xxx, z, .55) * lerp(.44, .5, near), own, lerp(.35, .22, near));
                half3 c = lerp(dim, clear, _Known);
                // Resmin bittiği yerde kenarı uzayıp çizgi olmasın.
                float2 rim = min(s, 1 - s);
                c = lerp(half3(.11, .105, .095), c, saturate(min(rim.x, rim.y) * 30));
            #ifndef UNITY_COLORSPACE_GAMMA
                c = SRGBToLinear(saturate(c));
            #endif
                return half4(c * nightColor(i.w), 0);
            }
            ENDHLSL
        }
    }
}
