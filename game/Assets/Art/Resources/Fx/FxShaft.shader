Shader "Game/FxShaft"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 0.85, 0.6, 1)
        _Strength ("Strength", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "Shaft"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Strength;
            CBUFFER_END

            float4 _LookShaft;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 local : TEXCOORD2;
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.local = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 v = normalize(_WorldSpaceCameraPos - input.positionWS);
                half facing = abs(dot(normalize(half3(n.x, 0, n.z) + 0.0001), normalize(half3(v.x, 0, v.z) + 0.0001)));
                half core = pow(facing, 5.0) * step(abs(n.y), 0.5) * (dot(n, v) < 0.0 ? 0.35 : 1.0);
                float ang = atan2(input.local.z, input.local.x);
                half streak = 0.55 + 0.45 * Noise(float2(ang * 3.0, 0.3)) + 0.25 * Noise(float2(ang * 9.0 + _Time.y * 0.05, 1.7));
                half height = saturate(input.local.y * 0.5 + 0.5);
                half fade = smoothstep(0.0, 0.3, height) * (1.0 - 0.6 * smoothstep(0.6, 1.0, height)) * 1.6 + smoothstep(0.25, 0.0, height) * 0.25;
                half dust = 0.85 + 0.3 * Noise(input.positionWS.xy * float2(1.5, 0.6) + float2(0, _Time.y * 0.12));
                half dist = saturate((length(_WorldSpaceCameraPos.xz - TransformObjectToWorld(float3(0, 0, 0)).xz) - 4.0) / 16.0);
                half3 color = _LookShaft.a > 0.0 ? _LookShaft.rgb * _LookShaft.a : _Tint.rgb;
                return half4(color * (_Strength * 0.42 * core * streak * fade * dust * dist), 1);
            }
            ENDHLSL
        }
    }
}
