Shader "Game/Glow"
{
    // Ateş ve parlama: altındakinin üstüne ışık ekler.
    Properties
    {
        [MainTexture] _MainTex ("Texture", 2D) = "white" {}
        [HideInInspector] _Sprite ("Tinted by a sprite", Float) = 0
    }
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
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Sprite;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct A { float3 p : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V vert (A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                SetUpSpriteInstanceProperties();
                V o; o.pos = TransformObjectToHClip(i.p); o.color = i.color * (_Sprite > 0 ? unity_SpriteColor : 1); o.uv = i.uv; return o;
            }
            half4 frag (V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                return half4(t.rgb * i.color.rgb * i.color.a, 0);
            }
            ENDHLSL
        }
    }
}
