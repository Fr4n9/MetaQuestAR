using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

/// <summary>
/// Construye los colliders físicos de suelo, techo, paredes y muebles a partir de los anclas MRUK,
/// permitiendo perforar dinámicamente el suelo para el hoyo de Golf y alternar paredes en Breakout.
/// </summary>
public class RoomColliders : MonoBehaviour
{
    public PhysicsMaterial suelo;
    public PhysicsMaterial mueble;

    const float GrosorSuelo = 0.04f;
    const int SegmentosAnilloHueco = 24;

    struct SueloInfo
    {
        public BoxCollider collider;
        public Transform transform;
        public float ancho;
        public float alto;
    }

    readonly List<GameObject> _objetosCollidersCreados = new();
    readonly List<SueloInfo> _suelos = new();
    readonly HashSet<Collider> _setCollidersSuelo = new();
    readonly List<Collider> _collidersParedes = new();
    readonly HashSet<Collider> _setCollidersParedes = new();
    readonly List<Collider> _collidersTecho = new();
    readonly HashSet<Collider> _setCollidersTecho = new();
    readonly List<Collider> _collidersMuebles = new();
    readonly HashSet<Collider> _setCollidersMuebles = new();

    bool _collidersParedesActivos = true;
    Collider _colliderIgnorandoMuebles;

    // Sistema reutilizable para perforar físicamente el suelo en la posición del hoyo de Golf
    GameObject _contenedorHueco;
    BoxCollider[] _cajasPerimetro;
    MeshCollider _anilloHuecoCollider;
    Mesh _mallaAnilloHueco;
    Vector3[] _vertsAnillo;
    int[] _trisAnillo;
    int _indiceSueloPerforado = -1;
    bool _huecoPendiente;
    Vector3 _centroHuecoPendiente;
    float _radioHuecoPendiente;

    public bool CollidersParedesActivos => _collidersParedesActivos;
    public IReadOnlyList<Collider> CollidersMuebles => _collidersMuebles;

    void Start()
    {
        if (MRUK.Instance)
            MRUK.Instance.RegisterSceneLoadedCallback(AlCargar);
    }

    void OnDestroy()
    {
        if (_mallaAnilloHueco) Destroy(_mallaAnilloHueco);
        if (_contenedorHueco) Destroy(_contenedorHueco);
    }

    public bool EsColliderPared(Collider col)
    {
        return col && _setCollidersParedes.Contains(col);
    }

    public bool EsColliderTecho(Collider col)
    {
        return col && _setCollidersTecho.Contains(col);
    }

    public bool EsColliderMueble(Collider col)
    {
        return col && _setCollidersMuebles.Contains(col);
    }

    public bool EsColliderSuelo(Collider col)
    {
        if (!col) return false;
        if (_setCollidersSuelo.Contains(col)) return true;
        return _contenedorHueco && col.transform.IsChildOf(_contenedorHueco.transform);
    }

    public bool EsColliderEntorno(Collider col)
    {
        return EsColliderPared(col) || EsColliderTecho(col) || EsColliderMueble(col) || EsColliderSuelo(col);
    }

    public void EstablecerCollidersParedesActivos(bool activos)
    {
        _collidersParedesActivos = activos;
        for (int i = _collidersParedes.Count - 1; i >= 0; i--)
        {
            if (!_collidersParedes[i])
            {
                _collidersParedes.RemoveAt(i);
                continue;
            }
            _collidersParedes[i].enabled = activos;
        }
        for (int i = _collidersTecho.Count - 1; i >= 0; i--)
        {
            if (!_collidersTecho[i])
            {
                _collidersTecho.RemoveAt(i);
                continue;
            }
            _collidersTecho[i].enabled = activos;
        }
    }

    public void IgnorarMueblesParaCollider(Collider colBola, bool ignorar)
    {
        if (!colBola) return;
        _colliderIgnorandoMuebles = ignorar ? colBola : null;

        for (int i = _collidersMuebles.Count - 1; i >= 0; i--)
        {
            var mc = _collidersMuebles[i];
            if (!mc)
            {
                _collidersMuebles.RemoveAt(i);
                continue;
            }
            Physics.IgnoreCollision(colBola, mc, ignorar);
        }
    }

    public void ConfigurarHuecoSuelo(Vector3 centroMundo, float radioHueco)
    {
        radioHueco = Mathf.Max(0.05f, radioHueco);

        if (_suelos.Count == 0)
        {
            _huecoPendiente = true;
            _centroHuecoPendiente = centroMundo;
            _radioHuecoPendiente = radioHueco;
            return;
        }

        _huecoPendiente = false;
        int idxSuelo = BuscarIndiceSuelo(centroMundo);
        if (idxSuelo < 0) return;

        // Restaurar suelo anterior si cambió de ancla
        if (_indiceSueloPerforado >= 0 && _indiceSueloPerforado < _suelos.Count && _indiceSueloPerforado != idxSuelo)
        {
            if (_suelos[_indiceSueloPerforado].collider)
                _suelos[_indiceSueloPerforado].collider.enabled = true;
        }

        _indiceSueloPerforado = idxSuelo;
        var info = _suelos[idxSuelo];
        if (!info.collider || !info.transform) return;

        AsegurarRigHuecoSuelo();

        _contenedorHueco.transform.SetParent(info.transform, false);
        _contenedorHueco.transform.localPosition = Vector3.zero;
        _contenedorHueco.transform.localRotation = Quaternion.identity;
        _contenedorHueco.transform.localScale = Vector3.one;

        Vector3 localHole = info.transform.InverseTransformPoint(centroMundo);
        float hx = localHole.x;
        float hz = localHole.z;

        float minX = -info.ancho * 0.5f;
        float maxX = info.ancho * 0.5f;
        float minZ = -info.alto * 0.5f;
        float maxZ = info.alto * 0.5f;

        // Parche central con recorte circular exacto rodeado por 4 BoxCollider sólidos
        float rExt = radioHueco + 0.16f;
        float pMinX = Mathf.Max(minX, hx - rExt);
        float pMaxX = Mathf.Min(maxX, hx + rExt);
        float pMinZ = Mathf.Max(minZ, hz - rExt);
        float pMaxZ = Mathf.Min(maxZ, hz + rExt);

        // Si el hoyo cae demasiado pegado a un borde del suelo para recortar limpio, ampliar ligeramente los límites del parche
        if (pMaxX - hx < radioHueco + 0.02f) pMaxX = hx + radioHueco + 0.02f;
        if (hx - pMinX < radioHueco + 0.02f) pMinX = hx - radioHueco - 0.02f;
        if (pMaxZ - hz < radioHueco + 0.02f) pMaxZ = hz + radioHueco + 0.02f;
        if (hz - pMinZ < radioHueco + 0.02f) pMinZ = hz - radioHueco - 0.02f;

        // 0: Norte, 1: Sur, 2: Oeste, 3: Este
        ConfigurarCajaPerimetro(_cajasPerimetro[0], minX, maxX, pMaxZ, maxZ);
        ConfigurarCajaPerimetro(_cajasPerimetro[1], minX, maxX, minZ, pMinZ);
        ConfigurarCajaPerimetro(_cajasPerimetro[2], minX, pMinX, pMinZ, pMaxZ);
        ConfigurarCajaPerimetro(_cajasPerimetro[3], pMaxX, maxX, pMinZ, pMaxZ);

        ActualizarMallaAnilloHueco(hx, hz, pMinX, pMaxX, pMinZ, pMaxZ, radioHueco);

        info.collider.enabled = false;
        _contenedorHueco.SetActive(true);
    }

    public void RestaurarSueloIntacto()
    {
        _huecoPendiente = false;

        if (_contenedorHueco)
            _contenedorHueco.SetActive(false);

        for (int i = 0; i < _suelos.Count; i++)
        {
            if (_suelos[i].collider)
                _suelos[i].collider.enabled = true;
        }
        _indiceSueloPerforado = -1;
    }

    public void ReconstruirDesdeMRUK()
    {
        if (_contenedorHueco)
        {
            _contenedorHueco.transform.SetParent(null, false);
            _contenedorHueco.SetActive(false);
        }

        for (int i = 0; i < _objetosCollidersCreados.Count; i++)
        {
            if (_objetosCollidersCreados[i])
                Destroy(_objetosCollidersCreados[i]);
        }
        _objetosCollidersCreados.Clear();
        _suelos.Clear();
        _setCollidersSuelo.Clear();
        _collidersParedes.Clear();
        _setCollidersParedes.Clear();
        _collidersTecho.Clear();
        _setCollidersTecho.Clear();
        _collidersMuebles.Clear();
        _setCollidersMuebles.Clear();
        _indiceSueloPerforado = -1;

        AlCargar();
    }

    void AlCargar()
    {
        if (!MRUK.Instance) return;
        foreach (var sala in MRUK.Instance.Rooms)
            Crear(sala);

        if (_huecoPendiente)
            ConfigurarHuecoSuelo(_centroHuecoPendiente, _radioHuecoPendiente);
    }

    void Crear(MRUKRoom sala)
    {
        foreach (var ancla in sala.Anchors)
        {
            if (Tiene(ancla, MRUKAnchor.SceneLabels.FLOOR))
                CrearSuelo(ancla);
            else if (Tiene(ancla, MRUKAnchor.SceneLabels.CEILING))
                CrearTecho(ancla);
            else if (Tiene(ancla, MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE))
                CrearPared(ancla);
            else if (Tiene(ancla, MRUKAnchor.SceneLabels.TABLE)
                  || Tiene(ancla, MRUKAnchor.SceneLabels.COUCH)
                  || Tiene(ancla, MRUKAnchor.SceneLabels.BED)
                  || Tiene(ancla, MRUKAnchor.SceneLabels.STORAGE)
                  || Tiene(ancla, MRUKAnchor.SceneLabels.OTHER))
                CrearCaja(ancla, mueble, esPared: false, esMueble: true);
        }
    }

    void CrearSuelo(MRUKAnchor ancla)
    {
        if (!ancla.PlaneRect.HasValue) return;

        var rect = ancla.PlaneRect.Value;
        Vector3 centroMundo = ancla.transform.TransformPoint(new Vector3(rect.center.x, rect.center.y, 0f));

        Vector3 ejeX = Vector3.ProjectOnPlane(ancla.transform.right, Vector3.up);
        if (ejeX.sqrMagnitude < 0.001f) ejeX = Vector3.right;
        else ejeX.Normalize();
        Vector3 ejeZ = Vector3.Cross(ejeX, Vector3.up).normalized;

        var go = new GameObject("ColliderSuelo");
        _objetosCollidersCreados.Add(go);
        go.transform.SetParent(ancla.transform, true);
        go.transform.SetPositionAndRotation(
            centroMundo - Vector3.up * (GrosorSuelo * 0.5f),
            Quaternion.LookRotation(ejeZ, Vector3.up));
        go.transform.localScale = Vector3.one;

        var caja = go.AddComponent<BoxCollider>();
        caja.size = new Vector3(rect.width, GrosorSuelo, rect.height);
        caja.material = suelo;
        _setCollidersSuelo.Add(caja);

        _suelos.Add(new SueloInfo
        {
            collider = caja,
            transform = go.transform,
            ancho = rect.width,
            alto = rect.height
        });
    }

    void CrearTecho(MRUKAnchor ancla)
    {
        if (!ancla.PlaneRect.HasValue) return;

        var rect = ancla.PlaneRect.Value;
        Vector3 centroMundo = ancla.transform.TransformPoint(new Vector3(rect.center.x, rect.center.y, 0f));

        Vector3 ejeX = Vector3.ProjectOnPlane(ancla.transform.right, Vector3.up);
        if (ejeX.sqrMagnitude < 0.001f) ejeX = Vector3.right;
        else ejeX.Normalize();
        Vector3 ejeZ = Vector3.Cross(ejeX, Vector3.up).normalized;

        const float grosorTecho = 0.12f;
        var go = new GameObject("ColliderTecho");
        _objetosCollidersCreados.Add(go);
        go.transform.SetParent(ancla.transform, true);
        go.transform.SetPositionAndRotation(
            centroMundo + Vector3.up * (grosorTecho * 0.5f),
            Quaternion.LookRotation(ejeZ, Vector3.up));
        go.transform.localScale = Vector3.one;

        var caja = go.AddComponent<BoxCollider>();
        caja.size = new Vector3(rect.width, grosorTecho, rect.height);
        caja.material = mueble;
        caja.enabled = _collidersParedesActivos;
        _collidersTecho.Add(caja);
        _setCollidersTecho.Add(caja);
    }

    void CrearPared(MRUKAnchor ancla)
    {
        if (ancla.VolumeBounds.HasValue)
        {
            CrearCaja(ancla, mueble, esPared: true, esMueble: false);
            return;
        }

        if (!ancla.PlaneRect.HasValue) return;

        var rect = ancla.PlaneRect.Value;
        var go = new GameObject("ColliderPared");
        _objetosCollidersCreados.Add(go);
        go.transform.SetParent(ancla.transform, false);
        go.transform.localPosition = new Vector3(rect.center.x, rect.center.y, 0f);

        var caja = go.AddComponent<BoxCollider>();
        caja.size = new Vector3(rect.width, rect.height, 0.08f);
        caja.material = mueble;
        caja.enabled = _collidersParedesActivos;
        RegistrarColliderPared(caja);
    }

    void CrearCaja(MRUKAnchor ancla, PhysicsMaterial material, bool esPared = false, bool esMueble = false)
    {
        if (ancla.VolumeBounds.HasValue)
        {
            var volumen = ancla.VolumeBounds.Value;
            var go = new GameObject("Collider" + ancla.Label);
            _objetosCollidersCreados.Add(go);
            go.transform.SetParent(ancla.transform, false);
            go.transform.localPosition = volumen.center;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var caja = go.AddComponent<BoxCollider>();
            caja.size = volumen.size;
            caja.material = material;
            if (esPared)
            {
                caja.enabled = _collidersParedesActivos;
                RegistrarColliderPared(caja);
            }
            if (esMueble) RegistrarColliderMueble(caja);
            return;
        }

        if (!ancla.PlaneRect.HasValue) return;

        var rect = ancla.PlaneRect.Value;
        var plano = new GameObject("Collider" + ancla.Label);
        _objetosCollidersCreados.Add(plano);
        plano.transform.SetParent(ancla.transform, false);
        plano.transform.localPosition = new Vector3(rect.center.x, rect.center.y, 0f);
        plano.transform.localRotation = Quaternion.identity;
        plano.transform.localScale = Vector3.one;

        var cajaPlano = plano.AddComponent<BoxCollider>();
        cajaPlano.size = new Vector3(rect.width, rect.height, 0.05f);
        cajaPlano.material = material;
        if (esPared)
        {
            cajaPlano.enabled = _collidersParedesActivos;
            RegistrarColliderPared(cajaPlano);
        }
        if (esMueble) RegistrarColliderMueble(cajaPlano);
    }

    void RegistrarColliderPared(Collider col)
    {
        if (!col) return;
        _collidersParedes.Add(col);
        _setCollidersParedes.Add(col);
    }

    void RegistrarColliderMueble(Collider col)
    {
        if (!col) return;
        _collidersMuebles.Add(col);
        _setCollidersMuebles.Add(col);
        if (_colliderIgnorandoMuebles)
            Physics.IgnoreCollision(_colliderIgnorandoMuebles, col, true);
    }

    int BuscarIndiceSuelo(Vector3 puntoMundo)
    {
        int mejorIdx = -1;
        float mejorDist = float.MaxValue;

        for (int i = 0; i < _suelos.Count; i++)
        {
            var s = _suelos[i];
            if (!s.transform) continue;
            Vector3 loc = s.transform.InverseTransformPoint(puntoMundo);
            bool dentro = Mathf.Abs(loc.x) <= s.ancho * 0.5f + 0.1f &&
                          Mathf.Abs(loc.z) <= s.alto * 0.5f + 0.1f;
            float dist = loc.x * loc.x + loc.z * loc.z;
            if (dentro) return i;
            if (dist < mejorDist)
            {
                mejorDist = dist;
                mejorIdx = i;
            }
        }
        return mejorIdx;
    }

    void AsegurarRigHuecoSuelo()
    {
        if (_contenedorHueco) return;

        _contenedorHueco = new GameObject("SueloPerforadoGolf");
        _cajasPerimetro = new BoxCollider[4];
        for (int i = 0; i < 4; i++)
        {
            var go = new GameObject($"PerimetroSuelo_{i}");
            go.transform.SetParent(_contenedorHueco.transform, false);
            var box = go.AddComponent<BoxCollider>();
            box.material = suelo;
            _cajasPerimetro[i] = box;
        }

        var goAnillo = new GameObject("AnilloHuecoSuelo");
        goAnillo.transform.SetParent(_contenedorHueco.transform, false);
        _anilloHuecoCollider = goAnillo.AddComponent<MeshCollider>();
        _anilloHuecoCollider.convex = false;
        _anilloHuecoCollider.material = suelo;

        _mallaAnilloHueco = new Mesh { name = "MallaAnilloHuecoSuelo" };
        _vertsAnillo = new Vector3[SegmentosAnilloHueco * 2];
        _trisAnillo = new int[SegmentosAnilloHueco * 6];
        for (int i = 0; i < SegmentosAnilloHueco; i++)
        {
            int next = (i + 1) % SegmentosAnilloHueco;
            int i0 = i * 2;
            int o0 = i0 + 1;
            int i1 = next * 2;
            int o1 = i1 + 1;
            int t = i * 6;
            _trisAnillo[t] = i0;
            _trisAnillo[t + 1] = i1;
            _trisAnillo[t + 2] = o0;
            _trisAnillo[t + 3] = i1;
            _trisAnillo[t + 4] = o1;
            _trisAnillo[t + 5] = o0;
        }

        _contenedorHueco.SetActive(false);
    }

    static void ConfigurarCajaPerimetro(BoxCollider box, float x0, float x1, float z0, float z1)
    {
        float w = x1 - x0;
        float h = z1 - z0;
        if (w <= 0.005f || h <= 0.005f)
        {
            box.enabled = false;
            return;
        }

        box.enabled = true;
        box.transform.localPosition = new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f);
        box.size = new Vector3(w, GrosorSuelo, h);
    }

    void ActualizarMallaAnilloHueco(
        float hx, float hz,
        float pMinX, float pMaxX,
        float pMinZ, float pMaxZ,
        float radioHueco)
    {
        float yTop = GrosorSuelo * 0.5f;
        float relMinX = pMinX - hx;
        float relMaxX = pMaxX - hx;
        float relMinZ = pMinZ - hz;
        float relMaxZ = pMaxZ - hz;

        _anilloHuecoCollider.transform.localPosition = new Vector3(hx, 0f, hz);

        for (int i = 0; i < SegmentosAnilloHueco; i++)
        {
            float ang = (i / (float)SegmentosAnilloHueco) * Mathf.PI * 2f;
            float dx = Mathf.Cos(ang);
            float dz = Mathf.Sin(ang);

            float tX = Mathf.Abs(dx) > 1e-5f
                ? (dx > 0f ? relMaxX / dx : relMinX / dx)
                : 1e6f;
            float tZ = Mathf.Abs(dz) > 1e-5f
                ? (dz > 0f ? relMaxZ / dz : relMinZ / dz)
                : 1e6f;
            float tOut = Mathf.Max(radioHueco + 0.01f, Mathf.Min(tX, tZ));

            _vertsAnillo[i * 2] = new Vector3(dx * radioHueco, yTop, dz * radioHueco);
            _vertsAnillo[i * 2 + 1] = new Vector3(dx * tOut, yTop, dz * tOut);
        }

        _mallaAnilloHueco.Clear();
        _mallaAnilloHueco.vertices = _vertsAnillo;
        _mallaAnilloHueco.triangles = _trisAnillo;
        _mallaAnilloHueco.RecalculateNormals();
        _mallaAnilloHueco.RecalculateBounds();

        _anilloHuecoCollider.sharedMesh = null;
        _anilloHuecoCollider.sharedMesh = _mallaAnilloHueco;
    }

    static bool Tiene(MRUKAnchor ancla, MRUKAnchor.SceneLabels etiqueta)
    {
        return (ancla.Label & etiqueta) != 0;
    }
}
