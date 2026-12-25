Shader "Game/Lamps"
{
    // Şehir ışıkları: her biri kendi yerinde karanlık çökünce yanar.
    Properties { _Size ("Map units per point", Float) = .01 _Power ("Brightness", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Night.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Size; float _Power;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float3 s : TEXCOORD0; };
            // s: köşe, boy, parlaklık; tam sayı kısmı parlaklığın, kalanı yanma sırası.
            V vert (float3 p : POSITION, float4 s : TEXCOORD0)
            {
                V o; float2 w = TransformObjectToWorld(p).xy;
                float order = frac(s.w), on = smoothstep(.45 + order * .3, .75 + order * .25, darkAt(w.x)) * min(1, _Night.y * 1.6);
                on *= floor(s.w) / 100 * _Power * (.94 + .06 * sin(_Time.y * 7 + order * 50));
                o.s = float3(s.xy, on);
                o.pos = TransformWorldToHClip(float3(w + s.xy * (on > 0 ? s.z * _Size * .5 : 0), 0)); return o;
            }
            half4 frag (V i) : SV_Target
            {
                float d = length(i.s.xy);
                float3 a = float3(1, .87, .6), b = float3(1, .6, .22), c = float3(.2, .07, .012);
                float3 l = d < .18 ? lerp(a, b, d / .18) : d < .45 ? lerp(b, c, (d - .18) / .27) : lerp(c, 0, saturate((d - .45) / .55));
                return half4(l * i.s.z, 0);
            }
            ENDHLSL
        }
    }
}
