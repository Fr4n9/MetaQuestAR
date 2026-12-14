Shader "Project/PintadoEntornoMRUK"
{
    Properties
    {
        _RutaColor ("Color Flechas Camino", Color) = (0.15, 0.95, 1.0, 0.92)
        _RutaArrowSpacing ("Distancia Entre Flechas (m)", Range(0.15, 0.8)) = 0.30
        _RutaSpeed ("Velocidad Flechas (m/s)", Range(0.1, 3.0)) = 0.85
        _HoyoColorBorde ("Color Borde Hoyo", Color) = (0.90, 0.92, 0.96, 1.0)
        _HoyoColorCentro ("Color Interior Hoyo", Color) = (0.02, 0.02, 0.03, 1.0)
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
            Name "PintadoEntornoMRUK"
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
                half4 _RutaColor;
                float _RutaArrowSpacing;
                float _RutaSpeed;
                half4 _HoyoColorBorde;
                half4 _HoyoColorCentro;
            CBUFFER_END

            // Uniforms globales actualizados desde PintorMeshMRUK (compatibles con múltiples mallas de EffectMesh)
            float _RutaActiva;
            float _RutaCount;
            float4 _RutaPuntos[64];
            float _RutaLargoTotal;
            float _RutaAncho;
            float _RutaAlturaY;

            float _HoyoActivo;
            float _HoyoRecorteSuelo;
            float4 _HoyoPosRadio;

            float _DianasActivas;
            float _DianasCount;
            float4 _DianasPosRadio[24];
            float4 _DianasNormalEstado[24];

            float _CrateresActivos;
            float _CrateresCount;
            float4 _CrateresPosRadio[24];
            float4 _CrateresNormal[24];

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

            half4 MezclarEncima(half4 baseCol, half4 capa)
            {
                half outA = saturate(capa.a + baseCol.a * (1.0h - capa.a));
                half3 outRGB = outA > 1e-4h
                    ? (capa.rgb * capa.a + baseCol.rgb * baseCol.a * (1.0h - capa.a)) / outA
                    : half3(0.0h, 0.0h, 0.0h);
                return half4(outRGB, outA);
            }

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

                float nLenSq = dot(input.normalWS, input.normalWS);
                float3 nWS = nLenSq > 1e-6 ? input.normalWS * rsqrt(nLenSq) : float3(0.0, 1.0, 0.0);

                half4 outColor = half4(0.0h, 0.0h, 0.0h, 0.0h);

                // 1. Camino de golf sobre el suelo
                if (_RutaActiva > 0.5 && _RutaCount >= 2.0 &&
                    abs(nWS.y) > 0.75 && abs(input.positionWS.y - _RutaAlturaY) < 0.08)
                {
                    float ancho = _RutaAncho > 0.001 ? _RutaAncho : 0.16;
                    float medioAncho = max(ancho * 0.5, 0.01);
                    float medioAnchoSq = medioAncho * medioAncho;
                    int segCount = min((int)(_RutaCount + 0.5), 64) - 1;

                    float minDistSq = 1e9;
                    float bestU = 0.0;

                    for (int i = 0; i < 63; i++)
                    {
                        if (i >= segCount) break;
                        float4 p0 = _RutaPuntos[i];
                        float4 p1 = _RutaPuntos[i + 1];
                        float2 a = p0.xz;
                        float2 b = p1.xz;
                        float2 ab = b - a;
                        float abLenSq = dot(ab, ab);
                        float t = abLenSq > 1e-6 ? saturate(dot(input.positionWS.xz - a, ab) / abLenSq) : 0.0;
                        float2 proj = a + ab * t;
                        float2 diff = input.positionWS.xz - proj;
                        float dSq = dot(diff, diff);
                        if (dSq < minDistSq)
                        {
                            minDistSq = dSq;
                            bestU = lerp(p0.w, p1.w, t);
                        }
                    }

                    if (minDistSq < medioAnchoSq)
                    {
                        float dist = sqrt(minDistSq);
                        float lateral = dist / medioAncho;
                        float spacing = max(_RutaArrowSpacing, 0.05);
                        float phase = frac((bestU - _Time.y * _RutaSpeed) / spacing + lateral * 0.45);

                        float chevron = smoothstep(0.18, 0.28, phase) * (1.0 - smoothstep(0.50, 0.60, phase));
                        float edgeFade = 1.0 - smoothstep(0.72, 1.0, lateral);
                        float arrowMask = chevron * edgeFade;

                        float rail = (1.0 - smoothstep(0.0, 0.28, lateral)) * 0.18;
                        float tNorm = _RutaLargoTotal > 0.001 ? saturate(bestU / _RutaLargoTotal) : 0.0;
                        float endFade = smoothstep(0.0, 0.08, tNorm) * (1.0 - smoothstep(0.90, 1.0, tNorm));

                        float intensity = saturate(max(arrowMask, rail)) * endFade;
                        half3 colRuta = lerp(_RutaColor.rgb, half3(1.0h, 1.0h, 1.0h), (half)(arrowMask * 0.45));
                        half alphaRuta = (half)intensity * _RutaColor.a;
                        outColor = MezclarEncima(outColor, half4(colRuta, alphaRuta));
                    }
                }

                // 2. Hoyo de golf sobre el suelo
                if (_HoyoActivo > 0.5 &&
                    abs(nWS.y) > 0.75 && abs(input.positionWS.y - _HoyoPosRadio.y) < 0.08)
                {
                    float radio = max(_HoyoPosRadio.w, 0.02);
                    float dHoyo = length(input.positionWS.xz - _HoyoPosRadio.xz);
                    float rNorm = dHoyo / radio;

                    if (rNorm < 1.16)
                    {
                        if (_HoyoRecorteSuelo > 0.5)
                        {
                            // Hoyo físicamente sumergido: dejar el interior abierto y pintar solo un aro sutil en el borde del suelo
                            if (rNorm >= 0.95)
                            {
                                float factorAro = smoothstep(0.95, 1.01, rNorm) * (1.0 - smoothstep(1.06, 1.15, rNorm));
                                outColor = MezclarEncima(outColor, half4(_HoyoColorBorde.rgb, (half)(factorAro * 0.85)));
                            }
                        }
                        else
                        {
                            // Gradiente radial oscuro en el centro para simular profundidad + aro exterior claro
                            float gradCentro = smoothstep(0.20, 0.86, rNorm);
                            half3 colInterior = lerp(_HoyoColorCentro.rgb, _HoyoColorCentro.rgb + half3(0.09h, 0.10h, 0.12h), (half)gradCentro);
                            float factorBorde = smoothstep(0.82, 0.90, rNorm) * (1.0 - smoothstep(1.04, 1.14, rNorm));
                            half3 colHoyo = lerp(colInterior, _HoyoColorBorde.rgb, (half)factorBorde);
                            half alphaHoyo = (half)(1.0 - smoothstep(1.03, 1.15, rNorm));
                            outColor = MezclarEncima(outColor, half4(colHoyo, alphaHoyo));
                        }
                    }
                }

                // 3. Dianas de tenis sobre paredes, techo y muebles
                if (_DianasActivas > 0.5 && _DianasCount > 0.5)
                {
                    int dianasCount = min((int)(_DianasCount + 0.5), 24);
                    for (int i = 0; i < 24; i++)
                    {
                        if (i >= dianasCount) break;

                        float4 normEstado = _DianasNormalEstado[i];
                        float estado = normEstado.w;
                        if (abs(estado) < 0.001) continue;

                        // Descarte rápido por distancia al plano y radio al cuadrado antes de usar sqrt
                        float3 dianaNormal = normEstado.xyz;
                        float4 posRadio = _DianasPosRadio[i];
                        float3 delta = input.positionWS - posRadio.xyz;
                        float distPlano = dot(delta, dianaNormal);
                        if (abs(distPlano) >= 0.06) continue;

                        float alineacion = abs(dot(nWS, dianaNormal));
                        if (alineacion <= 0.70) continue;

                        float radioActual = max(posRadio.w, 0.01) * abs(estado);
                        float3 deltaPlano = delta - dianaNormal * distPlano;
                        float distRadialSq = dot(deltaPlano, deltaPlano);
                        if (distRadialSq > radioActual * radioActual) continue;

                        {
                            float r = sqrt(distRadialSq) / radioActual;
                            half alphaDiana = (half)(1.0 - smoothstep(0.95, 1.0, r));
                            half3 colDiana;

                            if (estado < 0.0)
                            {
                                // Diana acertada: verde brillante con pulso radial
                                float pulso = 0.5 + 0.5 * sin(_Time.y * 18.0 - r * 8.0);
                                half3 verdeBase = half3(0.14h, 0.92h, 0.42h);
                                half3 verdeBrillo = half3(0.68h, 1.0h, 0.78h);
                                colDiana = lerp(verdeBase, verdeBrillo, (half)(pulso * 0.55 + (1.0 - r) * 0.35));
                            }
                            else
                            {
                                // Anillos concéntricos clásicos: marco oscuro / rojo / blanco / rojo / centro amarillo
                                half3 rojo = half3(0.90h, 0.18h, 0.16h);
                                half3 blanco = half3(0.96h, 0.96h, 0.98h);
                                half3 amarillo = half3(1.00h, 0.80h, 0.14h);
                                half3 marco = half3(0.16h, 0.18h, 0.23h);

                                colDiana = marco;
                                colDiana = lerp(colDiana, rojo, (half)(1.0 - smoothstep(0.90, 0.935, r)));
                                colDiana = lerp(colDiana, blanco, (half)(1.0 - smoothstep(0.64, 0.675, r)));
                                colDiana = lerp(colDiana, rojo, (half)(1.0 - smoothstep(0.38, 0.415, r)));
                                colDiana = lerp(colDiana, amarillo, (half)(1.0 - smoothstep(0.16, 0.195, r)));
                            }

                            outColor = MezclarEncima(outColor, half4(colDiana, alphaDiana));
                        }
                    }
                }

                // 4. Cráteres/daño grabados directamente en los vértices (deformación 3D + mesh.colors32) de la EffectMesh
                if (_CrateresActivos > 0.5 && input.color.a > 0.005h)
                {
                    // Sombreado direccional con la normal 3D deformada nWS para resaltar el hundimiento cóncavo real
                    float3 luzDir = normalize(float3(0.35, 0.85, 0.40));
                    half sombreado = (half)(0.62 + 0.48 * saturate(dot(nWS, luzDir) * 0.5 + 0.5));
                    half4 capaCrater = half4(saturate(input.color.rgb * sombreado), saturate(input.color.a));

                    // Refuerzo por píxel sobre la malla ya deformada para obtener bordes nítidos, núcleo oscuro y grietas radiales
                    if (_CrateresCount > 0.5)
                    {
                        int craterCount = min((int)(_CrateresCount + 0.5), 24);
                        for (int i = 0; i < 24; i++)
                        {
                            if (i >= craterCount) break;
                            float4 posRadio = _CrateresPosRadio[i];
                            float radio = max(posRadio.w, 0.02);

                            float3 cNorm = _CrateresNormal[i].xyz;
                            float cLenSq = dot(cNorm, cNorm);
                            if (cLenSq < 1e-6) continue;
                            cNorm *= rsqrt(cLenSq);

                            float3 delta = input.positionWS - posRadio.xyz;
                            float distPlano = dot(delta, cNorm);
                            if (distPlano < -0.18 || distPlano > 0.12) continue;

                            float3 deltaPlano = delta - cNorm * distPlano;
                            float distRadialSq = dot(deltaPlano, deltaPlano);
                            if (distRadialSq > radio * radio) continue;

                            float r = sqrt(distRadialSq) / radio;

                            // Coordenadas locales en el plano del cráter para patrón determinista de grietas radiales
                            float3 refUp = abs(cNorm.y) > 0.9 ? float3(1.0, 0.0, 0.0) : float3(0.0, 1.0, 0.0);
                            float3 tangX = normalize(cross(refUp, cNorm));
                            float3 tangY = cross(cNorm, tangX);
                            float ang = atan2(dot(deltaPlano, tangY), dot(deltaPlano, tangX));
                            float grietas = pow(abs(sin(ang * 7.0 + r * 5.0 + posRadio.x * 11.0)), 6.0);
                            float mascaraGrieta = grietas * smoothstep(0.18, 0.55, r) * (1.0 - smoothstep(0.78, 0.98, r));

                            // Profundidad real medida en el plano normal para enfatizar el cuenco 3D
                            float hundimientoNorm = saturate(-distPlano / max(_CrateresNormal[i].w, 0.02));
                            half3 colNucleo = lerp(half3(0.02h, 0.03h, 0.05h), half3(0.10h, 0.13h, 0.17h), (half)(1.0 - hundimientoNorm * 0.75)) * sombreado;
                            half3 colAnillo = half3(0.15h, 0.92h, 1.00h);
                            half3 colChispa = half3(1.00h, 0.58h, 0.14h);

                            float anillo = smoothstep(0.60, 0.76, r) * (1.0 - smoothstep(0.84, 0.98, r));
                            float nucleo = 1.0 - smoothstep(0.58, 0.78, r);

                            half3 colDet = colNucleo;
                            colDet = lerp(colDet, colChispa, (half)(mascaraGrieta * 0.55));
                            colDet = lerp(colDet, colAnillo, (half)saturate(anillo * 1.15));

                            half alphaDet = (half)saturate(max(nucleo * 0.96, max(anillo * 0.95, mascaraGrieta * 0.75)));
                            alphaDet *= (half)(1.0 - smoothstep(0.90, 1.0, r));
                            capaCrater = MezclarEncima(capaCrater, half4(colDet, alphaDet));
                        }
                    }

                    outColor = MezclarEncima(outColor, capaCrater);
                }

                clip(outColor.a - 0.001h);
                return outColor;
            }
            ENDHLSL
        }
    }
}
