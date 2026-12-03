Shader "Project/SuperficieAR"
{
    Properties
    {
        _Color ("Color Base", Color) = (0.15, 0.82, 1.0, 0.30)
        _GlowColor ("Color Brillo", Color) = (0.40, 0.95, 1.0, 1.0)
        _GridScale ("Escala Rejilla", Float) = 3.0
        _GridStrength ("Intensidad Rejilla", Range(0.0, 1.0)) = 0.65
        _Pulse ("Pulso Impacto", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Geometry-1"
        }

        Pass
        {
            Name "SuperficieAR"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite On
            ZTest LEqual
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _GlowColor;
                float _GridScale;
                float _GridStrength;
                float _Pulse;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.posWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionHCS = TransformWorldToHClip(output.posWS);
                return output;
            }

            float GridLine(float2 coord)
            {
                float2 derivative = max(fwidth(coord), float2(0.0005, 0.0005));
                float2 grid = abs(frac(coord - 0.5) - 0.5) / derivative;
                float lineDist = min(grid.x, grid.y);
                return 1.0 - min(lineDist, 1.0);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 n = abs(normalize(input.normalWS));
                float3 scaled = input.posWS * max(_GridScale, 0.25);

                float gx = GridLine(scaled.yz);
                float gy = GridLine(scaled.xz);
                float gz = GridLine(scaled.xy);
                float grid = saturate(gx * n.x + gy * n.y + gz * n.z);

                float gridMask = grid * _GridStrength;
                half3 baseCol = lerp(_Color.rgb, _GlowColor.rgb, saturate(gridMask * 0.75 + _Pulse * 0.85));
                float alpha = saturate(_Color.a + gridMask * 0.48 + _Pulse * 0.45);
                return half4(baseCol, alpha);
            }
            ENDHLSL
        }
    }
}
