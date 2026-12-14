using System;
using System.Collections;
using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Gestiona el modo Breakout directamente sobre la malla real de EffectMesh (MRUK) para Tenis:
/// - NO oculta EffectMesh ni sustituye paredes/techo por quads nuevos.
/// - Delega en ModificadorMeshMRUK la subdivisión conforme de las mallas reales de paredes y techo
///   (WALL_FACE, INNER_WALL_FACE, CEILING y GLOBAL_MESH) y la eliminación real de triángulos al impactar
///   una PelotaTenis golpeada (actualizando MeshFilter y MeshCollider del propio EffectMeshObject).
/// - Protege suelo (FLOOR), muebles y aberturas DOOR_FRAME / WINDOW_FRAME.
/// - Coordina RoomColliders (desactiva el BoxCollider sólido completo de paredes/techo en Tenis y lo restaura al salir).
/// - Coloca un escenario virtual exterior 3D opaco + dianas doradas detrás de paredes y techo.
/// - Al salir de Tenis, restaura todos los triángulos originales desde el snapshot base para que otros modos
///   puedan seguir pintando sobre la sala intacta.
/// </summary>
public class BreakoutEntornoMRUK : MonoBehaviour
{
    [Header("Referencias")]
    public PlaySpace espacio;
    public EffectMesh effectMesh;
    public PintorMeshMRUK pintorMesh;
    public ModificadorMeshMRUK modificadorMesh;
    public RoomColliders roomColliders;

    [Header("Subdivisión y Rotura de EffectMesh")]
    [Tooltip("Tamaño objetivo de arista al subdividir paredes de EffectMesh (m).")]
    public float tamanoCeldaPared = 0.52f;
    [Tooltip("Tamaño objetivo de arista al subdividir techo de EffectMesh (m).")]
    public float tamanoCeldaTecho = 0.62f;
    [Tooltip("Radio de recorte de triángulos en pared al impactar una pelota (m).")]
    public float radioRoturaPared = 0.35f;
    [Tooltip("Radio de recorte de triángulos en techo al impactar una pelota (m).")]
    public float radioRoturaTecho = 0.42f;

    [Header("Dianas Doradas Tras Muros y Techo")]
    public GameObject dianaDoradaPrefab;
    public int cantidadDianasDoradas = 8;
    public float distanciaMinDetrasSuperficie = 0.70f;
    public float distanciaMaxDetrasSuperficie = 1.35f;
    public float tiempoRespawnDianaDorada = 4.5f;

    [Header("Escenario Virtual Exterior")]
    [Tooltip("Prefab SalaEntrenamientoTenis.prefab (o un GameObject ya colocado en la escena) usado como escenario detrás de paredes y techo.")]
    public GameObject escenarioExteriorPersonalizado;

    struct ZonaRota
    {
        public Vector3 centro;
        public float radio;

        public ZonaRota(Vector3 centro, float radio)
        {
            this.centro = centro;
            this.radio = radio;
        }
    }

    readonly List<ZonaRota> _zonasRotas = new();
    readonly List<Pose> _posesDianasDoradas = new();
    readonly List<DianaDoradaTenis> _dianasDoradas = new();

    GameObject _contenedorFondo;
    bool _fondoEsObjetoDeEscena;
    GameObject _contenedorDianasDoradas;
    ParticleSystem[] _poolParticulas;
    int _indiceParticulas;
    Material _matParticula;

    MRUKRoom _salaConstruida;
    float _sueloMinimoSala;
    bool _breakoutActivo;
    bool _construido;

    public bool BreakoutActivo => _breakoutActivo;
    public int TotalTriangulosRompibles => modificadorMesh ? modificadorMesh.ContarTriangulosRompiblesBreakout() : 0;

    /// <summary>
    /// Disparado cuando una pelota recorta triángulos reales de EffectMesh: (puntoImpacto, radioAfectado, esTecho).
    /// </summary>
    public event Action<Vector3, float, bool> OnZonaRota;
    public event Action<DianaDoradaTenis> OnDianaDoradaAcertada;

    void Awake()
    {
        ResolverReferencias();
    }

    void OnDestroy()
    {
        DesactivarBreakout();
        LimpiarRecursosConstruidos();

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
        if (!modificadorMesh) modificadorMesh = GetComponent<ModificadorMeshMRUK>();
        if (!modificadorMesh) modificadorMesh = FindFirstObjectByType<ModificadorMeshMRUK>();
        if (!modificadorMesh) modificadorMesh = gameObject.AddComponent<ModificadorMeshMRUK>();

        if (modificadorMesh)
        {
            if (effectMesh && !modificadorMesh.effectMesh) modificadorMesh.effectMesh = effectMesh;
            if (pintorMesh && !modificadorMesh.pintorMesh) modificadorMesh.pintorMesh = pintorMesh;
            if (espacio && !modificadorMesh.espacio) modificadorMesh.espacio = espacio;
            modificadorMesh.longitudMaxAristaPared = Mathf.Max(0.20f, tamanoCeldaPared);
            modificadorMesh.longitudMaxAristaTecho = Mathf.Max(0.22f, tamanoCeldaTecho);
        }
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
            Debug.LogWarning("[BreakoutEntornoMRUK] No hay sala MRUK cargada para activar Breakout sobre EffectMesh.", this);
            return;
        }

        if (!_construido || _salaConstruida != sala)
        {
            LimpiarRecursosConstruidos();
            ConstruirEscenarioYObjetivosParaSala(sala);
        }

        // 1. Desactivar los BoxCollider monolíticos de paredes/techo para que los huecos de la Mesh real sean atravesables
        if (roomColliders)
            roomColliders.EstablecerCollidersParedesActivos(false);

        // 2. Activar MeshCollider y receptor de impactos directamente sobre las mallas reales de EffectMesh
        if (modificadorMesh)
        {
            modificadorMesh.OnImpactoPelotaEnMalla -= AlImpactarPelotaEnMalla;
            modificadorMesh.OnImpactoPelotaEnMalla += AlImpactarPelotaEnMalla;
            PhysicsMaterial physPared = roomColliders ? roomColliders.mueble : null;
            modificadorMesh.EstablecerMeshCollidersBreakoutActivos(true, physPared);
        }

        if (pintorMesh)
            pintorMesh.SincronizarMaterialesEnMallas();

        if (_contenedorFondo)
            _contenedorFondo.SetActive(true);

        if (_contenedorDianasDoradas)
            _contenedorDianasDoradas.SetActive(true);

        RestaurarPiezasYObjetivos();
    }

    public void DesactivarBreakout()
    {
        _breakoutActivo = false;
        StopAllCoroutines();
        _zonasRotas.Clear();

        if (modificadorMesh)
        {
            modificadorMesh.OnImpactoPelotaEnMalla -= AlImpactarPelotaEnMalla;
            modificadorMesh.EstablecerMeshCollidersBreakoutActivos(false);
            modificadorMesh.RestaurarTodasLasMallas();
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

        // Restaurar BoxCollider sólido de paredes/techo para Golf, Boxeo y Defensa MR
        if (roomColliders)
            roomColliders.EstablecerCollidersParedesActivos(true);
    }

    public void RestaurarPiezasYObjetivos()
    {
        StopAllCoroutines();
        _zonasRotas.Clear();

        if (modificadorMesh)
            modificadorMesh.RestaurarEtiquetas(ModificadorMeshMRUK.EtiquetasBreakoutVisual);

        if (_breakoutActivo)
            ColocarDianasDoradas();
    }

    public bool EstaSuperficieRotaEn(Vector3 puntoMundo, float margenExtra = 0.20f)
    {
        for (int i = 0; i < _zonasRotas.Count; i++)
        {
            var zona = _zonasRotas[i];
            float r = zona.radio + margenExtra;
            if ((zona.centro - puntoMundo).sqrMagnitude <= r * r)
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

    void AlImpactarPelotaEnMalla(MRUKAnchor ancla, bool esTecho, Vector3 puntoImpacto, Vector3 normalImpacto)
    {
        if (!_breakoutActivo || !modificadorMesh) return;

        // No romper aberturas de puerta o ventana
        if (!esTecho && PuntoEnAberturaPared(puntoImpacto))
            return;

        float radio = esTecho ? Mathf.Max(0.18f, radioRoturaTecho) : Mathf.Max(0.16f, radioRoturaPared);

        bool rompio = modificadorMesh.RecortarTriangulosEnEsfera(
            puntoImpacto,
            radio,
            ModificadorMeshMRUK.EtiquetasBreakoutVisual,
            _sueloMinimoSala + 0.14f,
            PuntoEnAberturaPared,
            out int triangulosEliminados,
            out bool afectoTecho,
            anclaPrioritaria: ancla);

        if (!rompio || triangulosEliminados <= 0) return;

        bool rotoEnTecho = esTecho || afectoTecho;
        _zonasRotas.Add(new ZonaRota(puntoImpacto, radio));

        EmitirParticulas(puntoImpacto, new Color(0.45f, 0.92f, 1f, 1f), 14);
        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirRoturaPieza(puntoImpacto);

        OnZonaRota?.Invoke(puntoImpacto, radio, rotoEnTecho);
    }

    bool PuntoEnAberturaPared(Vector3 puntoMundo)
    {
        return espacio && espacio.EstaEnAberturaPared(puntoMundo);
    }

    void ConstruirEscenarioYObjetivosParaSala(MRUKRoom sala)
    {
        _salaConstruida = sala;
        AsegurarRecursosParticulas();
        AsegurarPoolParticulas();

        Vector3 centroSala = CalcularCentroSala(sala);
        _sueloMinimoSala = CalcularSueloMinimoSala(sala, centroSala);

        _posesDianasDoradas.Clear();
        foreach (var ancla in sala.Anchors)
        {
            if (!ancla || !ancla.PlaneRect.HasValue) continue;
            if (ancla.HasAnyLabel(MRUKAnchor.SceneLabels.FLOOR)) continue;

            bool esPared = ancla.HasAnyLabel(ModificadorMeshMRUK.EtiquetasPared);
            bool esTecho = ancla.HasAnyLabel(MRUKAnchor.SceneLabels.CEILING);
            if (!esPared && !esTecho) continue;

            RecolectarPosesDianasDoradasParaAncla(ancla, esTecho, centroSala, _sueloMinimoSala);
        }

        ConstruirFondoExterior(centroSala, _sueloMinimoSala);
        ConstruirPoolDianasDoradas();

        _construido = true;
    }

    void RecolectarPosesDianasDoradasParaAncla(MRUKAnchor ancla, bool esTecho, Vector3 centroSala, float sueloY)
    {
        Rect rect = ancla.PlaneRect.Value;
        if (rect.width < 0.20f || rect.height < 0.20f) return;

        float pasoBase = esTecho ? Mathf.Max(0.28f, tamanoCeldaTecho) : Mathf.Max(0.25f, tamanoCeldaPared);
        int cols = Mathf.Clamp(Mathf.RoundToInt(rect.width / pasoBase), 1, 14);
        int filas = Mathf.Clamp(Mathf.RoundToInt(rect.height / pasoBase), 1, 10);

        float anchoCelda = rect.width / cols;
        float altoCelda = rect.height / filas;

        Vector3 normalHaciaSala = CalcularNormalHaciaSala(ancla, esTecho, centroSala);
        Vector3 normalHaciaFuera = -normalHaciaSala;

        bool tieneBoundary = ancla.PlaneBoundary2D != null && ancla.PlaneBoundary2D.Count >= 3;
        int candidatasEnAncla = 0;

        for (int ix = 0; ix < cols; ix++)
        {
            float cx = rect.xMin + (ix + 0.5f) * anchoCelda;
            for (int iy = 0; iy < filas; iy++)
            {
                float cy = rect.yMin + (iy + 0.5f) * altoCelda;
                if (tieneBoundary && !CeldaDentroDeBoundary(ancla, cx, cy, anchoCelda, altoCelda))
                    continue;

                Vector3 centroMundo = ancla.transform.TransformPoint(new Vector3(cx, cy, 0f));
                if (!esTecho && PuntoEnAberturaPared(centroMundo))
                    continue;

                bool esCandidatoDorado = esTecho
                    ? ((ix + iy) % 2 == 0)
                    : (centroMundo.y >= sueloY + 0.95f && centroMundo.y <= sueloY + 2.25f && (ix % 2 == 0) && (iy % 2 == 0));

                if (!esCandidatoDorado) continue;

                float dist = UnityEngine.Random.Range(distanciaMinDetrasSuperficie, distanciaMaxDetrasSuperficie);
                Vector3 posDorada = centroMundo + normalHaciaFuera * dist;
                Quaternion rotDorada = esTecho
                    ? Quaternion.LookRotation(Vector3.down, Vector3.forward)
                    : Quaternion.LookRotation(normalHaciaSala, Vector3.up);
                _posesDianasDoradas.Add(new Pose(posDorada, rotDorada));
                candidatasEnAncla++;
            }
        }

        if (candidatasEnAncla == 0 && _posesDianasDoradas.Count < cantidadDianasDoradas)
        {
            Vector3 centroAncla = ancla.transform.TransformPoint(new Vector3(rect.center.x, rect.center.y, 0f));
            if (esTecho || (centroAncla.y >= sueloY + 0.85f && !PuntoEnAberturaPared(centroAncla)))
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

    float CalcularSueloMinimoSala(MRUKRoom sala, Vector3 centroSala)
    {
        float sueloY = espacio ? espacio.AlturaSueloEn(centroSala) : (centroSala.y - 1.2f);
        if (sala != null && sala.FloorAnchors != null)
        {
            for (int i = 0; i < sala.FloorAnchors.Count; i++)
            {
                var f = sala.FloorAnchors[i];
                if (f) sueloY = Mathf.Min(sueloY, f.transform.position.y);
            }
        }
        return sueloY;
    }

    void ConstruirFondoExterior(Vector3 centroSala, float sueloY)
    {
        if (!escenarioExteriorPersonalizado)
        {
            Debug.LogWarning("[BreakoutEntornoMRUK] Falta asignar 'escenarioExteriorPersonalizado' (SalaEntrenamientoTenis.prefab). Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
            return;
        }

        if (escenarioExteriorPersonalizado.scene.IsValid())
        {
            _contenedorFondo = escenarioExteriorPersonalizado;
            _fondoEsObjetoDeEscena = true;
        }
        else
        {
            Vector3 posSuelo = new Vector3(centroSala.x, sueloY, centroSala.z);
            Quaternion rotEscenario = Quaternion.identity;
            if (espacio && espacio.cabeza)
            {
                Vector3 fwd = espacio.cabeza.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.001f)
                    rotEscenario = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            }
            _contenedorFondo = Instantiate(escenarioExteriorPersonalizado, posSuelo, rotEscenario);
            _contenedorFondo.name = $"EscenarioExterior_{escenarioExteriorPersonalizado.name}";
            _fondoEsObjetoDeEscena = false;

            // Combinar los ~113 primitivos estáticos del escenario exterior por material para ahorrar draw calls en Quest
            StaticBatchingUtility.Combine(_contenedorFondo);
        }

        AsegurarCollidersPistaExterior(_contenedorFondo);
        _contenedorFondo.SetActive(false);
    }

    void AsegurarCollidersPistaExterior(GameObject raizFondo)
    {
        if (!raizFondo) return;
        if (raizFondo.transform.Find("CollidersPistaExterior") != null) return;

        // Dimensiones exactas de SalaEntrenamientoTenis.prefab:
        // X: [-11, +11], Z: [-9, +19] (centro Z=+5, fondo=28), ySuelo=-0.06 (6 cm bajo el suelo real), altoY=6.5, red en Z=+6.2
        var contenedor = new GameObject("CollidersPistaExterior");
        contenedor.transform.SetParent(raizFondo.transform, false);

        PhysicsMaterial matSuelo = roomColliders ? roomColliders.suelo : null;
        PhysicsMaterial matPared = roomColliders ? roomColliders.mueble : matSuelo;

        const float anchoX = 22f;
        const float zMin = -9f;
        const float zMax = 19f;
        const float fondoZ = zMax - zMin;
        const float zCentro = (zMin + zMax) * 0.5f;
        const float altoY = 6.5f;
        const float mitadX = anchoX * 0.5f;
        const float ySuelo = -0.06f;

        CrearBoxColliderExterior(contenedor.transform, "ColliderSueloPista", new Vector3(0f, ySuelo - 0.04f, zCentro), new Vector3(anchoX + 0.4f, 0.08f, fondoZ + 0.4f), matSuelo);
        CrearBoxColliderExterior(contenedor.transform, "ColliderTechoPista", new Vector3(0f, altoY + 0.05f, zCentro), new Vector3(anchoX + 0.4f, 0.10f, fondoZ + 0.4f), matPared);
        CrearBoxColliderExterior(contenedor.transform, "ColliderParedNorte", new Vector3(0f, altoY * 0.5f, zMax + 0.05f), new Vector3(anchoX + 0.4f, altoY + 0.4f, 0.10f), matPared);
        CrearBoxColliderExterior(contenedor.transform, "ColliderParedSur", new Vector3(0f, altoY * 0.5f, zMin - 0.05f), new Vector3(anchoX + 0.4f, altoY + 0.4f, 0.10f), matPared);
        CrearBoxColliderExterior(contenedor.transform, "ColliderParedOeste", new Vector3(-mitadX - 0.05f, altoY * 0.5f, zCentro), new Vector3(0.10f, altoY + 0.4f, fondoZ + 0.4f), matPared);
        CrearBoxColliderExterior(contenedor.transform, "ColliderParedEste", new Vector3(mitadX + 0.05f, altoY * 0.5f, zCentro), new Vector3(0.10f, altoY + 0.4f, fondoZ + 0.4f), matPared);
        CrearBoxColliderExterior(contenedor.transform, "ColliderRedCentral", new Vector3(0f, ySuelo + 0.46f, 6.2f), new Vector3(10.8f, 0.92f, 0.08f), matPared);
    }

    static void CrearBoxColliderExterior(Transform padre, string nombre, Vector3 centroLocal, Vector3 tamano, PhysicsMaterial material)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        go.transform.localPosition = centroLocal;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        var box = go.AddComponent<BoxCollider>();
        box.size = tamano;
        if (material) box.material = material;
    }

    void ConstruirPoolDianasDoradas()
    {
        _contenedorDianasDoradas = new GameObject("DianasDoradasBreakout");

        if (!dianaDoradaPrefab)
        {
            Debug.LogWarning("[BreakoutEntornoMRUK] Falta asignar 'dianaDoradaPrefab' (DianaDoradaTenis.prefab). Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
            _contenedorDianasDoradas.SetActive(false);
            return;
        }

        int total = Mathf.Clamp(cantidadDianasDoradas, 1, Mathf.Max(1, _posesDianasDoradas.Count));
        for (int i = 0; i < total; i++)
        {
            var go = Instantiate(dianaDoradaPrefab, _contenedorDianasDoradas.transform);
            go.name = $"DianaDorada_{i + 1}";

            var diana = go.GetComponent<DianaDoradaTenis>();
            if (!diana) diana = go.AddComponent<DianaDoradaTenis>();
            diana.OnDianaDoradaAcertada += AlAcertarDianaDorada;
            diana.Ocultar();
            _dianasDoradas.Add(diana);
        }

        _contenedorDianasDoradas.SetActive(false);
    }

    void ColocarDianasDoradas()
    {
        if (_posesDianasDoradas.Count == 0) return;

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

    void AsegurarRecursosParticulas()
    {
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

    void LimpiarRecursosConstruidos()
    {
        _zonasRotas.Clear();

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
        _salaConstruida = null;
        _construido = false;
    }
}
