Shader "LastLifeline/LitRim"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.894, 0.902, 0.910, 1)
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _RimColor ("Rim Color", Color) = (0.55, 0.72, 0.90, 1)
        _RimPower ("Rim Power", Range(0.5, 8.0)) = 2.8
        _RimIntensity ("Rim Intensity", Range(0.0, 2.0)) = 0.45
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.25
        _PulseSpeed ("Emission Pulse Speed", Range(0.0, 12.0)) = 0.0
        _PulseMin ("Emission Pulse Min", Range(0.0, 1.0)) = 0.25
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _EmissionColor;
            half4 _RimColor;
            half _RimPower;
            half _RimIntensity;
            half _Smoothness;
            half _PulseSpeed;
            half _PulseMin;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);
                output.positionHCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                half3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));

                Light mainLight = GetMainLight();
                half3 lightDir = normalize(mainLight.direction);

                // Yumuşak sarılmış (wrapped) difüz + ortam ışığı: koyu gövdeler gölgede kaybolmaz
                half ndl = saturate(dot(normalWS, lightDir) * 0.72h + 0.28h);
                half3 diffuse = mainLight.color * ndl;
                half3 ambient = SampleSH(normalWS);

                // Hafif endüstriyel speküler parlama
                half3 halfVec = normalize(lightDir + viewDirWS);
                half specPow = lerp(8.0h, 64.0h, _Smoothness);
                half spec = pow(saturate(dot(normalWS, halfVec)), specPow) * (_Smoothness * 0.35h);
                half3 specular = mainLight.color * spec;

                // Koyu uzay zemininden silüeti ayıran Fresnel kenar ışığı (rim light)
                half fresnel = pow(1.0h - saturate(dot(normalWS, viewDirWS)), _RimPower);
                half3 rim = _RimColor.rgb * (fresnel * _RimIntensity);

                // İsteğe bağlı yanıp sönen emisyon (<= %30 Sarı Arızalı durum için 0 CPU maliyeti)
                half pulse = _PulseSpeed > 0.001h
                    ? lerp(_PulseMin, 1.0h, 0.5h + 0.5h * sin(_Time.y * _PulseSpeed))
                    : 1.0h;
                half3 emission = _EmissionColor.rgb * pulse;

                half3 finalColor = (_BaseColor.rgb * (diffuse + ambient)) + specular + rim + emission;
                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
