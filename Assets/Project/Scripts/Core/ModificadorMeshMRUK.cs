using System;
using System.Collections;
using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

/// <summary>
/// Gestiona la modificación real en tiempo de ejecución de las mallas generadas por MRUK EffectMesh:
/// - Toma el Mesh original de cada EffectMeshObject y, si es un plano con triángulos grandes
///   (WALL_FACE, INNER_WALL_FACE, CEILING, FLOOR, muebles), lo subdivide mediante refinamiento
///   conforme de aristas (sin T-junctions) preservando exactamente el contorno escaneado y CutHoles.
/// - Guarda un snapshot base inmutable por ancla (vértices, normales, UVs, triángulos y colores α=0)
///   y asigna una instancia editable (MarkDynamic) al MeshFilter del propio EffectMeshObject.
/// - Permite recortar triángulos en runtime (Tenis Breakout, y preparado para Golf/PvP) y restaurar
///   todas las mallas intactas en 1 frame al cambiar de deporte para que PintorMeshMRUK vuelva a pintarlas.
/// </summary>
public class ModificadorMeshMRUK : MonoBehaviour
{
    public const MRUKAnchor.SceneLabels EtiquetasPared =
        MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE;

    public const MRUKAnchor.SceneLabels EtiquetasBreakoutColision =
        MRUKAnchor.SceneLabels.WALL_FACE |
        MRUKAnchor.SceneLabels.INNER_WALL_FACE |
        MRUKAnchor.SceneLabels.CEILING;

    public const MRUKAnchor.SceneLabels EtiquetasBreakoutVisual =
        MRUKAnchor.SceneLabels.WALL_FACE |
        MRUKAnchor.SceneLabels.INNER_WALL_FACE |
        MRUKAnchor.SceneLabels.INVISIBLE_WALL_FACE |
        MRUKAnchor.SceneLabels.CEILING |
        MRUKAnchor.SceneLabels.GLOBAL_MESH;

    [Header("Referencias MRUK")]
    public EffectMesh effectMesh;
    public PintorMeshMRUK pintorMesh;
    public PlaySpace espacio;

    [Header("Subdivisión de EffectMesh")]
    [Tooltip("Longitud máxima aproximada de arista al subdividir paredes (m). Similar al tamaño de celda Breakout.")]
    public float longitudMaxAristaPared = 0.52f;
    [Tooltip("Longitud máxima aproximada de arista al subdividir techo (m).")]
    public float longitudMaxAristaTecho = 0.62f;
    [Tooltip("Longitud máxima aproximada de arista para suelo y muebles (m).")]
    public float longitudMaxAristaOtros = 0.46f;
    [Tooltip("Límite de seguridad de triángulos por ancla subdividida para mantener rendimiento en Quest.")]
    public int maxTriangulosPorAncla = 500;
    [Tooltip("Si GLOBAL_MESH ya trae al menos esta cantidad de triángulos, no se subdivide más.")]
    public int umbralTriangulosGlobalMesh = 180;

    public event Action<MRUKAnchor, bool, Vector3, Vector3> OnImpactoPelotaEnMalla;

    public const int MaxCrateresShader = 12;

    static readonly int IdCrateresActivos = Shader.PropertyToID("_CrateresActivos");
    static readonly int IdCrateresCount = Shader.PropertyToID("_CrateresCount");
    static readonly int IdCrateresBounds = Shader.PropertyToID("_CrateresBounds");
    static readonly int IdCrateresPosRadio = Shader.PropertyToID("_CrateresPosRadio");
    static readonly int IdCrateresNormal = Shader.PropertyToID("_CrateresNormal");

    class EntradaMallaEditable
    {
        public MRUKAnchor ancla;
        public GameObject effectMeshGO;
        public MeshFilter meshFilter;
        public MeshRenderer meshRenderer;
        public MeshCollider meshCollider;
        public ReceptorImpactoEffectMesh receptorImpacto;

        public Mesh meshOriginalFuente;
        public Mesh meshEditable;

        public Vector3[] verticesBase;
        public Vector3[] normalsBase;
        public Vector2[] uvBase;
        public Color32[] colorsBase;
        public int[] trianglesBase;
        public Vector3[] centroidesTriLocal;

        public Vector3[] verticesTrabajo;
        public Color32[] colorsTrabajo;
        public bool[] triActivo;
        public readonly List<int> trisActivosBuffer = new();

        public List<Vector3> craterVertsBase;
        public List<Vector3> craterVerts;
        public List<Vector3> craterNorms;
        public List<Vector2> craterUvs;
        public List<Color32> craterColors;
        public List<int> craterTris;

        public bool modificada;
        public bool tieneCrater;
        public bool topologiaPersonalizada;
        public bool colliderSucio;
        public bool esTecho;
        public bool esPared;
        public bool esGlobalMesh;
        public int triangulosBaseCount;
    }

    readonly Dictionary<MRUKAnchor, EntradaMallaEditable> _entradas = new();
    readonly List<MRUKAnchor> _clavesAEliminar = new();

    MRUKRoom _salaSuscrita;
    Coroutine _corrutinaSincronizacion;
    int _ultimaCantidadMallas = -1;

    bool _breakoutCollidersActivos;
    bool _hayCollidersSucios;
    bool _hayCrateresActivos;
    int _crateresCount;
    int _crateresCursor;
    readonly Vector4[] _bufferCrateresPosRadio = new Vector4[MaxCrateresShader];
    readonly Vector4[] _bufferCrateresNormal = new Vector4[MaxCrateresShader];
    bool _hoyoSueloActivo;
    Vector3 _centroHoyoSuelo;
    float _radioHoyoSuelo;
    PhysicsMaterial _materialFisicoBreakout;

    public int CantidadMallasRegistradas => _entradas.Count;

    void Awake()
    {
        ResolverReferencias();
        LimpiarUniformsCrateres();
    }

    void OnDisable()
    {
        LimpiarUniformsCrateres();
    }

    void Start()
    {
        ResolverReferencias();
        if (MRUK.Instance)
            MRUK.Instance.RegisterSceneLoadedCallback(AlCargarEscenaMRUK);

        SincronizarConEffectMesh();
    }

    void LateUpdate()
    {
        if (effectMesh && effectMesh.EffectMeshObjects != null)
        {
            int cantidadActual = effectMesh.EffectMeshObjects.Count;
            if (cantidadActual > 0 && cantidadActual != _ultimaCantidadMallas)
                SincronizarConEffectMesh();
        }

        if (_hayCollidersSucios)
            ProcesarCollidersSucios();
    }

    void ProcesarCollidersSucios()
    {
        _hayCollidersSucios = false;
        foreach (var kvp in _entradas)
        {
            var e = kvp.Value;
            if (e == null || !e.colliderSucio) continue;
            e.colliderSucio = false;

            if (!e.meshCollider || !_breakoutCollidersActivos || !EsAnclaColisionBreakout(e.ancla))
                continue;

            if (e.trisActivosBuffer.Count >= 3)
            {
                e.meshCollider.enabled = true;
                e.meshCollider.sharedMesh = null;
                e.meshCollider.sharedMesh = e.meshEditable;
            }
            else
            {
                e.meshCollider.enabled = false;
            }
        }
    }

    void OnDestroy()
    {
        LimpiarUniformsCrateres();
        DesuscribirEventosSala();
        foreach (var kvp in _entradas)
        {
            var e = kvp.Value;
            if (e != null && e.meshEditable)
                Destroy(e.meshEditable);
        }
        _entradas.Clear();
    }

    public void ResolverReferencias()
    {
        if (!effectMesh) effectMesh = FindFirstObjectByType<EffectMesh>();
        if (!pintorMesh) pintorMesh = GetComponent<PintorMeshMRUK>();
        if (!pintorMesh) pintorMesh = FindFirstObjectByType<PintorMeshMRUK>();
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
    }

    void AlCargarEscenaMRUK()
    {
        ResolverReferencias();
        SuscribirEventosSalaActual();
        SincronizarConEffectMesh();

        if (_corrutinaSincronizacion != null)
            StopCoroutine(_corrutinaSincronizacion);
        _corrutinaSincronizacion = StartCoroutine(SincronizarTrasCargaCoroutine());
    }

    IEnumerator SincronizarTrasCargaCoroutine()
    {
        for (int i = 0; i < 15; i++)
        {
            yield return null;
            SincronizarConEffectMesh();
        }
        _corrutinaSincronizacion = null;
    }

    void SuscribirEventosSalaActual()
    {
        MRUKRoom sala = espacio ? espacio.SalaActual : null;
        if (sala == null && MRUK.Instance && MRUK.Instance.Rooms.Count > 0)
            sala = MRUK.Instance.Rooms[0];

        if (sala == _salaSuscrita) return;

        DesuscribirEventosSala();
        _salaSuscrita = sala;
        if (_salaSuscrita != null)
        {
            _salaSuscrita.AnchorCreatedEvent.AddListener(AlActualizarAnclaMRUK);
            _salaSuscrita.AnchorUpdatedEvent.AddListener(AlActualizarAnclaMRUK);
        }
    }

    void DesuscribirEventosSala()
    {
        if (_salaSuscrita == null) return;
        _salaSuscrita.AnchorCreatedEvent.RemoveListener(AlActualizarAnclaMRUK);
        _salaSuscrita.AnchorUpdatedEvent.RemoveListener(AlActualizarAnclaMRUK);
        _salaSuscrita = null;
    }

    void AlActualizarAnclaMRUK(MRUKAnchor _)
    {
        StartCoroutine(SincronizarSiguienteFrameCoroutine());
    }

    IEnumerator SincronizarSiguienteFrameCoroutine()
    {
        yield return null;
        SincronizarConEffectMesh();
    }

    public void SincronizarConEffectMesh()
    {
        ResolverReferencias();
        SuscribirEventosSalaActual();

        if (!effectMesh || effectMesh.EffectMeshObjects == null) return;

        Vector3 centroSala = CalcularCentroSala();

        // Limpiar entradas cuyos anclas u objetos hayan desaparecido
        _clavesAEliminar.Clear();
        foreach (var kvp in _entradas)
        {
            if (!kvp.Key || kvp.Value == null || !kvp.Value.effectMeshGO ||
                !effectMesh.EffectMeshObjects.ContainsKey(kvp.Key))
            {
                _clavesAEliminar.Add(kvp.Key);
            }
        }
        for (int i = 0; i < _clavesAEliminar.Count; i++)
        {
            var clave = _clavesAEliminar[i];
            if (_entradas.TryGetValue(clave, out var vieja) && vieja != null && vieja.meshEditable)
                Destroy(vieja.meshEditable);
            _entradas.Remove(clave);
        }

        bool huboCambios = false;
        foreach (var kvp in effectMesh.EffectMeshObjects)
        {
            MRUKAnchor ancla = kvp.Key;
            var obj = kvp.Value;
            if (!ancla || obj == null || !obj.effectMeshGO) continue;

            var mf = obj.effectMeshGO.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh) continue;

            // Si ya tenemos registrada esta ancla y el MeshFilter sigue apuntando a nuestra malla editable, no recrear
            if (_entradas.TryGetValue(ancla, out var existente) &&
                existente != null &&
                existente.effectMeshGO == obj.effectMeshGO &&
                mf.sharedMesh == existente.meshEditable)
            {
                if (_breakoutCollidersActivos && EsAnclaColisionBreakout(ancla))
                    AsegurarColliderBreakoutEnEntrada(existente, true);
                continue;
            }

            if (existente != null && existente.meshEditable)
                Destroy(existente.meshEditable);

            var nueva = CrearEntradaEditable(ancla, obj.effectMeshGO, mf, centroSala);
            if (nueva != null)
            {
                _entradas[ancla] = nueva;
                huboCambios = true;
                if (_breakoutCollidersActivos && EsAnclaColisionBreakout(ancla))
                    AsegurarColliderBreakoutEnEntrada(nueva, true);
            }
        }

        _ultimaCantidadMallas = effectMesh.EffectMeshObjects.Count;

        if (huboCambios && _hoyoSueloActivo)
            AplicarRecorteHoyoSueloActual();

        if (huboCambios && pintorMesh)
            pintorMesh.SincronizarMaterialesEnMallas();
    }

    public int ContarTriangulosRompiblesBreakout()
    {
        SincronizarConEffectMesh();
        int total = 0;
        foreach (var kvp in _entradas)
        {
            var e = kvp.Value;
            if (e != null && (e.esPared || e.esTecho))
                total += e.triangulosBaseCount;
        }
        return total;
    }

    public void EstablecerMeshCollidersBreakoutActivos(bool activos, PhysicsMaterial materialFisico = null)
    {
        _breakoutCollidersActivos = activos;
        if (materialFisico) _materialFisicoBreakout = materialFisico;

        SincronizarConEffectMesh();

        foreach (var kvp in _entradas)
        {
            var e = kvp.Value;
            if (e == null || !e.effectMeshGO) continue;
            if (!EsAnclaColisionBreakout(e.ancla)) continue;

            AsegurarColliderBreakoutEnEntrada(e, activos);
        }
    }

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
        _hayCrateresActivos = true;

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
        _hayCrateresActivos = false;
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

                    bool aDentro = DistanciaXZSq(wa, _centroHoyoSuelo) <= radioInteriorSq;
                    bool bDentro = DistanciaXZSq(wb, _centroHoyoSuelo) <= radioInteriorSq;
                    bool cDentro = DistanciaXZSq(wc, _centroHoyoSuelo) <= radioInteriorSq;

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

                    if (DistanciaXZSq(wa, _centroHoyoSuelo) <= radioInteriorSq &&
                        DistanciaXZSq(wb, _centroHoyoSuelo) <= radioInteriorSq &&
                        DistanciaXZSq(wc, _centroHoyoSuelo) <= radioInteriorSq)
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
        return DistanciaXZSq(mid, centro) <= radioZonaSq ||
               DistanciaXZSq(p0, centro) <= radioZonaSq ||
               DistanciaXZSq(p1, centro) <= radioZonaSq;
    }

    static float DistanciaXZSq(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    public void RestaurarTodasLasMallas()
    {
        RestaurarEtiquetasInterno((MRUKAnchor.SceneLabels)~0, limpiarEstadoHoyo: true);
    }

    public void RestaurarEtiquetas(MRUKAnchor.SceneLabels etiquetas)
    {
        bool limpiaFloor = (etiquetas & MRUKAnchor.SceneLabels.FLOOR) != 0;
        RestaurarEtiquetasInterno(etiquetas, limpiarEstadoHoyo: limpiaFloor);
    }

    void RestaurarEtiquetasInterno(MRUKAnchor.SceneLabels etiquetas, bool limpiarEstadoHoyo)
    {
        if (limpiarEstadoHoyo)
            _hoyoSueloActivo = false;

        bool algunaRestaurada = false;

        foreach (var kvp in _entradas)
        {
            var e = kvp.Value;
            if (e == null || !e.ancla || !e.meshEditable) continue;
            if (!e.modificada) continue;
            if (!e.ancla.HasAnyLabel(etiquetas)) continue;

            Array.Copy(e.verticesBase, e.verticesTrabajo, e.verticesBase.Length);
            Array.Copy(e.colorsBase, e.colorsTrabajo, e.colorsBase.Length);
            for (int i = 0; i < e.triActivo.Length; i++)
                e.triActivo[i] = true;

            if (e.topologiaPersonalizada)
            {
                e.meshEditable.Clear();
                if (e.verticesBase.Length > 65535)
                    e.meshEditable.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                e.meshEditable.SetVertices(e.verticesTrabajo);
                e.meshEditable.SetNormals(e.normalsBase);
                e.meshEditable.SetUVs(0, e.uvBase);
                e.meshEditable.SetColors(e.colorsTrabajo);
                e.meshEditable.SetTriangles(e.trianglesBase, 0, calculateBounds: true);
                e.topologiaPersonalizada = false;
                e.craterVertsBase = null;
                e.craterVerts = null;
                e.craterNorms = null;
                e.craterUvs = null;
                e.craterColors = null;
                e.craterTris = null;
            }
            else
            {
                e.meshEditable.SetVertices(e.verticesTrabajo);
                e.meshEditable.SetNormals(e.normalsBase);
                e.meshEditable.SetColors(e.colorsTrabajo);
                e.meshEditable.SetTriangles(e.trianglesBase, 0, calculateBounds: true);
            }

            if (e.meshCollider)
            {
                bool debeEstarActivo = _breakoutCollidersActivos && EsAnclaColisionBreakout(e.ancla);
                e.meshCollider.sharedMesh = null;
                e.meshCollider.sharedMesh = e.meshEditable;
                e.meshCollider.enabled = debeEstarActivo;
            }

            e.modificada = false;
            e.tieneCrater = false;
            e.colliderSucio = false;
            algunaRestaurada = true;
        }

        bool quedanCrateres = false;
        foreach (var kvp in _entradas)
        {
            if (kvp.Value != null && kvp.Value.tieneCrater)
            {
                quedanCrateres = true;
                break;
            }
        }
        if (!quedanCrateres)
            LimpiarUniformsCrateres();
        else
        {
            _hayCrateresActivos = true;
            Shader.SetGlobalFloat(IdCrateresActivos, 1f);
        }

        if (algunaRestaurada && pintorMesh)
            pintorMesh.SincronizarMaterialesEnMallas();
    }

    void AplicarTriangulosActivos(EntradaMallaEditable e)
    {
        var buffer = e.trisActivosBuffer;
        buffer.Clear();

        int numTris = e.triangulosBaseCount;
        int[] baseTris = e.trianglesBase;
        for (int t = 0; t < numTris; t++)
        {
            if (!e.triActivo[t]) continue;
            int idx = t * 3;
            buffer.Add(baseTris[idx]);
            buffer.Add(baseTris[idx + 1]);
            buffer.Add(baseTris[idx + 2]);
        }

        e.meshEditable.SetTriangles(buffer, 0, calculateBounds: false);

        if (e.meshCollider && _breakoutCollidersActivos && EsAnclaColisionBreakout(e.ancla))
        {
            // Agrupar re-cooking de PhysX a 1 sola actualización por ancla y frame en LateUpdate
            e.colliderSucio = true;
            _hayCollidersSucios = true;
        }
    }

    void AsegurarColliderBreakoutEnEntrada(EntradaMallaEditable e, bool activo)
    {
        if (!e.effectMeshGO) return;

        if (!e.meshCollider)
        {
            e.meshCollider = e.effectMeshGO.GetComponent<MeshCollider>();
            if (!e.meshCollider)
                e.meshCollider = e.effectMeshGO.AddComponent<MeshCollider>();
            e.meshCollider.convex = false;
            // La malla subdividida conforme ya es limpia: desactivar mesh cleaning/welding acelera el cooking en Quest
            e.meshCollider.cookingOptions = MeshColliderCookingOptions.UseFastMidphase;
        }

        if (_materialFisicoBreakout)
            e.meshCollider.material = _materialFisicoBreakout;

        if (activo)
        {
            int activosCount = e.modificada ? e.trisActivosBuffer.Count : e.trianglesBase.Length;
            if (activosCount >= 3)
            {
                e.meshCollider.sharedMesh = null;
                e.meshCollider.sharedMesh = e.meshEditable;
                e.meshCollider.enabled = true;
            }
            else
            {
                e.meshCollider.enabled = false;
            }
        }
        else
        {
            e.meshCollider.enabled = false;
        }

        if (!e.receptorImpacto)
        {
            e.receptorImpacto = e.effectMeshGO.GetComponent<ReceptorImpactoEffectMesh>();
            if (!e.receptorImpacto)
                e.receptorImpacto = e.effectMeshGO.AddComponent<ReceptorImpactoEffectMesh>();
        }
        e.receptorImpacto.Inicializar(this, e.ancla, e.esTecho);
        e.receptorImpacto.enabled = activo;
    }

    internal void NotificarImpactoPelota(MRUKAnchor ancla, bool esTecho, Vector3 puntoImpacto, Vector3 normalImpacto)
    {
        OnImpactoPelotaEnMalla?.Invoke(ancla, esTecho, puntoImpacto, normalImpacto);
    }

    EntradaMallaEditable CrearEntradaEditable(MRUKAnchor ancla, GameObject go, MeshFilter mf, Vector3 centroSala)
    {
        Mesh fuente = mf.sharedMesh;
        if (!fuente || fuente.vertexCount < 3 || fuente.triangles == null || fuente.triangles.Length < 3)
            return null;

        bool esTecho = ancla.HasAnyLabel(MRUKAnchor.SceneLabels.CEILING);
        bool esPared = ancla.HasAnyLabel(EtiquetasPared);
        bool esGlobalMesh = ancla.HasAnyLabel(MRUKAnchor.SceneLabels.GLOBAL_MESH);

        float maxArista = esTecho
            ? Mathf.Max(0.22f, longitudMaxAristaTecho)
            : (esPared ? Mathf.Max(0.20f, longitudMaxAristaPared) : Mathf.Max(0.20f, longitudMaxAristaOtros));

        var verts = new List<Vector3>(fuente.vertices);
        var norms = new List<Vector3>();
        if (fuente.normals != null && fuente.normals.Length == verts.Count)
            norms.AddRange(fuente.normals);
        else
            for (int i = 0; i < verts.Count; i++) norms.Add(Vector3.forward);

        var uvs = new List<Vector2>();
        if (fuente.uv != null && fuente.uv.Length == verts.Count)
            uvs.AddRange(fuente.uv);
        else
            for (int i = 0; i < verts.Count; i++) uvs.Add(Vector2.zero);

        var tris = new List<int>(fuente.triangles);

        // En paredes y techo aseguramos que el winding de triángulos mire hacia el interior de la sala
        // para que el MeshCollider no convexo de PhysX siempre colisione desde dentro de la habitación.
        if ((esPared || esTecho) && !esGlobalMesh)
            AsegurarWindingHaciaSala(go.transform, verts, norms, tris, esTecho, centroSala);

        bool debeSubdividir = !esGlobalMesh || (tris.Count / 3) < umbralTriangulosGlobalMesh;
        if (debeSubdividir)
        {
            SubdividirMallaPorArista(
                go.transform,
                verts,
                norms,
                uvs,
                tris,
                maxArista,
                Mathf.Max(64, maxTriangulosPorAncla));
        }

        int vCount = verts.Count;
        int triCount = tris.Count / 3;
        if (vCount < 3 || triCount < 1) return null;

        var colorsBase = new Color32[vCount];
        for (int i = 0; i < vCount; i++)
            colorsBase[i] = new Color32(0, 0, 0, 0);

        var vertsBase = verts.ToArray();
        var normsBase = norms.ToArray();
        var uvBase = uvs.ToArray();
        var trisBase = tris.ToArray();

        var centroides = new Vector3[triCount];
        for (int t = 0; t < triCount; t++)
        {
            int idx = t * 3;
            centroides[t] = (vertsBase[trisBase[idx]] + vertsBase[trisBase[idx + 1]] + vertsBase[trisBase[idx + 2]]) * (1f / 3f);
        }

        var meshEditable = new Mesh
        {
            name = $"{ancla.name}_EditableMRUK"
        };
        if (vCount > 65535)
            meshEditable.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        meshEditable.MarkDynamic();

        var vertsTrabajo = new Vector3[vCount];
        var colorsTrabajo = new Color32[vCount];
        Array.Copy(vertsBase, vertsTrabajo, vCount);
        Array.Copy(colorsBase, colorsTrabajo, vCount);

        meshEditable.SetVertices(vertsTrabajo);
        meshEditable.SetNormals(normsBase);
        meshEditable.SetUVs(0, uvBase);
        meshEditable.SetColors(colorsTrabajo);
        meshEditable.SetTriangles(trisBase, 0, calculateBounds: true);

        mf.sharedMesh = meshEditable;

        var entrada = new EntradaMallaEditable
        {
            ancla = ancla,
            effectMeshGO = go,
            meshFilter = mf,
            meshRenderer = go.GetComponent<MeshRenderer>(),
            meshOriginalFuente = fuente,
            meshEditable = meshEditable,
            verticesBase = vertsBase,
            normalsBase = normsBase,
            uvBase = uvBase,
            colorsBase = colorsBase,
            trianglesBase = trisBase,
            centroidesTriLocal = centroides,
            verticesTrabajo = vertsTrabajo,
            colorsTrabajo = colorsTrabajo,
            triActivo = new bool[triCount],
            esTecho = esTecho,
            esPared = esPared,
            esGlobalMesh = esGlobalMesh,
            triangulosBaseCount = triCount,
            modificada = false
        };

        for (int t = 0; t < triCount; t++)
            entrada.triActivo[t] = true;

        return entrada;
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

    static bool EsAnclaColisionBreakout(MRUKAnchor ancla)
    {
        if (!ancla) return false;
        if (ancla.HasAnyLabel(MRUKAnchor.SceneLabels.FLOOR)) return false;
        return ancla.HasAnyLabel(EtiquetasBreakoutColision);
    }

    Vector3 CalcularCentroSala()
    {
        MRUKRoom sala = espacio ? espacio.SalaActual : null;
        if (sala == null && MRUK.Instance && MRUK.Instance.Rooms.Count > 0)
            sala = MRUK.Instance.Rooms[0];

        if (sala != null && sala.FloorAnchors != null && sala.FloorAnchors.Count > 0)
        {
            Vector3 suma = Vector3.zero;
            int n = 0;
            for (int i = 0; i < sala.FloorAnchors.Count; i++)
            {
                var f = sala.FloorAnchors[i];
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
}

/// <summary>
/// Receptor ligero adjuntado directamente sobre cada GameObject de EffectMesh (pared/techo)
/// durante el modo Tenis Breakout para detectar impactos de PelotaTenis golpeada.
/// </summary>
public class ReceptorImpactoEffectMesh : MonoBehaviour
{
    ModificadorMeshMRUK _modificador;
    MRUKAnchor _ancla;
    bool _esTecho;

    public void Inicializar(ModificadorMeshMRUK modificador, MRUKAnchor ancla, bool esTecho)
    {
        _modificador = modificador;
        _ancla = ancla;
        _esTecho = esTecho;
    }

    void OnCollisionEnter(Collision colision)
    {
        if (!enabled || !_modificador || !_ancla) return;

        var pelota = colision.collider.GetComponentInParent<PelotaTenis>();
        if (!pelota || !pelota.Golpeada) return;

        Vector3 punto;
        Vector3 normal;
        if (colision.contactCount > 0)
        {
            var c = colision.GetContact(0);
            punto = c.point;
            normal = c.normal;
        }
        else
        {
            punto = pelota.transform.position;
            normal = -colision.relativeVelocity.normalized;
        }

        _modificador.NotificarImpactoPelota(_ancla, _esTecho, punto, normal);
    }
}
