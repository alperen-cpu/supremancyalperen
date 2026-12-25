Shader "Game/MapLine"
{
    Properties
    {
        _Color ("Color", Color) = (0,0,0,1)
        _FadeColor ("Fade color", Color) = (0,0,0,1)
        _World ("Half width, world", Float) = 0
        _Pixels ("Half width, pixels", Float) = 1
        _Fade ("Fade to outer edge", Range(0,1)) = 0
        [HideInInspector] _Wave ("Wave", Vector) = (0,0,0,0)
        [HideInInspector] _Bright ("Not darkened by night", Float) = 0
        [IntRange] _Ref ("Stencil", Range(0,255)) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _Comp ("Stencil test", Float) = 8
        [Enum(UnityEngine.Rendering.BlendOp)] _Op ("Blend op", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            BlendOp [_Op]
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            Stencil { Ref [_Ref] Comp [_Comp] }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local_fragment _ _WAVE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Wave.hlsl"
            #include "Night.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color; float4 _FadeColor; float _World; float _Pixels; float _Fade; float _Ref; float _Comp; float _Op; float4 _Wave; float _Bright;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float side : TEXCOORD0; float2 w : TEXCOORD1; };
            V vert (float3 p : POSITION, float4 s : TEXCOORD0)
            {
                V o; float3 w = TransformObjectToWorld(p);
                float unit = 2 * unity_OrthoParams.y / _ScreenParams.y;
                w.xy += s.xy * max(_World, _Pixels * unit);
                o.side = s.z; o.w = w.xy; o.pos = TransformWorldToHClip(w); return o;
            }
            float4 frag (V i) : SV_Target
            {
            #if _WAVE
                clip(waveEdge(i.w, _Wave) * _Wave.w);
            #endif
                float d = saturate(abs(i.side));
                float4 c = lerp(_Color, _FadeColor, smoothstep(0, 1, d) * _Fade);
                c.rgb *= lerp(nightColor(i.w), 1, _Bright);
                return c;
            }
            ENDHLSL
        }
    }
}
