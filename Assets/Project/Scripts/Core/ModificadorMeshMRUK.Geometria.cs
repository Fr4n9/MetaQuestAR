using System;
using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

/// <summary>
/// Operaciones geométricas de ModificadorMeshMRUK: subdivisión conforme de aristas,
/// recorte de triángulos (Tenis Breakout) y recorte del hoyo en suelo (Golf).
/// </summary>
public partial class ModificadorMeshMRUK
{
    /// <summary>
    /// Elimina realmente los triángulos de las mallas de EffectMesh cuyo centroide cae dentro de la esfera
    /// de impacto (actualizando MeshFilter.sharedMesh y, si está activo, el MeshCollider del propio EffectMeshObject).
    /// </summary>
    public bool RecortarTriangulosEnEsfera(
        Vector3 centroMundo,
        float radioMundo,
        MRUKAnchor.SceneLabels etiquetasPermitidas,
        float alturaMinSueloGlobalMesh,
        Func<Vector3, bool> excluirPuntoMundo,
        out int triangulosEliminados,
        out bool afectoTecho,
        MRUKAnchor anclaPrioritaria = null)
    {
        if (_entradas.Count == 0)
            SincronizarConEffectMesh();

        triangulosEliminados = 0;
        afectoTecho = false;
        float radio = Mathf.Max(0.05f, radioMundo);
        float radioSq = radio * radio;
        float fallbackSq = (radio * 1.5f) * (radio * 1.5f);

        foreach (var kvp in _entradas)
        {
            var e = kvp.Value;
            if (e == null || !e.ancla || !e.meshEditable || !e.effectMeshGO) continue;
            if (!e.ancla.HasAnyLabel(etiquetasPermitidas)) continue;
            if (e.ancla.HasAnyLabel(MRUKAnchor.SceneLabels.FLOOR) && !e.esGlobalMesh) continue;

            // Descarte rápido por bounding box en mundo antes de recorrer triángulos
            if (e.meshRenderer)
            {
                Bounds b = e.meshRenderer.bounds;
                b.Expand(radio * 2.5f + 0.1f);
                if (!b.Contains(centroMundo)) continue;
            }

            Transform tr = e.effectMeshGO.transform;
            int eliminadosAqui = 0;
            int numTris = e.triangulosBaseCount;
            int mejorFallbackIdx = -1;
            float mejorFallbackDistSq = fallbackSq;

            for (int t = 0; t < numTris; t++)
            {
                if (!e.triActivo[t]) continue;

                Vector3 cMundo = tr.TransformPoint(e.centroidesTriLocal[t]);
                float distSq = (cMundo - centroMundo).sqrMagnitude;
                if (distSq > fallbackSq) continue;

                // En GLOBAL_MESH proteger siempre el suelo real (FLOOR)
                if (e.esGlobalMesh && cMundo.y <= alturaMinSueloGlobalMesh)
                    continue;

                // Proteger puertas/ventanas u otras zonas excluidas en paredes y GLOBAL_MESH
                if (!e.esTecho && excluirPuntoMundo != null && excluirPuntoMundo(cMundo))
                    continue;

                if (distSq <= radioSq)
                {
                    e.triActivo[t] = false;
                    eliminadosAqui++;
                }
                else if (e.ancla == anclaPrioritaria && distSq < mejorFallbackDistSq)
                {
                    mejorFallbackDistSq = distSq;
                    mejorFallbackIdx = t;
                }
            }

            // Si la pelota impactó justo en un vértice/arista y ningún centroide quedó dentro de radio,
            // eliminar al menos el triángulo más cercano del ancla golpeada para garantizar respuesta táctil.
            if (eliminadosAqui == 0 && mejorFallbackIdx >= 0)
            {
                e.triActivo[mejorFallbackIdx] = false;
                eliminadosAqui = 1;
            }

            if (eliminadosAqui <= 0) continue;

            AplicarTriangulosActivos(e);
            e.modificada = true;
            triangulosEliminados += eliminadosAqui;
            if (e.esTecho) afectoTecho = true;
        }

        return triangulosEliminados > 0;
    }

    /// <summary>
    /// Recorta realmente el hueco del hoyo de Golf en la malla FLOOR (y GLOBAL_MESH) de EffectMesh:
    /// refina localmente solo los triángulos cercanos al hoyo y elimina los triángulos interiores al radio
    /// sin invadir nunca el exterior de la copa 3D (HoyoSumergidoMRUK).
    /// </summary>
    public bool RecortarHoyoSueloEnMalla(Vector3 centroMundo, float radioMundo)
    {
        _hoyoSueloActivo = true;
        _centroHoyoSuelo = centroMundo;
        _radioHoyoSuelo = Mathf.Max(0.05f, radioMundo);

        SincronizarConEffectMesh();
        return AplicarRecorteHoyoSueloActual();
    }

    public void RestaurarHoyoSueloEnMalla()
    {
        _hoyoSueloActivo = false;
        RestaurarEtiquetasInterno(MRUKAnchor.SceneLabels.FLOOR | MRUKAnchor.SceneLabels.GLOBAL_MESH, limpiarEstadoHoyo: true);
    }

    bool AplicarRecorteHoyoSueloActual()
    {
        // Restaurar suelo previo antes de recortar en la nueva posición del hoyo
        RestaurarEtiquetasInterno(MRUKAnchor.SceneLabels.FLOOR | MRUKAnchor.SceneLabels.GLOBAL_MESH, limpiarEstadoHoyo: false);

        float radio = Mathf.Max(0.05f, _radioHoyoSuelo);
        float radioInteriorSq = (radio * 0.99f) * (radio * 0.99f);
        float radioZonaRefino = radio * 2.35f;
        int totalEliminados = 0;

        foreach (var kvp in _entradas)
        {
            var e = kvp.Value;
            if (e == null || !e.ancla || !e.meshEditable || !e.effectMeshGO) continue;

            bool esFloor = e.ancla.HasAnyLabel(MRUKAnchor.SceneLabels.FLOOR) && !e.esGlobalMesh;
            if (!esFloor && !e.esGlobalMesh) continue;

            if (e.meshRenderer)
            {
                Bounds b = e.meshRenderer.bounds;
                b.Expand(radioZonaRefino + 0.15f);
                if (!b.Contains(_centroHoyoSuelo)) continue;
            }

            Transform tr = e.effectMeshGO.transform;

            if (esFloor)
            {
                var verts = new List<Vector3>(e.verticesBase);
                var norms = new List<Vector3>(e.normalsBase);
                var uvs = new List<Vector2>(e.uvBase);
                var tris = new List<int>(e.trianglesBase);

                // Refinar localmente solo alrededor del hoyo para cortar triángulos pequeños dentro del círculo
                SubdividirLocalmenteEnZonaXZ(
                    tr,
                    verts,
                    norms,
                    uvs,
                    tris,
                    _centroHoyoSuelo,
                    radioZonaRefino,
                    maxAristaLocal: 0.055f,
                    maxPasadas: 4,
                    maxTriangulosTotales: e.triangulosBaseCount + 450);

                var trisRecortados = new List<int>(tris.Count);
                int eliminadosAqui = 0;

                for (int i = 0; i + 2 < tris.Count; i += 3)
                {
                    int a = tris[i];
                    int b = tris[i + 1];
                    int c = tris[i + 2];

                    Vector3 wa = tr.TransformPoint(verts[a]);
                    Vector3 wb = tr.TransformPoint(verts[b]);
                    Vector3 wc = tr.TransformPoint(verts[c]);

                    bool aDentro = UtilidadesMR.DistanciaXZSq(wa, _centroHoyoSuelo) <= radioInteriorSq;
                    bool bDentro = UtilidadesMR.DistanciaXZSq(wb, _centroHoyoSuelo) <= radioInteriorSq;
                    bool cDentro = UtilidadesMR.DistanciaXZSq(wc, _centroHoyoSuelo) <= radioInteriorSq;

                    if (aDentro && bDentro && cDentro)
                    {
                        eliminadosAqui++;
                        continue;
                    }

                    trisRecortados.Add(a);
                    trisRecortados.Add(b);
                    trisRecortados.Add(c);
                }

                if (eliminadosAqui > 0)
                {
                    var cols = new Color32[verts.Count];
                    for (int i = 0; i < cols.Length; i++)
                        cols[i] = new Color32(0, 0, 0, 0);

                    e.meshEditable.Clear();
                    if (verts.Count > 65535)
                        e.meshEditable.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    e.meshEditable.SetVertices(verts);
                    e.meshEditable.SetNormals(norms);
                    e.meshEditable.SetUVs(0, uvs);
                    e.meshEditable.SetColors(cols);
                    e.meshEditable.SetTriangles(trisRecortados, 0, calculateBounds: true);

                    e.modificada = true;
                    e.topologiaPersonalizada = true;
                    totalEliminados += eliminadosAqui;
                }
            }
            else if (e.esGlobalMesh)
            {
                int numTris = e.triangulosBaseCount;
                int[] baseTris = e.trianglesBase;
                int eliminadosAqui = 0;

                for (int t = 0; t < numTris; t++)
                {
                    if (!e.triActivo[t]) continue;
                    int idx = t * 3;
                    Vector3 wa = tr.TransformPoint(e.verticesBase[baseTris[idx]]);
                    if (Mathf.Abs(wa.y - _centroHoyoSuelo.y) > 0.09f) continue;

                    Vector3 wb = tr.TransformPoint(e.verticesBase[baseTris[idx + 1]]);
                    Vector3 wc = tr.TransformPoint(e.verticesBase[baseTris[idx + 2]]);
                    if (Mathf.Abs(wb.y - _centroHoyoSuelo.y) > 0.09f || Mathf.Abs(wc.y - _centroHoyoSuelo.y) > 0.09f)
                        continue;

                    if (UtilidadesMR.DistanciaXZSq(wa, _centroHoyoSuelo) <= radioInteriorSq &&
                        UtilidadesMR.DistanciaXZSq(wb, _centroHoyoSuelo) <= radioInteriorSq &&
                        UtilidadesMR.DistanciaXZSq(wc, _centroHoyoSuelo) <= radioInteriorSq)
                    {
                        e.triActivo[t] = false;
                        eliminadosAqui++;
                    }
                }

                if (eliminadosAqui > 0)
                {
                    AplicarTriangulosActivos(e);
                    e.modificada = true;
                    totalEliminados += eliminadosAqui;
                }
            }
        }

        if (totalEliminados > 0 && pintorMesh)
            pintorMesh.SincronizarMaterialesEnMallas();

        return totalEliminados > 0;
    }

    static void SubdividirLocalmenteEnZonaXZ(
        Transform tr,
        List<Vector3> verts,
        List<Vector3> norms,
        List<Vector2> uvs,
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
        var nuevosTris = new List<int>(tris.Count + 256);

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

                Vector3 wa = tr.TransformPoint(verts[a]);
                Vector3 wb = tr.TransformPoint(verts[b]);
                Vector3 wc = tr.TransformPoint(verts[c]);

                // Dividir una arista solo si su punto medio (o extremos) caen en la vecindad del hoyo
                // y supera maxAristaLocal; al depender estrictamente de los extremos de cada arista,
                // dos triángulos vecinos acuerdan siempre si dividen la arista (cero T-junctions).
                bool divAB = AristaCercaDeHoyoYGrande(wa, wb, centroMundo, radioZonaSq, maxAristaSq);
                bool divBC = AristaCercaDeHoyoYGrande(wb, wc, centroMundo, radioZonaSq, maxAristaSq);
                bool divCA = AristaCercaDeHoyoYGrande(wc, wa, centroMundo, radioZonaSq, maxAristaSq);

                int countDiv = (divAB ? 1 : 0) + (divBC ? 1 : 0) + (divCA ? 1 : 0);
                if (countDiv == 0)
                {
                    AgregarTriangulo(nuevosTris, a, b, c);
                    continue;
                }

                huboDivision = true;

                if (countDiv == 3)
                {
                    int mab = ObtenerOCrearPuntoMedio(a, b, verts, norms, uvs, cacheAristas);
                    int mbc = ObtenerOCrearPuntoMedio(b, c, verts, norms, uvs, cacheAristas);
                    int mca = ObtenerOCrearPuntoMedio(c, a, verts, norms, uvs, cacheAristas);

                    AgregarTriangulo(nuevosTris, a, mab, mca);
                    AgregarTriangulo(nuevosTris, mab, b, mbc);
                    AgregarTriangulo(nuevosTris, mca, mbc, c);
                    AgregarTriangulo(nuevosTris, mab, mbc, mca);
                }
                else if (countDiv == 1)
                {
                    if (divAB)
                    {
                        int m = ObtenerOCrearPuntoMedio(a, b, verts, norms, uvs, cacheAristas);
                        AgregarTriangulo(nuevosTris, a, m, c);
                        AgregarTriangulo(nuevosTris, m, b, c);
                    }
                    else if (divBC)
                    {
                        int m = ObtenerOCrearPuntoMedio(b, c, verts, norms, uvs, cacheAristas);
                        AgregarTriangulo(nuevosTris, a, b, m);
                        AgregarTriangulo(nuevosTris, a, m, c);
                    }
                    else
                    {
                        int m = ObtenerOCrearPuntoMedio(c, a, verts, norms, uvs, cacheAristas);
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

                    int m01 = ObtenerOCrearPuntoMedio(v0, v1, verts, norms, uvs, cacheAristas);
                    int m12 = ObtenerOCrearPuntoMedio(v1, v2, verts, norms, uvs, cacheAristas);

                    AgregarTriangulo(nuevosTris, m01, v1, m12);
                    float diag1 = (verts[v0] - verts[m12]).sqrMagnitude;
                    float diag2 = (verts[v2] - verts[m01]).sqrMagnitude;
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

    static bool AristaCercaDeHoyoYGrande(Vector3 p0, Vector3 p1, Vector3 centro, float radioZonaSq, float maxAristaSq)
    {
        if ((p1 - p0).sqrMagnitude <= maxAristaSq) return false;
        Vector3 mid = (p0 + p1) * 0.5f;
        return UtilidadesMR.DistanciaXZSq(mid, centro) <= radioZonaSq ||
               UtilidadesMR.DistanciaXZSq(p0, centro) <= radioZonaSq ||
               UtilidadesMR.DistanciaXZSq(p1, centro) <= radioZonaSq;
    }

    static void AsegurarWindingHaciaSala(
        Transform tr,
        List<Vector3> verts,
        List<Vector3> norms,
        List<int> tris,
        bool esTecho,
        Vector3 centroSala)
    {
        if (tris.Count < 3) return;

        // Calcular normal geométrica media en mundo del primer triángulo válido
        Vector3 normalMundo = Vector3.zero;
        Vector3 centroMundo = Vector3.zero;
        for (int i = 0; i + 2 < tris.Count; i += 3)
        {
            Vector3 a = tr.TransformPoint(verts[tris[i]]);
            Vector3 b = tr.TransformPoint(verts[tris[i + 1]]);
            Vector3 c = tr.TransformPoint(verts[tris[i + 2]]);
            Vector3 cr = Vector3.Cross(b - a, c - a);
            if (cr.sqrMagnitude > 1e-8f)
            {
                normalMundo = cr.normalized;
                centroMundo = (a + b + c) * (1f / 3f);
                break;
            }
        }

        if (normalMundo.sqrMagnitude < 0.5f) return;

        Vector3 dirEsperada = esTecho ? Vector3.down : (centroSala - centroMundo);
        if (Vector3.Dot(normalMundo, dirEsperada) < 0f)
        {
            for (int i = 0; i + 2 < tris.Count; i += 3)
                (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);

            for (int i = 0; i < norms.Count; i++)
                norms[i] = -norms[i];
        }
    }

    /// <summary>
    /// Refinamiento conforme de triángulos (1->4, 1->3, 1->2 según aristas que superan maxAristaMundo).
    /// Al usar un diccionario compartido de puntos medios por par de vértices, dos triángulos adyacentes
    /// siempre acuerdan si dividen su arista común: cero T-junctions y contorno exacto de MRUK conservado.
    /// </summary>
    static void SubdividirMallaPorArista(
        Transform tr,
        List<Vector3> verts,
        List<Vector3> norms,
        List<Vector2> uvs,
        List<int> tris,
        float maxAristaMundo,
        int maxTriangulos)
    {
        float maxAristaSq = maxAristaMundo * maxAristaMundo;
        var cacheAristas = new Dictionary<long, int>();
        var nuevosTris = new List<int>(tris.Count * 2);

        const int maxPasadas = 6;
        for (int pasada = 0; pasada < maxPasadas; pasada++)
        {
            int numTrisActual = tris.Count / 3;
            if (numTrisActual >= maxTriangulos) break;

            cacheAristas.Clear();
            nuevosTris.Clear();
            bool huboDivision = false;

            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                int a = tris[i];
                int b = tris[i + 1];
                int c = tris[i + 2];

                Vector3 wa = tr.TransformPoint(verts[a]);
                Vector3 wb = tr.TransformPoint(verts[b]);
                Vector3 wc = tr.TransformPoint(verts[c]);

                bool divAB = (wb - wa).sqrMagnitude > maxAristaSq;
                bool divBC = (wc - wb).sqrMagnitude > maxAristaSq;
                bool divCA = (wa - wc).sqrMagnitude > maxAristaSq;

                int countDiv = (divAB ? 1 : 0) + (divBC ? 1 : 0) + (divCA ? 1 : 0);
                if (countDiv == 0)
                {
                    nuevosTris.Add(a);
                    nuevosTris.Add(b);
                    nuevosTris.Add(c);
                    continue;
                }

                huboDivision = true;

                if (countDiv == 3)
                {
                    int mab = ObtenerOCrearPuntoMedio(a, b, verts, norms, uvs, cacheAristas);
                    int mbc = ObtenerOCrearPuntoMedio(b, c, verts, norms, uvs, cacheAristas);
                    int mca = ObtenerOCrearPuntoMedio(c, a, verts, norms, uvs, cacheAristas);

                    AgregarTriangulo(nuevosTris, a, mab, mca);
                    AgregarTriangulo(nuevosTris, mab, b, mbc);
                    AgregarTriangulo(nuevosTris, mca, mbc, c);
                    AgregarTriangulo(nuevosTris, mab, mbc, mca);
                }
                else if (countDiv == 1)
                {
                    if (divAB)
                    {
                        int m = ObtenerOCrearPuntoMedio(a, b, verts, norms, uvs, cacheAristas);
                        AgregarTriangulo(nuevosTris, a, m, c);
                        AgregarTriangulo(nuevosTris, m, b, c);
                    }
                    else if (divBC)
                    {
                        int m = ObtenerOCrearPuntoMedio(b, c, verts, norms, uvs, cacheAristas);
                        AgregarTriangulo(nuevosTris, a, b, m);
                        AgregarTriangulo(nuevosTris, a, m, c);
                    }
                    else
                    {
                        int m = ObtenerOCrearPuntoMedio(c, a, verts, norms, uvs, cacheAristas);
                        AgregarTriangulo(nuevosTris, a, b, m);
                        AgregarTriangulo(nuevosTris, m, b, c);
                    }
                }
                else // countDiv == 2
                {
                    // Rotar vértices para que las dos aristas divididas sean (v0-v1) y (v1-v2)
                    int v0, v1, v2;
                    if (divAB && divBC) { v0 = a; v1 = b; v2 = c; }
                    else if (divBC && divCA) { v0 = b; v1 = c; v2 = a; }
                    else { v0 = c; v1 = a; v2 = b; }

                    int m01 = ObtenerOCrearPuntoMedio(v0, v1, verts, norms, uvs, cacheAristas);
                    int m12 = ObtenerOCrearPuntoMedio(v1, v2, verts, norms, uvs, cacheAristas);

                    AgregarTriangulo(nuevosTris, m01, v1, m12);

                    // Dividir el cuadrilátero (v0, m01, m12, v2) por la diagonal más corta para buena calidad de triángulos
                    float diag1 = (verts[v0] - verts[m12]).sqrMagnitude;
                    float diag2 = (verts[v2] - verts[m01]).sqrMagnitude;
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

            if ((tris.Count / 3) >= maxTriangulos) break;
        }
    }

    static int ObtenerOCrearPuntoMedio(
        int i0,
        int i1,
        List<Vector3> verts,
        List<Vector3> norms,
        List<Vector2> uvs,
        Dictionary<long, int> cache)
    {
        int lo = i0 < i1 ? i0 : i1;
        int hi = i0 < i1 ? i1 : i0;
        long key = ((long)lo << 32) | (uint)hi;
        if (cache.TryGetValue(key, out int idxExistente))
            return idxExistente;

        int nuevoIdx = verts.Count;
        verts.Add((verts[i0] + verts[i1]) * 0.5f);
        Vector3 n = norms[i0] + norms[i1];
        norms.Add(n.sqrMagnitude > 1e-6f ? n.normalized : Vector3.forward);
        uvs.Add((uvs[i0] + uvs[i1]) * 0.5f);

        cache[key] = nuevoIdx;
        return nuevoIdx;
    }

    static void AgregarTriangulo(List<int> lista, int a, int b, int c)
    {
        lista.Add(a);
        lista.Add(b);
        lista.Add(c);
    }
}
