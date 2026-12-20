Shader "Game/FxSoft"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Boost ("Boost", Float) = 1
        _Soft ("Soft Round", Float) = 1
        _Lit ("Lit By Lamp", Float) = 0
        _Shape ("Shape 0 quad 1 ring 2 flash 3 smoke 4 streak", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Boost;
                float _Soft;
                float _Lit;
                float _Shape;
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END

            float _UgMode;
            float4 _UgLamp;
            float4 _UgLampColor;
            float4 _UgCavern;
            float4 _UgCavernColor;

            float FxHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float FxNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(FxHash(i), FxHash(i + float2(1, 0)), f.x), lerp(FxHash(i + float2(0, 1)), FxHash(i + float2(1, 1)), f.x), f.y);
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.color = input.color * _Tint;
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 c = input.color;
                float2 d = input.uv * 2.0 - 1.0;
                float r = saturate(1.0 - dot(d, d));
                float shape = lerp(1.0, r * r, saturate(_Soft));
                int mode = (int)(_Shape + 0.5);
                float rad = length(d);
                if (mode == 1)
                {
                    float band = 1.0 - smoothstep(0.0, 0.1, abs(rad - 0.84));
                    shape = band + 0.05 * smoothstep(0.3, 0.84, rad) * step(rad, 0.84);
                }
                else if (mode == 2)
                {
                    float ang = atan2(d.y, d.x);
                    float rays = pow(abs(cos(ang * 3.0 + 0.4)), 24.0) + 0.6 * pow(abs(cos(ang * 5.0 + 1.3)), 40.0);
                    shape = saturate(pow(saturate(1.0 - rad), 3.0) * 2.5 + rays * pow(saturate(1.0 - rad), 1.5) * 0.9);
                }
                else if (mode == 3)
                {
                    float2 seed = floor(input.positionWS.xz * 0.7) * 0.37;
                    float n1 = FxNoise(d * 2.2 + seed + _Time.y * 0.15);
                    float n2 = FxNoise(d * 5.0 - seed);
                    shape = smoothstep(0.85, 0.2, rad + (n1 - 0.5) * 0.5 + (n2 - 0.5) * 0.18) * smoothstep(1.0, 0.75, rad);
                    c.rgb *= 0.75 + 0.5 * n1 - 0.25 * d.y;
                }
                else if (mode == 4)
                {
                    shape = exp(-d.y * d.y * 9.0) * saturate(1.0 - d.x * d.x);
                    c.rgb = lerp(c.rgb, half3(1, 1, 1), 0.6 * exp(-d.y * d.y * 60.0));
                }
                half3 rgb = c.rgb * _Boost;
                if (_Lit > 0.5 && _UgMode > 0.5)
                {
                    float3 toLamp = _UgLamp.xyz - input.positionWS;
                    float att = saturate(1.0 - length(toLamp) / max(0.01, _UgLamp.w));
                    float cavern = smoothstep(_UgCavern.x - 0.5, _UgCavern.x + 1.5, input.positionWS.z) * _UgCavern.y;
                    rgb *= _UgLampColor.rgb * att * att * 0.8 + _UgLampColor.a + _UgCavernColor.rgb * cavern;
                }
                return half4(rgb, c.a * shape);
            }
            ENDHLSL
        }
    }
}
