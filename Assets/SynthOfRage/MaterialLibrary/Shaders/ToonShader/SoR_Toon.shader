
Shader "Custom/SOR/Toon"
{
    Properties
    {
        [Header(Base)]
        _BaseMap("Base Color Texture", 2D) = "white" {}
        _BaseColor("Base Color Tint", Color) = (1,1,1,1)

        [Header(Normal Map)]
        [Normal] _NormalMap("Normal Map", 2D) = "bump" {}
        _NormalStrength("Normal Strength", Range(0,2)) = 1

        [Header(Emission ID Map)]
        _EmissionIDMap("Emission ID Map (sRGB OFF)", 2D) = "black" {}
        [HDR] _EmissionColor1("Emission ID 1 - #000000", Color) = (0,0,0,1)
        [HDR] _EmissionColor2("Emission ID 2 - #404040", Color) = (0,0,0,1)
        [HDR] _EmissionColor3("Emission ID 3 - #808080", Color) = (0,0,0,1)
        [HDR] _EmissionColor4("Emission ID 4 - #BFBFBF", Color) = (0,0,0,1)
        [HDR] _EmissionColor5("Emission ID 5 - #FFFFFF", Color) = (0,0,0,1)
        _EmissionStrength("Emission Strength", Range(0,10)) = 1

        [Header(Toon Lighting)]
        _LightBands("Light Bands", Range(2,32)) = 4
        _LightBias("Light Bias", Range(-0.5,0.5)) = 0
        _ShadowColor("Shadow Tint", Color) = (0.18,0.18,0.24,1)
        _DirectLightStrength("Direct Light Strength", Range(0,3)) = 1
        _AdditionalLightStrength("Additional Light Strength", Range(0,3)) = 1
        _AmbientStrength("Ambient / Probe Strength", Range(0,2)) = 0.25
        _ReceiveShadowStrength("Receive Shadow Strength", Range(0,1)) = 1

        [Toggle(_TOON_BAND_AA)]
        _UseBandAA("Anti-Aliased Toon Bands", Float) = 0

        [Header(Toon Step Pattern)]
        [Toggle(_TOON_STEP_PATTERN)]
        _UseStepPattern("Enable Step Pattern", Float) = 1
        _StepPattern("Step Pattern", 2D) = "gray" {}
        _StepPatternWorldScale("Pattern World Scale", Range(0.01,20)) = 1
        _StepPatternWorldOffset("Pattern World Offset", Vector) = (0,0,0,0)
        _StepPatternStrength("Light Steps Distortion", Range(0,0.5)) = 0.08
        _RimPatternStrength("Rim Distortion", Range(0,0.5)) = 0.08
        _StepPatternContrast("Pattern Contrast", Range(0.1,8)) = 1
        _StepPatternProjectionBlend("Triplanar Sharpness", Range(1,16)) = 4
        [Toggle] _StepPatternInvert("Invert Pattern", Float) = 0

        [Header(Halftone)]
        _HalftoneStrength("Halftone Strength", Range(0,1)) = 0.8
        _HalftoneColor("Halftone Color", Color) = (0.03,0.03,0.04,1)
        _HalftoneSize("Dot Cell Size (pixels)", Range(2,64)) = 10
        _HalftoneLevels("Halftone Levels", Range(2,8)) = 4
        _HalftoneMinRadius("Min Dot Radius", Range(0,0.7)) = 0.04
        _HalftoneMaxRadius("Max Dot Radius", Range(0,0.7)) = 0.46
        _HalftoneAngle("Halftone Angle", Range(0,180)) = 45

        [Header(Halftone Anchoring)]
        [Toggle(_HALFTONE_WORLD_SPACE)]
        _HalftoneWorldSpace("Lock Dots To World", Float) = 0
        _HalftoneWorldScale("World Dot Density", Range(0.05,20)) = 2
        _HalftoneWorldOffset("World Dot Offset", Vector) = (0,0,0,0)
        _HalftoneWorldProjectionBlend("World Projection Sharpness", Range(1,16)) = 6

        [Header(Posterization)]
        _PosterizeSteps("Final Color Steps", Range(2,32)) = 8
        _PosterizeStrength("Posterize Strength", Range(0,1)) = 1

        [Header(Toon Specular)]
        _SpecularColor("Specular Color", Color) = (1,1,1,1)
        _SpecularStrength("Specular Strength", Range(0,2)) = 0.2
        _SpecularPower("Specular Power", Range(1,256)) = 64
        _SpecularThreshold("Specular Threshold", Range(0,1)) = 0.6

        [Header(Rim)]
        _RimColor("Rim Color", Color) = (1,1,1,1)
        _RimStrength("Rim Strength", Range(0,2)) = 0.1
        _RimPower("Rim Power", Range(0.1,16)) = 4
        _RimThreshold("Rim Threshold", Range(0,1)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE

        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        TEXTURE2D(_NormalMap);
        SAMPLER(sampler_NormalMap);

        TEXTURE2D(_EmissionIDMap);
        SAMPLER(sampler_EmissionIDMap);

        TEXTURE2D(_StepPattern);
        SAMPLER(sampler_StepPattern);

        CBUFFER_START(UnityPerMaterial)

        float4 _BaseMap_ST;
        float4 _BaseColor;

        float4 _NormalMap_ST;
        float _NormalStrength;

        float4 _EmissionIDMap_ST;

        float4 _EmissionColor1;
        float4 _EmissionColor2;
        float4 _EmissionColor3;
        float4 _EmissionColor4;
        float4 _EmissionColor5;
        float _EmissionStrength;

        float4 _ShadowColor;

        float _LightBands;
        float _LightBias;
        float _DirectLightStrength;
        float _AdditionalLightStrength;
        float _AmbientStrength;
        float _ReceiveShadowStrength;

        float4 _StepPatternWorldOffset;
        float _StepPatternWorldScale;
        float _StepPatternStrength;
        float _RimPatternStrength;
        float _StepPatternContrast;
        float _StepPatternProjectionBlend;
        float _StepPatternInvert;

        float4 _HalftoneColor;
        float4 _HalftoneWorldOffset;

        float _HalftoneStrength;
        float _HalftoneSize;
        float _HalftoneLevels;
        float _HalftoneMinRadius;
        float _HalftoneMaxRadius;
        float _HalftoneAngle;
        float _HalftoneWorldScale;
        float _HalftoneWorldProjectionBlend;

        float _PosterizeSteps;
        float _PosterizeStrength;

        float4 _SpecularColor;
        float _SpecularStrength;
        float _SpecularPower;
        float _SpecularThreshold;

        float4 _RimColor;
        float _RimStrength;
        float _RimPower;
        float _RimThreshold;

        CBUFFER_END

        // ============================================================
        // GENERAL UTILITIES
        // ============================================================

        float Quantize01(float value, float levels)
        {
            levels = max(2.0, round(levels));
            value = saturate(value);

            return floor(value * (levels - 1.0) + 0.5)
                / (levels - 1.0);
        }

        float Quantize01AA(float value, float levels)
        {
            levels = max(2.0, round(levels));

            float scaled = saturate(value) * (levels - 1.0);
            float lower = floor(scaled);
            float fraction = frac(scaled);
            float aa = max(fwidth(scaled), 0.0001);

            float blend = smoothstep(
                0.5 - aa,
                0.5 + aa,
                fraction
            );

            float result = lerp(lower, lower + 1.0, blend);

            return saturate(result / (levels - 1.0));
        }

        float GetToonValue(float value, float levels)
        {
            #if defined(_TOON_BAND_AA)
                return Quantize01AA(value, levels);
            #else
                return Quantize01(value, levels);
            #endif
        }

        float3 PosterizeColor(float3 color, float steps)
        {
            steps = max(2.0, round(steps));

            return round(saturate(color) * (steps - 1.0))
                / (steps - 1.0);
        }

        float2 Rotate2D(float2 p, float angleRad)
        {
            float s = sin(angleRad);
            float c = cos(angleRad);

            return float2(
                c * p.x - s * p.y,
                s * p.x + c * p.y
            );
        }

        // ============================================================
        // EMISSION ID
        // ============================================================

        half3 GetEmissionColor(float2 uv)
        {
            half grayscale = SAMPLE_TEXTURE2D(
                _EmissionIDMap,
                sampler_EmissionIDMap,
                uv
            ).r;

            half emissionID = floor(
                saturate(grayscale) * 4.0h + 0.5h
            );

            half3 emissionColor = _EmissionColor5.rgb;

            if (emissionID < 0.5h)
                emissionColor = _EmissionColor1.rgb;
            else if (emissionID < 1.5h)
                emissionColor = _EmissionColor2.rgb;
            else if (emissionID < 2.5h)
                emissionColor = _EmissionColor3.rgb;
            else if (emissionID < 3.5h)
                emissionColor = _EmissionColor4.rgb;

            return emissionColor * _EmissionStrength;
        }

        // ============================================================
        // HALFTONE
        // ============================================================

        half HalftoneDotMask(float2 patternPosition, half darkness)
        {
            if (_HalftoneStrength <= 0.0001 || darkness <= 0.0001h)
                return 0.0h;

            darkness = GetToonValue(darkness, _HalftoneLevels);

            float2 cell = frac(patternPosition) - 0.5;
            float distToCenter = length(cell);

            float radius = lerp(
                _HalftoneMinRadius,
                _HalftoneMaxRadius,
                darkness
            );

            float aa = max(fwidth(distToCenter), 0.0001);

            return 1.0h - smoothstep(
                radius - aa,
                radius + aa,
                distToCenter
            );
        }

        half HalftoneMaskScreen(float2 pixelPosition, half darkness)
        {
            float2 p = Rotate2D(
                pixelPosition,
                radians(_HalftoneAngle)
            );

            p /= max(_HalftoneSize, 1.0);

            return HalftoneDotMask(p, darkness)
                * _HalftoneStrength;
        }

        half HalftoneMaskWorld(
            float3 positionWS,
            half3 geometricNormalWS,
            half darkness
        )
        {
            if (_HalftoneStrength <= 0.0001)
                return 0.0h;

            float3 p =
                (positionWS + _HalftoneWorldOffset.xyz)
                * max(_HalftoneWorldScale, 0.0001);

            float angle = radians(_HalftoneAngle);

            float3 weights = abs(geometricNormalWS);

            weights = pow(
                max(weights, 0.0001),
                max(_HalftoneWorldProjectionBlend, 1.0)
            );

            weights /= max(
                weights.x + weights.y + weights.z,
                0.0001
            );

            float maskX = HalftoneDotMask(
                Rotate2D(p.zy, angle), darkness
            );

            float maskY = HalftoneDotMask(
                Rotate2D(p.xz, angle), darkness
            );

            float maskZ = HalftoneDotMask(
                Rotate2D(p.xy, angle), darkness
            );

            return (
                maskX * weights.x +
                maskY * weights.y +
                maskZ * weights.z
            ) * _HalftoneStrength;
        }

        half HalftoneMask(
            float2 pixelPosition,
            float3 positionWS,
            half3 geometricNormalWS,
            half darkness
        )
        {
            #if defined(_HALFTONE_WORLD_SPACE)

                return HalftoneMaskWorld(
                    positionWS,
                    geometricNormalWS,
                    darkness
                );

            #else

                return HalftoneMaskScreen(
                    pixelPosition,
                    darkness
                );

            #endif
        }

        // ============================================================
        // TOON STEP PATTERN
        // ============================================================

        half GetStepPatternSigned(
            float3 positionWS,
            half3 geometricNormalWS
        )
        {
            #if defined(_TOON_STEP_PATTERN)

                float3 patternPosition =
                    (positionWS + _StepPatternWorldOffset.xyz)
                    * _StepPatternWorldScale;

                float3 weights = abs(geometricNormalWS);

                weights = pow(
                    max(weights, 0.0001),
                    max(_StepPatternProjectionBlend, 1.0)
                );

                weights /= max(
                    weights.x + weights.y + weights.z,
                    0.0001
                );

                half maskX = SAMPLE_TEXTURE2D(
                    _StepPattern,
                    sampler_StepPattern,
                    frac(patternPosition.zy)
                ).r;

                half maskY = SAMPLE_TEXTURE2D(
                    _StepPattern,
                    sampler_StepPattern,
                    frac(patternPosition.xz)
                ).r;

                half maskZ = SAMPLE_TEXTURE2D(
                    _StepPattern,
                    sampler_StepPattern,
                    frac(patternPosition.xy)
                ).r;

                half pattern =
                    maskX * weights.x +
                    maskY * weights.y +
                    maskZ * weights.z;

                pattern = saturate(
                    (pattern - 0.5h) * _StepPatternContrast + 0.5h
                );

                pattern = lerp(
                    pattern,
                    1.0h - pattern,
                    saturate(_StepPatternInvert)
                );

                return pattern * 2.0h - 1.0h;

            #else

                return 0.0h;

            #endif
        }

        // ============================================================
        // NORMAL MAPPING
        // ============================================================

        half3 BuildNormalWS(
            half3 baseNormalWS,
            half3 tangentWS,
            half tangentSign,
            float2 uvNormal
        )
        {
            half3 n = normalize(baseNormalWS);
            half3 t = normalize(tangentWS);
            half3 b = tangentSign * cross(n, t);

            half4 normalSample = SAMPLE_TEXTURE2D(
                _NormalMap,
                sampler_NormalMap,
                uvNormal
            );

            half3 normalTS = UnpackNormalScale(
                normalSample,
                _NormalStrength
            );

            half3x3 tangentToWorld = half3x3(t, b, n);

            return NormalizeNormalPerPixel(
                TransformTangentToWorld(
                    normalTS,
                    tangentToWorld
                )
            );
        }

        // ============================================================
        // SHARED TOON LIGHT BAND
        // ============================================================

        half EvaluateToonBand(
            half3 normalWS,
            Light light,
            half signedPattern
        )
        {
            half ndotl = saturate(
                dot(normalize(normalWS), normalize(light.direction))
            );

            half lightValue = ndotl + _LightBias;

            #if defined(_TOON_STEP_PATTERN)
                lightValue += signedPattern * _StepPatternStrength;
            #endif

            // Important:
            // Toon band is calculated BEFORE physical attenuation.
            // This prevents spot falloff from collapsing the toon bands.

            return GetToonValue(
                saturate(lightValue),
                _LightBands
            );
        }

        // ============================================================
        // ADDITIONAL LIGHT EVALUATION
        // ============================================================

        half3 EvaluateToonAdditionalLight(
            half3 normalWS,
            Light light,
            half signedPattern
        )
        {
            half toonBand = EvaluateToonBand(
                normalWS,
                light,
                signedPattern
            );

            // Contains point distance and spotlight cone attenuation.
            half distanceAttenuation = saturate(
                light.distanceAttenuation
            );

            // Realtime shadow attenuation.
            half shadowAttenuation = lerp(
                1.0h,
                saturate(light.shadowAttenuation),
                _ReceiveShadowStrength
            );

            half finalAttenuation =
                distanceAttenuation * shadowAttenuation;

            return light.color
                * toonBand
                * finalAttenuation
                * _AdditionalLightStrength;
        }

        ENDHLSL

        // ============================================================
        // FORWARD ONLY PASS
        // Compatible with Deferred+ / Forward+ / Forward
        // ============================================================

        Pass
        {
            Name "ToonForwardOnly"

            Tags
            {
                "LightMode" = "UniversalForwardOnly"
            }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM

            #pragma target 4.5

            #pragma vertex ToonVert
            #pragma fragment ToonFrag

            #pragma multi_compile_fog

            #pragma shader_feature_local_fragment _ _TOON_STEP_PATTERN
            #pragma shader_feature_local_fragment _ _HALFTONE_WORLD_SPACE
            #pragma shader_feature_local_fragment _ _TOON_BAND_AA

            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN

            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _LIGHT_COOKIES

            struct ToonAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct ToonVaryings
            {
                float4 positionCS : SV_POSITION;

                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;

                float2 uvBase : TEXCOORD3;
                float2 uvNormal : TEXCOORD4;
                float2 uvEmission : TEXCOORD5;

                float fogFactor : TEXCOORD6;
            };

            ToonVaryings ToonVert(ToonAttributes IN)
            {
                ToonVaryings OUT = (ToonVaryings)0;

                VertexPositionInputs posInputs =
                    GetVertexPositionInputs(IN.positionOS.xyz);

                VertexNormalInputs normalInputs =
                    GetVertexNormalInputs(
                        IN.normalOS,
                        IN.tangentOS
                    );

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normalInputs.normalWS;

                half tangentSign =
                    IN.tangentOS.w * GetOddNegativeScale();

                OUT.tangentWS = float4(
                    normalInputs.tangentWS,
                    tangentSign
                );

                OUT.uvBase =
                    IN.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;

                OUT.uvNormal =
                    IN.uv * _NormalMap_ST.xy + _NormalMap_ST.zw;

                OUT.uvEmission =
                    IN.uv * _EmissionIDMap_ST.xy +
                    _EmissionIDMap_ST.zw;

                OUT.fogFactor = ComputeFogFactor(
                    posInputs.positionCS.z
                );

                return OUT;
            }

            half4 ToonFrag(ToonVaryings IN) : SV_Target
            {
                // BASE COLOR

                half4 baseSample = SAMPLE_TEXTURE2D(
                    _BaseMap,
                    sampler_BaseMap,
                    IN.uvBase
                );

                half3 albedo = baseSample.rgb * _BaseColor.rgb;

                // NORMALS

                half3 geometricNormalWS = normalize(IN.normalWS);

                half3 normalWS = BuildNormalWS(
                    IN.normalWS,
                    IN.tangentWS.xyz,
                    IN.tangentWS.w,
                    IN.uvNormal
                );

                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(
                    IN.positionWS
                );

                // STEP PATTERN

                half signedPattern = GetStepPatternSigned(
                    IN.positionWS,
                    geometricNormalWS
                );

                // INPUT DATA REQUIRED BY LIGHT_LOOP_BEGIN

                InputData inputData = (InputData)0;

                inputData.positionWS = IN.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.normalizedScreenSpaceUV =
                    GetNormalizedScreenSpaceUV(IN.positionCS);

                // SHADOW MASK

                half4 shadowMask = half4(1, 1, 1, 1);

                // MAIN LIGHT

                float4 shadowCoord = TransformWorldToShadowCoord(
                    IN.positionWS
                );

                Light mainLight = GetMainLight(
                    shadowCoord,
                    IN.positionWS,
                    shadowMask
                );

                half mainToonBand = EvaluateToonBand(
                    normalWS,
                    mainLight,
                    signedPattern
                );

                half mainShadowAttenuation = lerp(
                    1.0h,
                    saturate(mainLight.shadowAttenuation),
                    _ReceiveShadowStrength
                );

                half mainAttenuation =
                    mainLight.distanceAttenuation *
                    mainShadowAttenuation;

                half3 mainLightColor = lerp(
                    _ShadowColor.rgb,
                    mainLight.color,
                    mainToonBand
                );

                mainLightColor *=
                    mainAttenuation * _DirectLightStrength;

                // AMBIENT LIGHT

                half3 ambient = max(
                    SampleSH(normalWS),
                    0.0h
                ) * _AmbientStrength;

                half3 color = albedo * (
                    mainLightColor + ambient
                );

                // ====================================================
                // ADDITIONAL LIGHTS
                // Point / Spot / Additional Directional
                // ====================================================

                half3 additionalLighting = half3(0, 0, 0);

                #if defined(_ADDITIONAL_LIGHTS) || USE_CLUSTER_LIGHT_LOOP

                    // ADDITIONAL DIRECTIONAL LIGHTS
                    // Required for clustered Forward+ / Deferred+.

                    #if USE_CLUSTER_LIGHT_LOOP

                        UNITY_LOOP
                        for (
                            uint directionalIndex = 0u;
                            directionalIndex < min(
                                (uint)URP_FP_DIRECTIONAL_LIGHTS_COUNT,
                                (uint)MAX_VISIBLE_LIGHTS
                            );
                            ++directionalIndex
                        )
                        {
                            Light additionalDirectional = GetAdditionalLight(
                                directionalIndex,
                                inputData.positionWS,
                                shadowMask
                            );

                            additionalLighting +=
                                EvaluateToonAdditionalLight(
                                    normalWS,
                                    additionalDirectional,
                                    signedPattern
                                );
                        }

                    #endif

                    // POINT LIGHTS + SPOT LIGHTS
                    // In clustered mode, LIGHT_LOOP_BEGIN handles
                    // the punctual lights affecting this fragment.

                    uint additionalLightCount =
                        GetAdditionalLightsCount();

                    LIGHT_LOOP_BEGIN(additionalLightCount)

                        Light additionalLight = GetAdditionalLight(
                            lightIndex,
                            inputData.positionWS,
                            shadowMask
                        );

                        additionalLighting +=
                            EvaluateToonAdditionalLight(
                                normalWS,
                                additionalLight,
                                signedPattern
                            );

                    LIGHT_LOOP_END

                #endif

                color += albedo * additionalLighting;

                // HALFTONE

                if (_HalftoneStrength > 0.0001)
                {
                    half darkness = 1.0h - mainToonBand;

                    half halftone = HalftoneMask(
                        IN.positionCS.xy,
                        IN.positionWS,
                        geometricNormalWS,
                        darkness
                    );

                    color = lerp(
                        color,
                        color * _HalftoneColor.rgb,
                        halftone
                    );
                }

                // TOON SPECULAR - MAIN LIGHT

                if (_SpecularStrength > 0.0001)
                {
                    half3 halfDir = SafeNormalize(
                        mainLight.direction + viewDirWS
                    );

                    half ndoth = saturate(
                        dot(normalWS, halfDir)
                    );

                    half spec = pow(
                        ndoth,
                        max(_SpecularPower, 1.0)
                    );

                    spec = step(
                        _SpecularThreshold,
                        spec
                    );

                    spec *=
                        mainToonBand *
                        mainAttenuation *
                        _SpecularStrength;

                    color +=
                        _SpecularColor.rgb *
                        mainLight.color *
                        spec;
                }

                // RIM LIGHT

                if (_RimStrength > 0.0001)
                {
                    half rimRaw = 1.0h - saturate(
                        dot(normalWS, viewDirWS)
                    );

                    rimRaw = pow(
                        rimRaw,
                        max(_RimPower, 0.0001)
                    );

                    half rimThreshold = _RimThreshold;

                    #if defined(_TOON_STEP_PATTERN)

                        rimThreshold = saturate(
                            _RimThreshold -
                            signedPattern * _RimPatternStrength
                        );

                    #endif

                    half rim = step(
                        rimThreshold,
                        rimRaw
                    ) * _RimStrength;

                    color += _RimColor.rgb * rim;
                }

                // POSTERIZATION

                if (_PosterizeStrength > 0.0001)
                {
                    half3 posterized = PosterizeColor(
                        color,
                        _PosterizeSteps
                    );

                    color = lerp(
                        color,
                        posterized,
                        _PosterizeStrength
                    );
                }

                // EMISSION ID

                color += GetEmissionColor(IN.uvEmission);

                // FOG

                color = MixFog(color, IN.fogFactor);

                return half4(
                    color,
                    baseSample.a * _BaseColor.a
                );
            }

            ENDHLSL
        }

        // ============================================================
        // OUTLINE SURFACE DATA
        // ============================================================

        Pass
        {
            Name "OutlineSurfaceData"

            Tags
            {
                "LightMode" = "OutlineSurfaceData"
            }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM

            #pragma target 4.5

            #pragma vertex OutlineSurfaceDataVert
            #pragma fragment OutlineSurfaceDataFrag

            struct OutlineSurfaceDataAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct OutlineSurfaceDataVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float eyeDepth : TEXCOORD3;
            };

            struct OutlineSurfaceDataTargets
            {
                float4 localPosition : SV_Target0;
                float4 localNormal : SV_Target1;
                float4 worldNormal : SV_Target2;
            };

            OutlineSurfaceDataVaryings OutlineSurfaceDataVert(
                OutlineSurfaceDataAttributes IN
            )
            {
                OutlineSurfaceDataVaryings OUT =
                    (OutlineSurfaceDataVaryings)0;

                float3 positionWS = TransformObjectToWorld(
                    IN.positionOS.xyz
                );

                OUT.positionCS = TransformWorldToHClip(positionWS);

                OUT.eyeDepth = max(
                    -TransformWorldToView(positionWS).z,
                    0.0001
                );

                OUT.positionOS = IN.positionOS.xyz;
                OUT.normalOS = normalize(IN.normalOS);

                OUT.normalWS = TransformObjectToWorldNormal(
                    IN.normalOS
                );

                return OUT;
            }

            OutlineSurfaceDataTargets OutlineSurfaceDataFrag(
                OutlineSurfaceDataVaryings IN
            )
            {
                OutlineSurfaceDataTargets OUT;

                OUT.localPosition = float4(
                    IN.positionOS,
                    IN.eyeDepth
                );

                OUT.localNormal = float4(
                    normalize(IN.normalOS),
                    1
                );

                OUT.worldNormal = float4(
                    normalize(IN.normalWS),
                    1
                );

                return OUT;
            }

            ENDHLSL
        }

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

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM

            #pragma target 4.5

            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            float4 GetCustomShadowPositionHClip(
                ShadowAttributes IN
            )
            {
                float3 positionWS = TransformObjectToWorld(
                    IN.positionOS.xyz
                );

                float3 normalWS = TransformObjectToWorldNormal(
                    IN.normalOS
                );

                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)

                    float3 lightDirectionWS = normalize(
                        _LightPosition - positionWS
                    );

                #else

                    float3 lightDirectionWS = _LightDirection;

                #endif

                float4 positionCS = TransformWorldToHClip(
                    ApplyShadowBias(
                        positionWS,
                        normalWS,
                        lightDirectionWS
                    )
                );

                return ApplyShadowClamping(positionCS);
            }

            ShadowVaryings ShadowVert(ShadowAttributes IN)
            {
                ShadowVaryings OUT = (ShadowVaryings)0;

                OUT.positionCS = GetCustomShadowPositionHClip(IN);

                return OUT;
            }

            half4 ShadowFrag(ShadowVaryings IN) : SV_Target
            {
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

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM

            #pragma target 4.5

            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            DepthVaryings DepthVert(DepthAttributes IN)
            {
                DepthVaryings OUT = (DepthVaryings)0;

                OUT.positionCS = TransformObjectToHClip(
                    IN.positionOS.xyz
                );

                return OUT;
            }

            half DepthFrag(DepthVaryings IN) : SV_Target
            {
                return 0;
            }

            ENDHLSL
        }

        // ============================================================
        // DEPTH NORMALS ONLY
        // ============================================================

        Pass
        {
            Name "DepthNormalsOnly"

            Tags
            {
                "LightMode" = "DepthNormalsOnly"
            }

            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM

            #pragma target 4.5

            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag

            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct DepthNormalsAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct DepthNormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float4 tangentWS : TEXCOORD1;
                float2 uvNormal : TEXCOORD2;
            };

            DepthNormalsVaryings DepthNormalsVert(
                DepthNormalsAttributes IN
            )
            {
                DepthNormalsVaryings OUT = (DepthNormalsVaryings)0;

                OUT.positionCS = TransformObjectToHClip(
                    IN.positionOS.xyz
                );

                VertexNormalInputs normalInputs =
                    GetVertexNormalInputs(
                        IN.normalOS,
                        IN.tangentOS
                    );

                OUT.normalWS = normalInputs.normalWS;

                half tangentSign =
                    IN.tangentOS.w * GetOddNegativeScale();

                OUT.tangentWS = float4(
                    normalInputs.tangentWS,
                    tangentSign
                );

                OUT.uvNormal =
                    IN.uv * _NormalMap_ST.xy +
                    _NormalMap_ST.zw;

                return OUT;
            }

            half4 DepthNormalsFrag(
                DepthNormalsVaryings IN
            ) : SV_Target
            {
                half3 normalWS = BuildNormalWS(
                    IN.normalWS,
                    IN.tangentWS.xyz,
                    IN.tangentWS.w,
                    IN.uvNormal
                );

                #if defined(_GBUFFER_NORMALS_OCT)

                    float2 octNormal =
                        PackNormalOctQuadEncode(normalWS);

                    float2 remapped = saturate(
                        octNormal * 0.5 + 0.5
                    );

                    half3 packed = PackFloat2To888(remapped);

                    return half4(packed, 0);

                #else

                    return half4(normalWS, 0);

                #endif
            }

            ENDHLSL
        }
    }

    CustomEditor "_Dev.Vincent.ToonShaders.Editor.SORShaderGUI"

    FallBack Off
}
