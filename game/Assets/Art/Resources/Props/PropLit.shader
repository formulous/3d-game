Shader "Game/PropLit"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _EmisBoost ("Emission Boost", Float) = 1.3
        _Pulse ("Pulse", Float) = 0.12
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float _EmisBoost;
            float _Pulse;
        CBUFFER_END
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
                half4 color : COLOR;
                float2 uv : TEXCOORD2;
            };

            float _UgMode;
            float4 _UgLamp;
            float4 _UgLampColor;
            float4 _UgCavern;
            float4 _UgCavernColor;
            float4 _UgSpill;
            float4 _UgSpillColor;
            float4 _UgShafts[8];
            float _UgShaftCount;
            float4 _LookFog;

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 v = normalize(_WorldSpaceCameraPos - input.positionWS);
                half3 albedo = pow(abs(input.color.rgb), 2.2) * _Tint.rgb;
                half gloss = input.color.a;
                half metal = input.uv.x;
                half3 emis = albedo * input.uv.y * _EmisBoost * (1.0 - _Pulse + _Pulse * sin(_Time.y * 2.2 + input.positionWS.y * 3.0));
                half ndv = saturate(dot(n, v));
                emis *= 0.3 + 0.9 * ndv * ndv + 0.25 * saturate(n.y);

                if (_UgMode > 0.5)
                {
                    float3 toLamp = _UgLamp.xyz - input.positionWS;
                    float lampDist = max(0.001, length(toLamp));
                    half3 ld = toLamp / lampDist;
                    float lampAtt = saturate(1.0 - lampDist / max(0.01, _UgLamp.w));
                    lampAtt *= lampAtt;
                    float3 light = _UgLampColor.rgb * (lampAtt * (saturate(dot(n, ld)) * 0.7 + 0.3)) + _UgLampColor.a;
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
                            shaft += s.w * exp(-dot(off, off) * 1.6) * (0.5 + 0.5 * saturate(n.y));
                        }
                    }
                    light += _UgCavernColor.rgb * (cavern * sky + saturate(cavern) * shaft);
                    float3 toSpill = _UgSpill.xyz - input.positionWS;
                    float spillAtt = saturate(1.0 - length(toSpill) / max(0.01, _UgSpill.w));
                    light += _UgSpillColor.rgb * (spillAtt * spillAtt * (1.0 - cavern));
                    light = min(light, 1.6);
                    half3 lampSpec = _UgLampColor.rgb * lampAtt;
                    half ndh = saturate(dot(n, normalize(ld + v)));
                    half3 env = _UgCavernColor.rgb * saturate(cavern) * 0.6 + lampSpec * 0.3 + _UgLampColor.a;
                    half3 r = reflect(-v, n);
                    half sky2 = smoothstep(-0.3, 0.8, r.y);
                    float3 lit = albedo * light * lerp(1.0, 0.65, metal * gloss);
                    lit += lerp(half3(0.25, 0.25, 0.25), albedo * 1.6, metal) * lampSpec * pow(ndh, lerp(10.0, 110.0, gloss)) * gloss;
                    lit += albedo * env * sky2 * metal * (0.3 + gloss);
                    lit += emis + albedo * input.uv.y * pow(1.0 - ndv, 2.0) * 0.5;
                    float haze = (1.0 - exp(-length(_WorldSpaceCameraPos - input.positionWS) * _UgCavern.z)) * saturate(cavern) * (1.0 - saturate(input.uv.y));
                    if (_LookFog.a > 0.0) lit = lerp(lit, _LookFog.rgb, 1.0 - exp(-length(_WorldSpaceCameraPos - input.positionWS) * _LookFog.a));
                    else lit = lerp(lit, _UgCavernColor.rgb * _UgCavern.w, haze);
                    return half4(lit, 1);
                }

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndl = saturate(dot(n, mainLight.direction));
                half3 lit2 = half3(0.42, 0.43, 0.46) * (0.7 + 0.3 * n.y) + mainLight.color * ndl * mainLight.shadowAttenuation * 0.75;
                half ndh2 = saturate(dot(n, normalize(mainLight.direction + v)));
                half3 outc = albedo * lit2 + lerp(half3(0.25, 0.25, 0.25), albedo * 1.6, metal) * mainLight.color * pow(ndh2, lerp(10.0, 110.0, gloss)) * gloss + emis;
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half4 frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
