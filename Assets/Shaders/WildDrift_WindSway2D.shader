Shader "WildDrift/URP2D_WindSwaySprite"
{
    Properties
    {
        [MainTexture] _MainTex ("Sprite Texture", 2D) = "white" {}
        [MainColor] _Color ("Tint", Color) = (1,1,1,1)
        _SwaySpeed ("Breeze Speed", Float) = 1.6
        _SwayAmplitude ("Breeze Bend Amplitude", Float) = 0.08
        _PhaseOffset ("World Phase Variation", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _SwaySpeed;
                float _SwayAmplitude;
                float _PhaseOffset;
            CBUFFER_END

            float _WildDriftWindStrength;

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 pos = IN.positionOS.xyz;

                // Roots pinned at uv.y == 0; upper canopy bends cleanly without sliding trunk base
                float heightMask = saturate(IN.uv.y);
                heightMask *= heightMask;

                float globalStrength = max(0.25, _WildDriftWindStrength);
                float worldSeed = unity_ObjectToWorld._m03 * _PhaseOffset;
                float wave = sin(_Time.y * _SwaySpeed + worldSeed + IN.uv.y * 2.1);

                pos.x += wave * _SwayAmplitude * globalStrength * heightMask;

                OUT.positionHCS = TransformObjectToHClip(pos);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color * _Color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 texCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                return texCol * IN.color;
            }
            ENDHLSL
        }
    }
}
