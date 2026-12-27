Shader "Game/MapEdge"
{
    // Sınırın iç yanı: ülke renginin orada ne kadar koyulacağını saydamlığa yazar, rengi MapTint boyar. Üst üste binen parçalar böylece iz bırakmaz.
    Properties
    {
        _Strength ("At the border", Range(0,1)) = .66
        _World ("Widest, map units", Float) = .42
        _Pixels ("Widest, points", Float) = 62
        [IntRange] _Ref ("Stencil", Range(0,255)) = 0
        [HideInInspector] _Wave ("Wave", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ColorMask A
            BlendOp Max
            Blend One One
            ZWrite Off ZTest Always Cull Off
            Stencil { Ref [_Ref] Comp Equal }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local_fragment _ _WAVE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Wave.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Strength; float _World; float _Pixels; float _Ref; float4 _Wave;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float side : TEXCOORD0; float2 w : TEXCOORD1; };
            V vert (float3 p : POSITION, float4 s : TEXCOORD0)
            {
                V o; float3 w = TransformObjectToWorld(p);
                w.xy += s.xy * min(_World, _Pixels * 2 * unity_OrthoParams.y / 900);
                o.side = s.z; o.w = w.xy; o.pos = TransformWorldToHClip(w); return o;
            }
            half4 frag (V i) : SV_Target
            {
            #if _WAVE
                clip(waveEdge(i.w, _Wave) * _Wave.w);
            #endif
                half d = 1 - saturate(abs(i.side));
                return half4(0, 0, 0, _Strength * d * sqrt(d));
            }
            ENDHLSL
        }
    }
}
