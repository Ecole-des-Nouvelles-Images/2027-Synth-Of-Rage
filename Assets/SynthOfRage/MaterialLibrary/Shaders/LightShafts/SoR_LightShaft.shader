
Shader "Custom/SOR/LightShaft"
{
    Properties
    {
        // BASE COLOR
        [MainTexture]
        _BaseMap("Base Map", 2D) = "white" {}

        [MainColor]
        _BaseColor("Base Color", Color) = (1,1,1,1)

        // EMISSION
        [Header(Emission)]
        _EmissionMap("Emission Map", 2D) = "white" {}

        [HDR]
        _EmissionColor("Emission Color", Color) = (0,0,0,1)

        _EmissionStrength("Emission Strength", Range(0,10)) = 1

        // TRANSPARENCY
        [Header(Transparency)]
        _Alpha("Alpha Multiplier", Range(0,1)) = 1

        // DEPTH RETRACTION
        [Header(Depth Retraction)]

        [Toggle]
        _UseDepthFade("Use Depth Retraction", Float) = 1

        _DepthFadeDistance(
            "Retraction Fade Distance",
            Range(0.01,25)
        ) = 0.5

        _DepthFadeOffset(
            "Retraction Offset",
            Range(-10,10)
        ) = 0

        // SMOKE
        [Header(Animated Smoke)]

        [Toggle]
        _UseSmoke("Use Smoke", Float) = 0

        _SmokeTexture("Smoke Noise Texture", 2D) = "gray" {}

        _SmokeTiling("Smoke Tiling", Range(0.1,10)) = 2

        _SmokeSpeed("Smoke Speed", Range(0,5)) = 0.5

        _SmokeDensity("Smoke Density", Range(0,1)) = 0.5

        _SmokeContrast("Smoke Contrast", Range(0.1,5)) = 1.5

        _SmokeIntensity("Smoke Intensity", Range(0,1)) = 0.5

        _SmokeDirection("Smoke Direction", Vector) = (0,1,0,0)

        // SPRITE3D DEPTH
        [Header(Sprite3D Depth)]

        [Enum(Off,0,Front,1,Back,2)]
        _FaceCull("Face Culling", Float) = 2

        [Toggle]
        _UseSprite3DDepth("Use Sprite3D Depth", Float) = 0

        _SpriteDepthSortEpsilon(
            "Sprite Depth Sort Epsilon",
            Range(0.0001,0.1)
        ) = 0.005

        // VERTEX COLOR
        [Header(Vertex Color)]

        [Toggle]
        _UseVertexColor("Use Vertex Color", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "LightShaft"

            Tags
            {
                "LightMode" = "LightShaft"
            }

            // Additive RGB, preserve destination alpha.
            Blend SrcAlpha One, Zero One

            Cull [_FaceCull]
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM

            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            // STRUCTURES

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;

                float beamDepth : TEXCOORD1;

                half4 color : COLOR;

                UNITY_VERTEX_OUTPUT_STEREO
            };

            // TEXTURES

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            TEXTURE2D(_SmokeTexture);
            SAMPLER(sampler_SmokeTexture);

            // R32_SFloat, linear eye depth.
            Texture2D<float> _Sprite3DSceneDepthTexture;

            // MATERIAL PROPERTIES

            CBUFFER_START(UnityPerMaterial)

                float4 _BaseMap_ST;
                float4 _EmissionMap_ST;

                half4 _BaseColor;
                half4 _EmissionColor;

                half _EmissionStrength;
                half _Alpha;

                half _UseDepthFade;
                half _DepthFadeDistance;
                half _DepthFadeOffset;

                float4 _SmokeTexture_ST;

                half _UseSmoke;
                half _SmokeTiling;
                half _SmokeSpeed;
                half _SmokeDensity;
                half _SmokeContrast;
                half _SmokeIntensity;

                float4 _SmokeDirection;

                float _UseSprite3DDepth;
                float _SpriteDepthSortEpsilon;

                float _UseVertexColor;

            CBUFFER_END

            // VERTEX

            Varyings Vert(Attributes input)
            {
                Varyings output;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs pos =
                    GetVertexPositionInputs(input.positionOS.xyz);

                output.positionCS = pos.positionCS;

                output.beamDepth =
                    -TransformWorldToView(pos.positionWS).z;

                output.uv = input.uv;

                output.color = lerp(
                    half4(1,1,1,1),
                    input.color,
                    saturate(_UseVertexColor)
                );

                return output;
            }

            // SPRITE3D DEPTH OCCLUSION

            void ApplySprite3DDepthSorting(Varyings input)
            {
                if (_UseSprite3DDepth < 0.5)
                    return;

                int2 pixelCoord = int2(input.positionCS.xy);

                float spriteDepth =
                    _Sprite3DSceneDepthTexture.Load(
                        int3(pixelCoord, 0)
                    );

                // No Sprite3D occluder.
                if (spriteDepth > _ProjectionParams.z)
                    return;

                // Discard beam fragments behind Sprite3D.
                clip(
                    _SpriteDepthSortEpsilon -
                    (input.beamDepth - spriteDepth)
                );
            }

            // DEPTH RETRACTION
            // Fade the beam before it reaches scene geometry.

            half ApplyDepthRetraction(
                Varyings input,
                half alpha
            )
            {
                if (_UseDepthFade < 0.5)
                    return alpha;

                float2 screenUV =
                    GetNormalizedScreenSpaceUV(input.positionCS);

                float rawDepth =
                    SampleSceneDepth(screenUV);

                // Convert scene depth to linear eye depth.
                float sceneDepth =
                    LinearEyeDepth(rawDepth, _ZBufferParams);

                // Distance between beam fragment and surface.
                float depthDifference =
                    sceneDepth - input.beamDepth;

                // Progressive fade before intersection.
                float fade =
                    saturate(
                        (depthDifference + _DepthFadeOffset) /
                        max(_DepthFadeDistance, 0.0001)
                    );

                return alpha * fade;
            }

            // ANIMATED SMOKE
            // Two scrolling noise samples with different directions.

            half SampleSmoke(float2 uv)
            {
                float time = _Time.y * _SmokeSpeed;

                float2 smokeUV =
                    uv * _SmokeTiling * _SmokeTexture_ST.xy +
                    _SmokeTexture_ST.zw;

                float2 direction =
                    _SmokeDirection.xy;

                half noiseA = SAMPLE_TEXTURE2D(
                    _SmokeTexture,
                    sampler_SmokeTexture,
                    smokeUV + direction * time
                ).r;

                half noiseB = SAMPLE_TEXTURE2D(
                    _SmokeTexture,
                    sampler_SmokeTexture,
                    smokeUV * 1.7 -
                    direction.yx * (time * 0.73)
                ).r;

                half noise =
                    noiseA * 0.6h +
                    noiseB * 0.4h;

                noise = saturate(
                    (noise - 0.5h) * _SmokeContrast + 0.5h
                );

                return noise;
            }

            // FRAGMENT

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // SPRITE3D OCCLUSION
                ApplySprite3DDepthSorting(input);

                // UV
                float2 baseUV =
                    input.uv * _BaseMap_ST.xy +
                    _BaseMap_ST.zw;

                float2 emissionUV =
                    input.uv * _EmissionMap_ST.xy +
                    _EmissionMap_ST.zw;

                // TEXTURES

                half4 baseTex = SAMPLE_TEXTURE2D(
                    _BaseMap,
                    sampler_BaseMap,
                    baseUV
                );

                half3 emissionTex = SAMPLE_TEXTURE2D(
                    _EmissionMap,
                    sampler_EmissionMap,
                    emissionUV
                ).rgb;

                // FINAL RGB

                half3 finalRGB =
                    (
                        baseTex.rgb * _BaseColor.rgb +
                        emissionTex * _EmissionColor.rgb * _EmissionStrength
                    ) * input.color.rgb;

                // FINAL ALPHA

                half finalAlpha = saturate(
                    baseTex.a *
                    _BaseColor.a *
                    input.color.a *
                    _Alpha
                );

                // DEPTH RETRACTION

                finalAlpha = ApplyDepthRetraction(
                    input,
                    finalAlpha
                );

                // SMOKE

                if (_UseSmoke > 0.5)
                {
                    half smoke = SampleSmoke(input.uv);

                    half smokeFactor = lerp(
                        1.0h,
                        smoke,
                        _SmokeDensity
                    );

                    finalAlpha *= lerp(
                        1.0h,
                        smokeFactor,
                        _SmokeIntensity
                    );
                }

                return half4(finalRGB, finalAlpha);
            }

            ENDHLSL
        }
    }

    FallBack Off
}
