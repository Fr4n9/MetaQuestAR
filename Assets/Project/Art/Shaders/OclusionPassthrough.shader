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

            // Uniforms globales actualizados por ModificadorMeshMRUK para que mallas planas (ej. GLOBAL_MESH sin deformar)
            // no ocluyan por Z-buffer los cráteres realmente hundidos en WALL_FACE / muebles durante Defensa MR (PvP)
            float _CrateresActivos;
            float _CrateresCount;
            float4 _CrateresBounds;
            float4 _CrateresPosRadio[12];
            float4 _CrateresNormal[12];

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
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
                output.color = (half4)input.color;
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

                // Si esta malla NO tiene vértices deformados de cráter (color.a == 0, ej. GLOBAL_MESH plano),
                // descartar los píxeles que caen por delante del disco del cráter para nunca tapar el hundimiento 3D real.
                if (_CrateresActivos > 0.5 && _CrateresCount > 0.5 && input.color.a < 0.02h)
                {
                    float3 dBounds = input.positionWS - _CrateresBounds.xyz;
                    if (dot(dBounds, dBounds) <= _CrateresBounds.w)
                    {
                        int craterCount = min((int)(_CrateresCount + 0.5), 12);
                        for (int i = 0; i < 12; i++)
                        {
                            if (i >= craterCount) break;
                            float4 posRadio = _CrateresPosRadio[i];
                            float radio = posRadio.w;
                            if (radio <= 0.001) continue;

                            float3 delta = input.positionWS - posRadio.xyz;
                            float radioSq = radio * radio;
                            if (dot(delta, delta) > radioSq + 0.02) continue;

                            // Normal ya pre-normalizada desde CPU (sin rsqrt por píxel)
                            float3 cNorm = _CrateresNormal[i].xyz;
                            float distPlano = dot(delta, cNorm);
                            if (distPlano > -0.04 && distPlano < 0.12)
                            {
                                float3 deltaPlano = delta - cNorm * distPlano;
                                if (dot(deltaPlano, deltaPlano) < radioSq)
                                    discard;
                            }
                        }
                    }
                }

                return 0;
            }
            ENDHLSL
        }
    }
}
