Shader "Game/Scene"
{
    // Yakından bakılan savaşların resimleri ve dumanı: geceyle kararır, batan gemi su çizgisinde kesilir.
    Properties
    {
        [MainTexture] _MainTex ("Texture", 2D) = "white" {}
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _Line ("Waterline: point and normal", Vector) = (0,0,0,0)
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
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float4 _Line; float _Lift;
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
                clip(dot(i.w - _Line.xy, _Line.zw));
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                c.rgb *= lerp(nightColor(i.w), 1, _Lift);
                return c;
            }
            ENDHLSL
        }
    }
}
