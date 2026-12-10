using System;
using System.Collections;
using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Gestiona el modo Breakout sobre EffectMesh para Tenis:
/// - Segmenta únicamente paredes (WALL_FACE, INNER_WALL_FACE) y techo (CEILING) de la sala actual
///   en celdas independientes con OclusionPassthrough + PintadoMRUK (sin tocar FLOOR ni muebles).
/// - Excluye aberturas DOOR_FRAME / WINDOW_FRAME dejándolas como oclusión fija no rompible.
/// - Coordina RoomColliders (desactiva BoxCollider sólido de paredes en Tenis y lo restaura al salir).
/// - Coloca un escenario virtual exterior 3D opaco + dianas doradas detrás de paredes y techo.
/// </summary>
public class BreakoutEntornoMRUK : MonoBehaviour
{
    [Header("Referencias")]
    public PlaySpace espacio;
    public EffectMesh effectMesh;
    public PintorMeshMRUK pintorMesh;
    public RoomColliders roomColliders;
    public Material materialFondoExterior;

    [Header("Segmentación de Paredes y Techo")]
    public float tamanoCeldaPared = 0.38f;
    public float tamanoCeldaTecho = 0.45f;

    [Header("Dianas Doradas Tras Muros y Techo")]
    public int cantidadDianasDoradas = 8;
    public float distanciaMinDetrasSuperficie = 0.70f;
    public float distanciaMaxDetrasSuperficie = 1.35f;
    public float tiempoRespawnDianaDorada = 4.5f;

    [Header("Escenario Virtual Exterior")]
    [Tooltip("Opcional: asigna un Prefab o un GameObject de la escena para usarlo como escenario detrás de paredes/techo. Si se deja vacío, se usa el escenario espacial procedural.")]
    public GameObject escenarioExteriorPersonalizado;
    public float radioCupulaFondo = 16f;

    const MRUKAnchor.SceneLabels EtiquetasPared =
        MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE;

    const MRUKAnchor.SceneLabels EtiquetasOcultarEffectMesh =
        MRUKAnchor.SceneLabels.WALL_FACE |
        MRUKAnchor.SceneLabels.INNER_WALL_FACE |
        MRUKAnchor.SceneLabels.INVISIBLE_WALL_FACE |
        MRUKAnchor.SceneLabels.CEILING |
        MRUKAnchor.SceneLabels.GLOBAL_MESH;

    readonly List<MeshRenderer> _renderersEffectMeshOcultos = new();
    readonly List<GameObject> _contenedoresPiezas = new();
    readonly List<PiezaBreakoutMRUK> _piezasRompibles = new();
    readonly List<Pose> _posesDianasDoradas = new();
    readonly List<DianaDoradaTenis> _dianasDoradas = new();

    GameObject _contenedorFondo;
    bool _fondoEsObjetoDeEscena;
    GameObject _contenedorDianasDoradas;
    ParticleSystem[] _poolParticulas;
    int _indiceParticulas;

    Mesh _mallaQuadCompartida;
    Material _matFondoRuntime;
    Material _matOroPrincipal;
    Material _matOroBrillo;
    Material _matEstructuraExterior;
    Material _matAcentoExterior;
    Material _matParticula;

    MRUKRoom _salaSegmentada;
    bool _breakoutActivo;
    bool _construido;

    public bool BreakoutActivo => _breakoutActivo;
    public int TotalPiezasRompibles => _piezasRompibles.Count;

    public event Action<PiezaBreakoutMRUK, Vector3> OnPiezaRota;
    public event Action<DianaDoradaTenis> OnDianaDoradaAcertada;

    void Awake()
    {
        ResolverReferencias();
    }

    void OnDestroy()
    {
        DesuscribirEventosSala();
        DesactivarBreakout();
        LimpiarGeometriaConstruida();

        if (_mallaQuadCompartida) Destroy(_mallaQuadCompartida);
        if (_matFondoRuntime) Destroy(_matFondoRuntime);
        if (_matOroPrincipal) Destroy(_matOroPrincipal);
        if (_matOroBrillo) Destroy(_matOroBrillo);
        if (_matEstructuraExterior) Destroy(_matEstructuraExterior);
        if (_matAcentoExterior) Destroy(_matAcentoExterior);
        if (_matParticula) Destroy(_matParticula);
    }

    void ResolverReferencias()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (!effectMesh) effectMesh = FindFirstObjectByType<EffectMesh>();
        if (!pintorMesh) pintorMesh = GetComponent<PintorMeshMRUK>();
        if (!pintorMesh) pintorMesh = FindFirstObjectByType<PintorMeshMRUK>();
        if (!roomColliders) roomColliders = FindFirstObjectByType<RoomColliders>();
    }

    public void ActivarBreakout()
    {
        ResolverReferencias();
        _breakoutActivo = true;

        MRUKRoom sala = espacio ? espacio.SalaActual : null;
        if (sala == null && MRUK.Instance && MRUK.Instance.Rooms.Count > 0)
            sala = MRUK.Instance.Rooms[0];

        if (sala == null)
        {
            Debug.LogWarning("[BreakoutEntornoMRUK] No hay sala MRUK cargada para segmentar paredes y techo.", this);
            return;
        }

        if (!_construido || _salaSegmentada != sala)
        {
            LimpiarGeometriaConstruida();
            ConstruirTodoParaSala(sala);
        }

        // Desactivar BoxCollider sólido completo de paredes para permitir atravesar huecos (FLOOR intacto)
        if (roomColliders)
            roomColliders.EstablecerCollidersParedesActivos(false);

        SuscribirEventosSala(sala);
        RecolectarRenderersEffectMeshAOcultar();
        EstablecerRenderersEffectMeshOriginales(false);

        for (int i = 0; i < _contenedoresPiezas.Count; i++)
        {
            if (_contenedoresPiezas[i])
                _contenedoresPiezas[i].SetActive(true);
        }

        if (_contenedorFondo)
            _contenedorFondo.SetActive(true);

        if (_contenedorDianasDoradas)
            _contenedorDianasDoradas.SetActive(true);

        RestaurarPiezasYObjetivos();
    }

    public void DesactivarBreakout()
    {
        _breakoutActivo = false;
        DesuscribirEventosSala();
        StopAllCoroutines();

        for (int i = 0; i < _contenedoresPiezas.Count; i++)
        {
            if (_contenedoresPiezas[i])
                _contenedoresPiezas[i].SetActive(false);
        }

        if (_contenedorFondo)
            _contenedorFondo.SetActive(false);

        if (_contenedorDianasDoradas)
            _contenedorDianasDoradas.SetActive(false);

        for (int i = 0; i < _dianasDoradas.Count; i++)
        {
            if (_dianasDoradas[i])
                _dianasDoradas[i].Ocultar();
        }

        // Restaurar mallas originales de EffectMesh y BoxCollider sólido de paredes
        EstablecerRenderersEffectMeshOriginales(true);

        if (roomColliders)
            roomColliders.EstablecerCollidersParedesActivos(true);
    }

    public void RestaurarPiezasYObjetivos()
    {
        StopAllCoroutines();

        for (int i = 0; i < _piezasRompibles.Count; i++)
        {
            if (_piezasRompibles[i])
                _piezasRompibles[i].Restaurar();
        }

        if (_breakoutActivo)
            ColocarDianasDoradas();
    }

    public bool EstaSuperficieRotaEn(Vector3 puntoMundo, float margenExtra = 0.20f)
    {
        for (int i = 0; i < _piezasRompibles.Count; i++)
        {
            var pieza = _piezasRompibles[i];
            if (!pieza || !pieza.EstaRota) continue;

            float radio = pieza.RadioCelda + margenExtra;
            if ((pieza.CentroMundo - puntoMundo).sqrMagnitude <= radio * radio)
                return true;
        }
        return false;
    }

    public DianaDoradaTenis BuscarDianaDoradaActivaCercana(Vector3 desde)
    {
        DianaDoradaTenis mejor = null;
        float mejorDist = float.MaxValue;
        for (int i = 0; i < _dianasDoradas.Count; i++)
        {
            var d = _dianasDoradas[i];
            if (!d || !d.Disponible) continue;
            float dist = (d.transform.position - desde).sqrMagnitude;
            if (dist < mejorDist)
            {
                mejorDist = dist;
                mejor = d;
            }
        }
        return mejor;
    }

    public PiezaBreakoutMRUK BuscarPiezaIntactaCercana(Vector3 desde)
    {
        PiezaBreakoutMRUK mejor = null;
        float mejorDist = float.MaxValue;
        for (int i = 0; i < _piezasRompibles.Count; i++)
        {
            var p = _piezasRompibles[i];
            if (!p || p.EstaRota) continue;
            float dist = (p.CentroMundo - desde).sqrMagnitude;
            if (dist < mejorDist)
            {
                mejorDist = dist;
                mejor = p;
            }
        }
        return mejor;
    }

    void ConstruirTodoParaSala(MRUKRoom sala)
    {
        _salaSegmentada = sala;
        AsegurarRecursosCompartidos();
        AsegurarPoolParticulas();

        Material matOclusion = ResolverMaterialOclusion();
        Material matPintado = pintorMesh ? pintorMesh.materialPintado : null;
        Material[] matsRompible = matPintado && matOclusion
            ? new[] { matOclusion, matPintado }
            : (matOclusion ? new[] { matOclusion } : new[] { matPintado });
        Material[] matsFija = matOclusion ? new[] { matOclusion } : matsRompible;
        PhysicsMaterial physPared = roomColliders ? roomColliders.mueble : null;

        Vector3 centroSala = CalcularCentroSala(sala);
        float sueloY = espacio ? espacio.AlturaSueloEn(centroSala) : (centroSala.y - 1.2f);

        foreach (var ancla in sala.Anchors)
        {
            if (!ancla || !ancla.PlaneRect.HasValue) continue;

            // El suelo (FLOOR) y muebles NO se segmentan nunca
            if (ancla.HasAnyLabel(MRUKAnchor.SceneLabels.FLOOR)) continue;

            bool esPared = ancla.HasAnyLabel(EtiquetasPared);
            bool esTecho = ancla.HasAnyLabel(MRUKAnchor.SceneLabels.CEILING);
            if (!esPared && !esTecho) continue;

            SegmentarAncla(ancla, esTecho, centroSala, sueloY, matsRompible, matsFija, physPared);
        }

        RecolectarRenderersEffectMeshAOcultar();
        ConstruirFondoExterior(centroSala);
        ConstruirPoolDianasDoradas();

        _construido = true;
    }

    void RecolectarRenderersEffectMeshAOcultar()
    {
        if (!effectMesh || effectMesh.EffectMeshObjects == null) return;

        // Ocultar en Tenis los renderers originales de paredes, techo y GLOBAL_MESH
        // (GLOBAL_MESH cubre toda la habitación con OclusionPassthrough y taparía los huecos).
        // FLOOR y muebles NO se tocan y siguen ocluyendo normalmente.
        foreach (var kvp in effectMesh.EffectMeshObjects)
        {
            var ancla = kvp.Key;
            var obj = kvp.Value;
            if (!ancla || obj == null || !obj.effectMeshGO) continue;
            if (ancla.HasAnyLabel(MRUKAnchor.SceneLabels.FLOOR)) continue;
            if (!ancla.HasAnyLabel(EtiquetasOcultarEffectMesh)) continue;

            var renderers = obj.effectMeshGO.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] && !_renderersEffectMeshOcultos.Contains(renderers[i]))
                    _renderersEffectMeshOcultos.Add(renderers[i]);
            }
        }
    }

    void SuscribirEventosSala(MRUKRoom sala)
    {
        DesuscribirEventosSala();
        if (sala == null) return;
        sala.AnchorUpdatedEvent.AddListener(AlActualizarAnclaMRUK);
        sala.AnchorCreatedEvent.AddListener(AlActualizarAnclaMRUK);
    }

    void DesuscribirEventosSala()
    {
        if (_salaSegmentada == null) return;
        _salaSegmentada.AnchorUpdatedEvent.RemoveListener(AlActualizarAnclaMRUK);
        _salaSegmentada.AnchorCreatedEvent.RemoveListener(AlActualizarAnclaMRUK);
    }

    void AlActualizarAnclaMRUK(MRUKAnchor ancla)
    {
        if (!_breakoutActivo || !ancla) return;
        if (ancla.HasAnyLabel(MRUKAnchor.SceneLabels.FLOOR)) return;
        if (!ancla.HasAnyLabel(EtiquetasOcultarEffectMesh)) return;

        // EffectMesh recrea su MeshRenderer al actualizarse un ancla: volver a ocultarlo tras 1 frame
        StartCoroutine(OcultarAnclaRecreadaCoroutine());
    }

    IEnumerator OcultarAnclaRecreadaCoroutine()
    {
        yield return null;
        if (!_breakoutActivo) yield break;
        RecolectarRenderersEffectMeshAOcultar();
        EstablecerRenderersEffectMeshOriginales(false);
    }

    void EstablecerRenderersEffectMeshOriginales(bool activos)
    {
        for (int i = _renderersEffectMeshOcultos.Count - 1; i >= 0; i--)
        {
            if (!_renderersEffectMeshOcultos[i])
            {
                _renderersEffectMeshOcultos.RemoveAt(i);
                continue;
            }
            _renderersEffectMeshOcultos[i].enabled = activos;
        }
    }

    void SegmentarAncla(
        MRUKAnchor ancla,
        bool esTecho,
        Vector3 centroSala,
        float sueloY,
        Material[] matsRompible,
        Material[] matsFija,
        PhysicsMaterial physMaterial)
    {
        Rect rect = ancla.PlaneRect.Value;
        if (rect.width < 0.20f || rect.height < 0.20f) return;

        float pasoBase = esTecho ? Mathf.Max(0.28f, tamanoCeldaTecho) : Mathf.Max(0.25f, tamanoCeldaPared);
        int cols = Mathf.Clamp(Mathf.RoundToInt(rect.width / pasoBase), 1, 14);
        int filas = Mathf.Clamp(Mathf.RoundToInt(rect.height / pasoBase), 1, 10);

        float anchoCelda = rect.width / cols;
        float altoCelda = rect.height / filas;
        float radioCelda = 0.5f * Mathf.Sqrt(anchoCelda * anchoCelda + altoCelda * altoCelda);

        Vector3 normalHaciaSala = CalcularNormalHaciaSala(ancla, esTecho, centroSala);
        Vector3 normalHaciaFuera = -normalHaciaSala;

        var contenedor = new GameObject($"Breakout_{(esTecho ? "Techo" : "Pared")}_{ancla.name}");
        contenedor.transform.SetParent(ancla.transform, false);
        contenedor.transform.localPosition = Vector3.zero;
        contenedor.transform.localRotation = Quaternion.identity;
        contenedor.transform.localScale = Vector3.one;
        _contenedoresPiezas.Add(contenedor);

        bool tieneBoundary = ancla.PlaneBoundary2D != null && ancla.PlaneBoundary2D.Count >= 3;
        int piezasParedEstaAncla = 0;

        for (int ix = 0; ix < cols; ix++)
        {
            float cx = rect.xMin + (ix + 0.5f) * anchoCelda;
            for (int iy = 0; iy < filas; iy++)
            {
                float cy = rect.yMin + (iy + 0.5f) * altoCelda;
                if (tieneBoundary && !CeldaDentroDeBoundary(ancla, cx, cy, anchoCelda, altoCelda))
                    continue;

                Vector3 centroMundo = ancla.transform.TransformPoint(new Vector3(cx, cy, 0f));
                bool enAbertura = !esTecho && espacio && espacio.EstaEnAberturaPared(centroMundo);

                var go = new GameObject(enAbertura ? $"Fija_{ix}_{iy}" : $"Pieza_{ix}_{iy}");
                go.transform.SetParent(contenedor.transform, false);
                go.transform.localPosition = new Vector3(cx, cy, 0f);
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = new Vector3(anchoCelda, altoCelda, 1f);

                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _mallaQuadCompartida;

                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.sharedMaterials = enAbertura ? matsFija : matsRompible;

                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(1f, 1f, 0.08f);
                box.center = Vector3.zero;
                box.material = physMaterial;

                if (!enAbertura)
                {
                    var pieza = go.AddComponent<PiezaBreakoutMRUK>();
                    pieza.Inicializar(mr, box, esTecho, centroMundo, normalHaciaSala, radioCelda);
                    pieza.OnPiezaRota += AlRompersePieza;
                    _piezasRompibles.Add(pieza);
                    piezasParedEstaAncla++;

                    // Candidato para diana dorada detrás de esta pared o por encima de este techo
                    bool esCandidatoDorado = esTecho
                        ? ((ix + iy) % 2 == 0)
                        : (centroMundo.y >= sueloY + 0.95f && centroMundo.y <= sueloY + 2.25f && (ix % 2 == 0) && (iy % 2 == 0));

                    if (esCandidatoDorado)
                    {
                        float dist = UnityEngine.Random.Range(distanciaMinDetrasSuperficie, distanciaMaxDetrasSuperficie);
                        Vector3 posDorada = centroMundo + normalHaciaFuera * dist;
                        Quaternion rotDorada = esTecho
                            ? Quaternion.LookRotation(Vector3.down, Vector3.forward)
                            : Quaternion.LookRotation(normalHaciaSala, Vector3.up);
                        _posesDianasDoradas.Add(new Pose(posDorada, rotDorada));
                    }
                }
            }
        }

        // Si la pared era estrecha y no generó ningún candidato en el muestreo alterno, añadir uno centrado
        if (piezasParedEstaAncla > 0 && _posesDianasDoradas.Count < cantidadDianasDoradas)
        {
            Vector3 centroAncla = ancla.transform.TransformPoint(new Vector3(rect.center.x, rect.center.y, 0f));
            if (esTecho || (centroAncla.y >= sueloY + 0.85f && (!espacio || !espacio.EstaEnAberturaPared(centroAncla))))
            {
                float dist = (distanciaMinDetrasSuperficie + distanciaMaxDetrasSuperficie) * 0.5f;
                Vector3 posDorada = centroAncla + normalHaciaFuera * dist;
                Quaternion rotDorada = esTecho
                    ? Quaternion.LookRotation(Vector3.down, Vector3.forward)
                    : Quaternion.LookRotation(normalHaciaSala, Vector3.up);
                _posesDianasDoradas.Add(new Pose(posDorada, rotDorada));
            }
        }
    }

    static bool CeldaDentroDeBoundary(MRUKAnchor ancla, float cx, float cy, float ancho, float alto)
    {
        if (ancla.IsPositionInBoundary(new Vector2(cx, cy))) return true;
        float dx = ancho * 0.35f;
        float dy = alto * 0.35f;
        return ancla.IsPositionInBoundary(new Vector2(cx - dx, cy - dy)) ||
               ancla.IsPositionInBoundary(new Vector2(cx + dx, cy - dy)) ||
               ancla.IsPositionInBoundary(new Vector2(cx - dx, cy + dy)) ||
               ancla.IsPositionInBoundary(new Vector2(cx + dx, cy + dy));
    }

    static Vector3 CalcularNormalHaciaSala(MRUKAnchor ancla, bool esTecho, Vector3 centroSala)
    {
        if (esTecho) return Vector3.down;

        Vector3 n = ancla.transform.forward;
        Vector3 haciaCentro = centroSala - ancla.transform.position;
        if (Vector3.Dot(n, haciaCentro) < 0f)
            n = -n;
        n.y = 0f;
        if (n.sqrMagnitude < 0.001f) return Vector3.forward;
        return n.normalized;
    }

    Vector3 CalcularCentroSala(MRUKRoom sala)
    {
        if (sala != null && sala.FloorAnchors.Count > 0)
        {
            Vector3 suma = Vector3.zero;
            int n = 0;
            foreach (var f in sala.FloorAnchors)
            {
                if (!f) continue;
                Vector3 p = f.PlaneRect.HasValue
                    ? f.transform.TransformPoint(new Vector3(f.PlaneRect.Value.center.x, f.PlaneRect.Value.center.y, 0f))
                    : f.transform.position;
                suma += p;
                n++;
            }
            if (n > 0) return suma / n + Vector3.up * 1.2f;
        }
        return espacio && espacio.cabeza ? espacio.cabeza.position : Vector3.up * 1.2f;
    }

    void ConstruirFondoExterior(Vector3 centroSala)
    {
        if (escenarioExteriorPersonalizado)
        {
            if (escenarioExteriorPersonalizado.scene.IsValid())
            {
                // Ya es un GameObject colocado a mano en la escena
                _contenedorFondo = escenarioExteriorPersonalizado;
                _fondoEsObjetoDeEscena = true;
            }
            else
            {
                // Es un Prefab del proyecto: instanciarlo centrado en la sala
                _contenedorFondo = Instantiate(escenarioExteriorPersonalizado, centroSala, Quaternion.identity);
                _contenedorFondo.name = $"EscenarioExterior_{escenarioExteriorPersonalizado.name}";
                _fondoEsObjetoDeEscena = false;
            }

            _contenedorFondo.SetActive(false);
            return;
        }

        _fondoEsObjetoDeEscena = false;
        _contenedorFondo = new GameObject("EscenarioVirtualBreakout");
        _contenedorFondo.transform.position = centroSala;
        _contenedorFondo.transform.rotation = Quaternion.identity;

        // 1. Cúpula espacial/celeste opaca rodeando toda la sala (Queue = Geometry 2000)
        var cupula = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        cupula.name = "CupulaEspacialBreakout";
        cupula.transform.SetParent(_contenedorFondo.transform, false);
        cupula.transform.localPosition = Vector3.zero;
        cupula.transform.localScale = Vector3.one * (radioCupulaFondo * 2f);
        var colCupula = cupula.GetComponent<Collider>();
        if (colCupula) Destroy(colCupula);

        var mrCupula = cupula.GetComponent<MeshRenderer>();
        mrCupula.shadowCastingMode = ShadowCastingMode.Off;
        mrCupula.receiveShadows = false;
        mrCupula.sharedMaterial = ResolverMaterialFondo();

        // 2. Elementos 3D distantes alrededor y arriba para potenciar el paralaje real al mover la cabeza
        const int pilares = 10;
        for (int i = 0; i < pilares; i++)
        {
            float ang = (i / (float)pilares) * Mathf.PI * 2f;
            float dist = 7.5f + (i % 3) * 1.6f;
            float altura = 5.5f + (i % 4) * 1.8f;

            var pilar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pilar.name = $"MonolitoExterior_{i}";
            pilar.transform.SetParent(_contenedorFondo.transform, false);
            pilar.transform.localPosition = new Vector3(Mathf.Cos(ang) * dist, altura * 0.15f - 1.2f, Mathf.Sin(ang) * dist);
            pilar.transform.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);
            pilar.transform.localScale = new Vector3(0.55f, altura, 0.55f);
            var col = pilar.GetComponent<Collider>();
            if (col) Destroy(col);
            var mr = pilar.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sharedMaterial = _matEstructuraExterior;

            // Aro/acento luminoso flotante junto al monolito
            var acento = GameObject.CreatePrimitive(PrimitiveType.Cube);
            acento.name = $"AcentoExterior_{i}";
            acento.transform.SetParent(pilar.transform, false);
            acento.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            acento.transform.localScale = new Vector3(1.18f, 0.04f, 1.18f);
            var colA = acento.GetComponent<Collider>();
            if (colA) Destroy(colA);
            var mrA = acento.GetComponent<MeshRenderer>();
            mrA.shadowCastingMode = ShadowCastingMode.Off;
            mrA.receiveShadows = false;
            mrA.sharedMaterial = _matAcentoExterior;
        }

        // Planeta/anillo flotando en lo alto para cuando el jugador rompe el techo
        var astro = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        astro.name = "AstroTechoBreakout";
        astro.transform.SetParent(_contenedorFondo.transform, false);
        astro.transform.localPosition = new Vector3(1.8f, 8.2f, 2.2f);
        astro.transform.localScale = Vector3.one * 2.1f;
        var colAstro = astro.GetComponent<Collider>();
        if (colAstro) Destroy(colAstro);
        var mrAstro = astro.GetComponent<MeshRenderer>();
        mrAstro.shadowCastingMode = ShadowCastingMode.Off;
        mrAstro.receiveShadows = false;
        mrAstro.sharedMaterial = _matAcentoExterior;

        _contenedorFondo.SetActive(false);
    }

    void ConstruirPoolDianasDoradas()
    {
        _contenedorDianasDoradas = new GameObject("DianasDoradasBreakout");
        int total = Mathf.Clamp(cantidadDianasDoradas, 1, Mathf.Max(1, _posesDianasDoradas.Count));

        for (int i = 0; i < total; i++)
        {
            var go = new GameObject($"DianaDorada_{i + 1}");
            go.transform.SetParent(_contenedorDianasDoradas.transform, false);

            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.34f;
            col.center = Vector3.zero;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);

            // Disco dorado exterior
            CrearPiezaDorada(PrimitiveType.Cylinder, "DiscoExterno", Vector3.zero,
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.54f, 0.024f, 0.54f), _matOroPrincipal, visual.transform);

            // Núcleo brillante interior
            CrearPiezaDorada(PrimitiveType.Cylinder, "Nucleo", new Vector3(0f, 0f, 0.014f),
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.28f, 0.026f, 0.28f), _matOroBrillo, visual.transform);

            // Estrella/rombo central para lectura inmediata a través de huecos pequeños
            CrearPiezaDorada(PrimitiveType.Cube, "Rombo", Vector3.zero,
                Quaternion.Euler(0f, 0f, 45f), new Vector3(0.16f, 0.16f, 0.09f), _matOroBrillo, visual.transform);

            var diana = go.AddComponent<DianaDoradaTenis>();
            diana.Inicializar(visual.transform, col);
            diana.OnDianaDoradaAcertada += AlAcertarDianaDorada;
            diana.Ocultar();
            _dianasDoradas.Add(diana);
        }

        _contenedorDianasDoradas.SetActive(false);
    }

    static void CrearPiezaDorada(
        PrimitiveType tipo,
        string nombre,
        Vector3 pos,
        Quaternion rot,
        Vector3 escala,
        Material mat,
        Transform padre)
    {
        var go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = escala;

        var col = go.GetComponent<Collider>();
        if (col) Destroy(col);

        var mr = go.GetComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.sharedMaterial = mat;
    }

    void ColocarDianasDoradas()
    {
        if (_posesDianasDoradas.Count == 0) return;

        // Barajar poses candidatas para repartirlas por distintas paredes y techo
        for (int i = _posesDianasDoradas.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (_posesDianasDoradas[i], _posesDianasDoradas[j]) = (_posesDianasDoradas[j], _posesDianasDoradas[i]);
        }

        int n = Mathf.Min(_dianasDoradas.Count, _posesDianasDoradas.Count);
        for (int i = 0; i < _dianasDoradas.Count; i++)
        {
            if (i < n)
                _dianasDoradas[i].ColocarYActivar(_posesDianasDoradas[i]);
            else
                _dianasDoradas[i].Ocultar();
        }
    }

    void AlRompersePieza(PiezaBreakoutMRUK pieza, Vector3 puntoImpacto)
    {
        EmitirParticulas(puntoImpacto, new Color(0.45f, 0.92f, 1f, 1f), 14);
        OnPiezaRota?.Invoke(pieza, puntoImpacto);
    }

    void AlAcertarDianaDorada(DianaDoradaTenis diana)
    {
        if (diana)
            EmitirParticulas(diana.transform.position, new Color(1f, 0.84f, 0.18f, 1f), 22);

        OnDianaDoradaAcertada?.Invoke(diana);

        if (_breakoutActivo && diana)
            StartCoroutine(RespawnDianaDoradaCoroutine(diana));
    }

    IEnumerator RespawnDianaDoradaCoroutine(DianaDoradaTenis diana)
    {
        yield return new WaitForSeconds(tiempoRespawnDianaDorada);
        if (!_breakoutActivo || !diana || _posesDianasDoradas.Count == 0) yield break;

        Pose elegida = ElegirPoseLibreDianaDorada();
        diana.ColocarYActivar(elegida);
    }

    Pose ElegirPoseLibreDianaDorada()
    {
        int inicio = UnityEngine.Random.Range(0, _posesDianasDoradas.Count);
        for (int k = 0; k < _posesDianasDoradas.Count; k++)
        {
            Pose candidata = _posesDianasDoradas[(inicio + k) % _posesDianasDoradas.Count];
            bool ocupada = false;
            for (int i = 0; i < _dianasDoradas.Count; i++)
            {
                var d = _dianasDoradas[i];
                if (d && d.Disponible && (d.transform.position - candidata.position).sqrMagnitude < 0.45f)
                {
                    ocupada = true;
                    break;
                }
            }
            if (!ocupada) return candidata;
        }
        return _posesDianasDoradas[inicio];
    }

    void AsegurarPoolParticulas()
    {
        if (_poolParticulas != null) return;

        _poolParticulas = new ParticleSystem[3];
        for (int i = 0; i < _poolParticulas.Length; i++)
        {
            var go = new GameObject($"ParticulasBreakout_{i}");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.45f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
            main.gravityModifier = 0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = _matParticula;

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _poolParticulas[i] = ps;
        }
    }

    void EmitirParticulas(Vector3 pos, Color color, int cantidad)
    {
        if (_poolParticulas == null || _poolParticulas.Length == 0) return;

        var ps = _poolParticulas[_indiceParticulas];
        _indiceParticulas = (_indiceParticulas + 1) % _poolParticulas.Length;
        if (!ps) return;

        ps.transform.position = pos;
        var main = ps.main;
        main.startColor = color;
        ps.Emit(cantidad);
    }

    void AsegurarRecursosCompartidos()
    {
        if (!_mallaQuadCompartida)
        {
            _mallaQuadCompartida = new Mesh { name = "QuadCeldaBreakoutMRUK" };
            _mallaQuadCompartida.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            _mallaQuadCompartida.normals = new[]
            {
                Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward
            };
            _mallaQuadCompartida.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            _mallaQuadCompartida.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _mallaQuadCompartida.RecalculateBounds();
        }

        if (!_matOroPrincipal)
            _matOroPrincipal = CrearMaterialURP(new Color(0.98f, 0.76f, 0.14f, 1f), metallic: 0.75f, smoothness: 0.78f, emision: new Color(0.55f, 0.36f, 0.04f, 1f));
        if (!_matOroBrillo)
            _matOroBrillo = CrearMaterialURP(new Color(1.0f, 0.94f, 0.45f, 1f), metallic: 0.25f, smoothness: 0.85f, emision: new Color(1.25f, 0.95f, 0.20f, 1f));
        if (!_matEstructuraExterior)
            _matEstructuraExterior = CrearMaterialURP(new Color(0.11f, 0.17f, 0.30f, 1f), metallic: 0.4f, smoothness: 0.5f, emision: Color.black);
        if (!_matAcentoExterior)
            _matAcentoExterior = CrearMaterialURP(new Color(0.20f, 0.85f, 1.0f, 1f), metallic: 0.1f, smoothness: 0.7f, emision: new Color(0.35f, 1.15f, 1.45f, 1f));
        if (!_matParticula)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!sh) sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (!sh) sh = Shader.Find("Sprites/Default");
            _matParticula = new Material(sh);
            if (_matParticula.HasProperty("_BaseColor")) _matParticula.SetColor("_BaseColor", Color.white);
            if (_matParticula.HasProperty("_Color")) _matParticula.SetColor("_Color", Color.white);
        }
    }

    Material ResolverMaterialOclusion()
    {
        if (pintorMesh && pintorMesh.materialOclusion) return pintorMesh.materialOclusion;
        if (effectMesh && effectMesh.MeshMaterial) return effectMesh.MeshMaterial;
        return null;
    }

    Material ResolverMaterialFondo()
    {
        if (materialFondoExterior) return materialFondoExterior;
        if (!_matFondoRuntime)
        {
            var sh = Shader.Find("Project/FondoBreakoutMRUK");
            if (!sh) sh = Shader.Find("Universal Render Pipeline/Unlit");
            _matFondoRuntime = new Material(sh);
            _matFondoRuntime.renderQueue = 2000;
        }
        return _matFondoRuntime;
    }

    static Material CrearMaterialURP(Color color, float metallic, float smoothness, Color emision)
    {
        var sh = Shader.Find("Universal Render Pipeline/Lit");
        if (!sh) sh = Shader.Find("Universal Render Pipeline/Unlit");
        var mat = new Material(sh);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (emision.maxColorComponent > 0.01f)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emision);
        }
        mat.renderQueue = 2000;
        return mat;
    }

    void LimpiarGeometriaConstruida()
    {
        EstablecerRenderersEffectMeshOriginales(true);
        _renderersEffectMeshOcultos.Clear();

        for (int i = 0; i < _piezasRompibles.Count; i++)
        {
            if (_piezasRompibles[i])
                _piezasRompibles[i].OnPiezaRota -= AlRompersePieza;
        }
        _piezasRompibles.Clear();

        for (int i = 0; i < _contenedoresPiezas.Count; i++)
        {
            if (_contenedoresPiezas[i])
                Destroy(_contenedoresPiezas[i]);
        }
        _contenedoresPiezas.Clear();

        for (int i = 0; i < _dianasDoradas.Count; i++)
        {
            if (_dianasDoradas[i])
                _dianasDoradas[i].OnDianaDoradaAcertada -= AlAcertarDianaDorada;
        }
        _dianasDoradas.Clear();

        if (_contenedorDianasDoradas)
        {
            Destroy(_contenedorDianasDoradas);
            _contenedorDianasDoradas = null;
        }

        if (_contenedorFondo)
        {
            if (_fondoEsObjetoDeEscena)
                _contenedorFondo.SetActive(false);
            else
                Destroy(_contenedorFondo);
            _contenedorFondo = null;
            _fondoEsObjetoDeEscena = false;
        }

        _posesDianasDoradas.Clear();
        _salaSegmentada = null;
        _construido = false;
    }
}
