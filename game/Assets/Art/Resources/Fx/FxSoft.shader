Shader "Game/FxSoft"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Boost ("Boost", Float) = 1
        _Soft ("Soft Round", Float) = 1
        _Lit ("Lit By Lamp", Float) = 0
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
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END

            float _UgMode;
            float4 _UgLamp;
            float4 _UgLampColor;
            float4 _UgCavern;
            float4 _UgCavernColor;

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
