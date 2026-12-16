Shader "WildDrift/URP2D_WindSwaySprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _SwaySpeed ("Breeze Speed", Float) = 1.35
        _SwayAmplitude ("Breeze Bend Amplitude", Float) = 0.09
        _RustleAmplitude ("Canopy Leaf Rustle Amplitude", Float) = 0.022
        _TrunkRigidHeight ("Rigid Trunk Lock Height UV", Range(0.0, 1.0)) = 0.44
        _PhaseOffset ("World Phase Variation", Float) = 1.15
        _ReceiveWeatherCaps ("Receive Snow & Sun Rim Caps", Range(0.0, 1.0)) = 1.0

        [MaterialToggle] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    // =========================================================================
    // SUBSHADER 1: Universal Render Pipeline (URP 2D / UniversalForward)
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
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _SwaySpeed;
                float _SwayAmplitude;
                float _RustleAmplitude;
                float _TrunkRigidHeight;
                float _PhaseOffset;
                float _ReceiveWeatherCaps;
            CBUFFER_END

            float _WildDriftWindStrength;
            float _WildDriftSnowAmount;
            float _WildDriftSunRimIntensity;
            half4 _WildDriftSunRimColor;
            float _WildDriftWetDarken;
            float _WildDriftWaterlineY;

            Varyings vertURP(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                SetUpSpriteInstanceProperties();

                float3 flippedOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                float3 worldPos = TransformObjectToWorld(flippedOS);

                float canopyMask = smoothstep(_TrunkRigidHeight, 0.98, saturate(input.uv.y));
                canopyMask *= canopyMask;

                float globalStrength = max(0.22, _WildDriftWindStrength);
                float worldSeed = unity_ObjectToWorld._m03 * _PhaseOffset + unity_ObjectToWorld._m13 * 0.43;

                float primaryWave = sin(_Time.y * _SwaySpeed + worldSeed + input.uv.y * 1.85);
                float leafRustle  = sin(_Time.y * (_SwaySpeed * 2.45) + worldSeed * 1.9 + input.uv.x * 5.2 + input.uv.y * 4.1);

                worldPos.x += (primaryWave * _SwayAmplitude + leafRustle * _RustleAmplitude) * globalStrength * canopyMask;

                o.positionWS = worldPos;
                o.positionCS = TransformWorldToHClip(worldPos);
                o.uv = input.uv;
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 fragURP(Varyings IN) : SV_Target
            {
                half4 texCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                if (texCol.a <= 0.01h) return half4(0, 0, 0, 0);

                half3 rgb = texCol.rgb * IN.color.rgb;
                half alpha = texCol.a * IN.color.a;
                bool isDarkOutline = ((texCol.r + texCol.g + texCol.b) < 0.42h);

                half wet = saturate((half)_WildDriftWetDarken) * 0.20h;
                rgb *= (1.0h - wet);

                if (_ReceiveWeatherCaps > 0.5)
                {
                    float waterlineY = (_WildDriftWaterlineY == 0.0) ? -2.22 : _WildDriftWaterlineY;
                    if (IN.positionWS.y >= waterlineY && IN.uv.y > 0.12)
                    {
                        float2 texelXY = (_MainTex_TexelSize.x > 0.00001) ? _MainTex_TexelSize.xy : float2(1.0 / 256.0, 1.0 / 256.0);
                        float step2 = texelXY.y * 2.0;
                        float step4 = texelXY.y * 4.0;

                        float aUp2 = (IN.uv.y + step2 > 1.0) ? 0.0 : SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(IN.uv.x, IN.uv.y + step2)).a;
                        float aUp4 = (IN.uv.y + step4 > 1.0) ? 0.0 : SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(IN.uv.x, IN.uv.y + step4)).a;

                        bool up2Air = (aUp2 < 0.25);
                        bool up4Air = (aUp4 < 0.25);

                        half snowAmt = saturate((half)_WildDriftSnowAmount);
                        half sunRim  = saturate((half)_WildDriftSunRimIntensity);

                        if (snowAmt > 0.02h && (up2Air || up4Air))
                        {
                            float2 blockCoord = floor(IN.uv / max(0.0001, texelXY * 2.0));
                            float checker = fmod(abs(blockCoord.x + blockCoord.y), 3.0);
                            if (!isDarkOutline)
                            {
                                half3 snowCrest = half3(0.957h, 0.965h, 1.000h);
                                half3 snowShelf = (checker > 0.5) ? snowCrest : half3(0.812h, 0.902h, 1.000h);
                                rgb = lerp(rgb, up2Air ? snowCrest : snowShelf, snowAmt * (up2Air ? 0.96h : 0.82h));
                            }
                            else if (up2Air)
                            {
                                rgb = lerp(rgb, half3(0.16h, 0.20h, 0.40h), snowAmt * 0.65h);
                            }
                        }
                        else if (sunRim > 0.02h && !isDarkOutline && (up2Air || up4Air))
                        {
                            half3 rimCol = (_WildDriftSunRimColor.a > 0.01h) ? _WildDriftSunRimColor.rgb : half3(1.00h, 0.89h, 0.52h);
                            rgb = lerp(rgb, rimCol, sunRim * (up2Air ? 0.48h : 0.26h));
                        }
                    }
                }
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }

    // =========================================================================
    // SUBSHADER 2: Built-In Render Pipeline (Default SpriteRenderer Pipeline)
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
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 uv       : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _RendererColor;
            half2 _Flip;

            float _SwaySpeed;
            float _SwayAmplitude;
            float _RustleAmplitude;
            float _TrunkRigidHeight;
            float _PhaseOffset;
            float _ReceiveWeatherCaps;

            float _WildDriftWindStrength;
            float _WildDriftSnowAmount;
            float _WildDriftSunRimIntensity;
            half4 _WildDriftSunRimColor;
            float _WildDriftWetDarken;
            float _WildDriftWaterlineY;

            v2f vertBuiltIn(appdata_t IN)
            {
                v2f OUT;
                float4 localPos = IN.vertex;
                localPos.xy *= _Flip.xy;

                float3 worldPos = mul(unity_ObjectToWorld, localPos).xyz;

                // Strict Trunk Lock Mask: 0.000 displacement below _TrunkRigidHeight (anti-pohon joget!)
                float canopyMask = smoothstep(_TrunkRigidHeight, 0.98, saturate(IN.texcoord.y));
                canopyMask *= canopyMask;

                float globalStrength = max(0.22, _WildDriftWindStrength);
                float worldSeed = unity_ObjectToWorld._m03 * _PhaseOffset + unity_ObjectToWorld._m13 * 0.43;

                float primaryWave = sin(_Time.y * _SwaySpeed + worldSeed + IN.texcoord.y * 1.85);
                float leafRustle  = sin(_Time.y * (_SwaySpeed * 2.45) + worldSeed * 1.9 + IN.texcoord.x * 5.2 + IN.texcoord.y * 4.1);

                worldPos.x += (primaryWave * _SwayAmplitude + leafRustle * _RustleAmplitude) * globalStrength * canopyMask;

                OUT.worldPos = worldPos;
                OUT.vertex = mul(UNITY_MATRIX_VP, float4(worldPos, 1.0));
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

                half3 rgb = texCol.rgb * IN.color.rgb;
                half alpha = texCol.a * IN.color.a;

                bool isDarkOutline = ((texCol.r + texCol.g + texCol.b) < 0.42);

                half wet = saturate((half)_WildDriftWetDarken) * 0.20;
                rgb *= (1.0 - wet);

                if (_ReceiveWeatherCaps > 0.5)
                {
                    float waterlineY = (_WildDriftWaterlineY == 0.0) ? -2.22 : _WildDriftWaterlineY;
                    if (IN.worldPos.y >= waterlineY && IN.uv.y > 0.12)
                    {
                        float2 texelXY = (_MainTex_TexelSize.x > 0.00001) ? _MainTex_TexelSize.xy : float2(1.0 / 256.0, 1.0 / 256.0);
                        float step2 = texelXY.y * 2.0;
                        float step4 = texelXY.y * 4.0;

                        float aUp2 = (IN.uv.y + step2 > 1.0) ? 0.0 : tex2D(_MainTex, float2(IN.uv.x, IN.uv.y + step2)).a;
                        float aUp4 = (IN.uv.y + step4 > 1.0) ? 0.0 : tex2D(_MainTex, float2(IN.uv.x, IN.uv.y + step4)).a;

                        bool up2Air = (aUp2 < 0.25);
                        bool up4Air = (aUp4 < 0.25);

                        half snowAmt = saturate((half)_WildDriftSnowAmount);
                        half sunRim  = saturate((half)_WildDriftSunRimIntensity);

                        if (snowAmt > 0.02 && (up2Air || up4Air))
                        {
                            float2 blockCoord = floor(IN.uv / max(0.0001, texelXY * 2.0));
                            float checker = fmod(abs(blockCoord.x + blockCoord.y), 3.0);
                            if (!isDarkOutline)
                            {
                                half3 snowCrest = half3(0.957, 0.965, 1.000);
                                half3 snowShelf = (checker > 0.5) ? snowCrest : half3(0.812, 0.902, 1.000);
                                rgb = lerp(rgb, up2Air ? snowCrest : snowShelf, snowAmt * (up2Air ? 0.96 : 0.82));
                            }
                            else if (up2Air)
                            {
                                rgb = lerp(rgb, half3(0.16, 0.20, 0.40), snowAmt * 0.65);
                            }
                        }
                        else if (sunRim > 0.02 && !isDarkOutline && (up2Air || up4Air))
                        {
                            half3 rimCol = (_WildDriftSunRimColor.a > 0.01) ? _WildDriftSunRimColor.rgb : half3(1.00, 0.89, 0.52);
                            rgb = lerp(rgb, rimCol, sunRim * (up2Air ? 0.48 : 0.26));
                        }
                    }
                }

                return fixed4(rgb, alpha);
            }
            ENDCG
        }
    }
}
