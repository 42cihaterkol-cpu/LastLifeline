// Ceres cüce gezegeni: tek dörtgen üzerinde hesaplanan kraterli küre (doku ve küre modeli yok).
Shader "LastLifeline/Planet"
{
    Properties
    {
        _BaseColor ("Ground (light)", Color) = (0.47, 0.46, 0.50, 1)
        _DarkColor ("Ground (dark)", Color) = (0.20, 0.19, 0.24, 1)
        _GlowColor ("Edge Glow", Color) = (0.30, 0.62, 0.95, 1)
        _LightDir ("Light Direction (view space)", Vector) = (-0.80, 0.42, 0.05, 0)
        _Exposure ("Exposure", Range(0, 3)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" }

        Pass
        {
            Name "Planet"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _DarkColor;
                half4 _GlowColor;
                float4 _LightDir;
                half _Exposure;
            CBUFFER_END

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float Noise3(float3 p)
            {
                float3 c = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float4 low = float4(Hash33(c).x, Hash33(c + float3(1, 0, 0)).x, Hash33(c + float3(0, 1, 0)).x, Hash33(c + float3(1, 1, 0)).x);
                float4 high = float4(Hash33(c + float3(0, 0, 1)).x, Hash33(c + float3(1, 0, 1)).x, Hash33(c + float3(0, 1, 1)).x, Hash33(c + float3(1, 1, 1)).x);
                float4 z = lerp(low, high, f.z);
                float2 y = lerp(z.xy, z.zw, f.y);
                return lerp(y.x, y.y, f.x);
            }

            // xyz: yüzey eğimi, w: krater tabanı koyuluğu
            float4 Craters(float3 p, float frequency)
            {
                float3 g = p * frequency - 0.5;
                float3 c = floor(g);
                float4 result = 0.0;
                for (int i = 0; i < 8; i++)
                {
                    float3 cell = c + float3(i & 1, (i >> 1) & 1, (i >> 2) & 1);
                    float3 rnd = Hash33(cell + 19.0);
                    float3 center = cell + 0.35 + 0.3 * rnd;
                    float radius = 0.20 + 0.34 * rnd.x * rnd.y;
                    float3 delta = g - center;
                    float d = length(delta);
                    float t = d / radius;
                    // Çanak içe, kenar halkası dışa eğimli
                    float slope = t < 1.0 ? t * (1.0 - t * t) * 2.4 : -1.6 * (t - 1.0) * exp(-(t - 1.0) * 5.0) * 3.0;
                    float on = step(0.18, rnd.z);
                    result.xyz += delta / max(d, 1e-4) * (slope * on);
                    result.w += saturate(1.0 - t) * on;
                }
                return result;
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
                // Küre yarıçapı dörtgenin 0.88'i; kalan pay kenar parlaması içindir
                float2 uv = input.uv / 0.88;
                float r = length(uv);
                float pixel = max(fwidth(r), 1e-5);
                float3 lightDir = normalize(_LightDir.xyz);

                float3 n = float3(uv, sqrt(saturate(1.0 - r * r)));
                float inside = saturate((1.0 - r) / pixel + 0.5);

                float3 s = float3(n.x * 0.94 + n.z * 0.34, n.y, n.z * 0.94 - n.x * 0.34);
                float4 relief = Craters(s, 3.4) * 0.70 + Craters(s + 3.7, 8.0) * 0.55 + Craters(s + 8.1, 19.0) * 0.40;
                float3 slope = float3(relief.x * 0.94 - relief.z * 0.34, relief.y, relief.z * 0.94 + relief.x * 0.34);
                float patches = Noise3(s * 3.0) * 0.55 + Noise3(s * 8.0 + 5.0) * 0.30 + Noise3(s * 26.0) * 0.15;
                float3 bumped = normalize(n - slope * 0.55);

                // Gece yarısı çizgisi, engebeyle kırılır
                float day = smoothstep(-0.10, 0.25, dot(n, lightDir));
                float litMask = saturate(dot(bumped, lightDir)) * day;
                float3 ground = lerp(_DarkColor.rgb, _BaseColor.rgb, smoothstep(0.22, 0.72, patches));
                ground *= 1.0 - 0.30 * saturate(relief.w);
                float3 color = ground * (litMask * 1.15 + 0.030);

                float facing = saturate(dot(normalize(float3(uv, 0.25)), lightDir) * 0.8 + 0.25);
                color += _GlowColor.rgb * (pow(saturate(r), 9.0) * facing * 0.45);
                float halo = r > 1.0 ? exp(-(r - 1.0) * 42.0) * saturate((1.136 - r) * 12.0) : 0.0;
                float3 result = color * inside + _GlowColor.rgb * (halo * facing * 0.40 * (1.0 - inside));
                return half4(result * _Exposure, inside);
            }
            ENDHLSL
        }
    }
}
