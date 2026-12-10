Shader "Project/FondoBreakoutMRUK"
{
    Properties
    {
        _ColorCenit ("Color Cenit", Color) = (0.04, 0.06, 0.18, 1.0)
        _ColorHorizonte ("Color Horizonte", Color) = (0.10, 0.38, 0.62, 1.0)
        _ColorInferior ("Color Inferior", Color) = (0.05, 0.08, 0.16, 1.0)
        _ColorRejilla ("Color Rejilla", Color) = (0.25, 0.85, 1.0, 1.0)
        _ColorEstrellas ("Color Estrellas", Color) = (1.0, 0.96, 0.82, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "FondoBreakoutMRUK"
            Tags { "LightMode" = "UniversalForward" }

            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorCenit;
                half4 _ColorHorizonte;
                half4 _ColorInferior;
                half4 _ColorRejilla;
                half4 _ColorEstrellas;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 dirLocal : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.dirLocal = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 dir = normalize(input.dirLocal);
                float h = dir.y;

                // Gradiente cielo / horizonte / fondo inferior
                half3 cielo = lerp(_ColorHorizonte.rgb, _ColorCenit.rgb, (half)pow(saturate(h), 0.55));
                half3 bajo = lerp(_ColorHorizonte.rgb, _ColorInferior.rgb, (half)pow(saturate(-h), 0.45));
                half3 col = h >= 0.0 ? cielo : bajo;

                // Banda luminosa suave en el horizonte
                half banda = (half)exp(-abs(h) * 8.5);
                col += _ColorRejilla.rgb * (banda * 0.22h);

                // Rejilla esférica sutil para dar referencia espacial clara al mover la cabeza
                float az = atan2(dir.x, dir.z);
                float el = asin(clamp(h, -1.0, 1.0));
                float gx = abs(frac(az * 3.8197) - 0.5); // ~24 meridianos
                float gy = abs(frac(el * 5.0929) - 0.5); // paralelos
                float linea = max(1.0 - smoothstep(0.0, 0.025, gx), 1.0 - smoothstep(0.0, 0.025, gy));
                float fadePolo = 1.0 - smoothstep(0.78, 0.98, abs(h));
                col = lerp(col, _ColorRejilla.rgb, (half)(linea * fadePolo * 0.16));

                // Estrellas suaves en la parte superior y lateral
                if (h > -0.15)
                {
                    float2 uvEst = float2(az * 9.0, el * 14.0);
                    float2 celda = floor(uvEst);
                    float2 f = frac(uvEst) - 0.5;
                    float rnd = Hash21(celda);
                    if (rnd > 0.90)
                    {
                        float d = length(f);
                        float punto = 1.0 - smoothstep(0.04, 0.16, d);
                        float parpadeo = 0.65 + 0.35 * sin(_Time.y * (2.5 + rnd * 5.0) + rnd * 40.0);
                        float visibilidad = smoothstep(-0.12, 0.18, h);
                        col += _ColorEstrellas.rgb * (half)(punto * parpadeo * visibilidad * 0.95);
                    }
                }

                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
}
