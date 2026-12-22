Shader "WildDrift/URP2D_PlayerRodSwap"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _RodMaskTex ("Rod Mask Texture", 2D) = "black" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _RodStyleActive ("Rod Style Active", Range(0.0, 1.0)) = 0.0
        _RodShaftDark ("Rod Shaft Dark", Color) = (0.41, 0.20, 0.08, 1)
        _RodShaftLight ("Rod Shaft Light", Color) = (0.73, 0.40, 0.15, 1)
        _RodReelColor ("Rod Reel Accent", Color) = (1.0, 0.71, 0.18, 1)
        _RodTipColor ("Rod Tip Charm", Color) = (0.49, 0.78, 1.0, 1)
        _RodShimmer ("Rod Shimmer Strength", Range(0.0, 1.0)) = 0.0

        [MaterialToggle] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    // =========================================================================
    // SUBSHADER 1: Universal Render Pipeline (URP 2D)
    // =========================================================================
    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        Lighting Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex vertURP
            #pragma fragment fragURP
            #pragma multi_compile_instancing

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4 color       : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_RodMaskTex);
            SAMPLER(sampler_RodMaskTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _RodStyleActive;
                half4 _RodShaftDark;
                half4 _RodShaftLight;
                half4 _RodReelColor;
                half4 _RodTipColor;
                float _RodShimmer;
            CBUFFER_END

            Varyings vertURP(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                SetUpSpriteInstanceProperties();

                float3 flippedOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                float3 worldPos = TransformObjectToWorld(flippedOS);
                o.positionCS = TransformWorldToHClip(worldPos);
                o.uv = input.uv;
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 fragURP(Varyings IN) : SV_Target
            {
                half4 texCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                if (texCol.a <= 0.01h) return half4(0, 0, 0, 0);

                half3 rgb = texCol.rgb;
                if (_RodStyleActive > 0.5)
                {
                    half4 mask = SAMPLE_TEXTURE2D(_RodMaskTex, sampler_RodMaskTex, IN.uv);
                    if (mask.a > 0.5h)
                    {
                        if (mask.b > 0.5h)
                        {
                            // Rod tip charm with gentle magical/metallic pulse
                            half pulse = 1.0h + (half)(_RodShimmer * (0.28 + 0.22 * sin(_Time.y * 5.2)));
                            rgb = saturate(_RodTipColor.rgb * pulse);
                        }
                        else if (mask.g > 0.5h)
                        {
                            // Reel & gold/brass handle trim
                            rgb = _RodReelColor.rgb;
                        }
                        else if (mask.r > 0.1h)
                        {
                            // Shaded rod shaft (preserves dark/mid/light pixel shading from the mask)
                            half shade = saturate((mask.r - 0.41h) / 0.49h);
                            half3 shaft = lerp(_RodShaftDark.rgb, _RodShaftLight.rgb, shade);

                            // Subtle traveling metallic/arcane sheen along the rod shaft for higher tiers & skins
                            if (_RodShimmer > 0.02)
                            {
                                float sweep = sin(_Time.y * 3.8 + IN.uv.x * 46.0 + IN.uv.y * 28.0);
                                half glint = (half)(smoothstep(0.68, 0.99, sweep) * _RodShimmer * 0.48);
                                shaft = saturate(shaft + lerp(_RodTipColor.rgb, half3(1, 1, 1), 0.45h) * glint);
                            }
                            rgb = shaft;
                        }
                    }
                }

                return half4(rgb * IN.color.rgb, texCol.a * IN.color.a);
            }
            ENDHLSL
        }
    }

    // =========================================================================
    // SUBSHADER 2: Built-In Render Pipeline Fallback
    // =========================================================================
    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vertBuiltIn
            #pragma fragment fragBuiltIn
            #pragma target 2.0
            #pragma multi_compile_local _ PIXELSNAP_ON
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color  : COLOR;
                float2 uv     : TEXCOORD0;
            };

            sampler2D _MainTex;
            sampler2D _RodMaskTex;
            fixed4 _Color;
            fixed4 _RendererColor;
            half2 _Flip;

            float _RodStyleActive;
            half4 _RodShaftDark;
            half4 _RodShaftLight;
            half4 _RodReelColor;
            half4 _RodTipColor;
            float _RodShimmer;

            v2f vertBuiltIn(appdata_t IN)
            {
                v2f OUT;
                float4 localPos = IN.vertex;
                localPos.xy *= _Flip.xy;
                OUT.vertex = UnityObjectToClipPos(localPos);
                #ifdef PIXELSNAP_ON
                OUT.vertex = UnityPixelSnap(OUT.vertex);
                #endif
                OUT.uv = IN.texcoord;
                OUT.color = IN.color * _Color * _RendererColor;
                return OUT;
            }

            fixed4 fragBuiltIn(v2f IN) : SV_Target
            {
                half4 texCol = tex2D(_MainTex, IN.uv);
                if (texCol.a <= 0.01) return fixed4(0, 0, 0, 0);

                half3 rgb = texCol.rgb;
                if (_RodStyleActive > 0.5)
                {
                    half4 mask = tex2D(_RodMaskTex, IN.uv);
                    if (mask.a > 0.5)
                    {
                        if (mask.b > 0.5)
                        {
                            half pulse = 1.0 + (half)(_RodShimmer * (0.28 + 0.22 * sin(_Time.y * 5.2)));
                            rgb = saturate(_RodTipColor.rgb * pulse);
                        }
                        else if (mask.g > 0.5)
                        {
                            rgb = _RodReelColor.rgb;
                        }
                        else if (mask.r > 0.1)
                        {
                            half shade = saturate((mask.r - 0.41) / 0.49);
                            half3 shaft = lerp(_RodShaftDark.rgb, _RodShaftLight.rgb, shade);
                            if (_RodShimmer > 0.02)
                            {
                                float sweep = sin(_Time.y * 3.8 + IN.uv.x * 46.0 + IN.uv.y * 28.0);
                                half glint = (half)(smoothstep(0.68, 0.99, sweep) * _RodShimmer * 0.48);
                                shaft = saturate(shaft + lerp(_RodTipColor.rgb, half3(1, 1, 1), 0.45) * glint);
                            }
                            rgb = shaft;
                        }
                    }
                }

                return fixed4(rgb * IN.color.rgb, texCol.a * IN.color.a);
            }
            ENDCG
        }
    }
}
