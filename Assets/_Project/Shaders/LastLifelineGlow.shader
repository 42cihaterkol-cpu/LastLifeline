// Patlama ve itici alevi. Dokusuzdur; hareketi köşe programı hesaplar, betik yalnızca süreyi veya alev boyunu verir.
// Parça türü UV0.z'dedir: 0 duman, 1 halka, 2 parlama, 3 kıvılcım (BlastPool) / 4 dış alev, 5 alevin özü (TrainThrusters).
Shader "LastLifeline/Glow"
{
    Properties
    {
        _CoreColor ("Flash / Flame Core", Color) = (0.92, 1, 1, 1)
        _RingColor ("Ring / Outer Flame", Color) = (0.2, 0.85, 0.9, 1)
        _SparkColor ("Sparks", Color) = (1, 0.36, 0.3, 1)
        _SmokeColor ("Smoke (alpha = density)", Color) = (0.46, 0.52, 0.64, 0.5)
        _Gain ("Glow Strength", Range(0, 5)) = 1.1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth Test", Float) = 4

        _DepthPull ("Blast Pull Toward Camera (m)", Range(0, 3)) = 1

        [Header(Written by scripts)]
        _Age ("Blast Age (0..1)", Range(0, 1)) = 0
        _Sparks ("Spark Count", Float) = 24
        _Length ("Flame Length (minus = forward)", Float) = 0.42
        _Width ("Flame Width", Float) = 1
        _Brightness ("Flame Brightness", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+50"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForward" }

            // Işık eklenir (alfa 0), duman örter (alfa > 0); ikisi tek çizimde
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _RingColor;
                half4 _SparkColor;
                half4 _SmokeColor;
                float _Gain;
                float _ZTest;
                float _Age;
                float _Sparks;
                float _Length;
                float _Width;
                float _Brightness;
                float _DepthPull;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 data : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float4 color : COLOR;
                float4 shape : TEXCOORD0; // köşe (xy), tür, halkada yarıçap payı
                float ringWidth : TEXCOORD1;
            };

            Varyings Hidden()
            {
                Varyings output;
                output.positionHCS = float4(0, 0, -2, 1);
                output.color = 0;
                output.shape = 0;
                output.ringWidth = 1;
                return output;
            }

            Varyings Flame(Attributes input, bool core)
            {
                float side = _Length >= 0 ? 1.0 : -1.0;
                float reach = input.positionOS.z * _Length * (core ? 0.55 : 1.0);
                float3 position = float3(input.positionOS.xy + input.normalOS.xy * _Width, -(side * input.data.w + reach));

                Varyings output;
                output.positionHCS = TransformObjectToHClip(position);
                output.color = float4((core ? _CoreColor : _RingColor).rgb * (input.data.x * _Brightness * _Gain), 0);
                output.shape = float4(0, 0, input.data.z, 0);
                output.ringWidth = 1;
                return output;
            }

            Varyings Vert(Attributes input)
            {
                float type = input.data.z;
                if (type > 3.5)
                {
                    return Flame(input, type > 4.5);
                }

                float age = saturate(_Age);
                float left = 1.0 - age;
                float radius = length(TransformObjectToWorldDir(float3(1, 0, 0), false)); // nesnenin ölçeği yarıçaptır
                float2 corner = input.data.xy;
                float3 direction = input.positionOS.xyz;
                float3 positionWS = 0;

                Varyings output;
                output.shape = float4(corner, type, 0);
                output.ringWidth = 1;

                if (type < 0.5)
                {
                    float3 center = direction * (1.0 - left * left) + float3(0, 0.25 * age, 0);
                    float size = input.data.w * (0.6 + 0.9 * age) * 1.8 * radius;
                    positionWS = TransformObjectToWorld(center)
                        + (UNITY_MATRIX_V[0].xyz * corner.x + UNITY_MATRIX_V[1].xyz * corner.y) * size;
                    output.color = float4(_SmokeColor.rgb, _SmokeColor.a * saturate(age * 6.0) * pow(max(left, 1e-4), 0.8));
                }
                else if (type < 1.5)
                {
                    // Trenin düzleminde yatan halka
                    float reach = 1.0 - left * left * left;
                    float width = 0.03 + 0.1 * left;
                    float extent = reach + 2.5 * width;
                    positionWS = TransformObjectToWorld(float3(corner.x, 0, corner.y) * extent);
                    output.shape.w = reach / extent;
                    output.ringWidth = width / extent;
                    output.color = float4(_RingColor.rgb * (1.1 * pow(max(left, 1e-4), 1.4) * _Gain), 0);
                }
                else if (type < 2.5)
                {
                    float fade = 1.0 - age / 0.45;
                    if (fade <= 0.0)
                    {
                        return Hidden();
                    }

                    float size = (0.42 + 0.35 * (1.0 - fade * fade)) * 1.7 * radius;
                    positionWS = TransformObjectToWorld(float3(0, 0, 0))
                        + (UNITY_MATRIX_V[0].xyz * corner.x + UNITY_MATRIX_V[1].xyz * corner.y) * size;
                    output.color = float4(_CoreColor.rgb * (1.9 * pow(fade, 1.5) * _Gain), 0);
                }
                else
                {
                    if (input.data.w > _Sparks - 0.5)
                    {
                        return Hidden();
                    }

                    // Uzun ince çizgi: başı uzaklaşır, kuyruğu yetişir
                    float head = 1.0 - pow(max(left, 1e-4), 2.2);
                    float along = corner.y * 0.5 + 0.5;
                    float place = lerp(head * (0.45 + 0.4 * age), head, along);
                    positionWS = TransformObjectToWorld(direction * place);
                    float3 directionWS = TransformObjectToWorldDir(direction, true);
                    float3 toCamera = GetWorldSpaceNormalizeViewDir(positionWS);
                    float3 across = cross(directionWS, toCamera);
                    across /= max(length(across), 1e-3);
                    positionWS += across * (corner.x * 0.044 * (0.45 + 0.55 * along) * radius);
                    output.color = float4(
                        _SparkColor.rgb * ((0.25 + 0.75 * along) * 1.4 * pow(max(left, 1e-4), 1.2) * _Gain), 0);
                }

                output.positionHCS = TransformWorldToHClip(positionWS);

                // Derinlik biraz öne alınır, ekrandaki yer değişmez: patlama kendi vagonuna gömülmez ama istasyonun arkasında kalır
                float4 pulled = TransformWorldToHClip(positionWS + GetWorldSpaceNormalizeViewDir(positionWS) * _DepthPull);
                output.positionHCS.z = pulled.z / pulled.w * output.positionHCS.w;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float type = input.shape.z;
                if (type > 3.5)
                {
                    return half4(input.color.rgb, 0);
                }

                float distance2 = dot(input.shape.xy, input.shape.xy);
                if (type < 0.5)
                {
                    float density = input.color.a * exp(-6.5 * distance2);
                    return half4(input.color.rgb * density, density);
                }

                float glow;
                if (type < 1.5)
                {
                    float offset = (sqrt(distance2) - input.shape.w) / input.ringWidth;
                    glow = exp(-offset * offset);
                }
                else if (type < 2.5)
                {
                    glow = exp(-7.2 * distance2);
                }
                else
                {
                    glow = exp(-4.8 * input.shape.x * input.shape.x);
                }

                return half4(input.color.rgb * glow, 0);
            }
            ENDHLSL
        }
    }
}
