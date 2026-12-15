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
public partial class ModificadorMeshMRUK : MonoBehaviour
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
            Shader.SetGlobalFloat(IdCrateresActivos, 1f);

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
