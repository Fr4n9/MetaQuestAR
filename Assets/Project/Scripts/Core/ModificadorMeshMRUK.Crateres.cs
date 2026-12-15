using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Deformación 3D de vértices, pintado en mesh.colors32 y sincronización de uniforms
/// de cráteres sobre EffectMesh para el modo Defensa MR.
/// </summary>
public partial class ModificadorMeshMRUK
{
    /// <summary>
    /// Deforma realmente los vértices (hundimiento cóncavo + reborde sutil) y pinta mesh.colors32
    /// directamente sobre las mallas de EffectMesh afectadas por un impacto (Defensa MR / PvP):
    /// - En superficies semánticas (paredes, techo, suelo, muebles) refina localmente la malla alrededor
    ///   del punto de impacto (~8.5 cm) para crear un cuenco 3D nítido con 15-30 vértices deformados.
    /// - En GLOBAL_MESH abre ventana de oclusión sobre el cráter para que GLOBAL_MESH nunca tape por Z-test
    ///   el hundimiento real de la pared/mueble (o deforma GLOBAL_MESH si no hubo superficie semántica ahí).
    /// </summary>
    public bool AplicarCraterEnMalla(
        Vector3 puntoMundo,
        Vector3 normalMundo,
        float radioMundo = 0.34f,
        float profundidadMundo = 0.055f)
    {
        if (_entradas.Count == 0)
            SincronizarConEffectMesh();

        if (_entradas.Count == 0) return false;

        Vector3 normal = normalMundo.sqrMagnitude > 1e-5f ? normalMundo.normalized : Vector3.up;
        float radio = Mathf.Max(0.14f, radioMundo);
        float radioZonaRefino = radio * 1.45f;
        float maxDistPlano = Mathf.Max(0.24f, radio * 0.85f);
        float prof = Mathf.Clamp(profundidadMundo, 0.01f, 0.14f);
        float maxProfAcum = prof * 1.45f;

        int totalVerticesAfectados = 0;
        bool deformoSemantica = false;
        Vector3 puntoSuperficieFinal = puntoMundo;
        bool tienePuntoSuperficie = false;

        // 1. Primero procesar mallas semánticas (paredes, techo, suelo, muebles) con refinamiento local 3D
        foreach (var kvp in _entradas)
        {
            var e = kvp.Value;
            if (e == null || !e.ancla || !e.meshEditable || !e.effectMeshGO || e.esGlobalMesh) continue;

            if (e.meshRenderer)
            {
                Bounds b = e.meshRenderer.bounds;
                b.Expand(radioZonaRefino + 0.25f);
                if (!b.Contains(puntoMundo)) continue;
            }

            Transform tr = e.effectMeshGO.transform;
            if (!MallaCercaDeImpacto(tr, e, puntoMundo, normal, radioZonaRefino, maxDistPlano, out Vector3 puntoProyectado))
                continue;

            AsegurarBuffersCrater(e);

            // Refinar localmente solo alrededor del impacto proyectado sobre la malla real (densidad optimizada para Quest)
            SubdividirLocalmenteEnEsfera3D(
                tr,
                e.craterVertsBase,
                e.craterVerts,
                e.craterNorms,
                e.craterUvs,
                e.craterColors,
                e.craterTris,
                puntoProyectado,
                radioZonaRefino,
                maxAristaLocal: 0.13f,
                maxPasadas: 2,
                maxTriangulosTotales: e.triangulosBaseCount + 380);

            int afectadosAqui = DeformarYPintarListaCrater(tr, e, puntoProyectado, normal, radio, maxDistPlano, prof, maxProfAcum);
            if (afectadosAqui <= 0) continue;

            e.meshEditable.Clear();
            if (e.craterVerts.Count > 65535)
                e.meshEditable.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            e.meshEditable.SetVertices(e.craterVerts);
            e.meshEditable.SetNormals(e.craterNorms);
            e.meshEditable.SetUVs(0, e.craterUvs);
            e.meshEditable.SetColors(e.craterColors);
            e.meshEditable.SetTriangles(e.craterTris, 0, calculateBounds: true);
            e.meshEditable.RecalculateNormals();

            e.modificada = true;
            e.tieneCrater = true;
            e.topologiaPersonalizada = true;
            deformoSemantica = true;
            totalVerticesAfectados += afectadosAqui;
            if (!tienePuntoSuperficie)
            {
                puntoSuperficieFinal = puntoProyectado;
                tienePuntoSuperficie = true;
            }
        }

        // 2. Gestionar GLOBAL_MESH para que su OclusionPassthrough no tape el cuenco hundido
        foreach (var kvp in _entradas)
        {
            var e = kvp.Value;
            if (e == null || !e.ancla || !e.meshEditable || !e.effectMeshGO || !e.esGlobalMesh) continue;

            if (e.meshRenderer)
            {
                Bounds b = e.meshRenderer.bounds;
                b.Expand(radioZonaRefino + 0.25f);
                if (!b.Contains(puntoMundo)) continue;
            }

            Transform tr = e.effectMeshGO.transform;

            if (deformoSemantica)
            {
                if (e.topologiaPersonalizada) continue;

                // Abrir ventana en GLOBAL_MESH sobre triángulos pequeños dentro del cráter
                // (los triángulos grandes de GLOBAL_MESH quedan descartados por píxel en OclusionPassthrough.shader)
                float radioCorteSq = (radio * 1.12f) * (radio * 1.12f);
                int numTris = e.triangulosBaseCount;
                int eliminadosAqui = 0;

                for (int t = 0; t < numTris; t++)
                {
                    if (!e.triActivo[t]) continue;
                    Vector3 cMundo = tr.TransformPoint(e.centroidesTriLocal[t]);
                    Vector3 delta = cMundo - puntoSuperficieFinal;
                    float distPlano = Mathf.Abs(Vector3.Dot(delta, normal));
                    if (distPlano > maxDistPlano) continue;

                    Vector3 deltaPlano = delta - normal * Vector3.Dot(delta, normal);
                    if (deltaPlano.sqrMagnitude <= radioCorteSq)
                    {
                        e.triActivo[t] = false;
                        eliminadosAqui++;
                    }
                }

                if (eliminadosAqui > 0)
                {
                    AplicarTriangulosActivos(e);
                    e.modificada = true;
                    e.tieneCrater = true;
                }
            }
            else
            {
                // Sin superficie semántica en esta zona: refinar localmente y deformar GLOBAL_MESH directamente
                if (!MallaCercaDeImpacto(tr, e, puntoMundo, normal, radioZonaRefino, maxDistPlano, out Vector3 puntoProyectado))
                    continue;

                AsegurarBuffersCrater(e);

                SubdividirLocalmenteEnEsfera3D(
                    tr,
                    e.craterVertsBase,
                    e.craterVerts,
                    e.craterNorms,
                    e.craterUvs,
                    e.craterColors,
                    e.craterTris,
                    puntoProyectado,
                    radioZonaRefino,
                    maxAristaLocal: 0.14f,
                    maxPasadas: 2,
                    maxTriangulosTotales: e.triangulosBaseCount + 380);

                int afectadosAqui = DeformarYPintarListaCrater(tr, e, puntoProyectado, normal, radio, maxDistPlano, prof, maxProfAcum);
                if (afectadosAqui > 0)
                {
                    e.meshEditable.Clear();
                    if (e.craterVerts.Count > 65535)
                        e.meshEditable.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    e.meshEditable.SetVertices(e.craterVerts);
                    e.meshEditable.SetNormals(e.craterNorms);
                    e.meshEditable.SetUVs(0, e.craterUvs);
                    e.meshEditable.SetColors(e.craterColors);
                    e.meshEditable.SetTriangles(e.craterTris, 0, calculateBounds: true);
                    e.meshEditable.RecalculateNormals();

                    e.modificada = true;
                    e.tieneCrater = true;
                    e.topologiaPersonalizada = true;
                    totalVerticesAfectados += afectadosAqui;
                    if (!tienePuntoSuperficie)
                    {
                        puntoSuperficieFinal = puntoProyectado;
                        tienePuntoSuperficie = true;
                    }
                }
            }
        }

        if (totalVerticesAfectados > 0)
        {
            RegistrarCraterEnShader(puntoSuperficieFinal, normal, radio, prof);
            return true;
        }

        return false;
    }

    void RegistrarCraterEnShader(Vector3 puntoSuperficie, Vector3 normal, float radio, float profundidad)
    {
        Vector3 nNorm = normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.up;
        int idx = _crateresCursor % MaxCrateresShader;
        _bufferCrateresPosRadio[idx] = new Vector4(puntoSuperficie.x, puntoSuperficie.y, puntoSuperficie.z, radio);
        _bufferCrateresNormal[idx] = new Vector4(nNorm.x, nNorm.y, nNorm.z, profundidad);
        _crateresCursor++;
        _crateresCount = Mathf.Min(_crateresCount + 1, MaxCrateresShader);

        // Esfera envolvente global para descarte en 1 operación en OclusionPassthrough.shader
        Vector3 centro = Vector3.zero;
        for (int i = 0; i < _crateresCount; i++)
            centro += new Vector3(_bufferCrateresPosRadio[i].x, _bufferCrateresPosRadio[i].y, _bufferCrateresPosRadio[i].z);
        centro /= _crateresCount;

        float maxAlcance = 0f;
        for (int i = 0; i < _crateresCount; i++)
        {
            var pr = _bufferCrateresPosRadio[i];
            float d = Vector3.Distance(centro, new Vector3(pr.x, pr.y, pr.z)) + pr.w + 0.14f;
            if (d > maxAlcance) maxAlcance = d;
        }

        Shader.SetGlobalVector(IdCrateresBounds, new Vector4(centro.x, centro.y, centro.z, maxAlcance * maxAlcance));
        Shader.SetGlobalVectorArray(IdCrateresPosRadio, _bufferCrateresPosRadio);
        Shader.SetGlobalVectorArray(IdCrateresNormal, _bufferCrateresNormal);
        Shader.SetGlobalFloat(IdCrateresCount, _crateresCount);
        Shader.SetGlobalFloat(IdCrateresActivos, 1f);
    }

    void LimpiarUniformsCrateres()
    {
        _crateresCount = 0;
        _crateresCursor = 0;
        for (int i = 0; i < MaxCrateresShader; i++)
        {
            _bufferCrateresPosRadio[i] = Vector4.zero;
            _bufferCrateresNormal[i] = Vector4.zero;
        }
        Shader.SetGlobalFloat(IdCrateresActivos, 0f);
        Shader.SetGlobalFloat(IdCrateresCount, 0f);
        Shader.SetGlobalVector(IdCrateresBounds, Vector4.zero);
        Shader.SetGlobalVectorArray(IdCrateresPosRadio, _bufferCrateresPosRadio);
        Shader.SetGlobalVectorArray(IdCrateresNormal, _bufferCrateresNormal);
    }

    static bool MallaCercaDeImpacto(
        Transform tr,
        EntradaMallaEditable e,
        Vector3 puntoMundo,
        Vector3 normal,
        float radioZona,
        float maxDistPlano,
        out Vector3 puntoProyectado)
    {
        puntoProyectado = puntoMundo;
        float radioZonaSq = radioZona * radioZona;
        bool encontrada = false;
        float mejorDistSq = float.MaxValue;
        float mejorOffsetPlano = 0f;

        var vertsLista = e.craterVertsBase;
        if (vertsLista != null && vertsLista.Count > 0)
        {
            for (int i = 0; i < vertsLista.Count; i++)
            {
                Vector3 vMundo = tr.TransformPoint(vertsLista[i]);
                Vector3 delta = vMundo - puntoMundo;
                float offPlano = Vector3.Dot(delta, normal);
                if (Mathf.Abs(offPlano) > maxDistPlano) continue;

                Vector3 deltaPlano = delta - normal * offPlano;
                float dSq = deltaPlano.sqrMagnitude;
                if (dSq < mejorDistSq)
                {
                    mejorDistSq = dSq;
                    mejorOffsetPlano = offPlano;
                }
                if (dSq <= radioZonaSq * 1.4f)
                    encontrada = true;
            }
        }
        else
        {
            for (int i = 0; i < e.verticesBase.Length; i++)
            {
                Vector3 vMundo = tr.TransformPoint(e.verticesBase[i]);
                Vector3 delta = vMundo - puntoMundo;
                float offPlano = Vector3.Dot(delta, normal);
                if (Mathf.Abs(offPlano) > maxDistPlano) continue;

                Vector3 deltaPlano = delta - normal * offPlano;
                float dSq = deltaPlano.sqrMagnitude;
                if (dSq < mejorDistSq)
                {
                    mejorDistSq = dSq;
                    mejorOffsetPlano = offPlano;
                }
                if (dSq <= radioZonaSq * 1.5f)
                    encontrada = true;
            }

            if (!encontrada)
            {
                for (int t = 0; t < e.centroidesTriLocal.Length; t++)
                {
                    Vector3 cMundo = tr.TransformPoint(e.centroidesTriLocal[t]);
                    Vector3 delta = cMundo - puntoMundo;
                    float offPlano = Vector3.Dot(delta, normal);
                    if (Mathf.Abs(offPlano) > maxDistPlano) continue;

                    Vector3 deltaPlano = delta - normal * offPlano;
                    float dSq = deltaPlano.sqrMagnitude;
                    if (dSq < mejorDistSq)
                    {
                        mejorDistSq = dSq;
                        mejorOffsetPlano = offPlano;
                    }
                    if (dSq <= radioZonaSq * 2.2f)
                        encontrada = true;
                }
            }
        }

        // Fallback para triángulos grandes: comprobar si alguna arista pasa cerca del punto de impacto
        if (!encontrada)
        {
            int[] trisArr = e.trianglesBase;
            Vector3[] vertsArr = e.verticesBase;
            for (int i = 0; i + 2 < trisArr.Length; i += 3)
            {
                Vector3 wa = tr.TransformPoint(vertsArr[trisArr[i]]);
                Vector3 wb = tr.TransformPoint(vertsArr[trisArr[i + 1]]);
                Vector3 wc = tr.TransformPoint(vertsArr[trisArr[i + 2]]);

                float offA = Vector3.Dot(wa - puntoMundo, normal);
                float offB = Vector3.Dot(wb - puntoMundo, normal);
                float offC = Vector3.Dot(wc - puntoMundo, normal);
                if (Mathf.Abs(offA) > maxDistPlano && Mathf.Abs(offB) > maxDistPlano && Mathf.Abs(offC) > maxDistPlano)
                    continue;

                if (DistanciaPuntoASegmentoSq(puntoMundo, wa, wb) <= radioZonaSq * 1.5f ||
                    DistanciaPuntoASegmentoSq(puntoMundo, wb, wc) <= radioZonaSq * 1.5f ||
                    DistanciaPuntoASegmentoSq(puntoMundo, wc, wa) <= radioZonaSq * 1.5f)
                {
                    encontrada = true;
                    mejorOffsetPlano = (offA + offB + offC) * (1f / 3f);
                    break;
                }
            }
        }

        if (encontrada)
            puntoProyectado = puntoMundo + normal * mejorOffsetPlano;

        return encontrada;
    }

    static void AsegurarBuffersCrater(EntradaMallaEditable e)
    {
        if (e.craterVertsBase != null) return;
        e.craterVertsBase = new List<Vector3>(e.verticesBase);
        e.craterVerts = new List<Vector3>(e.verticesTrabajo);
        e.craterNorms = new List<Vector3>(e.normalsBase);
        e.craterUvs = new List<Vector2>(e.uvBase);
        e.craterColors = new List<Color32>(e.colorsTrabajo);
        e.craterTris = new List<int>(e.trianglesBase);
    }

    static int DeformarYPintarListaCrater(
        Transform tr,
        EntradaMallaEditable e,
        Vector3 puntoMundo,
        Vector3 normal,
        float radio,
        float maxDistPlano,
        float prof,
        float maxProfAcum)
    {
        float radioSq = radio * radio;
        float fallbackSq = (radio * 1.55f) * (radio * 1.55f);
        int afectados = 0;
        int mejorFallbackIdx = -1;
        float mejorFallbackDistSq = fallbackSq;

        var vertsBase = e.craterVertsBase;
        var verts = e.craterVerts;
        var cols = e.craterColors;
        int count = vertsBase.Count;

        for (int v = 0; v < count; v++)
        {
            Vector3 posBaseMundo = tr.TransformPoint(vertsBase[v]);
            Vector3 delta = posBaseMundo - puntoMundo;
            float distPlano = Mathf.Abs(Vector3.Dot(delta, normal));
            if (distPlano > maxDistPlano) continue;

            Vector3 deltaPlano = delta - normal * Vector3.Dot(delta, normal);
            float distSq = deltaPlano.sqrMagnitude;
            if (distSq > fallbackSq) continue;

            if (distSq <= radioSq)
            {
                float u = Mathf.Sqrt(distSq) / radio;
                AplicarDeformacionYColorEnListas(tr, vertsBase, verts, cols, v, u, normal, prof, maxProfAcum);
                afectados++;
            }
            else if (distSq < mejorFallbackDistSq)
            {
                mejorFallbackDistSq = distSq;
                mejorFallbackIdx = v;
            }
        }

        if (afectados == 0 && mejorFallbackIdx >= 0)
        {
            AplicarDeformacionYColorEnListas(tr, vertsBase, verts, cols, mejorFallbackIdx, 0.2f, normal, prof, maxProfAcum);
            afectados = 1;
        }

        return afectados;
    }

    static void CalcularDesplazamientoYColorCrater(float u, float profundidad, out float desplazamiento, out Color nuevoCol)
    {
        if (u < 0.72f)
        {
            float k = Mathf.Cos((u / 0.72f) * Mathf.PI * 0.5f);
            desplazamiento = -profundidad * k;
        }
        else
        {
            float kRim = Mathf.Sin(((u - 0.72f) / 0.28f) * Mathf.PI);
            desplazamiento = profundidad * 0.22f * kRim;
        }

        // Alto contraste para leerse nítido sobre passthrough real: núcleo carbón + anillo cian brillante.
        // Mantener alpha > 0.08 dentro de u <= 0.96 para marcar los triángulos deformados en ambos shaders.
        Color colCentro = new Color(0.03f, 0.04f, 0.06f, 0.98f);
        Color colBorde = new Color(0.16f, 0.90f, 1.00f, 0.96f);
        float factorBorde = Mathf.SmoothStep(0.38f, 0.76f, u);
        nuevoCol = Color.Lerp(colCentro, colBorde, factorBorde);
        float fadeExterior = 1f - Mathf.SmoothStep(0.84f, 1.0f, u);
        nuevoCol.a = Mathf.Max(nuevoCol.a * fadeExterior, u < 0.96f ? 0.12f : 0f);
    }

    static void AplicarDeformacionYColorEnListas(
        Transform tr,
        List<Vector3> vertsBase,
        List<Vector3> vertsTrabajo,
        List<Color32> colorsTrabajo,
        int idx,
        float u,
        Vector3 normalMundo,
        float profundidad,
        float maxProfundidadAcum)
    {
        CalcularDesplazamientoYColorCrater(u, profundidad, out float desplazamiento, out Color nuevoCol);

        Vector3 offsetLocal = tr.InverseTransformVector(normalMundo * desplazamiento);
        Vector3 candidato = vertsTrabajo[idx] + offsetLocal;
        Vector3 desdeBase = candidato - vertsBase[idx];
        float maxDistLocal = tr.InverseTransformVector(normalMundo * maxProfundidadAcum).magnitude;
        if (maxDistLocal > 1e-5f && desdeBase.magnitude > maxDistLocal)
            candidato = vertsBase[idx] + desdeBase.normalized * maxDistLocal;
        vertsTrabajo[idx] = candidato;

        Color32 actual = colorsTrabajo[idx];
        byte nuevaA = (byte)Mathf.Clamp(Mathf.RoundToInt(nuevoCol.a * 255f), 0, 255);
        if (nuevaA >= actual.a)
        {
            colorsTrabajo[idx] = new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(nuevoCol.r * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(nuevoCol.g * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(nuevoCol.b * 255f), 0, 255),
                nuevaA);
        }
    }

    static void SubdividirLocalmenteEnEsfera3D(
        Transform tr,
        List<Vector3> vertsBase,
        List<Vector3> vertsTrabajo,
        List<Vector3> norms,
        List<Vector2> uvs,
        List<Color32> colors,
        List<int> tris,
        Vector3 centroMundo,
        float radioZona,
        float maxAristaLocal,
        int maxPasadas,
        int maxTriangulosTotales)
    {
        float radioZonaSq = radioZona * radioZona;
        float maxAristaSq = maxAristaLocal * maxAristaLocal;
        var cacheAristas = new Dictionary<long, int>();
        var nuevosTris = new List<int>(tris.Count + 128);

        for (int pasada = 0; pasada < maxPasadas; pasada++)
        {
            if ((tris.Count / 3) >= maxTriangulosTotales) break;

            cacheAristas.Clear();
            nuevosTris.Clear();
            bool huboDivision = false;

            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                int a = tris[i];
                int b = tris[i + 1];
                int c = tris[i + 2];

                Vector3 wa = tr.TransformPoint(vertsBase[a]);
                Vector3 wb = tr.TransformPoint(vertsBase[b]);
                Vector3 wc = tr.TransformPoint(vertsBase[c]);

                bool divAB = AristaCercaDeEsfera3DYGrande(wa, wb, centroMundo, radioZonaSq, maxAristaSq);
                bool divBC = AristaCercaDeEsfera3DYGrande(wb, wc, centroMundo, radioZonaSq, maxAristaSq);
                bool divCA = AristaCercaDeEsfera3DYGrande(wc, wa, centroMundo, radioZonaSq, maxAristaSq);

                int countDiv = (divAB ? 1 : 0) + (divBC ? 1 : 0) + (divCA ? 1 : 0);
                if (countDiv == 0)
                {
                    AgregarTriangulo(nuevosTris, a, b, c);
                    continue;
                }

                huboDivision = true;

                if (countDiv == 3)
                {
                    int mab = ObtenerOCrearPuntoMedioCrater(a, b, vertsBase, vertsTrabajo, norms, uvs, colors, cacheAristas);
                    int mbc = ObtenerOCrearPuntoMedioCrater(b, c, vertsBase, vertsTrabajo, norms, uvs, colors, cacheAristas);
                    int mca = ObtenerOCrearPuntoMedioCrater(c, a, vertsBase, vertsTrabajo, norms, uvs, colors, cacheAristas);

                    AgregarTriangulo(nuevosTris, a, mab, mca);
                    AgregarTriangulo(nuevosTris, mab, b, mbc);
                    AgregarTriangulo(nuevosTris, mca, mbc, c);
                    AgregarTriangulo(nuevosTris, mab, mbc, mca);
                }
                else if (countDiv == 1)
                {
                    if (divAB)
                    {
                        int m = ObtenerOCrearPuntoMedioCrater(a, b, vertsBase, vertsTrabajo, norms, uvs, colors, cacheAristas);
                        AgregarTriangulo(nuevosTris, a, m, c);
                        AgregarTriangulo(nuevosTris, m, b, c);
                    }
                    else if (divBC)
                    {
                        int m = ObtenerOCrearPuntoMedioCrater(b, c, vertsBase, vertsTrabajo, norms, uvs, colors, cacheAristas);
                        AgregarTriangulo(nuevosTris, a, b, m);
                        AgregarTriangulo(nuevosTris, a, m, c);
                    }
                    else
                    {
                        int m = ObtenerOCrearPuntoMedioCrater(c, a, vertsBase, vertsTrabajo, norms, uvs, colors, cacheAristas);
                        AgregarTriangulo(nuevosTris, a, b, m);
                        AgregarTriangulo(nuevosTris, m, b, c);
                    }
                }
                else
                {
                    int v0, v1, v2;
                    if (divAB && divBC) { v0 = a; v1 = b; v2 = c; }
                    else if (divBC && divCA) { v0 = b; v1 = c; v2 = a; }
                    else { v0 = c; v1 = a; v2 = b; }

                    int m01 = ObtenerOCrearPuntoMedioCrater(v0, v1, vertsBase, vertsTrabajo, norms, uvs, colors, cacheAristas);
                    int m12 = ObtenerOCrearPuntoMedioCrater(v1, v2, vertsBase, vertsTrabajo, norms, uvs, colors, cacheAristas);

                    AgregarTriangulo(nuevosTris, m01, v1, m12);
                    float diag1 = (vertsBase[v0] - vertsBase[m12]).sqrMagnitude;
                    float diag2 = (vertsBase[v2] - vertsBase[m01]).sqrMagnitude;
                    if (diag1 <= diag2)
                    {
                        AgregarTriangulo(nuevosTris, v0, m01, m12);
                        AgregarTriangulo(nuevosTris, v0, m12, v2);
                    }
                    else
                    {
                        AgregarTriangulo(nuevosTris, v0, m01, v2);
                        AgregarTriangulo(nuevosTris, m01, m12, v2);
                    }
                }
            }

            if (!huboDivision) break;

            tris.Clear();
            tris.AddRange(nuevosTris);
        }
    }

    static bool AristaCercaDeEsfera3DYGrande(Vector3 p0, Vector3 p1, Vector3 centro, float radioZonaSq, float maxAristaSq)
    {
        if ((p1 - p0).sqrMagnitude <= maxAristaSq) return false;
        return DistanciaPuntoASegmentoSq(centro, p0, p1) <= radioZonaSq;
    }

    static float DistanciaPuntoASegmentoSq(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 1e-8f) return (p - a).sqrMagnitude;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq);
        Vector3 proj = a + ab * t;
        return (p - proj).sqrMagnitude;
    }

    static int ObtenerOCrearPuntoMedioCrater(
        int i0,
        int i1,
        List<Vector3> vertsBase,
        List<Vector3> vertsTrabajo,
        List<Vector3> norms,
        List<Vector2> uvs,
        List<Color32> colors,
        Dictionary<long, int> cache)
    {
        int lo = i0 < i1 ? i0 : i1;
        int hi = i0 < i1 ? i1 : i0;
        long key = ((long)lo << 32) | (uint)hi;
        if (cache.TryGetValue(key, out int idxExistente))
            return idxExistente;

        int nuevoIdx = vertsBase.Count;
        vertsBase.Add((vertsBase[i0] + vertsBase[i1]) * 0.5f);
        vertsTrabajo.Add((vertsTrabajo[i0] + vertsTrabajo[i1]) * 0.5f);
        Vector3 n = norms[i0] + norms[i1];
        norms.Add(n.sqrMagnitude > 1e-6f ? n.normalized : Vector3.forward);
        uvs.Add((uvs[i0] + uvs[i1]) * 0.5f);
        colors.Add(Color32.Lerp(colors[i0], colors[i1], 0.5f));

        cache[key] = nuevoIdx;
        return nuevoIdx;
    }
}
