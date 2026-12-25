Shader "Game/Face"
{
    // Haritadaki yuvarlak general resmi: koyu kenar, renkli halka, içinde iki yüz arasında geçiş.
    Properties
    {
        [MainTexture] _MainTex ("Faces", 2D) = "white" {}
        _Ring ("Ring", Color) = (1,1,1,1)
        _Top ("Behind the head", Color) = (1,1,1,1)
        _Bottom ("Behind the shoulders", Color) = (0,0,0,1)
        _From ("Cell of the old face", Vector) = (0,0,1,1)
        _To ("Cell of the new face", Vector) = (0,0,1,1)
        _Blend ("Blend", Range(0,1)) = 1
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
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Ring; float4 _Top; float4 _Bottom; float4 _From; float4 _To; float _Blend;
            CBUFFER_END
            // The radius of the picture is 1; the mesh reaches 1.2 to every side.
            struct V { float4 pos : SV_POSITION; float2 at : TEXCOORD0; };
            V vert (float3 p : POSITION)
            {
                V o; o.pos = TransformObjectToHClip(p); o.at = p.xy; return o;
            }
            float3 face (float2 at, float4 cell, float3 back)
            {
                float2 uv = cell.xy + cell.zw * float2(at.x / 3.15 + .5, 1 - (1.685 - at.y) / 3.78);
                float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                return lerp(back, c.rgb, c.a);
            }
            float4 frag (V i) : SV_Target
            {
                float d = length(i.at), w = fwidth(d);
                float3 back = lerp(_Bottom.rgb, _Top.rgb, saturate(i.at.y * .5 + .5));
                float3 c = lerp(face(i.at, _From, back), face(i.at, _To, back), _Blend);
                c = lerp(c, _Ring.rgb, smoothstep(.96 - w, .96, d));
                c = lerp(c, float3(.005, .006, .007), smoothstep(1.08 - w, 1.08, d));
                return float4(c, 1 - smoothstep(1.17 - w, 1.17, d));
            }
            ENDHLSL
        }
    }
}
