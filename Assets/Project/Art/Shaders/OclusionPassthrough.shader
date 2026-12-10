Shader "Project/OclusionPassthrough"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry-2"
        }

        Pass
        {
            Name "DepthOccluder"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Offset 1, 1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Uniforms globales actualizados por PintorMeshMRUK para recortar el hueco circular del hoyo en FLOOR y GLOBAL_MESH
            float _HoyoActivo;
            float _HoyoRecorteSuelo;
            float4 _HoyoPosRadio;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionHCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                if (_HoyoActivo > 0.5 && _HoyoRecorteSuelo > 0.5)
                {
                    float nLenSq = dot(input.normalWS, input.normalWS);
                    float3 nWS = nLenSq > 1e-6 ? input.normalWS * rsqrt(nLenSq) : float3(0.0, 1.0, 0.0);
                    if (abs(nWS.y) > 0.70 && abs(input.positionWS.y - _HoyoPosRadio.y) < 0.09)
                    {
                        float radio = max(_HoyoPosRadio.w, 0.02);
                        float dHoyo = length(input.positionWS.xz - _HoyoPosRadio.xz);
                        if (dHoyo < radio)
                            discard;
                    }
                }

                return 0;
            }
            ENDHLSL
        }
    }
}
