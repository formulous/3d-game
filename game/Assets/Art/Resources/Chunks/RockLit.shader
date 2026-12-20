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
        _Open ("Open Faces", Float) = 0
        _Chamfer ("Chamfer", Float) = 1
        _Shell ("Shell Surface", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _EmisColor;
            half4 _BodyLift;
            float _Kind;
            float _Grain;
            float _Gloss;
            float _LineStrength;
            float _WarpAmp;
            float _AimStrength;
            float _Iris;
            float _Chamfer;
            float _Shell;
        CBUFFER_END

        UNITY_INSTANCING_BUFFER_START(RkProps)
            UNITY_DEFINE_INSTANCED_PROP(half4, _SpeckColor)
            UNITY_DEFINE_INSTANCED_PROP(float, _Damage)
            UNITY_DEFINE_INSTANCED_PROP(float, _Aim)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Anchor)
            UNITY_DEFINE_INSTANCED_PROP(float, _Open)
        UNITY_INSTANCING_BUFFER_END(RkProps)
        #define _SpeckColor UNITY_ACCESS_INSTANCED_PROP(RkProps, _SpeckColor)
        #define _Damage UNITY_ACCESS_INSTANCED_PROP(RkProps, _Damage)
        #define _Aim UNITY_ACCESS_INSTANCED_PROP(RkProps, _Aim)
        #define _Anchor UNITY_ACCESS_INSTANCED_PROP(RkProps, _Anchor)
        #define _Open UNITY_ACCESS_INSTANCED_PROP(RkProps, _Open)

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

        float RkOpenBit(float index)
        {
            return fmod(floor(_Open / exp2(index) + 0.01), 2.0);
        }

        float3 RkChamfer(float3 anchor, float3 p)
        {
            if (_Open < 0.5 || _Chamfer <= 0.0) return p;
            float3 s = sign(p);
            float3 open = float3(RkOpenBit(s.x > 0.0 ? 0.0 : 1.0), RkOpenBit(s.y > 0.0 ? 2.0 : 3.0), RkOpenBit(s.z > 0.0 ? 4.0 : 5.0));
            float r = (0.17 + 0.25 * RkHash3(floor((anchor + p) * 4.0 + 0.5))) * _Chamfer;
            float3 a = abs(p);
            float3 hit = open * step(0.5 - r, a);
            if (hit.x + hit.y + hit.z < 1.5)
            {
                float3 face = open * step(0.499, a);
                if (face.x + face.y + face.z > 0.5 && max(a.x, max(a.y, a.z)) > 0.499 && (a.x < 0.3 || face.x > 0.5) && (a.y < 0.3 || face.y > 0.5) && (a.z < 0.3 || face.z > 0.5))
                    p += s * face * (RkHash3(floor((anchor + p) * 4.0 + 0.5) + 7.0) - 0.62) * 0.16 * _Chamfer;
                return p;
            }
            float3 q = lerp(p, s * (0.5 - r), hit);
            float3 d = p - q;
            return q + d * (r / max(0.0001, length(d)));
        }

        float3 RkPosition(float3 positionOS, float warpFlag)
        {
            if (warpFlag < 0.5 || _Shell > 0.5) return TransformObjectToWorld(positionOS);
            if (warpFlag > 1.5)
            {
                float3 sg = sign(positionOS);
                float3 closed = _Open > 0.5 ? 1.0 - float3(RkOpenBit(sg.x > 0.0 ? 0.0 : 1.0), RkOpenBit(sg.y > 0.0 ? 2.0 : 3.0), RkOpenBit(sg.z > 0.0 ? 4.0 : 5.0)) : float3(0, 0, 0);
                return TransformObjectToWorld(sg * lerp(0.2, 0.5, closed));
            }
            float3 anchor = RkAnchor();
            return TransformObjectToWorld(RkChamfer(anchor, positionOS) + RkWarp(anchor, positionOS));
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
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
            float4 _LookFog;
            float4 _LookShaft;
            float4 _LookGlows[8];
            float4 _LookGlowColors[8];
            float _LookGlowCount;
            float4 _LookAmbientSky;
            float4 _LookAmbientGround;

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
                    float y = uv.y * 3.0 + RkNoise2(float2(uv.x * 1.3, 0.0)) * 0.22;
                    float broken = smoothstep(0.3, 0.45, RkNoise2(float2(uv.x * 1.7, floor(y + 0.5) * 3.1)));
                    return (1.0 - smoothstep(0.0, 0.03, abs(frac(y) - 0.5))) * broken * 0.8;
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
                    float k = id == 4 ? 1.25 : 1.9;
                    float e = RkVoro(float2(uv.x * 0.7, uv.y) * k + 2.0);
                    return (1.0 - smoothstep(0.0, 0.028, e)) * smoothstep(0.25, 0.5, RkNoise2(uv * 0.8 + 6.0));
                }
                if (id == 7) return 1.0 - smoothstep(0.0, 0.035, RkVoro(uv * 1.7 + 4.0));
                if (id == 8) return (1.0 - smoothstep(0.0, 0.045, RkVoro(uv * 2.1 + 9.0))) * smoothstep(0.3, 0.55, RkNoise2(uv * 0.9 + 2.0));
                return 0.0;
            }

            float3 RkFacet(float2 p)
            {
                float2 n = floor(p);
                float2 f = frac(p);
                float md = 8.0;
                float2 id = float2(0, 0);
                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2(i, j);
                        float2 o = float2(RkHash2(n + g + 31.7), RkHash2(n + g + 5.1));
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < md)
                        {
                            md = d;
                            id = n + g;
                        }
                    }
                }
                return float3(RkHash2(id + 2.3), RkHash2(id + 9.1), RkHash2(id + 4.7));
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 anchor = RkAnchor();
                output.positionWS = RkPosition(input.positionOS.xyz, input.color.b > 0.25 && input.color.b < 0.75 ? 2.0 : input.color.a);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.data = input.color;
                output.local = float4(input.positionOS.xyz, dot(floor(anchor + 0.5), float3(1.0, 57.0, 113.0)));
                output.site = float4(anchor + input.positionOS.xyz, 0);
                output.uv = input.uv;
                if (_Shell > 0.5)
                {
                    output.data = half4(1, 0, 1, 0);
                    output.local = float4(input.normalOS * 0.3, 0);
                    output.site = float4(output.positionWS, 0);
                    output.uv = float2(1, 0);
                }
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 dx = ddx(input.positionWS);
                float3 dy = ddy(input.positionWS);
                half3 vn = normalize(input.normalWS);
                half3 n = normalize(cross(dy, dx));
                if (dot(n, vn) < 0.0) n = -n;
                if (input.data.a < 0.5) n = vn;

                half ao = input.data.r;
                half h = input.data.g;
                bool body = input.data.b > 0.75;
                bool backing = input.data.b > 0.25 && !body;
                int kind = (int)(_Kind + 0.5);
                int gid = (int)(_Grain + 0.5);
                float seed = frac(input.local.w * 0.0137) * 10.0;
                half gloss = body ? _Gloss * 0.35 : _Gloss;
                float crack = saturate(_Damage) * 3.0;

                float3 l = input.local.xyz;
                float3 m = body ? abs(l) : abs(TransformWorldToObjectNormal(vn));
                float2 uv;
                float2 uo;
                float te;
                if (m.x > m.y && m.x > m.z) { uv = l.zy; uo = input.site.zy; te = max(m.y, m.z); }
                else if (m.y > m.z) { uv = l.xz; uo = input.site.xz; te = max(m.x, m.z); }
                else { uv = l.xy; uo = input.site.xy; te = max(m.x, m.y); }

                half3 albedo = _BaseColor.rgb * input.uv.x;
                if (backing) albedo = albedo * 0.5 + 0.006;
                half3 emis = half3(0, 0, 0);
                half glow = 0;

                if (body) albedo += _BodyLift.rgb;
                float camDist = length(_WorldSpaceCameraPos - input.positionWS);
                if (kind == 0 && body)
                {
                    float3 facet = RkFacet(uo * 2.3 + 0.37);
                    float3 tu = m.x > m.y && m.x > m.z ? float3(0, 0, 1) : float3(1, 0, 0);
                    float3 tv = m.y >= m.x && m.y > m.z ? float3(0, 0, 1) : float3(0, 1, 0);
                    if (gid != 6) n = normalize(n + (TransformObjectToWorldDir(tu) * (facet.x - 0.5) + TransformObjectToWorldDir(tv) * (facet.y - 0.5)) * 0.75);
                    albedo *= 0.88 + 0.24 * facet.z;
                    albedo *= lerp(half3(1.1, 1.0, 0.88), half3(0.88, 1.0, 1.12), smoothstep(0.3, 0.7, RkNoise3(input.site.xyz * 0.33 + 3.0)));
                    float g = RkGrain(gid, uo);
                    float g2 = g;
                    UNITY_BRANCH if (camDist < 14.0) g2 = lerp(RkGrain(gid, uo + float2(0.012, 0.018)), g, smoothstep(10.0, 14.0, camDist));
                    if (gid == 7 || (gid == 8 && _EmisColor.x < 0.5))
                    {
                        float veinMask = smoothstep(0.45, 0.7, RkNoise2(uo * 0.55 + 2.0));
                        if (gid == 8) veinMask = 0.12 + 0.88 * veinMask;
                        g *= veinMask;
                        g2 *= veinMask;
                    }
                    albedo *= 1.0 - (gid == 7 ? -0.25 * (1.0 - smoothstep(6.0, 18.0, camDist)) : 0.55) * g;
                    albedo += saturate(g2 - g) * (0.02 + 0.3 * albedo);
                    if (gid == 7)
                    {
                        albedo *= 0.62 + 0.6 * floor(RkNoise2(uo * 1.7 + 4.0) * 3.0) / 3.0;
                        float patch = RkNoise3(input.site.xyz * 0.23 + 11.0);
                        albedo = lerp(albedo, albedo * half3(1.55, 0.78, 1.3), smoothstep(0.6, 0.74, patch));
                        albedo = lerp(albedo, albedo * half3(0.55, 1.0, 0.95), smoothstep(0.48, 0.3, patch));
                        emis += half3(0.25, 0.8, 0.9) * g * 0.1 * (1.0 - 0.8 * smoothstep(6.0, 18.0, camDist));
                        UNITY_BRANCH if (camDist < 9.5)
                        {
                            float2 sc = floor(uo * 34.0);
                            float sh = RkHash2(sc + 5.1);
                            half3 sv = normalize(_WorldSpaceCameraPos - input.positionWS);
                            float tw = pow(saturate(sin(dot(sv, float3(41.0, 23.0, 37.0)) + sh * 62.8 + _Time.y * 1.5)), 10.0);
                            emis += lerp(half3(0.6, 0.95, 1.0), half3(1.0, 0.7, 0.95), frac(sh * 7.0)) * step(0.988, sh) * step(abs(frac(uo.x * 34.0) - 0.5) + abs(frac(uo.y * 34.0) - 0.5), 0.22) * tw * 1.6 * saturate(1.0 - camDist / 9.0);
                        }
                        {
                            float farC = smoothstep(7.0, 22.0, camDist);
                            float hue = RkNoise3(input.site.xyz * 0.09 + 31.0);
                            half3 wash = hue < 0.4 ? half3(0.1, 0.5, 0.6) : (hue < 0.62 ? half3(0.45, 0.2, 0.75) : half3(0.75, 0.3, 0.5));
                            emis += wash * (0.03 + 0.05 * facet.z) * (0.4 + 0.6 * farC);
                            albedo *= 1.0 + 0.6 * farC;
                        }
                        {
                            float se = RkVoro(uo * 0.27 + (RkNoise2(uo * 0.7) - 0.5) * 0.4 + 9.0);
                            float smask = smoothstep(0.45, 0.62, RkNoise3(input.site.xyz * 0.07 + 21.0));
                            float seam = (1.0 - smoothstep(0.0, 0.032, se)) * smask;
                            float seamCore = (1.0 - smoothstep(0.0, 0.01, se)) * smask;
                            half3 seamCol = lerp(half3(0.15, 0.85, 1.0), half3(0.7, 0.35, 1.0), smoothstep(0.35, 0.55, RkNoise3(input.site.xyz * 0.11 + 40.0)));
                            emis += seamCol * (seam * 0.4 + seamCore * 0.8);
                        }
                        float2 kp = uo * 2.6;
                        float2 kc = floor(kp);
                        float kcl = 0.0;
                        UNITY_BRANCH if (camDist < 16.0) kcl = smoothstep(0.62, 0.8, RkNoise2(kc * 0.37 + 29.0)) * (1.0 - smoothstep(9.0, 16.0, camDist));
                        UNITY_BRANCH if (RkHash2(kc + 41.7) < 0.4 * kcl)
                        {
                            float2 q = frac(kp) - 0.5 - (float2(RkHash2(kc + 3.3), RkHash2(kc + 8.8)) - 0.5) * 0.4;
                            float ang = RkHash2(kc + 12.1) * 3.14;
                            float2 rq = float2(q.x * cos(ang) - q.y * sin(ang), q.x * sin(ang) + q.y * cos(ang));
                            float sz = 0.14 + 0.16 * RkHash2(kc + 5.5);
                            float dd = abs(rq.x) * 1.9 + abs(rq.y);
                            float pick = RkHash2(kc + 77.0);
                            half3 kcol = pick < 0.45 ? half3(1.0, 0.55, 0.15) : (pick < 0.75 ? half3(1.0, 0.3, 0.65) : half3(0.62, 0.36, 1.0));
                            if (dd < sz)
                            {
                                albedo = kcol * 0.5;
                                emis += kcol * (rq.x + rq.y * 0.4 > 0.0 ? 1.5 : 0.8) * (0.85 + 0.15 * sin(_Time.y * 1.7 + pick * 20.0)) ;
                            }
                            else emis += kcol * 0.4 * saturate(1.0 - (dd - sz) / 0.45) * saturate(1.0 - (dd - sz) / 0.45);
                        }
                    }
                    if (gid == 8)
                    {
                        float nearK = 1.0 - smoothstep(5.0, 14.0, camDist);
                        if (_EmisColor.x > 0.5) emis += half3(1.0, 0.3, 0.05) * g * (1.0 + _EmisColor.x) * (0.75 + 0.25 * sin(_Time.y * 1.3 + uo.x * 2.0 + uo.y));
                        else
                        {
                            emis += half3(1.0, 0.3, 0.05) * g * 0.35 * nearK;
                            float se = RkVoro(uo * 0.24 + (RkNoise2(uo * 0.6) - 0.5) * 0.45 + 13.0);
                            float smask = smoothstep(0.4, 0.58, RkNoise3(input.site.xyz * 0.07 + 5.0));
                            float seam = (1.0 - smoothstep(0.0, 0.06, se)) * smask;
                            float seamCore = (1.0 - smoothstep(0.0, 0.022, se)) * smask;
                            float flow = 0.82 + 0.18 * sin(_Time.y * 0.9 + input.site.x * 0.5 + input.site.y * 0.7 + input.site.z * 0.4);
                            emis += (half3(1.0, 0.2, 0.02) * seam * 0.9 + half3(1.0, 0.78, 0.25) * seamCore * 1.4) * flow;
                            albedo *= 1.0 - 0.7 * seam;
                            float pn = RkNoise2(input.site.xz * 0.1 + 3.0);
                            float up = saturate(vn.y * 2.0 - 0.6);
                            float pool = smoothstep(0.69, 0.72, pn) * up;
                            float crust = smoothstep(0.02, 0.09, RkVoro(input.site.xz * 1.1 + _Time.y * 0.03));
                            emis += lerp(half3(1.0, 0.75, 0.22), half3(1.0, 0.2, 0.02), crust) * pool * (1.1 + 0.3 * flow);
                            albedo *= 1.0 - 0.9 * pool;
                            emis += half3(1.0, 0.28, 0.05) * smoothstep(0.5, 0.72, pn) * (1.0 - pool) * 0.1 * (0.5 + 0.9 * facet.z);
                        }
                    }
                    if (gid == 5) emis += half3(0.5, 0.14, 0.8) * g * 0.5;
                    if (gid == 4) emis += half3(0.55, 0.2, 0.95) * g * 0.4;
                    if (gid == 4 || gid == 5) albedo *= 0.75 + 0.5 * step(0.5, facet.z);
                    if (gid == 6) albedo *= 0.7 + 0.9 * RkNoise2(uo * 3.0);
                }
                if (_SpeckColor.a > 0.0 && kind != 0)
                {
                    float3 cell = floor((l - vn * 0.012) * 30.0 + 15.0);
                    if (RkHash3(cell + input.local.w) < _SpeckColor.a * 0.3)
                    {
                        albedo = _SpeckColor.rgb;
                        glow = 0.12;
                    }
                }
                if (_SpeckColor.a > 0.0 && kind == 0 && body)
                {
                    float2 gp = uo * 5.0;
                    float2 gc = floor(gp);
                    float cluster = smoothstep(0.62, 0.8, RkNoise2(gc * 0.31 + 17.0));
                    if (RkHash2(gc + 71.3) < _SpeckColor.a * 1.6 * cluster)
                    {
                        float2 q = frac(gp) - 0.5 - (float2(RkHash2(gc + 3.3), RkHash2(gc + 8.8)) - 0.5) * 0.4;
                        float ang = RkHash2(gc + 12.1) * 3.14;
                        float2 rq = float2(q.x * cos(ang) - q.y * sin(ang), q.x * sin(ang) + q.y * cos(ang));
                        float sz = 0.16 + 0.14 * RkHash2(gc + 5.5);
                        float dd = abs(rq.x) * 1.7 + abs(rq.y);
                        if (dd < sz)
                        {
                            albedo = _SpeckColor.rgb * (rq.x + rq.y * 0.4 > 0.0 ? 1.25 : 0.62) * (0.8 + 0.4 * step(0.0, rq.y));
                            glow = 0.1;
                        }
                        else if (dd < sz + 0.05) albedo *= 0.55;
                    }
                }
                float lineMask = 0;
                float vein = 0;
                if (!body && _Aim > 0.0) albedo = albedo * (1.0 + 0.3 * _Aim) + 0.02 * _Aim;
                {
                    if (crack > 0.3)
                    {
                        float2 cu = uv + (float2(RkHash2(float2(seed, 1.0)), RkHash2(float2(seed, 2.0))) - 0.5) * 0.2;
                        float e = RkVoro(cu * 4.2 + seed * 3.0);
                        float reach = 0.08 + crack * 0.15;
                        float cl = (1.0 - smoothstep(0.0, 0.016 + 0.01 * crack, e)) * (1.0 - smoothstep(reach - 0.1, reach, length(cu)));
                        albedo = lerp(albedo, albedo * 0.1 + 0.004, cl * 0.9);
                    }
                }
                if (body)
                {
                    UNITY_BRANCH if (camDist < 6.5) lineMask = (1.0 - smoothstep(0.002, 0.013, 0.5 - te + (RkNoise2(uo * 11.0) - 0.5) * 0.012)) * (1.0 - step(0.5, _Shell));
                    float lineNear = saturate(1.0 - camDist / 6.0);
                    float strength = (kind == 0 && gid == 6) ? 0.0 : _LineStrength;
                    float lum = dot(albedo, half3(0.333, 0.333, 0.333));
                    half3 lineColor = lum < 0.05 ? albedo * 2.2 + 0.035 : albedo * 0.3;
                    albedo = lerp(albedo, lineColor, lineMask * strength * lineNear);
                    if (_Aim > 0.0)
                    {
                        float am = (1.0 - smoothstep(0.006, 0.03, 0.5 - te)) * _Aim * _AimStrength + 0.08 * _Aim;
                        albedo = lerp(albedo, albedo * 1.7 + 0.07, am);
                    }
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
                    float lampFacing = saturate(ndl) * 0.82 + 0.18;
                    half3 lampColor = _UgLampColor.rgb * (_LookAmbientSky.a > 0.5 ? half3(1, 1, 1) : half3(1.12, 0.93, 0.7));
                    half3 ambSky = _LookAmbientSky.a > 0.5 ? _LookAmbientSky.rgb : half3(0.5, 0.85, 1.5);
                    half3 ambGround = _LookAmbientSky.a > 0.5 ? _LookAmbientGround.rgb : half3(1.1, 0.7, 0.5);
                    float3 light = lampColor * (lampAtt * lampFacing) + _UgLampColor.a * 1.5 * lerp(ambGround, ambSky, n.y * 0.5 + 0.5);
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
                            shaft += s.w * (exp(-k * 1.6) + 0.35 * exp(-k * 0.22)) * (0.5 + 0.5 * saturate(n.y) + 0.25 * saturate(-n.y)) + s.w * 1.6 * exp(-k * 3.5) * saturate(n.y);
                            shaft += s.w * 4.0 * saturate(-n.y - 0.2) * exp(-k * 1.2);
                        }
                    }
                    if (body && kind == 0 && gid <= 3 && cavern > 0.0)
                    {
                        float moss = smoothstep(0.48, 0.66, RkNoise3(input.site.xyz * float3(0.35, 0.9, 0.35) + 60.0)) * saturate(vn.y * 0.6 + 0.6) * saturate(cavern);
                        albedo = lerp(albedo, half3(0.16, 0.42, 0.3) * (0.7 + 0.6 * RkNoise2(uo * 3.0)), moss * 0.38);
                    }
                    light += _UgCavernColor.rgb * (cavern * sky);
                    light += (_LookShaft.a > 0.0 ? _LookShaft.rgb * (_LookShaft.a * 0.75) : _UgCavernColor.rgb) * (saturate(cavern) * shaft);
                    float3 toSpill = _UgSpill.xyz - input.positionWS;
                    float spillAtt = saturate(1.0 - length(toSpill) / max(0.01, _UgSpill.w));
                    light += _UgSpillColor.rgb * (spillAtt * spillAtt * (1.0 - cavern));
                    half3 glowSum = half3(0, 0, 0);
                    for (int gi = 0; gi < 8; gi++)
                    {
                        if (gi >= _LookGlowCount) break;
                        float3 tg = _LookGlows[gi].xyz - input.positionWS;
                        float gd = max(0.001, length(tg));
                        float ga = saturate(1.0 - gd / max(0.01, _LookGlows[gi].w));
                        ga *= ga;
                        half3 gcol = _LookGlowColors[gi].rgb;
                        if (kind != 0) gcol = lerp(gcol, dot(gcol, half3(0.3, 0.5, 0.2)).xxx, 0.75) * 0.7;
                        light += gcol * (ga * (0.35 + 0.65 * saturate(dot(n, tg / gd))));
                        glowSum += _LookGlowColors[gi].rgb * ga;
                    }
                    UNITY_BRANCH if (body && kind == 0 && glowSum.r + glowSum.g + glowSum.b > 0.002)
                    {
                        vein = (1.0 - smoothstep(0.0, 0.012, RkVoro(uo * 2.3 + 3.0))) * smoothstep(0.45, 0.6, RkNoise2(uo * 1.3 + 8.0));
                        emis += glowSum * (vein * (gid >= 7 ? 1.2 : (gid == 2 ? 0.8 : 0.2)) + lineMask * 0.12);
                    }
                    light = min(light, 2.6) * occ;

                    half3 hv = normalize(ld + v);
                    half ndh = saturate(dot(n, hv));
                    half ndv = saturate(dot(n, v));
                    half3 lampSpec = lampColor * lampAtt;
                    half3 env = _UgCavernColor.rgb * saturate(cavern) * 0.6 + lampSpec * 0.3 + _UgLampColor.a;
                    float3 lit;
                    if (kind == 1)
                    {
                        half3 r = reflect(-v, n);
                        half band = smoothstep(0.35, 0.6, r.y * 0.5 + 0.5 + 0.2 * RkNoise2(r.xz * 2.0)) * 0.7 + smoothstep(0.75, 0.9, abs(r.x)) * 0.5;
                        half sp = pow(ndh, lerp(14.0, 160.0, gloss));
                        half3 bright = lerp(albedo, half3(1, 1, 1), 0.35 * gloss);
                        lit = albedo * light * lerp(0.8, 0.4, gloss) + bright * lampSpec * sp * (1.0 + 5.0 * gloss) * occ + bright * (env + lampSpec * 0.35) * band * (0.3 + 0.8 * gloss) * occ + albedo * lampSpec * pow(1.0 - ndv, 3.0) * 0.6 * gloss;
                        lit *= 0.62 + 0.5 * step(0.5, frac(dot(n, half3(3.1, 5.3, 2.2)) * 1.7)) + 0.25 * pow(1.0 - ndv, 2.0);
                    }
                    else if (kind == 2 || kind == 4)
                    {
                        half3 a2 = lerp(albedo * 0.55, albedo * 1.1 + 0.05, h);
                        a2 *= 0.78 + 0.44 * step(0.5, frac(dot(n, half3(3.1, 5.3, 2.2)) + dot(v, half3(1.3, 0.7, 1.9))));
                        half fr = pow(1.0 - ndv, 2.5);
                        half back = saturate(-ndl);
                        lit = a2 * (light * 1.1 + lampSpec * (back * 0.5 + 0.3 * h) * occ) + lerp(a2, half3(1, 1, 1), 0.5) * (lampSpec + env) * fr * 0.7 + lampSpec * pow(ndh, 220.0) * gloss * 1.6;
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
                        if (kind == 5) lit += (albedo * 2.0 + 0.03) * lampSpec * (pow(1.0 - ndv, 2.0) * 0.5 + pow(ndh, 12.0) * 0.5) * gloss;
                        if (kind == 5 && gloss > 0.6) lit += _SpeckColor.rgb * lampSpec * pow(1.0 - ndv, 3.0) * 0.12;
                    }
                    if (kind == 5 && glow > 0.0 && gloss > 0.6) emis += _SpeckColor.rgb * 0.5;
                    lit += emis;
                    if (body && kind == 0 && _UgLeak.z > 0.0 && input.positionWS.z < _UgLeak.x + _UgLeak.w - 0.6)
                    {
                        float near = pow(saturate((input.positionWS.z - _UgLeak.x + _UgLeak.y) / max(0.01, _UgLeak.y)), max(0.05, _UgLeakSpan.z));
                        near *= smoothstep(_UgLeakSpan.x - 0.5, _UgLeakSpan.x + 2.0, input.positionWS.x) * (1.0 - smoothstep(_UgLeakSpan.y - 2.0, _UgLeakSpan.y + 0.5, input.positionWS.x));
                        float inside = smoothstep(_UgLeak.x + 0.1, _UgLeak.x + 0.9, input.positionWS.z);
                        if (vein == 0.0) vein = (1.0 - smoothstep(0.0, 0.012, RkVoro(uo * 2.3 + 3.0))) * smoothstep(0.45, 0.6, RkNoise2(uo * 1.3 + 8.0));
                        if (camDist >= 6.5) lineMask = (1.0 - smoothstep(0.002, 0.013, 0.5 - te + (RkNoise2(uo * 11.0) - 0.5) * 0.012)) * (1.0 - step(0.5, _Shell));
                        lit += _UgCavernColor.rgb * (min(_UgLeak.z, 1.5) * (lineMask * 0.28 + vein * 0.16) * near * lerp(1.0, 0.12, inside));
                    }
                    if (backing) lit *= 0.3;
                    float haze = (1.0 - exp(-length(_WorldSpaceCameraPos - input.positionWS) * _UgCavern.z)) * saturate(cavern);
                    if (_LookFog.a > 0.0) lit = lerp(lit, _LookFog.rgb * (kind == 0 && gid == 8 ? 0.55 + 1.6 * saturate((input.positionWS.y - _WorldSpaceCameraPos.y + 2.0) / 14.0) : 1.0), 1.0 - exp(-length(_WorldSpaceCameraPos - input.positionWS) * _LookFog.a));
                    else lit = lerp(lit, _UgCavernColor.rgb * _UgCavern.w, haze);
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
                float3 positionWS = RkPosition(input.positionOS.xyz, input.color.b > 0.25 && input.color.b < 0.75 ? 2.0 : input.color.a);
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
                return TransformWorldToHClip(RkPosition(input.positionOS.xyz, input.color.b > 0.25 && input.color.b < 0.75 ? 2.0 : input.color.a));
            }

            half4 frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
