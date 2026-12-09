Shader "Project/GuiaCamino"
{
    Properties
    {
        _Color ("Color Flechas", Color) = (0.15, 0.95, 1.0, 0.92)
        _ArrowSpacing ("Distancia Entre Flechas (m)", Range(0.15, 0.8)) = 0.30
        _Speed ("Velocidad (m/s)", Range(0.1, 3.0)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "GuiaCamino"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest LEqual
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _ArrowSpacing;
                float _Speed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.uv2 = input.uv2;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float lateral = abs(input.uv.y - 0.5) * 2.0;
                float spacing = max(_ArrowSpacing, 0.05);
                float phase = frac((input.uv.x - _Time.y * _Speed) / spacing + lateral * 0.45);

                float chevron = smoothstep(0.18, 0.28, phase) * (1.0 - smoothstep(0.50, 0.60, phase));
                float edgeFade = 1.0 - smoothstep(0.72, 1.0, lateral);
                float arrowMask = chevron * edgeFade;

                float rail = (1.0 - smoothstep(0.0, 0.28, lateral)) * 0.18;
                float endFade = smoothstep(0.0, 0.08, input.uv2.x) * (1.0 - smoothstep(0.90, 1.0, input.uv2.x));

                float intensity = saturate(max(arrowMask, rail)) * endFade;
                half3 col = lerp(_Color.rgb, half3(1.0, 1.0, 1.0), arrowMask * 0.45);
                return half4(col, intensity * _Color.a);
            }
            ENDHLSL
        }
    }
}
