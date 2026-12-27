// Uzay zemini: koyu lacivert geçiş + bulutsu + üç boyutta yıldız. Doku ve kare başına CPU işi yoktur;
// kayma, kameranın X konumundan shader içinde hesaplanır.
Shader "LastLifeline/Nebula"
{
    Properties
    {
        _DeepColor ("Deep Space", Color) = (0.030, 0.045, 0.085, 1)
        _CloudColor ("Cloud (blue)", Color) = (0.12, 0.36, 0.52, 1)
        _AccentColor ("Cloud (violet)", Color) = (0.36, 0.17, 0.46, 1)
        _CloudStrength ("Cloud Strength", Range(0, 2)) = 1
        _StarStrength ("Star Strength", Range(0, 4)) = 1.6
        _Parallax ("Parallax (screen heights per metre)", Float) = 0.0006
    }

    SubShader
    {
        Tags { "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" }

        Pass
        {
            Name "Nebula"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _CloudColor;
                half4 _AccentColor;
                half _CloudStrength;
                half _StarStrength;
                float _Parallax;
            CBUFFER_END

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            float Hash21(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float ValueNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                return lerp(
                    lerp(Hash21(cell), Hash21(cell + float2(1, 0)), f.x),
                    lerp(Hash21(cell + float2(0, 1)), Hash21(cell + float2(1, 1)), f.x), f.y);
            }

            float Fbm(float2 p, int octaves)
            {
                float sum = 0.0;
                float amplitude = 0.5;
                for (int i = 0; i < octaves; i++)
                {
                    sum += ValueNoise(p) * amplitude;
                    p = float2(p.x * 1.62 - p.y * 1.18, p.x * 1.18 + p.y * 1.62) + 7.3;
                    amplitude *= 0.5;
                }
                return sum;
            }

            float3 Stars(float2 uv, float density, float radius, float chance)
            {
                float2 g = uv * density;
                float2 cell = floor(g);
                float seed = Hash21(cell + 11.0);
                float2 offset = float2(Hash21(cell + 23.0), Hash21(cell + 57.0)) * 0.7 + 0.15;
                float d = length(frac(g) - offset) / density;
                float falloff = saturate(1.0 - d / radius);
                float bright = step(1.0 - chance, seed) * falloff * falloff * falloff;
                // Buz mavisinden soluk pembeye; sarı ton yok
                float3 tint = lerp(float3(0.62, 0.82, 1.0), float3(1.0, 0.80, 0.88), step(0.8, Hash21(cell + 71.0)));
                return tint * (bright * (0.35 + 0.65 * Hash21(cell + 91.0)));
            }

            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(positionOS.xyz);
                output.uv = uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 p = uv + float2(GetCameraPositionWS().x * _Parallax, 0.0);

                float2 q = p * 1.7 + 3.1;
                float2 warp = float2(Fbm(q, 3), Fbm(q + 5.2, 3));
                float cloud = Fbm(q + warp * 1.9, 5);
                float lanes = Fbm(q * 2.3 - warp * 2.4 + 9.0, 4);

                // Bulut, üst-soldan alta doğru çapraz bir kuşakta toplanır; ekranın geri kalanı sakin kalır
                float band = uv.y - 0.18 + uv.x * 0.22 + (warp.x - 0.45) * 0.55;
                band = exp(-band * band * 7.0);
                float mask = smoothstep(0.30, 0.78, cloud) * (0.25 + 0.75 * band);
                float dark = smoothstep(0.38, 0.66, lanes);
                float3 color = _DeepColor.rgb * (0.65 + 0.7 * band);
                color += _CloudColor.rgb * (mask * (1.0 - 0.75 * dark) * 0.9 * _CloudStrength);
                color += _AccentColor.rgb * (mask * smoothstep(0.42, 0.62, warp.y) * (1.0 - 0.5 * dark) * 0.8 * _CloudStrength);
                color += _CloudColor.rgb * (mask * mask * mask * 0.8 * _CloudStrength);

                float veil = 1.0 - 0.6 * mask * dark;
                float3 stars = Stars(p * 1.00, 46.0, 0.0016, 0.55) * 0.35;
                stars += Stars(p * 1.02 + 0.37, 19.0, 0.0026, 0.32) * 0.9;
                stars += Stars(p * 1.05 + 0.71, 6.0, 0.0048, 0.16) * 3.0;
                color += stars * (_StarStrength * veil);

                // Koyu geçişlerde bantlaşmayı kıran sabit gren
                color += (Hash21(input.positionHCS.xy) - 0.5) * 0.0025;
                return half4(max(color, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
