Shader "Game/Uniform"
{
    // Gri çizilmiş askerler ve araçlar: boya resmi hangi parçanın hangi renge boyanacağını söyler. Geceyle kararır.
    Properties
    {
        [MainTexture] _MainTex ("Texture", 2D) = "white" {}
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [NoScaleOffset] _Paint ("Which part takes which colour", 2D) = "black" {}
        _Lift ("Light it keeps at night", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "Night.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Paint); SAMPLER(sampler_Paint);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float4 _Tones[8]; float _Lift;
            CBUFFER_END
            struct A { float3 pos : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float2 w : TEXCOORD1; };
            V vert (A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                SetUpSpriteInstanceProperties();
                V o; float3 w = TransformObjectToWorld(UnityFlipSprite(i.pos, unity_SpriteProps.xy));
                o.w = w.xy; o.pos = TransformWorldToHClip(w); o.uv = i.uv; o.color = i.color * _Color * unity_SpriteColor; return o;
            }
            half4 frag (V i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                // The eight corners of the colour cube are the parts; the black one keeps its own colour.
                half3 p = SAMPLE_TEXTURE2D(_Paint, sampler_Paint, i.uv).rgb;
                half3 low = lerp(lerp(_Tones[0].rgb, _Tones[1].rgb, p.r), lerp(_Tones[2].rgb, _Tones[3].rgb, p.r), p.g);
                half3 high = lerp(lerp(_Tones[4].rgb, _Tones[5].rgb, p.r), lerp(_Tones[6].rgb, _Tones[7].rgb, p.r), p.g);
                c.rgb = saturate(c.rgb * lerp(low, high, p.b));
                c *= i.color;
                c.rgb *= lerp(nightColor(i.w), 1, _Lift);
                return c;
            }
            ENDHLSL
        }
    }
}
