Shader "Custom/SOR/Sprite3D"
{
    Properties
    {
        // ============================================================
        // SPRITE
        // ============================================================

        [PerRendererData]
        [MainTexture]
        _MainTex("Sprite Texture", 2D) = "white" {}

        [MainColor]
        _Color("Color", Color) = (1,1,1,1)

        // ============================================================
        // LIGHTING
        // ============================================================

        [Toggle]
        _ReceiveShadows("Receive Shadows", Float) = 1

        [Toggle]
        _CastShadows("Cast Shadows", Float) = 1

        _ShadowAlphaClip("Shadow Alpha Clip", Range(0,1)) = 0.01
        _AmbientStrength("Ambient Strength", Range(0,1)) = 0.1
        _SpriteLightBoost("Sprite Light Boost", Range(0,3)) = 0

        // ============================================================
        // SPRITE EDGE LIGHT
        // ============================================================

        _EdgeWidth("Edge Width", Range(0.0005,0.05)) = 0.005
        _EdgeSensitivity("Edge Sensitivity", Range(0,10)) = 2
        _EdgeLightBoost("Edge Light Boost", Range(0,10)) = 3

        // ============================================================
        // 3D DEPTH SORTING
        // ============================================================

        [Header(3D Depth Sorting)]
        _SpriteDepthSortEpsilon("Depth Sort Epsilon", Range(0.0001,0.1)) = 0.005

        // ============================================================
        // BREATHING
        // ============================================================

        [Header(Breathing)]

        [Toggle]
        _BreathingEnabled("Breathing Enabled", Float) = 0

        _BreathingIntensity("Breathing Intensity", Range(0,0.2)) = 0.03
        _BreathingSpeed("Breathing Speed", Range(0,10)) = 2
        _BreathingDirection("Breathing Direction (X, Y, Z)", Vector) = (0, 1, 0, 0)

        // ============================================================
        // DEPTH OCCLUSION ALPHA
        // ============================================================

        _DepthOcclusionAlphaCutoff("Depth Occlusion Alpha Cutoff", Range(0,1)) = 0.9

        // ============================================================
        // PER INSTANCE OUTLINE
        // ============================================================

        [PerRendererData]
        _SpriteOutlineEnabled("Sprite Outline Enabled", Float) = 1

        // ============================================================
        // PER INSTANCE OUTLINE OCCLUSION
        // ============================================================

        [PerRendererData]
        _SpriteOutlineOcclusionEnabled("Sprite Outline Occlusion Enabled", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        // ============================================================
        // FORWARD LIT
        // ============================================================

        Pass
        {
            Name "ForwardLit"

            Tags
            {
                "LightMode" = "UniversalForwardOnly"
            }

            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest LEqual

            Stencil
            {
                Ref 8
                ReadMask 8
                WriteMask 8
                Comp Always
                Pass Replace
                Fail Keep
                ZFail Keep
            }

            HLSLPROGRAM

            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 breathingData : TEXCOORD1; // xyz = sprite pivot, w = random phase
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 color : COLOR;
                float4 shadowCoord : TEXCOORD2;
                float eyeDepth : TEXCOORD3;
            };

            Texture2D<float4> _MainTex;
            SamplerState sampler_MainTex;

            Texture2D<float> _Sprite3DSceneDepthTexture;

            CBUFFER_START(UnityPerMaterial)

                float4 _MainTex_ST;
                half4 _Color;

                half _ReceiveShadows;
                half _CastShadows;
                half _ShadowAlphaClip;
                half _AmbientStrength;

                half _SpriteLightBoost;
                half _EdgeWidth;
                half _EdgeSensitivity;
                half _EdgeLightBoost;

                float _SpriteDepthSortEpsilon;
                float _DepthOcclusionAlphaCutoff;

                float _BreathingEnabled;
                float _BreathingIntensity;
                float _BreathingSpeed;
                float4 _BreathingDirection;

            CBUFFER_END

            // ========================================================
            // BREATHING
            // ========================================================

            float3 ApplyBreathing(float3 positionOS, float4 breathingData)
            {
                if (_BreathingEnabled > 0.5)
                {
                    float breathing = sin(_Time.y * _BreathingSpeed + breathingData.w);
                    float3 breathingScale =
                        1.0 + (breathing * _BreathingIntensity) * _BreathingDirection.xyz;

                    // Each quad scales around its own planting point, not the chunk origin.
                    float3 offset = positionOS - breathingData.xyz;
                    offset *= breathingScale;
                    positionOS = breathingData.xyz + offset;
                }

                return positionOS;
            }


            float2 TransformMainUV(float2 uv)
            {
                return uv * _MainTex_ST.xy + _MainTex_ST.zw;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;

                float3 animatedPositionOS =
                    ApplyBreathing(input.positionOS.xyz, input.breathingData);

                VertexPositionInputs positionInputs =
                    GetVertexPositionInputs(animatedPositionOS);

                float3 positionVS =
                    TransformWorldToView(positionInputs.positionWS);

                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.uv = TransformMainUV(input.uv);
                output.color = input.color * _Color;
                output.shadowCoord = GetShadowCoord(positionInputs);
                output.eyeDepth = max(-positionVS.z, 0.0);

                return output;
            }

            void ApplySprite3DDepthSorting(Varyings input)
            {
                uint textureWidth;
                uint textureHeight;

                _Sprite3DSceneDepthTexture.GetDimensions(
                    textureWidth,
                    textureHeight
                );

                if (textureWidth == 0 || textureHeight == 0)
                    return;

                int2 pixelCoord = int2(input.positionCS.xy);

                pixelCoord.x = clamp(
                    pixelCoord.x,
                    0,
                    (int)textureWidth - 1
                );

                pixelCoord.y = clamp(
                    pixelCoord.y,
                    0,
                    (int)textureHeight - 1
                );

                float nearestEyeDepth =
                    _Sprite3DSceneDepthTexture.Load(
                        int3(pixelCoord, 0)
                    );

                if (nearestEyeDepth > _ProjectionParams.z)
                    return;

                float depthDifference =
                    input.eyeDepth - nearestEyeDepth;

                clip(
                    _SpriteDepthSortEpsilon - depthDifference
                );
            }

            half GetEdgeMask(float2 uv)
            {
                float2 offset = float2(_EdgeWidth, _EdgeWidth);

                float alphaLeft = _MainTex.Sample(
                    sampler_MainTex,
                    uv + float2(-offset.x, 0)
                ).a;

                float alphaRight = _MainTex.Sample(
                    sampler_MainTex,
                    uv + float2(offset.x, 0)
                ).a;

                float alphaUp = _MainTex.Sample(
                    sampler_MainTex,
                    uv + float2(0, offset.y)
                ).a;

                float alphaDown = _MainTex.Sample(
                    sampler_MainTex,
                    uv + float2(0, -offset.y)
                ).a;

                float2 gradient;

                gradient.x = alphaRight - alphaLeft;
                gradient.y = alphaUp - alphaDown;

                return saturate(
                    length(gradient) * _EdgeSensitivity
                );
            }

            half3 EvaluateLight(Light light, float3 normalWS)
            {
                float NdotL = saturate(
                    abs(dot(normalWS, light.direction))
                );

                half shadow = lerp(
                    1.0h,
                    light.shadowAttenuation,
                    _ReceiveShadows
                );

                return
                    light.color *
                    NdotL *
                    light.distanceAttenuation *
                    shadow;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float4 tex = _MainTex.Sample(
                    sampler_MainTex,
                    input.uv
                );

                half4 color = (half4)tex * input.color;

                clip(color.a - 0.001);

                ApplySprite3DDepthSorting(input);

                float3 normalWS = TransformObjectToWorldNormal(
                    float3(0, 0, -1)
                );

                normalWS = normalize(normalWS);

                InputData inputData = (InputData)0;

                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;

                inputData.viewDirectionWS =
                    GetWorldSpaceNormalizeViewDir(input.positionWS);

                inputData.normalizedScreenSpaceUV =
                    GetNormalizedScreenSpaceUV(input.positionCS);

                half3 lighting = 0;

                Light mainLight = GetMainLight(input.shadowCoord);

                lighting += EvaluateLight(mainLight, normalWS);

                #if defined(_ADDITIONAL_LIGHTS)

                    #if USE_CLUSTER_LIGHT_LOOP

                        [loop]
                        for (
                            uint lightIndex = 0;
                            lightIndex < min(
                                uint(URP_FP_DIRECTIONAL_LIGHTS_COUNT),
                                uint(MAX_VISIBLE_LIGHTS)
                            );
                            lightIndex++
                        )
                        {
                            Light light = GetAdditionalLight(
                                lightIndex,
                                inputData.positionWS,
                                half4(1, 1, 1, 1)
                            );

                            lighting += EvaluateLight(light, normalWS);
                        }

                        ClusterIterator clusterIterator = ClusterInit(
                            inputData.normalizedScreenSpaceUV,
                            inputData.positionWS,
                            0
                        );

                        uint clusterLightIndex;

                        [loop]
                        while (
                            ClusterNext(
                                clusterIterator,
                                clusterLightIndex
                            )
                        )
                        {
                            clusterLightIndex +=
                                URP_FP_DIRECTIONAL_LIGHTS_COUNT;

                            Light light = GetAdditionalLight(
                                clusterLightIndex,
                                inputData.positionWS,
                                half4(1, 1, 1, 1)
                            );

                            lighting += EvaluateLight(light, normalWS);
                        }

                    #else

                        uint pixelLightCount = GetAdditionalLightsCount();

                        [loop]
                        for (
                            uint lightIndex = 0;
                            lightIndex < pixelLightCount;
                            lightIndex++
                        )
                        {
                            Light light = GetAdditionalLight(
                                lightIndex,
                                inputData.positionWS,
                                half4(1, 1, 1, 1)
                            );

                            lighting += EvaluateLight(light, normalWS);
                        }

                    #endif

                #endif

                half3 ambient = SampleSH(normalWS);

                lighting += ambient * _AmbientStrength;

                half edgeMask = GetEdgeMask(input.uv);

                half edgeBoost =
                    1.0h + edgeMask * _EdgeLightBoost;

                lighting *= edgeBoost;

                color.rgb *= lighting + _SpriteLightBoost;

                return color;
            }

            ENDHLSL
        }

        // ============================================================
        // SPRITE SCENE DEPTH
        // ============================================================

        Pass
        {
            Name "SpriteSceneDepth"

            Tags
            {
                "LightMode" = "SpriteSceneDepth"
            }

            Cull Off
            ZWrite Off
            ZTest Always

            Blend One One
            BlendOp Min
            ColorMask R

            HLSLPROGRAM

            #pragma target 4.5
            #pragma vertex SpriteSceneDepthVert
            #pragma fragment SpriteSceneDepthFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 breathingData : TEXCOORD1; // xyz = sprite pivot, w = random phase
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float eyeDepth : TEXCOORD1;
            };

            Texture2D<float4> _MainTex;
            SamplerState sampler_MainTex;

            CBUFFER_START(UnityPerMaterial)

                float4 _MainTex_ST;
                half4 _Color;

                half _ReceiveShadows;
                half _CastShadows;
                half _ShadowAlphaClip;
                half _AmbientStrength;

                half _SpriteLightBoost;
                half _EdgeWidth;
                half _EdgeSensitivity;
                half _EdgeLightBoost;

                float _SpriteDepthSortEpsilon;
                float _DepthOcclusionAlphaCutoff;

                float _BreathingEnabled;
                float _BreathingIntensity;
                float _BreathingSpeed;
                float4 _BreathingDirection;

            CBUFFER_END

            float3 ApplyBreathing(float3 positionOS, float4 breathingData)
            {
                if (_BreathingEnabled > 0.5)
                {
                    float breathing = sin(_Time.y * _BreathingSpeed + breathingData.w);
                    float3 breathingScale =
                        1.0 + (breathing * _BreathingIntensity) * _BreathingDirection.xyz;

                    // Each quad scales around its own planting point, not the chunk origin.
                    float3 offset = positionOS - breathingData.xyz;
                    offset *= breathingScale;
                    positionOS = breathingData.xyz + offset;
                }

                return positionOS;
            }


            float2 TransformMainUV(float2 uv)
            {
                return uv * _MainTex_ST.xy + _MainTex_ST.zw;
            }

            Varyings SpriteSceneDepthVert(Attributes input)
            {
                Varyings output;

                float3 animatedPositionOS =
                    ApplyBreathing(input.positionOS.xyz, input.breathingData);

                VertexPositionInputs positionInputs =
                    GetVertexPositionInputs(animatedPositionOS);

                float3 positionVS =
                    TransformWorldToView(positionInputs.positionWS);

                output.positionCS = positionInputs.positionCS;
                output.uv = TransformMainUV(input.uv);
                output.color = input.color * _Color;
                output.eyeDepth = max(-positionVS.z, 0.0);

                return output;
            }

            float4 SpriteSceneDepthFrag(Varyings input) : SV_Target
            {
                float4 tex = _MainTex.Sample(
                    sampler_MainTex,
                    input.uv
                );

                float alpha = tex.a * input.color.a;

                clip(alpha - _DepthOcclusionAlphaCutoff);

                return float4(input.eyeDepth, 0, 0, 1);
            }

            ENDHLSL
        }

        // ============================================================
        // SPRITE OUTLINE DEPTH
        // ============================================================

        Pass
        {
            Name "SpriteOutlineDepth"

            Tags
            {
                "LightMode" = "SpriteOutlineDepth"
            }

            Cull Off
            ZWrite Off
            ZTest Always

            Blend One One
            BlendOp Min
            ColorMask R

            HLSLPROGRAM

            #pragma target 4.5
            #pragma vertex SpriteOutlineDepthVert
            #pragma fragment SpriteOutlineDepthFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 breathingData : TEXCOORD1; // xyz = sprite pivot, w = random phase
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float eyeDepth : TEXCOORD1;
            };

            Texture2D<float4> _MainTex;
            SamplerState sampler_MainTex;

            float _SpriteOutlineEnabled;

            CBUFFER_START(UnityPerMaterial)

                float4 _MainTex_ST;
                half4 _Color;

                half _ReceiveShadows;
                half _CastShadows;
                half _ShadowAlphaClip;
                half _AmbientStrength;

                half _SpriteLightBoost;
                half _EdgeWidth;
                half _EdgeSensitivity;
                half _EdgeLightBoost;

                float _SpriteDepthSortEpsilon;
                float _DepthOcclusionAlphaCutoff;

                float _BreathingEnabled;
                float _BreathingIntensity;
                float _BreathingSpeed;
                float4 _BreathingDirection;

            CBUFFER_END

            float3 ApplyBreathing(float3 positionOS, float4 breathingData)
            {
                if (_BreathingEnabled > 0.5)
                {
                    float breathing = sin(_Time.y * _BreathingSpeed + breathingData.w);
                    float3 breathingScale =
                        1.0 + (breathing * _BreathingIntensity) * _BreathingDirection.xyz;

                    // Each quad scales around its own planting point, not the chunk origin.
                    float3 offset = positionOS - breathingData.xyz;
                    offset *= breathingScale;
                    positionOS = breathingData.xyz + offset;
                }

                return positionOS;
            }


            float2 TransformMainUV(float2 uv)
            {
                return uv * _MainTex_ST.xy + _MainTex_ST.zw;
            }

            Varyings SpriteOutlineDepthVert(Attributes input)
            {
                Varyings output;

                float3 animatedPositionOS =
                    ApplyBreathing(input.positionOS.xyz, input.breathingData);

                VertexPositionInputs positionInputs =
                    GetVertexPositionInputs(animatedPositionOS);

                float3 positionVS =
                    TransformWorldToView(positionInputs.positionWS);

                output.positionCS = positionInputs.positionCS;
                output.uv = TransformMainUV(input.uv);
                output.color = input.color * _Color;
                output.eyeDepth = max(-positionVS.z, 0.0);

                return output;
            }

            float4 SpriteOutlineDepthFrag(Varyings input) : SV_Target
            {
                clip(_SpriteOutlineEnabled - 0.5);

                float4 tex = _MainTex.Sample(
                    sampler_MainTex,
                    input.uv
                );

                float alpha = tex.a * input.color.a;

                clip(alpha - 0.001);

                float farPlane = max(_ProjectionParams.z, 0.001);

                float depth01 = saturate(
                    input.eyeDepth / farPlane
                );

                return float4(depth01, 0, 0, 1);
            }

            ENDHLSL
        }

        // ============================================================
        // SPRITE OUTLINE OCCLUDER DEPTH
        // ============================================================
        //
        // Ce pass est indépendant de SpriteOutlineDepth.
        //
        // Il ne génère aucun outline.
        //
        // Il écrit la profondeur linéaire des sprites autorisés
        // à masquer les outlines qui se trouvent derrière eux.
        //
        // _SpriteOutlineOcclusionEnabled :
        // 0 = n'occulte pas les outlines
        // 1 = occulte les outlines derrière lui
        //
        // La profondeur prend en compte le breathing.
        // ============================================================

        Pass
        {
            Name "SpriteOutlineOccluderDepth"

            Tags
            {
                "LightMode" = "SpriteOutlineOccluderDepth"
            }

            Cull Off
            ZWrite Off
            ZTest Always

            Blend One One
            BlendOp Min
            ColorMask R

            HLSLPROGRAM

            #pragma target 4.5
            #pragma vertex SpriteOutlineOccluderDepthVert
            #pragma fragment SpriteOutlineOccluderDepthFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 breathingData : TEXCOORD1; // xyz = sprite pivot, w = random phase
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float eyeDepth : TEXCOORD1;
            };

            Texture2D<float4> _MainTex;
            SamplerState sampler_MainTex;

            float _SpriteOutlineOcclusionEnabled;

            CBUFFER_START(UnityPerMaterial)

                float4 _MainTex_ST;
                half4 _Color;

                half _ReceiveShadows;
                half _CastShadows;
                half _ShadowAlphaClip;
                half _AmbientStrength;

                half _SpriteLightBoost;
                half _EdgeWidth;
                half _EdgeSensitivity;
                half _EdgeLightBoost;

                float _SpriteDepthSortEpsilon;
                float _DepthOcclusionAlphaCutoff;

                float _BreathingEnabled;
                float _BreathingIntensity;
                float _BreathingSpeed;
                float4 _BreathingDirection;

            CBUFFER_END

            float3 ApplyBreathing(float3 positionOS, float4 breathingData)
            {
                if (_BreathingEnabled > 0.5)
                {
                    float breathing = sin(_Time.y * _BreathingSpeed + breathingData.w);
                    float3 breathingScale =
                        1.0 + (breathing * _BreathingIntensity) * _BreathingDirection.xyz;

                    // Each quad scales around its own planting point, not the chunk origin.
                    float3 offset = positionOS - breathingData.xyz;
                    offset *= breathingScale;
                    positionOS = breathingData.xyz + offset;
                }

                return positionOS;
            }


            float2 TransformMainUV(float2 uv)
            {
                return uv * _MainTex_ST.xy + _MainTex_ST.zw;
            }

            Varyings SpriteOutlineOccluderDepthVert(Attributes input)
            {
                Varyings output;

                float3 animatedPositionOS =
                    ApplyBreathing(input.positionOS.xyz, input.breathingData);

                VertexPositionInputs positionInputs =
                    GetVertexPositionInputs(animatedPositionOS);

                float3 positionVS =
                    TransformWorldToView(positionInputs.positionWS);

                output.positionCS = positionInputs.positionCS;
                output.uv = TransformMainUV(input.uv);
                output.color = input.color * _Color;
                output.eyeDepth = max(-positionVS.z, 0.0);

                return output;
            }

            float4 SpriteOutlineOccluderDepthFrag(Varyings input) : SV_Target
            {
                clip(_SpriteOutlineOcclusionEnabled - 0.5);

                float4 tex = _MainTex.Sample(
                    sampler_MainTex,
                    input.uv
                );

                float alpha = tex.a * input.color.a;

                clip(alpha - _DepthOcclusionAlphaCutoff);

                return float4(input.eyeDepth, 0, 0, 1);
            }

            ENDHLSL
        }


        // ============================================================
        // OBJECT-SPACE OUTLINE SURFACE DATA
        // ============================================================

        Pass
        {
            Name "OutlineSurfaceData"
            Tags { "LightMode" = "OutlineSurfaceData" }

            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex SurfaceDataVert
            #pragma fragment SurfaceDataFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 breathingData : TEXCOORD1; // xyz = sprite pivot, w = random phase
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half4 color : COLOR;
                float eyeDepth : TEXCOORD4;
            };

            Texture2D<float4> _MainTex;
            SamplerState sampler_MainTex;

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _DepthOcclusionAlphaCutoff;
                float _BreathingEnabled;
                float _BreathingIntensity;
                float _BreathingSpeed;
                float4 _BreathingDirection;
            CBUFFER_END

            float3 ApplyBreathing(float3 positionOS, float4 breathingData)
            {
                if (_BreathingEnabled > 0.5)
                {
                    float breathing = sin(_Time.y * _BreathingSpeed + breathingData.w);
                    float3 breathingScale =
                        1.0 + (breathing * _BreathingIntensity) * _BreathingDirection.xyz;

                    // Each quad scales around its own planting point, not the chunk origin.
                    float3 offset = positionOS - breathingData.xyz;
                    offset *= breathingScale;
                    positionOS = breathingData.xyz + offset;
                }

                return positionOS;
            }

            struct SurfaceTargets
            {
                float4 localPosition : SV_Target0;
                float4 localNormal : SV_Target1;
                float4 worldNormal : SV_Target2;
            };

            Varyings SurfaceDataVert(Attributes input)
            {
                Varyings output;
                float3 animatedPositionOS = ApplyBreathing(input.positionOS.xyz, input.breathingData);
                VertexPositionInputs positionInputs =
                    GetVertexPositionInputs(animatedPositionOS);

                output.positionCS = positionInputs.positionCS;
                output.eyeDepth = max(-TransformWorldToView(positionInputs.positionWS).z, 0.0001);
                // Keep the material pattern fixed to the original mesh coordinates.
                output.positionOS = input.positionOS.xyz;
                output.normalOS = float3(0, 0, -1);
                output.normalWS = TransformObjectToWorldNormal(float3(0, 0, -1));
                output.uv = input.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                output.color = input.color * _Color;
                return output;
            }

            SurfaceTargets SurfaceDataFrag(Varyings input)
            {
                float alpha = _MainTex.Sample(sampler_MainTex, input.uv).a * input.color.a;
                clip(alpha - 0.001);

                SurfaceTargets output;
                output.localPosition = float4(input.positionOS, input.eyeDepth);
                output.localNormal = float4(normalize(input.normalOS), 1);
                output.worldNormal = float4(normalize(input.normalWS), 1);
                return output;
            }
            ENDHLSL
        }

        // ============================================================
        // DEPTH NORMALS
        // ============================================================

        Pass
        {
            Name "DepthNormals"

            Tags
            {
                "LightMode" = "DepthNormalsOnly"
            }

            Cull Off
            ZWrite On

            HLSLPROGRAM

            #pragma target 4.5
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 breathingData : TEXCOORD1; // xyz = sprite pivot, w = random phase
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Texture2D<float4> _MainTex;
            SamplerState sampler_MainTex;

            CBUFFER_START(UnityPerMaterial)

                float4 _MainTex_ST;
                half4 _Color;

                half _ReceiveShadows;
                half _CastShadows;
                half _ShadowAlphaClip;
                half _AmbientStrength;

                half _SpriteLightBoost;
                half _EdgeWidth;
                half _EdgeSensitivity;
                half _EdgeLightBoost;

                float _SpriteDepthSortEpsilon;
                float _DepthOcclusionAlphaCutoff;

                float _BreathingEnabled;
                float _BreathingIntensity;
                float _BreathingSpeed;
                float4 _BreathingDirection;

            CBUFFER_END

            float3 ApplyBreathing(float3 positionOS, float4 breathingData)
            {
                if (_BreathingEnabled > 0.5)
                {
                    float breathing = sin(_Time.y * _BreathingSpeed + breathingData.w);
                    float3 breathingScale =
                        1.0 + (breathing * _BreathingIntensity) * _BreathingDirection.xyz;

                    // Each quad scales around its own planting point, not the chunk origin.
                    float3 offset = positionOS - breathingData.xyz;
                    offset *= breathingScale;
                    positionOS = breathingData.xyz + offset;
                }

                return positionOS;
            }


            float2 TransformMainUV(float2 uv)
            {
                return uv * _MainTex_ST.xy + _MainTex_ST.zw;
            }

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output;

                float3 animatedPositionOS =
                    ApplyBreathing(input.positionOS.xyz, input.breathingData);

                output.positionCS = TransformObjectToHClip(
                    animatedPositionOS
                );

                output.uv = TransformMainUV(input.uv);

                return output;
            }

            half4 DepthNormalsFrag(Varyings input) : SV_Target
            {
                float alpha = _MainTex.Sample(
                    sampler_MainTex,
                    input.uv
                ).a;

                clip(alpha - _DepthOcclusionAlphaCutoff);

                float3 normalWS = TransformObjectToWorldNormal(
                    float3(0, 0, -1)
                );

                normalWS = normalize(normalWS);

                return half4(normalWS * 0.5h + 0.5h, 0);
            }

            ENDHLSL
        }

        // ============================================================
        // SHADOW CASTER
        // ============================================================

        
        // ============================================================
        // SHADOW CASTER
        // ============================================================
        
        Pass
        {
            Name "ShadowCaster"
        
            Tags
            {
                "LightMode" = "ShadowCaster"
            }
        
            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0
        
            HLSLPROGRAM
        
            #pragma target 4.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
        
            // Support des ombres directionnelles et ponctuelles.
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
        
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        
            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 breathingData : TEXCOORD1; // xyz = sprite pivot, w = random phase
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };
        
        
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
        
            Texture2D<float4> _MainTex;
            SamplerState sampler_MainTex;
        
            CBUFFER_START(UnityPerMaterial)
        
                float4 _MainTex_ST;
                half4 _Color;
        
                half _ReceiveShadows;
                half _CastShadows;
                half _ShadowAlphaClip;
                half _AmbientStrength;
        
                half _SpriteLightBoost;
                half _EdgeWidth;
                half _EdgeSensitivity;
                half _EdgeLightBoost;
        
                float _SpriteDepthSortEpsilon;
                float _DepthOcclusionAlphaCutoff;
        
                float _BreathingEnabled;
                float _BreathingIntensity;
                float _BreathingSpeed;
                float4 _BreathingDirection;
            
                float3 _LightDirection;
                float3 _LightPosition;
        
            CBUFFER_END
        
            // ========================================================
            // BREATHING
            // ========================================================
        
            float3 ApplyBreathing(float3 positionOS, float4 breathingData)
            {
                if (_BreathingEnabled > 0.5)
                {
                    float breathing = sin(_Time.y * _BreathingSpeed + breathingData.w);
                    float3 breathingScale =
                        1.0 + (breathing * _BreathingIntensity) * _BreathingDirection.xyz;

                    // Each quad scales around its own planting point, not the chunk origin.
                    float3 offset = positionOS - breathingData.xyz;
                    offset *= breathingScale;
                    positionOS = breathingData.xyz + offset;
                }

                return positionOS;
            }
        
        
            float2 TransformMainUV(float2 uv)
            {
                return uv * _MainTex_ST.xy + _MainTex_ST.zw;
            }
        
            // ========================================================
            // VERTEX
            // ========================================================
        
            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
        
                float3 positionOS =
                    ApplyBreathing(input.positionOS.xyz, input.breathingData);
        
                float3 positionWS =
                    TransformObjectToWorld(positionOS);
        
                float3 normalWS =
                    TransformObjectToWorldNormal(input.normalOS);
        
                float3 lightDirectionWS;
        
                // Point Light / Spot Light
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
        
                    lightDirectionWS =
                        normalize(_LightPosition - positionWS);
        
                // Directional Light
                #else
        
                    lightDirectionWS = _LightDirection;
        
                #endif
        
                // Apply shadow bias.
                float4 positionCS = TransformWorldToHClip(
                    ApplyShadowBias(
                        positionWS,
                        normalWS,
                        lightDirectionWS
                    )
                );
        
                // Near plane clipping.
                #if UNITY_REVERSED_Z
        
                    positionCS.z = min(
                        positionCS.z,
                        positionCS.w * UNITY_NEAR_CLIP_VALUE
                    );
        
                #else
        
                    positionCS.z = max(
                        positionCS.z,
                        positionCS.w * UNITY_NEAR_CLIP_VALUE
                    );
        
                #endif
        
                output.positionCS = positionCS;
                output.uv = TransformMainUV(input.uv);
        
                return output;
            }
        
            // ========================================================
            // FRAGMENT
            // ========================================================
        
            half4 ShadowFrag(Varyings input) : SV_Target
            {
                // Shadow casting toggle.
                clip(_CastShadows - 0.5h);
        
                float alpha = _MainTex.Sample(
                    sampler_MainTex,
                    input.uv
                ).a;
        
                // Preserve sprite transparency.
                clip(alpha - _ShadowAlphaClip);
        
                return 0;
            }
        
            ENDHLSL
        }


        // ============================================================
        // DEPTH ONLY
        // ============================================================

        Pass
        {
            Name "DepthOnly"

            Tags
            {
                "LightMode" = "DepthOnly"
            }

            Cull Off
            ZWrite On
            ColorMask 0

            HLSLPROGRAM

            #pragma target 4.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 breathingData : TEXCOORD1; // xyz = sprite pivot, w = random phase
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Texture2D<float4> _MainTex;
            SamplerState sampler_MainTex;

            CBUFFER_START(UnityPerMaterial)

                float4 _MainTex_ST;
                half4 _Color;

                half _ReceiveShadows;
                half _CastShadows;
                half _ShadowAlphaClip;
                half _AmbientStrength;

                half _SpriteLightBoost;
                half _EdgeWidth;
                half _EdgeSensitivity;
                half _EdgeLightBoost;

                float _SpriteDepthSortEpsilon;
                float _DepthOcclusionAlphaCutoff;

                float _BreathingEnabled;
                float _BreathingIntensity;
                float _BreathingSpeed;
                float4 _BreathingDirection;

            CBUFFER_END

            float3 ApplyBreathing(float3 positionOS, float4 breathingData)
            {
                if (_BreathingEnabled > 0.5)
                {
                    float breathing = sin(_Time.y * _BreathingSpeed + breathingData.w);
                    float3 breathingScale =
                        1.0 + (breathing * _BreathingIntensity) * _BreathingDirection.xyz;

                    // Each quad scales around its own planting point, not the chunk origin.
                    float3 offset = positionOS - breathingData.xyz;
                    offset *= breathingScale;
                    positionOS = breathingData.xyz + offset;
                }

                return positionOS;
            }


            float2 TransformMainUV(float2 uv)
            {
                return uv * _MainTex_ST.xy + _MainTex_ST.zw;
            }

            Varyings DepthVert(Attributes input)
            {
                Varyings output;

                float3 animatedPositionOS =
                    ApplyBreathing(input.positionOS.xyz, input.breathingData);

                output.positionCS = TransformObjectToHClip(
                    animatedPositionOS
                );

                output.uv = TransformMainUV(input.uv);

                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target
            {
                float alpha = _MainTex.Sample(
                    sampler_MainTex,
                    input.uv
                ).a;

                clip(alpha - _DepthOcclusionAlphaCutoff);

                return 0;
            }

            ENDHLSL
        }
    }

    CustomEditor "SynthOfRage.Editor.SORShaderGUI"

    FallBack Off
}