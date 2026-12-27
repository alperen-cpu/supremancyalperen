Shader "Game/MapTint"
{
    // Ülke rengini MapEdge'in bıraktığı saydamlık kadar koyar.
    Properties
    {
        _Color ("Country", Color) = (1,1,1,1)
        [IntRange] _Ref ("Stencil", Range(0,255)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend DstAlpha OneMinusDstAlpha, One Zero
            ZWrite Off ZTest Always Cull Off
            Stencil { Ref [_Ref] Comp Equal }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Night.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color; float _Ref;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float2 w : TEXCOORD0; };
            V vert (float3 p : POSITION)
            {
                V o; float3 w = TransformObjectToWorld(p); o.w = w.xy; o.pos = TransformWorldToHClip(w); return o;
            }
            half4 frag (V i) : SV_Target { return half4(_Color.rgb * nightColor(i.w), 1); }
            ENDHLSL
        }
    }
}
