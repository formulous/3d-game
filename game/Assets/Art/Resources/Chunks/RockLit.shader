Shader "Game/RockLit"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.5, 0.5, 0.5, 1)
        _SpeckColor ("Speck", Color) = (0, 0, 0, 0)
        _EmisColor ("Emission", Vector) = (0, 0, 0, 0)
        _BodyLift ("Body Lift", Vector) = (0, 0, 0, 0)
        _Kind ("Kind", Float) = 0
        _Grain ("Grain", Float) = 0
        _Gloss ("Gloss", Float) = 0
        _LineStrength ("Line Strength", Float) = 0.45
        _WarpAmp ("Warp Amount", Float) = 1
        _Damage ("Damage", Float) = 0
        _Aim ("Aim", Float) = 0
        _AimStrength ("Aim Strength", Float) = 0.7
        _Anchor ("Anchor", Vector) = (0, 0, 0, 0)
        _Iris ("Iridescence", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _SpeckColor;
            half4 _EmisColor;
            half4 _BodyLift;
            float _Kind;
            float _Grain;
            float _Gloss;
            float _LineStrength;
            float _WarpAmp;
            float _Damage;
            float _Aim;
            float _AimStrength;
            float4 _Anchor;
            float _Iris;
        CBUFFER_END

        float RkHash3(float3 p)
        {
            p = frac(p * float3(0.1031, 0.1030, 0.0973));
            p += dot(p, p.yxz + 33.33);
            return frac((p.x + p.y) * p.z);
        }

        float RkHash2(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float RkNoise3(float3 x)
        {
            float3 i = floor(x);
            float3 f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            float a = lerp(lerp(RkHash3(i), RkHash3(i + float3(1, 0, 0)), f.x), lerp(RkHash3(i + float3(0, 1, 0)), RkHash3(i + float3(1, 1, 0)), f.x), f.y);
            float b = lerp(lerp(RkHash3(i + float3(0, 0, 1)), RkHash3(i + float3(1, 0, 1)), f.x), lerp(RkHash3(i + float3(0, 1, 1)), RkHash3(i + float3(1, 1, 1)), f.x), f.y);
            return lerp(a, b, f.z);
        }

        float RkNoise2(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(RkHash2(i), RkHash2(i + float2(1, 0)), f.x), lerp(RkHash2(i + float2(0, 1)), RkHash2(i + float2(1, 1)), f.x), f.y);
        }

        float3 RkAnchor()
        {
            return _Anchor.w > 0.5 ? _Anchor.xyz : TransformObjectToWorld(float3(0, 0, 0));
        }

        float3 RkWarp(float3 anchor, float3 local)
        {
            float3 p = anchor + local;
            float3 d;
            d.x = (RkNoise3(p * 0.8 + float3(3.1, 0, 0)) - 0.5) * 0.07 + (RkNoise3(p * 2.3 + float3(9.2, 0, 0)) - 0.5) * 0.024;
            d.y = (RkNoise3(p * 0.8 + float3(0, 7.7, 0)) - 0.5) * 0.056 + (RkNoise3(p * 2.3 + float3(0, 4.1, 0)) - 0.5) * 0.024;
            d.z = (RkNoise3(p * 0.8 + float3(0, 0, 5.3)) - 0.5) * 0.07 + (RkNoise3(p * 2.3 + float3(0, 0, 6.6)) - 0.5) * 0.024;
            float y0 = anchor.y - 0.5;
            float band = floor((p.y - y0) * 2.0 - 0.74) + 2.0 * round(y0);
            float k = 0.07 * (0.5 + RkNoise3(float3(p.x * 0.45, band * 1.7, p.z * 0.45)));
            d.x += (RkHash2(float2(band, 17.0)) - 0.5) * k;
            d.z += (RkHash2(float2(band, 5.0)) - 0.5) * k;
            return d * _WarpAmp;
        }

        float3 RkPosition(float3 positionOS, float warpFlag)
        {
            float3 offset = warpFlag > 0.5 ? RkWarp(RkAnchor(), positionOS) : float3(0, 0, 0);
            return TransformObjectToWorld(positionOS + offset);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 data : COLOR;
                float4 local : TEXCOORD2;
                float4 site : TEXCOORD3;
                float2 uv : TEXCOORD4;
            };

            float _UgMode;
            float4 _UgLamp;
            float4 _UgLampColor;
            float4 _UgCavern;
            float4 _UgCavernColor;
            float4 _UgSpill;
            float4 _UgSpillColor;
            float4 _UgLeak;
            float4 _UgLeakSpan;
            float4 _UgShafts[8];
            float _UgShaftCount;

            float RkVoro(float2 p)
            {
                float2 n = floor(p);
                float2 f = frac(p);
                float2 mg = float2(0, 0);
                float2 mr = float2(0, 0);
                float md = 8.0;
                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2(i, j);
                        float2 o = float2(RkHash2(n + g), RkHash2(n + g + 17.3));
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < md)
                        {
                            md = d;
                            mr = r;
                            mg = g;
                        }
                    }
                }
                md = 8.0;
                for (int j2 = -2; j2 <= 2; j2++)
                {
                    for (int i2 = -2; i2 <= 2; i2++)
                    {
                        float2 g = mg + float2(i2, j2);
                        float2 o = float2(RkHash2(n + g), RkHash2(n + g + 17.3));
                        float2 r = g + o - f;
                        float2 dr = mr - r;
                        if (dot(dr, dr) > 0.00001) md = min(md, dot(0.5 * (mr + r), normalize(r - mr)));
                    }
                }
                return md;
            }

            float RkGrain(int id, float2 uv)
            {
                if (id == 0)
                {
                    float2 p = uv * 5.0;
                    float2 i = floor(p);
                    float2 f = frac(p);
                    float2 c = float2(RkHash2(i + 3.1), RkHash2(i + 7.7)) * 0.6 + 0.2;
                    return step(0.74, RkHash2(i + 1.3)) * (1.0 - smoothstep(0.05, 0.13, length(f - c))) * 0.7;
                }
                if (id == 1)
                {
                    float y = uv.y * 4.0 + RkNoise2(float2(uv.x * 3.0, 0.0)) * 0.5;
                    return 1.0 - smoothstep(0.0, 0.09, abs(frac(y) - 0.5));
                }
                if (id == 2) return 1.0 - smoothstep(0.0, 0.05, RkVoro(uv * 3.2));
                if (id == 3)
                {
                    float x = uv.x * 6.0 + RkNoise2(float2(uv.y * 2.0, 0.0)) * 0.35;
                    float l = 1.0 - smoothstep(0.0, 0.11, abs(frac(x) - 0.5));
                    float br = step(0.72, RkHash2(float2(floor(x + 0.5), floor(uv.y * 3.0))));
                    float yb = 1.0 - smoothstep(0.0, 0.035, abs(frac(uv.y * 3.0) - 0.5));
                    return max(l, yb * br);
                }
                if (id == 4 || id == 5)
                {
                    float k = id == 4 ? 1.0 : 1.8;
                    float w = uv.y * 2.6 * k + 2.2 * RkNoise2(uv * 1.1 * k) + 0.8 * RkNoise2(uv * 2.7 * k + 5.0);
                    return 1.0 - smoothstep(0.0, id == 4 ? 0.16 : 0.11, abs(frac(w) - 0.5));
                }
                if (id == 7) return 1.0 - smoothstep(0.0, 0.035, RkVoro(uv * 1.7 + 4.0));
                if (id == 8) return (1.0 - smoothstep(0.0, 0.045, RkVoro(uv * 2.1 + 9.0))) * smoothstep(0.3, 0.55, RkNoise2(uv * 0.9 + 2.0));
                return 0.0;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 anchor = RkAnchor();
                output.positionWS = RkPosition(input.positionOS.xyz, input.color.a);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.data = input.color;
                output.local = float4(input.positionOS.xyz, dot(floor(anchor + 0.5), float3(1.0, 57.0, 113.0)));
                output.site = float4(anchor + input.positionOS.xyz, 0);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dx = ddx(input.positionWS);
                float3 dy = ddy(input.positionWS);
                half3 vn = normalize(input.normalWS);
                half3 n = normalize(cross(dy, dx));
                if (dot(n, vn) < 0.0) n = -n;
                if (input.data.a < 0.5) n = vn;

                half ao = input.data.r;
                half h = input.data.g;
                bool body = input.data.b > 0.5;
                int kind = (int)(_Kind + 0.5);
                int gid = (int)(_Grain + 0.5);
                float seed = frac(input.local.w * 0.0137) * 10.0;
                half gloss = body ? _Gloss * 0.35 : _Gloss;
                float crack = saturate(_Damage) * 3.0;

                float3 l = input.local.xyz;
                float3 m = abs(l);
                float2 uv;
                float2 uo;
                float te;
                if (m.x > m.y && m.x > m.z) { uv = l.zy; uo = input.site.zy; te = max(m.y, m.z); }
                else if (m.y > m.z) { uv = l.xz; uo = input.site.xz; te = max(m.x, m.z); }
                else { uv = l.xy; uo = input.site.xy; te = max(m.x, m.y); }

                half3 albedo = _BaseColor.rgb * input.uv.x;
                half3 emis = half3(0, 0, 0);
                half glow = 0;

                if (body) albedo += _BodyLift.rgb;
                if (kind == 0 && body)
                {
                    float g = RkGrain(gid, uo);
                    float g2 = RkGrain(gid, uo + float2(0.012, 0.018));
                    albedo *= 1.0 - (gid == 7 ? -0.5 : 0.55) * g;
                    albedo += saturate(g2 - g) * (0.02 + 0.3 * albedo);
                    if (gid == 7)
                    {
                        albedo *= 0.8 + 0.45 * floor(RkNoise2(uo * 1.7 + 4.0) * 3.0) / 3.0;
                        emis += half3(0.25, 0.8, 0.9) * g * 0.1;
                    }
                    if (gid == 8) emis += half3(1.0, 0.3, 0.05) * g * (0.75 + 0.25 * sin(_Time.y * 1.3 + uo.x * 2.0 + uo.y));
                    if (gid == 5) emis += half3(0.5, 0.14, 0.8) * g * 0.3;
                    if (gid == 6) albedo *= 0.7 + 0.9 * RkNoise2(uo * 3.0);
                }
                if (_SpeckColor.a > 0.0)
                {
                    float3 cell = floor((l - vn * 0.012) * 30.0 + 15.0);
                    float speckAmount = _SpeckColor.a * 0.3;
                    if (kind == 0) speckAmount *= 1.6 * smoothstep(0.5, 0.72, RkNoise3(input.site.xyz * 2.6 + 11.0));
                    if (RkHash3(cell + input.local.w) < speckAmount)
                    {
                        albedo = _SpeckColor.rgb;
                        glow = 0.12;
                    }
                }
                float lineMask = 0;
                float vein = 0;
                if (body)
                {
                    if (crack > 0.3)
                    {
                        float2 cu = uv + (float2(RkHash2(float2(seed, 1.0)), RkHash2(float2(seed, 2.0))) - 0.5) * 0.2;
                        float e = RkVoro(cu * 4.2 + seed * 3.0);
                        float reach = 0.08 + crack * 0.15;
                        float cl = (1.0 - smoothstep(0.0, 0.016 + 0.01 * crack, e)) * (1.0 - smoothstep(reach - 0.1, reach, length(cu)));
                        albedo = lerp(albedo, albedo * 0.1 + 0.004, cl * 0.9);
                    }
                    lineMask = 1.0 - smoothstep(0.003, 0.019, 0.5 - te + (RkNoise2(uo * 11.0) - 0.5) * 0.014);
                    float strength = (kind == 0 && gid == 6) ? 0.0 : _LineStrength;
                    float lum = dot(albedo, half3(0.333, 0.333, 0.333));
                    half3 lineColor = lum < 0.05 ? albedo * 2.2 + 0.035 : albedo * 0.3;
                    albedo = lerp(albedo, lineColor, lineMask * strength);
                    if (_Aim > 0.0)
                    {
                        float am = (1.0 - smoothstep(0.006, 0.03, 0.5 - te)) * _Aim * _AimStrength;
                        albedo = lerp(albedo, albedo * 1.7 + 0.07, am);
                    }
                    if (kind == 0) vein = (1.0 - smoothstep(0.0, 0.012, RkVoro(uo * 2.3 + 3.0))) * smoothstep(0.45, 0.6, RkNoise2(uo * 1.3 + 8.0));
                }
                {
                    float st = RkNoise2(input.site.xy * float2(2.4, 7.0) + input.site.z * 5.0);
                    float st2 = RkNoise2(input.site.zy * float2(8.0, 3.0) + input.site.x * 4.0 + 7.0);
                    float tone = floor((st * 0.65 + st2 * 0.35) * 4.0) / 4.0;
                    albedo *= 0.9 + 0.2 * tone;
                }

                half3 v = normalize(_WorldSpaceCameraPos - input.positionWS);
                half occ = lerp(0.3, 1.0, ao);

                if (_UgMode > 0.5)
                {
                    float3 toLamp = _UgLamp.xyz - input.positionWS;
                    float lampDist = max(0.001, length(toLamp));
                    half3 ld = toLamp / lampDist;
                    float lampAtt = saturate(1.0 - lampDist / max(0.01, _UgLamp.w));
                    lampAtt *= lampAtt;
                    float ndl = dot(n, ld);
                    float lampFacing = saturate(ndl) * 0.7 + 0.3;
                    float3 light = _UgLampColor.rgb * (lampAtt * lampFacing) + _UgLampColor.a;
                    float cavern = smoothstep(_UgCavern.x - 0.5, _UgCavern.x + 1.5, input.positionWS.z) * _UgCavern.y;
                    float sky = 0.72 + 0.28 * n.y + 0.08 * n.x;
                    float shaft = 0;
                    if (cavern > 0.0)
                    {
                        for (int i = 0; i < 8; i++)
                        {
                            if (i >= _UgShaftCount) break;
                            float4 s = _UgShafts[i];
                            float2 off = (input.positionWS.xz - s.xy) / max(0.5, s.z);
                            float k = dot(off, off);
                            shaft += s.w * exp(-k * 1.6) * (0.5 + 0.5 * saturate(n.y) + 0.25 * saturate(-n.y));
                            shaft += s.w * 2.5 * saturate(-n.y - 0.5) * saturate(1.0 - k * 9.0);
                        }
                    }
                    light += _UgCavernColor.rgb * (cavern * sky + saturate(cavern) * shaft);
                    float3 toSpill = _UgSpill.xyz - input.positionWS;
                    float spillAtt = saturate(1.0 - length(toSpill) / max(0.01, _UgSpill.w));
                    light += _UgSpillColor.rgb * (spillAtt * spillAtt * (1.0 - cavern));
                    light = min(light, 1.6) * occ;

                    half3 hv = normalize(ld + v);
                    half ndh = saturate(dot(n, hv));
                    half ndv = saturate(dot(n, v));
                    half3 lampSpec = _UgLampColor.rgb * lampAtt;
                    half3 env = _UgCavernColor.rgb * saturate(cavern) * 0.6 + lampSpec * 0.3 + _UgLampColor.a;
                    float3 lit;
                    if (kind == 1)
                    {
                        half3 r = reflect(-v, n);
                        half sky2 = smoothstep(-0.3, 0.8, r.y) * 0.8 + 0.2 * RkNoise2(r.xz * 3.0);
                        half sp = pow(ndh, lerp(10.0, 120.0, gloss));
                        lit = albedo * light * lerp(1.0, 0.6, gloss) + albedo * lampSpec * sp * (0.5 + 2.0 * gloss) * occ + albedo * env * sky2 * (0.3 + 1.0 * gloss) * occ;
                    }
                    else if (kind == 2 || kind == 4)
                    {
                        half3 a2 = lerp(albedo * 0.62, albedo * 1.05 + 0.04, h);
                        half fr = pow(1.0 - ndv, 2.5);
                        half back = saturate(-ndl);
                        lit = a2 * (light * 1.1 + lampSpec * back * 0.3 * occ) + a2 * (lampSpec + env) * fr * 0.5 + lampSpec * pow(ndh, 180.0) * gloss * 0.4;
                        if (kind == 4)
                        {
                            half3 ec = _EmisColor.rgb;
                            if (_Iris > 0.5) ec *= 0.55 + 0.45 * cos(6.2832 * (h * 0.8 + dot(input.site.xyz, float3(0.9, 0.7, 1.1)) + ndv * 0.6 + float3(0.0, 0.33, 0.67)));
                            emis += ec * (0.5 + 0.5 * h) * input.uv.y * (0.85 + 0.15 * sin(_Time.y * 2.0 + seed * 4.0));
                        }
                    }
                    else
                    {
                        lit = albedo * (light + glow) + lampSpec * pow(ndh, 50.0) * gloss * 0.6 * occ;
                        if (kind == 5 && gloss > 0.6) lit += _SpeckColor.rgb * lampSpec * pow(1.0 - ndv, 3.0) * 0.12;
                    }
                    if (kind == 5 && glow > 0.0 && gloss > 0.6) emis += _SpeckColor.rgb * 0.5;
                    lit += emis;
                    if (body && kind == 0 && _UgLeak.z > 0.0 && input.positionWS.z < _UgLeak.x + _UgLeak.w - 0.6)
                    {
                        float near = pow(saturate((input.positionWS.z - _UgLeak.x + _UgLeak.y) / max(0.01, _UgLeak.y)), max(0.05, _UgLeakSpan.z));
                        near *= smoothstep(_UgLeakSpan.x - 0.5, _UgLeakSpan.x + 2.0, input.positionWS.x) * (1.0 - smoothstep(_UgLeakSpan.y - 2.0, _UgLeakSpan.y + 0.5, input.positionWS.x));
                        float inside = smoothstep(_UgLeak.x + 0.1, _UgLeak.x + 0.9, input.positionWS.z);
                        lit += _UgCavernColor.rgb * (min(_UgLeak.z, 1.5) * (lineMask * 0.28 + vein * 0.16) * near * lerp(1.0, 0.12, inside));
                    }
                    float haze = (1.0 - exp(-length(_WorldSpaceCameraPos - input.positionWS) * _UgCavern.z)) * saturate(cavern);
                    lit = lerp(lit, _UgCavernColor.rgb * _UgCavern.w, haze);
                    return half4(lit, 1);
                }

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndl2 = saturate(dot(n, mainLight.direction));
                half3 ambient = half3(0.42, 0.43, 0.46) * (0.7 + 0.3 * n.y);
                half3 lit2 = (ambient + mainLight.color * ndl2 * mainLight.shadowAttenuation * 0.75) * occ;
                half3 hv2 = normalize(mainLight.direction + v);
                half3 outc = albedo * lit2 + mainLight.color * pow(saturate(dot(n, hv2)), lerp(12.0, 90.0, gloss)) * gloss * (kind == 1 ? albedo * 1.5 : half3(0.4, 0.4, 0.4));
                if (kind == 4) outc += _EmisColor.rgb * (0.5 + 0.5 * h) * input.uv.y;
                return half4(outc, 1);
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

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = RkPosition(input.positionOS.xyz, input.color.a);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 frag() : SV_Target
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
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformWorldToHClip(RkPosition(input.positionOS.xyz, input.color.a));
            }

            half4 frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
