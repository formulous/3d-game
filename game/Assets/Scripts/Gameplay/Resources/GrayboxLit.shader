Shader "Game/GrayboxLit"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.5, 0.5, 0.5, 1)
        _SpeckColor ("Speck", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _SpeckColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float4 speck : TEXCOORD2;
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

            float UgHash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                float3 pivot = TransformObjectToWorld(float3(0, 0, 0));
                output.speck = float4((input.positionOS.xyz - input.normalOS * 0.03) * 11.0 + 5.5, dot(floor(pivot), float3(1.0, 57.0, 113.0)));
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                if (_UgMode > 0.5)
                {
                    half3 albedo = _BaseColor.rgb * input.color.rgb;
                    half glow = 0;
                    if (_SpeckColor.a > 0.0)
                    {
                        float3 cell = floor(input.speck.xyz);
                        if (UgHash(cell + input.speck.w) < _SpeckColor.a)
                        {
                            albedo = _SpeckColor.rgb;
                            glow = 0.12;
                        }
                    }
                    float3 toLamp = _UgLamp.xyz - input.positionWS;
                    float lampDist = max(0.001, length(toLamp));
                    float lampAtt = saturate(1.0 - lampDist / max(0.01, _UgLamp.w));
                    lampAtt *= lampAtt;
                    float lampFacing = saturate(dot(n, toLamp / lampDist)) * 0.7 + 0.3;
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
                    float3 lit = albedo * (min(light, 1.6) + glow);
                    if (_UgLeak.z > 0.0 && input.positionWS.z < _UgLeak.x + _UgLeak.w - 0.6)
                    {
                        float3 q = abs((input.speck.xyz - 5.5) / 11.0);
                        float hi = max(q.x, max(q.y, q.z));
                        float mid = q.x + q.y + q.z - hi - min(q.x, min(q.y, q.z));
                        float rim = smoothstep(0.455, 0.5, mid) * step(hi, 0.6);
                        float near = pow(saturate((input.positionWS.z - _UgLeak.x + _UgLeak.y) / max(0.01, _UgLeak.y)), max(0.05, _UgLeakSpan.z));
                        near *= smoothstep(_UgLeakSpan.x - 0.5, _UgLeakSpan.x + 2.0, input.positionWS.x) * (1.0 - smoothstep(_UgLeakSpan.y - 2.0, _UgLeakSpan.y + 0.5, input.positionWS.x));
                        float inside = smoothstep(_UgLeak.x + 0.1, _UgLeak.x + 0.9, input.positionWS.z);
                        lit += _UgCavernColor.rgb * (_UgLeak.z * rim * near * lerp(1.0, 0.12, inside));
                    }
                    float haze = (1.0 - exp(-length(_WorldSpaceCameraPos - input.positionWS) * _UgCavern.z)) * saturate(cavern);
                    lit = lerp(lit, _UgCavernColor.rgb * _UgCavern.w, haze);
                    return half4(lit, 1);
                }
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndl = saturate(dot(n, mainLight.direction));
                half3 ambient = half3(0.42, 0.43, 0.46) * (0.7 + 0.3 * n.y);
                half3 lit = ambient + mainLight.color * ndl * mainLight.shadowAttenuation * 0.75;
                return half4(_BaseColor.rgb * input.color.rgb * lit, 1);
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _SpeckColor;
            CBUFFER_END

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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _SpeckColor;
            CBUFFER_END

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
