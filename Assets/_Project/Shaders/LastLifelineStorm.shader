// Güneş fırtınası. Dokusuzdur; betik yalnızca gücü (0..1) verir. _Kind: 0 haritadaki dumanlı alan (StormMapView),
// 1 uçuşta arkada akan kızıl dalgalar, 2 ekranın kenarlarındaki kızıllık (StormView). Sarı ton yoktur.
Shader "LastLifeline/Storm"
{
    Properties
    {
        _SmokeColor ("Smoke", Color) = (0.47, 0.055, 0.08, 1)
        _GlowColor ("Glow", Color) = (1, 0.22, 0.18, 1)
        _WaveStrength ("Wave Brightness", Range(0, 1.5)) = 0.42
        _EdgeStrength ("Edge Strength", Range(0, 1)) = 0.6
        _FlowSpeed ("Flow Speed", Range(0, 1)) = 0.12
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth Test", Float) = 4

        [Header(Written by scripts)]
        _Kind ("Kind", Float) = 0
        _Strength ("Strength (0..1)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-110"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Storm"
            Tags { "LightMode" = "UniversalForward" }

            // Duman örter, ışık eklenir; ikisi tek çizimde
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SmokeColor;
                half4 _GlowColor;
                float _WaveStrength;
                float _EdgeStrength;
                float _FlowSpeed;
                float _ZTest;
                float _Kind;
                float _Strength;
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
                f = f * f * (3.0 - 2.0 * f);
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

            // uv: alanın merkezi 0, dörtgenin kenarı 1. StormMapView dörtgeni yarıçapın 1,4 katı kurar
            half4 MapCloud(float2 uv)
            {
                float2 p = uv * 2.6;
                float time = _Time.y * 0.16;
                float2 warp = float2(Fbm(p + float2(time, 3.1), 3), Fbm(p + float2(5.2, -time), 3)) - 0.45;
                float smoke = Fbm(p + warp * 1.6 + float2(-time * 0.6, time * 0.4), 5);
                float reach = length(uv) * 1.4;
                float alpha = (1.0 - smoothstep(0.72, 1.2, reach + (smoke - 0.48) * 0.9)) * (1.0 - smoothstep(1.2, 1.4, reach));
                alpha *= 0.82 * _Strength;
                float3 color = _SmokeColor.rgb + _GlowColor.rgb * (smoothstep(0.46, 0.80, smoke) * 0.8);
                return half4(color * alpha, alpha);
            }

            // uv birimi ekran yüksekliğidir, ekranın ortası 0
            half4 Waves(float2 uv)
            {
                float time = _Time.y * _FlowSpeed;
                float2 p = float2(uv.x * 0.9 + time, uv.y * 2.3);
                float2 warp = float2(Fbm(p * 1.3 + 2.7, 3), Fbm(p * 1.3 + float2(9.1, time * 0.7), 3)) - 0.45;
                float field = Fbm(p + warp * float2(0.9, 1.5), 5);
                float ridge = smoothstep(0.86, 1.0, 1.0 - abs(field * 2.0 - 0.95));
                float smoke = smoothstep(0.26, 0.66, Fbm(p * 0.8 + warp + 4.4, 4));

                // Trenin geçtiği orta şerit daha sakindir: gemiler ve sarı vagon net seçilir
                float calm = lerp(0.45, 1.0, smoothstep(0.05, 0.28, abs(uv.y)));
                float3 color = _SmokeColor.rgb * (smoke * 0.42) + _GlowColor.rgb * (ridge * ridge * ridge * _WaveStrength);
                return half4(color * (calm * _Strength), 0.25 * smoke * _Strength);
            }

            half4 Edges(float2 screen)
            {
                float2 from = (screen * 2.0 - 1.0) * float2(0.82, 0.95);
                float edge = pow(saturate((length(from) - 0.72) / 0.5), 1.3);
                float breath = 0.94 + 0.06 * sin(_Time.y * 1.4);
                float alpha = edge * 0.42 * _Strength;
                return half4(_GlowColor.rgb * (edge * 0.42 * _EdgeStrength * breath * _Strength), alpha);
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
                if (_Kind < 0.5)
                {
                    return MapCloud(input.uv);
                }

                return _Kind < 1.5 ? Waves(input.uv) : Edges(input.positionHCS.xy / _ScreenParams.xy);
            }
            ENDHLSL
        }
    }
}
