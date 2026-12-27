// İstasyon ve vagon yüzeyi: gölge alan ana ışık + soğuk arka ışık + prosedürel panel/pencere + kimlik ışığı sızıntısı.
// Doku kullanmaz. Desenler, istasyon merkezine göre ölçeksiz model metresiyle hesaplanır.
Shader "LastLifeline/Station"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.30, 0.29, 0.31, 1)
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.35
        _Metal ("Metal", Range(0, 1)) = 0.35
        [Toggle] _ObjectSpace ("Pattern follows object (wagons)", Float) = 0
        _ModelScale ("Model Scale (StationScale)", Float) = 2.5

        [Header(Light)]
        _KeyStrength ("Key Light Strength", Range(0, 1.5)) = 0.30
        _AmbientStrength ("Ambient Strength", Range(0, 1.5)) = 0.8
        _BackColor ("Back Light Color", Color) = (0.25, 0.55, 0.85, 1)
        _BackDir ("Back Light Direction (to light)", Vector) = (-0.55, 0.25, 0.8, 0)
        _BackStrength ("Back Light Strength", Range(0, 3)) = 0.9
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.35

        [Header(Panels)]
        _PanelSize ("Panel Size XY (0 = off)", Vector) = (0.9, 0.6, 0, 0)
        _PanelContrast ("Panel Contrast", Range(0, 1)) = 0.35
        _LineWidth ("Panel Line Width", Range(0, 0.05)) = 0.012

        [Header(Domes and dish)]
        _RadialCenters ("Centers (abs X, Z, dish X, dish Z)", Vector) = (0, 0, 0, 0)
        _RadialShape ("Dome Radius, Dome Base Y, Unrolled Length (0 = off)", Vector) = (1, 0, 0, 0)

        [Header(Windows)]
        [HDR] _WindowColor ("Window Color", Color) = (0, 0, 0, 1)
        [Toggle] _WindowWalls ("Windows only on walls", Float) = 0
        _WindowLit ("Lit Window Ratio", Range(0, 1)) = 0.4

        [Header(Light Spill)]
        [HDR] _SpillColor ("Spill Color", Color) = (3.2, 0.16, 0.13, 1)
        _SpillEdge ("Platform Edge (Y, Z, Range, Strength)", Vector) = (-0.24, 1.02, 0.28, 0.6)
        _SpillDoors ("Door Lamps (Y, Z, Range, Strength)", Vector) = (0.38, 2.40, 0.42, 0.9)
        _SpillEdgeX ("Platform Edge X (Center, Half Length)", Vector) = (0, 5.3, 0, 0)
        _SpillDoorsX ("Door Lamps X (Center, Half Extent, Spacing, Half Width)", Vector) = (0, 3.75, 1.25, 0.3)
        _SpillPoint ("Beacon (X, Y, Z, Range; 0 = off)", Vector) = (0, 0, 0, 0)
        _SpillDoorsPhase ("Door Lamps Phase (0.5 = odd count)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _EmissionColor;
            half4 _BackColor;
            half4 _WindowColor;
            half4 _SpillColor;
            float4 _BackDir;
            float4 _PanelSize;
            float4 _SpillEdge;
            float4 _SpillDoors;
            float4 _SpillEdgeX;
            float4 _SpillDoorsX;
            float4 _SpillPoint;
            float4 _RadialCenters;
            float4 _RadialShape;
            float _ModelScale;
            float _LineWidth;
            float _SpillDoorsPhase;
            half _Smoothness;
            half _Metal;
            half _ObjectSpace;
            half _KeyStrength;
            half _AmbientStrength;
            half _BackStrength;
            half _RimStrength;
            half _PanelContrast;
            half _WindowLit;
            half _WindowWalls;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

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
                float3 positionLS : TEXCOORD2;
                float3 normalLS : TEXCOORD3;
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

            // Kutunun içi 1, dışı 0; kenar bir piksel genişliğinde yumuşatılır
            float Box(float2 p, float2 halfSize, float2 pixel)
            {
                float2 edge = saturate((halfSize - abs(p)) / max(pixel, 1e-5) + 0.5);
                return edge.x * edge.y;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionHCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionLS = (output.positionWS - TransformObjectToWorld(float3(0, 0, 0))) / max(_ModelScale, 0.01);
                output.normalLS = output.normalWS;
                if (_ObjectSpace > 0.5)
                {
                    // Vagon dönse de desen gövdeye yapışık kalır; model ölçeği hesaba katılmaz
                    float3 axisX = normalize(TransformObjectToWorldDir(float3(1, 0, 0), false));
                    float3 axisY = normalize(TransformObjectToWorldDir(float3(0, 1, 0), false));
                    float3 axisZ = normalize(TransformObjectToWorldDir(float3(0, 0, 1), false));
                    float3 local = output.positionLS;
                    output.positionLS = float3(dot(local, axisX), dot(local, axisY), dot(local, axisZ));
                    output.normalLS = float3(dot(output.normalWS, axisX), dot(output.normalWS, axisY), dot(output.normalWS, axisZ));
                }
                return output;
            }

            // Metalde yansıyan uzay: altta karanlık, ufukta soğuk şerit, arkada mavi bulutsu
            float3 SpaceReflection(float3 dir, float3 backDir)
            {
                float3 env = lerp(float3(0.010, 0.012, 0.020), float3(0.10, 0.15, 0.24), smoothstep(-0.4, 0.8, dir.y));
                float strip = (dir.y - 0.22) * 5.0;
                env += _BackColor.rgb * (exp(-strip * strip) * 0.55);
                float nebula = saturate(dot(dir, backDir));
                nebula *= nebula;
                return env + _BackColor.rgb * (nebula * nebula * 0.9);
            }

            // Bir ışık şeridinden (X boyunca uzanır) yüzeye düşen ışık
            float Spill(float3 toLight, float3 normalWS, float range)
            {
                float d2 = dot(toLight, toLight);
                float facing = saturate(dot(normalWS, toLight * rsqrt(max(d2, 1e-4))) * 0.7 + 0.3);
                return facing / (1.0 + d2 / (range * range) * 2.0 + d2 * d2 / (range * range * range * range) * 2.0);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = normalize(GetCameraPositionWS() - input.positionWS);
                float3 p = input.positionLS;

                // Yüzeyin baktığı eksene göre düzlem koordinatı
                float3 a = abs(normalize(input.normalLS));
                float2 uv = a.y > max(a.x, a.z) ? p.xz : (a.z > a.x ? p.xy : p.zy);
                float2 pixel = max(fwidth(p.xz), fwidth(p.xy));
                pixel = max(pixel, fwidth(p.zy));

                // Kubbe ve çanak: düz izdüşüm yerine merkezden açılan dilim ve halkalar
                float squeeze = 1.0;
                float windowMask = _WindowWalls > 0.5 ? step(abs(n.y), 0.6) : 1.0;
                if (_RadialShape.z > 0.001)
                {
                    bool dome = abs(p.x) > _RadialCenters.x * 0.5;
                    float2 rel = dome
                        ? float2(p.x - sign(p.x) * _RadialCenters.x, p.z - _RadialCenters.y)
                        : float2(p.x - _RadialCenters.z, p.z - _RadialCenters.w);
                    float radius = length(rel);
                    float climb = dome ? atan2(radius, max(p.y - _RadialShape.y, 0.0)) * _RadialShape.x : radius;
                    // Çanakta pencere olmaz
                    windowMask = dome ? 1.0 : 0.0;
                    uv = float2((atan2(rel.y, rel.x) / 6.2831853 + 0.5) * _RadialShape.z, climb);
                    squeeze = max(radius * 6.2831853 / _RadialShape.z, 0.02);
                }

                // Paneller: derz çizgisi, panelden panele ton farkı, hafif aşınma
                float tone = 1.0;
                float finish = 0.5;
                float2 tilt = 0.0;
                float seam = 0.0;
                if (_PanelSize.x > 0.001)
                {
                    float2 g = uv / _PanelSize.xy;
                    float2 cell = floor(g);
                    float2 f = frac(g);
                    // Bazı paneller ortadan ikiye bölünür; tekdüze ızgara görüntüsü kırılır
                    float split = step(0.62, Hash21(cell + 5.0));
                    cell.x += split * step(0.5, f.x) * 0.5;
                    f.x = lerp(f.x, frac(f.x * 2.0), split);
                    float2 inside = (0.5 - abs(f - 0.5)) * _PanelSize.xy * float2((1.0 - 0.5 * split) * squeeze, 1.0);
                    float2 w = max(pixel, _LineWidth);
                    float2 lines2 = saturate((w - inside) / max(pixel, 1e-5) + 0.5) * (_LineWidth / w);
                    seam = max(lines2.x, lines2.y);
                    finish = Hash21(cell + 29.0);
                    tilt = float2(Hash21(cell + 3.0), Hash21(cell + 13.0)) - 0.5;
                    tone = lerp(1.0, 0.55 + 0.90 * Hash21(cell + 17.0), _PanelContrast);
                }
                float wear = ValueNoise(uv * 2.3) * 0.6 + ValueNoise(uv * 9.0 + 4.0) * 0.4;
                // Fırçalanmış metal izi; uzakta pikselden küçükse söner
                float brush = (ValueNoise(uv * float2(2.5, 26.0) + 7.0) - 0.5) * saturate(1.0 - max(pixel.x, pixel.y) * 24.0);
                wear += brush * 0.35 * _Metal;
                float3 albedo = _BaseColor.rgb * tone * (0.82 + 0.36 * wear) * (1.0 - 0.60 * seam);
                float gloss = saturate(_Smoothness * (0.65 + 0.7 * wear) * (1.0 - seam) * lerp(1.0, 0.55 + 0.9 * finish, _Metal));

                // Ana ışık (gölgeli)
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light key = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));
                float ndl = saturate(dot(n, key.direction));
                float3 direct = key.color * (ndl * key.shadowAttenuation * _KeyStrength);

                float3 backDir = normalize(_BackDir.xyz);

                // Soğuk arka ışık ve ortam: alt yüzeyler koyulaşır, hacim okunur
                float back = saturate(dot(n, backDir) * 0.8 + 0.2);
                float3 backLight = _BackColor.rgb * (back * back * _BackStrength);
                float grounding = lerp(0.45, 1.0, saturate((input.positionWS.y - TransformObjectToWorld(float3(0, 0, 0)).y) / max(_ModelScale, 0.01) * 0.9 + 0.63));
                float3 ambient = max(SampleSH(n), 0.0) * (_AmbientStrength * grounding);

                float3 h = normalize(key.direction + v);
                float specPower = exp2(3.0 + gloss * 7.0);
                float spec = pow(saturate(dot(n, h)), specPower) * gloss * (specPower + 8.0) * 0.008;
                float3 specular = key.color * (spec * ndl * key.shadowAttenuation);

                // Metal: dağınık ışık azalır, uzay yansıması artar; her panel biraz farklı açıyla yansıtır
                float3 mirror = reflect(-v, normalize(n + float3(tilt.x, 0.0, tilt.y) * (0.16 * _Metal)));
                float3 reflectTint = lerp(0.05, albedo * 1.5 + 0.04, _Metal);
                float3 reflection = SpaceReflection(mirror, backDir) * reflectTint * (_Metal * (0.5 + 1.6 * gloss) * grounding);
                float sheen = saturate(dot(mirror, key.direction));
                sheen *= sheen;
                sheen *= sheen * sheen;
                reflection += key.color * reflectTint * (sheen * _Metal * gloss * 0.55 * key.shadowAttenuation);

                float fresnel = pow(1.0 - saturate(dot(n, v)), 4.0);
                float3 rim = _BackColor.rgb * (fresnel * _RimStrength * (0.3 + back));

                // Pencereler: küçük ve seyrek; istasyonun büyüklüğünü okutan ölçek ipucu
                float3 glow = _EmissionColor.rgb;
                if (dot(_WindowColor.rgb, 1.0) > 0.001)
                {
                    float2 size = float2(0.11, 0.25);
                    float2 wg = uv / size;
                    float2 id = floor(wg);
                    float block = windowMask * step(0.52, Hash21(floor(float2(id.x / 9.0, id.y)) + 3.7));
                    float litMask = step(1.0 - _WindowLit, Hash21(id + 41.0));
                    float shape = Box((frac(wg) - 0.5) * size, float2(0.032, 0.020), pixel);
                    // Uzakta pencere pikselden küçükse titremesin diye enerjisi korunarak yumuşatılır
                    shape *= saturate(0.040 / max(max(pixel.x, pixel.y), 0.040));
                    albedo *= 1.0 - 0.7 * shape * block;
                    glow += _WindowColor.rgb * (shape * block * litMask * (0.5 + 0.5 * Hash21(id + 9.0)));
                }

                // Işık şeritlerinin çevreye sızan ışığı
                float edgeX = p.x - _SpillEdgeX.x;
                float3 toEdge = float3(-sign(edgeX) * max(abs(edgeX) - _SpillEdgeX.y, 0.0), _SpillEdge.x - p.y, _SpillEdge.y - p.z);
                float doorX = p.x - _SpillDoorsX.x;
                float lampX = (frac(doorX / _SpillDoorsX.z + _SpillDoorsPhase) - 0.5) * _SpillDoorsX.z;
                float3 toDoor = float3(-sign(lampX) * max(abs(lampX) - _SpillDoorsX.w, 0.0), _SpillDoors.x - p.y, _SpillDoors.y - p.z);
                float doors = Spill(toDoor, n, _SpillDoors.z) * _SpillDoors.w * step(abs(doorX), _SpillDoorsX.y);
                float edge = Spill(toEdge, n, _SpillEdge.z) * _SpillEdge.w;
                float beacon = 0.0;
                if (_SpillPoint.w > 0.001)
                {
                    beacon = Spill(_SpillPoint.xyz - p, n, _SpillPoint.w);
                }
                float3 spill = _SpillColor.rgb * (doors + edge + beacon);

                float3 color = albedo * ((direct + ambient + backLight) * (1.0 - 0.45 * _Metal) + spill) + reflection + specular + rim + glow;
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            float4 ShadowVert(float4 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target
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

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half4 DepthFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
