using System;
using System.Collections;
using System.Collections.Generic;
using Oculus.Interaction.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Modo arcade "Defensa MR" (mantiene el slot ModoJuego.PVP en GameManager e Historia):
/// - El jugador permanece en su zona segura mientras paredes y muebles de la sala real lanzan drones.
/// - El jugador los devuelve a puñetazos con los GuanteBoxeo hacia las paredes y muebles (RoomColliders).
/// - Cada impacto contra el entorno deja una marca/cráter 3D opaco sobre la EffectMesh (pool limitado),
///   permite 1-2 rebotes físicos y suma puntos extra + racha.
/// </summary>
public class PvpManager : MonoBehaviour
{
    [Header("Referencias")]
    public PlaySpace espacio;
    public Partida partida;
    public RoomColliders roomColliders;
    public ModificadorMeshMRUK modificadorMesh;
    public GameObject dronPrefab;
    public GameObject craterPrefab;
    public GameObject portalPrefab;
    public GameObject guantePrefab;
    public ControladorGuantesCombate guantesCombate;
    [HideInInspector] public GameObject dummyPrefab;

    [Header("Cráteres en EffectMesh")]
    [Tooltip("Deforma vértices y pinta mesh.colors32 directamente sobre EffectMesh en lugar de instanciar prefabs de cráter.")]
    public bool usarCrateresEnEffectMesh = true;
    public float radioCraterMesh = 0.36f;
    public float profundidadCraterMesh = 0.06f;

    [Header("Oleadas y Cadencia")]
    public int tamanoPoolDrones = 6;
    public int maxDronesSimultaneos = 2;
    public float intervaloLanzamientoInicial = 2.1f;
    public float intervaloLanzamientoMinimo = 1.15f;
    public float duracionVueloInicial = 1.95f;
    public float duracionVueloMinima = 1.35f;
    public float retardoPortalAntesDeSalir = 0.42f;
    public int maxCrateresSala = 18;

    [Header("Velocidad Progresiva (1x - 3x)")]
    [Range(1f, 3f)] public float multiplicadorVelocidadMax = 2.0f;
    public float segundosHastaVelocidadMaxLibre = 80f;
    public float segundosHastaVelocidadMaxHistoria = 38f;

    static readonly float[] PasosVelocidadMax = { 1.0f, 1.5f, 2.0f, 2.5f, 3.0f };

    [Header("Puntuación")]
    public int puntosPorEliminado = 100;
    public int puntosImpactoParedMueble = 75;
    public int puntosImpactoSuelo = 25;
    public int puntosBonusRacha = 25;

    readonly List<DronCombate> _poolDrones = new();
    readonly List<Pose> _posesOrigen = new();

    GameObject _contenedorDrones;
    GameObject _contenedorCrateres;
    GameObject _contenedorPortales;
    GameObject[] _poolCrateres;
    GameObject[] _poolPortales;
    ParticleSystem[] _poolParticulas;
    Material _matParticula;
    PopupPuntos3D _popupsPuntos;

    int _indiceCrater;
    int _indicePortal;
    int _indiceParticula;
    int _ultimoIndicePose = -1;
    int _ultimoSector360 = -1;
    int _lanzamientosEnCurso;
    bool _alternarLadoObjetivo;

    bool _activo;
    bool _enPausa;
    bool _esModoHistoria;
    int _objetivoHistoria = 10;
    float _tiempoPartida;
    int _eliminados;
    int _impactosEntorno;
    int _racha;
    int _mejorRacha;
    int _puntos;
    int _mejorPuntuacion;
    float _fuerzaMaxima;
    float _proximoLanzamiento;
    float _proximoRefrescoHud;
    string _ultimoMensaje = "";

    readonly List<int>[] _posesPorSector = { new(), new(), new(), new() };
    readonly List<int> _sectoresDisponibles = new(4);
    readonly List<int> _candidatosFallback = new();

#if UNITY_EDITOR
    bool _alternarManoEditor;
#endif

    public bool Activo => _activo;
    public int Eliminados => _eliminados;
    public int ImpactosEntorno => _impactosEntorno;
    public int Racha => _racha;
    public int MejorRacha => _mejorRacha;
    public int Puntos => _puntos;
    public int MejorPuntuacion => _mejorPuntuacion;
    public float FuerzaMaxima => _fuerzaMaxima;
    public string UltimoMensaje => _ultimoMensaje;
    public float MultiplicadorVelocidadMax => Mathf.Clamp(multiplicadorVelocidadMax, 1f, 3f);
    public float MultiplicadorVelocidadActual => CalcularMultiplicadorVelocidadActual();

    public float DistanciaEnemigo
    {
        get
        {
            if (!espacio || !espacio.cabeza) return 0f;
            var cercano = BuscarDronEnVueloMasCercano();
            if (!cercano) return 0f;
            return Vector3.Distance(cercano.transform.position, espacio.cabeza.position);
        }
    }

    public event Action OnEstadoPvpCambiado;

    void Awake()
    {
        ResolverReferencias();
    }

    void ResolverReferencias()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (!partida && espacio) partida = espacio.partida;
        if (!partida) partida = FindFirstObjectByType<Partida>();
        if (!roomColliders) roomColliders = FindFirstObjectByType<RoomColliders>();
        if (!modificadorMesh) modificadorMesh = GetComponent<ModificadorMeshMRUK>();
        if (!modificadorMesh) modificadorMesh = FindFirstObjectByType<ModificadorMeshMRUK>();
        if (!guantesCombate) guantesCombate = GetComponent<ControladorGuantesCombate>();
        if (!guantesCombate) guantesCombate = FindFirstObjectByType<ControladorGuantesCombate>();
        if (!guantesCombate) guantesCombate = gameObject.AddComponent<ControladorGuantesCombate>();
        if (!_popupsPuntos) _popupsPuntos = GetComponent<PopupPuntos3D>();
        if (!_popupsPuntos) _popupsPuntos = gameObject.AddComponent<PopupPuntos3D>();
        _popupsPuntos.Inicializar(espacio ? espacio.cabeza : null);
    }

    void OnDestroy()
    {
        StopAllCoroutines();
        for (int i = 0; i < _poolDrones.Count; i++)
        {
            var d = _poolDrones[i];
            if (!d) continue;
            d.OnGolpeado -= AlGolpearDron;
            d.OnImpactoEntorno -= AlImpactarEntorno;
            d.OnExplotado -= AlExplotarDron;
            d.OnPerdido -= AlPerderDron;
        }
        _poolDrones.Clear();

        if (_contenedorDrones) Destroy(_contenedorDrones);
        if (_contenedorCrateres) Destroy(_contenedorCrateres);
        if (_contenedorPortales) Destroy(_contenedorPortales);
        if (_matParticula) Destroy(_matParticula);
    }

    public void ConfigurarModoHistoria(bool esHistoria, int objetivoDrones = 10)
    {
        _esModoHistoria = esHistoria;
        _objetivoHistoria = Mathf.Max(1, objetivoDrones);
    }

    public void SiguienteVelocidadMaxima()
    {
        float actual = MultiplicadorVelocidadMax;
        int siguienteIdx = 0;
        for (int i = 0; i < PasosVelocidadMax.Length; i++)
        {
            if (PasosVelocidadMax[i] > actual + 0.05f)
            {
                siguienteIdx = i;
                break;
            }
        }
        multiplicadorVelocidadMax = PasosVelocidadMax[siguienteIdx];
        OnEstadoPvpCambiado?.Invoke();
    }

    float CalcularMultiplicadorVelocidadActual()
    {
        float maxMult = MultiplicadorVelocidadMax;
        if (maxMult <= 1.001f) return 1f;

        float duracionTope = Mathf.Max(10f, _esModoHistoria ? segundosHastaVelocidadMaxHistoria : segundosHastaVelocidadMaxLibre);
        float progTiempo = Mathf.Clamp01(_tiempoPartida / duracionTope);
        float progElim = _esModoHistoria
            ? Mathf.Clamp01(_eliminados / (float)Mathf.Max(1, _objetivoHistoria - 1))
            : Mathf.Clamp01(_eliminados / 22f);

        float progreso = Mathf.Max(progTiempo, progElim);
        return Mathf.Lerp(1f, maxMult, progreso);
    }

    public void Activar()
    {
        ResolverReferencias();
        StopAllCoroutines();
        _activo = true;
        _lanzamientosEnCurso = 0;
        _ultimoIndicePose = -1;
        _ultimoSector360 = -1;

        AsegurarPools();
        LimpiarDronesPortalesYCrateres();
        ReiniciarEstadisticas();
        RefrescarPosesOrigen();

        if (roomColliders)
            roomColliders.EstablecerCollidersParedesActivos(true);

        if (guantesCombate)
            guantesCombate.ActivarPara(null, guantePrefab, !_enPausa);

        _proximoLanzamiento = Time.time + 0.55f;
        _ultimoMensaje = "Quédate en tu zona segura y devuelve los drones a puñetazos";
        OnEstadoPvpCambiado?.Invoke();
    }

    public void Desactivar()
    {
        StopAllCoroutines();
        _activo = false;
        _lanzamientosEnCurso = 0;

        LimpiarDronesPortalesYCrateres();
        if (_popupsPuntos) _popupsPuntos.OcultarTodos();
        if (guantesCombate) guantesCombate.Desactivar();
        OnEstadoPvpCambiado?.Invoke();
    }

    public void EstablecerPausa(bool pausado)
    {
        _enPausa = pausado;
        for (int i = 0; i < _poolDrones.Count; i++)
        {
            if (_poolDrones[i] && _poolDrones[i].gameObject.activeSelf)
                _poolDrones[i].EstablecerPausa(pausado);
        }
        if (_activo && guantesCombate)
            guantesCombate.EstablecerVisible(true, !_enPausa);
        OnEstadoPvpCambiado?.Invoke();
    }

    public void Reiniciar()
    {
        if (!_activo) return;
        StopAllCoroutines();
        _lanzamientosEnCurso = 0;
        _ultimoIndicePose = -1;
        _ultimoSector360 = -1;

        LimpiarDronesPortalesYCrateres();
        if (_popupsPuntos) _popupsPuntos.OcultarTodos();
        ReiniciarEstadisticas();
        RefrescarPosesOrigen();

        _proximoLanzamiento = Time.time + 0.45f;
        _ultimoMensaje = "Defensa MR reiniciada · ¡Devuelve los drones contra la sala!";
        OnEstadoPvpCambiado?.Invoke();
    }

    public void RecolocarDelanteJugador()
    {
        if (!_activo) return;
        StopAllCoroutines();
        _lanzamientosEnCurso = 0;

        LimpiarDronesPortalesYCrateres();
        RefrescarPosesOrigen();
        _proximoLanzamiento = Time.time + 0.25f;
        _ultimoMensaje = "Sala limpia · Nueva oleada entrante";
        OnEstadoPvpCambiado?.Invoke();
    }

    void ReiniciarEstadisticas()
    {
        _tiempoPartida = 0f;
        _eliminados = 0;
        _impactosEntorno = 0;
        _racha = 0;
        _mejorRacha = 0;
        _puntos = 0;
        _fuerzaMaxima = 0f;
    }

    void AsegurarPools()
    {
        AsegurarPoolParticulas();

        if (!_contenedorDrones)
            _contenedorDrones = new GameObject("PoolDronesCombate");

        if (_poolDrones.Count == 0)
        {
            if (!dronPrefab)
            {
                Debug.LogWarning("[PvpManager] Falta dronPrefab (DronCombate.prefab). Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
            }
            else
            {
                int total = Mathf.Max(3, tamanoPoolDrones);
                for (int i = 0; i < total; i++)
                {
                    var go = Instantiate(dronPrefab, _contenedorDrones.transform);
                    go.name = $"DronCombate_{i + 1}";
                    var dron = go.GetComponent<DronCombate>();
                    if (!dron) dron = go.AddComponent<DronCombate>();
                    dron.OnGolpeado += AlGolpearDron;
                    dron.OnImpactoEntorno += AlImpactarEntorno;
                    dron.OnExplotado += AlExplotarDron;
                    dron.OnPerdido += AlPerderDron;
                    dron.DesactivarInmediato();
                    _poolDrones.Add(dron);
                }
            }
        }

        if ((!usarCrateresEnEffectMesh || !modificadorMesh) && _poolCrateres == null && craterPrefab)
        {
            _contenedorCrateres = new GameObject("PoolCrateresCombate");
            int n = Mathf.Clamp(maxCrateresSala, 8, 24);
            _poolCrateres = new GameObject[n];
            for (int i = 0; i < n; i++)
            {
                var go = Instantiate(craterPrefab, _contenedorCrateres.transform);
                go.name = $"CraterCombate_{i + 1}";
                go.SetActive(false);
                _poolCrateres[i] = go;
            }
        }

        if (_poolPortales == null && portalPrefab)
        {
            _contenedorPortales = new GameObject("PoolPortalesCombate");
            _poolPortales = new GameObject[4];
            for (int i = 0; i < _poolPortales.Length; i++)
            {
                var go = Instantiate(portalPrefab, _contenedorPortales.transform);
                go.name = $"PortalCombate_{i + 1}";
                go.SetActive(false);
                _poolPortales[i] = go;
            }
        }
    }

    void AsegurarPoolParticulas()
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

        if (_poolParticulas != null) return;

        _poolParticulas = new ParticleSystem[3];
        for (int i = 0; i < _poolParticulas.Length; i++)
        {
            var go = new GameObject($"ParticulasDefensaMR_{i}");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.45f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.024f, 0.055f);
            main.gravityModifier = 0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 45;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.07f;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = _matParticula;

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _poolParticulas[i] = ps;
        }
    }

    void LimpiarDronesPortalesYCrateres()
    {
        for (int i = 0; i < _poolDrones.Count; i++)
        {
            if (_poolDrones[i])
                _poolDrones[i].DesactivarInmediato();
        }

        if (modificadorMesh)
            modificadorMesh.RestaurarTodasLasMallas();

        if (_poolCrateres != null)
        {
            for (int i = 0; i < _poolCrateres.Length; i++)
            {
                if (_poolCrateres[i])
                    _poolCrateres[i].SetActive(false);
            }
            _indiceCrater = 0;
        }

        if (_poolPortales != null)
        {
            for (int i = 0; i < _poolPortales.Length; i++)
            {
                if (_poolPortales[i])
                    _poolPortales[i].SetActive(false);
            }
            _indicePortal = 0;
        }
    }

    void RefrescarPosesOrigen()
    {
        if (espacio)
            espacio.ObtenerPosesOrigenCombateSala(_posesOrigen, 32, 0.50f);
    }

    void Update()
    {
        if (!_activo) return;

        if (guantesCombate)
            guantesCombate.ActualizarManosSiFaltan(null);

        if (_enPausa) return;

        _tiempoPartida += Time.deltaTime;

        // Gestionar oleada/cadencia de drones voladores con aceleración progresiva
        if (Time.time >= _proximoLanzamiento)
        {
            float multVel = CalcularMultiplicadorVelocidadActual();
            int baseSimultaneos = _eliminados >= 3 ? Mathf.Max(1, maxDronesSimultaneos) : 1;
            int limiteActivos = multVel >= 1.85f && _eliminados >= 4
                ? Mathf.Min(tamanoPoolDrones, baseSimultaneos + 1)
                : baseSimultaneos;

            int enVuelo = ContarDronesEnVuelo() + _lanzamientosEnCurso;
            if (enVuelo < limiteActivos)
            {
                LanzarSiguienteDron();
                float progreso = Mathf.Clamp01(_eliminados / 12f);
                float intervaloBase = Mathf.Lerp(intervaloLanzamientoInicial, intervaloLanzamientoMinimo, progreso);
                float intervalo = Mathf.Max(0.45f, intervaloBase / Mathf.Lerp(1f, multVel, 0.80f));
                _proximoLanzamiento = Time.time + intervalo;
            }
            else
            {
                _proximoLanzamiento = Time.time + 0.20f;
            }
        }

        if (Time.time >= _proximoRefrescoHud)
        {
            _proximoRefrescoHud = Time.time + 0.25f;
            OnEstadoPvpCambiado?.Invoke();
        }

#if UNITY_EDITOR
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            SimularGolpeEditor();
#endif
    }

    int ContarDronesEnVuelo()
    {
        int n = 0;
        for (int i = 0; i < _poolDrones.Count; i++)
        {
            if (_poolDrones[i] && _poolDrones[i].EnVueloHaciaJugador)
                n++;
        }
        return n;
    }

    DronCombate ObtenerDronLibre()
    {
        for (int i = 0; i < _poolDrones.Count; i++)
        {
            if (_poolDrones[i] && _poolDrones[i].DisponibleEnPool)
                return _poolDrones[i];
        }
        return null;
    }

    void LanzarSiguienteDron()
    {
        if (_posesOrigen.Count == 0)
            RefrescarPosesOrigen();
        if (_posesOrigen.Count == 0) return;

        var dron = ObtenerDronLibre();
        if (!dron) return;

        Pose origen = ElegirPoseOrigenSegura();
        StartCoroutine(SecuenciaPortalYLanzamientoCoroutine(dron, origen));
    }

    Pose ElegirPoseOrigenSegura()
    {
        Transform cam = espacio ? espacio.cabeza : null;
        if (!cam || _posesOrigen.Count <= 1)
        {
            int idx = UnityEngine.Random.Range(0, _posesOrigen.Count);
            _ultimoIndicePose = idx;
            return _posesOrigen[idx];
        }

        Vector3 frente = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
        frente.Normalize();
        Vector3 derecha = Vector3.Cross(Vector3.up, frente).normalized;

        for (int s = 0; s < 4; s++) _posesPorSector[s].Clear();
        _sectoresDisponibles.Clear();
        _candidatosFallback.Clear();

        // Clasificar todas las poses válidas en 4 cuadrantes 360° (frente, derecha, detrás, izquierda) sin sesgo frontal
        for (int i = 0; i < _posesOrigen.Count; i++)
        {
            Pose p = _posesOrigen[i];
            Vector3 haciaOrigen = p.position - cam.position;
            if (haciaOrigen.magnitude < 0.85f) continue;

            _candidatosFallback.Add(i);

            Vector3 dirXZ = new Vector3(haciaOrigen.x, 0f, haciaOrigen.z);
            float dotF = dirXZ.sqrMagnitude > 0.001f ? Vector3.Dot(frente, dirXZ.normalized) : 1f;
            float dotD = dirXZ.sqrMagnitude > 0.001f ? Vector3.Dot(derecha, dirXZ.normalized) : 0f;

            int sector;
            if (Mathf.Abs(dotF) >= Mathf.Abs(dotD))
                sector = dotF >= 0f ? 0 : 2; // 0 = frente, 2 = detrás
            else
                sector = dotD >= 0f ? 1 : 3; // 1 = derecha, 3 = izquierda

            _posesPorSector[sector].Add(i);
        }

        // Priorizar sectores distintos al último usado para obligar al jugador a vigilar los 360°
        for (int s = 0; s < 4; s++)
        {
            if (_posesPorSector[s].Count > 0 && s != _ultimoSector360)
                _sectoresDisponibles.Add(s);
        }
        if (_sectoresDisponibles.Count == 0)
        {
            for (int s = 0; s < 4; s++)
            {
                if (_posesPorSector[s].Count > 0)
                    _sectoresDisponibles.Add(s);
            }
        }

        if (_sectoresDisponibles.Count > 0)
        {
            int sectorElegido = _sectoresDisponibles[UnityEngine.Random.Range(0, _sectoresDisponibles.Count)];
            var listaSector = _posesPorSector[sectorElegido];

            int idxElegido = listaSector[UnityEngine.Random.Range(0, listaSector.Count)];
            if (idxElegido == _ultimoIndicePose && listaSector.Count > 1)
                idxElegido = listaSector[(listaSector.IndexOf(idxElegido) + UnityEngine.Random.Range(1, listaSector.Count)) % listaSector.Count];

            _ultimoSector360 = sectorElegido;
            _ultimoIndicePose = idxElegido;
            return _posesOrigen[idxElegido];
        }

        int fallbackIdx = _candidatosFallback.Count > 0
            ? _candidatosFallback[UnityEngine.Random.Range(0, _candidatosFallback.Count)]
            : UnityEngine.Random.Range(0, _posesOrigen.Count);
        _ultimoIndicePose = fallbackIdx;
        return _posesOrigen[fallbackIdx];
    }

    IEnumerator SecuenciaPortalYLanzamientoCoroutine(DronCombate dron, Pose origen)
    {
        _lanzamientosEnCurso++;
        Vector3 normal = (origen.rotation * Vector3.forward).normalized;
        if (normal.sqrMagnitude < 0.001f) normal = Vector3.forward;

        GameObject portal = MostrarPortalEnSuperficie(origen.position, normal);

        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirDisparoTenis(origen.position);

        float multVel = CalcularMultiplicadorVelocidadActual();
        float t = 0f;
        float durPortal = Mathf.Max(0.14f, retardoPortalAntesDeSalir / Mathf.Lerp(1f, multVel, 0.65f));
        while (t < durPortal)
        {
            if (!_activo)
            {
                if (portal) portal.SetActive(false);
                _lanzamientosEnCurso = Mathf.Max(0, _lanzamientosEnCurso - 1);
                yield break;
            }

            if (!_enPausa)
            {
                t += Time.deltaTime;
                if (portal)
                {
                    float u = Mathf.Clamp01(t / durPortal);
                    float escala = Mathf.Sin(u * Mathf.PI * 0.5f) * (0.95f + Mathf.Sin(u * 22f) * 0.12f);
                    portal.transform.localScale = Vector3.one * Mathf.Max(0.05f, escala);
                }
            }
            yield return null;
        }

        _lanzamientosEnCurso = Mathf.Max(0, _lanzamientosEnCurso - 1);
        if (!_activo)
        {
            if (portal) portal.SetActive(false);
            yield break;
        }

        // Alternar izquierda/derecha dentro de la zona segura delante del jugador (pecho-hombros, 0.48-0.62 m)
        _alternarLadoObjetivo = !_alternarLadoObjetivo;
        float ladoX = (_alternarLadoObjetivo ? 1f : -1f) * UnityEngine.Random.Range(0.10f, 0.24f);
        float altoY = UnityEngine.Random.Range(-0.24f, -0.08f);
        float distZ = UnityEngine.Random.Range(0.48f, 0.62f);

        float progreso = Mathf.Clamp01(_eliminados / 14f);
        float multVelActual = CalcularMultiplicadorVelocidadActual();
        float durVueloBase = Mathf.Lerp(duracionVueloInicial, duracionVueloMinima, progreso);
        float durVuelo = Mathf.Clamp(durVueloBase / multVelActual, 0.50f, 3.2f);

        dron.LanzarDesde(
            origen.position,
            normal,
            espacio ? espacio.cabeza : null,
            new Vector3(ladoX, altoY, distZ),
            durVuelo,
            roomColliders);

        EmitirParticulas(origen.position + normal * 0.08f, new Color(1.0f, 0.35f, 0.14f, 1f), 10);

        // Desvanecer portal tras salir el dron
        if (portal)
        {
            float fade = 0f;
            while (fade < 0.22f && _activo)
            {
                if (!_enPausa)
                {
                    fade += Time.deltaTime;
                    portal.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.01f, fade / 0.22f);
                }
                yield return null;
            }
            portal.SetActive(false);
        }
    }

    GameObject MostrarPortalEnSuperficie(Vector3 punto, Vector3 normal)
    {
        if (_poolPortales == null || _poolPortales.Length == 0) return null;

        var portal = _poolPortales[_indicePortal];
        _indicePortal = (_indicePortal + 1) % _poolPortales.Length;
        if (!portal) return null;

        Vector3 upRef = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.92f ? Vector3.forward : Vector3.up;
        Quaternion rot = Quaternion.LookRotation(normal, upRef);
        portal.transform.SetPositionAndRotation(punto + normal * 0.008f, rot);
        portal.transform.localScale = Vector3.one * 0.1f;
        portal.SetActive(true);
        return portal;
    }

    void ColocarCraterEnSuperficie(Vector3 punto, Vector3 normal)
    {
        if (usarCrateresEnEffectMesh && modificadorMesh)
        {
            if (modificadorMesh.AplicarCraterEnMalla(punto, normal, radioCraterMesh, profundidadCraterMesh))
                return;
        }

        if (_poolCrateres == null || _poolCrateres.Length == 0) return;

        var crater = _poolCrateres[_indiceCrater];
        _indiceCrater = (_indiceCrater + 1) % _poolCrateres.Length;
        if (!crater) return;

        Vector3 upRef = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.92f ? Vector3.forward : Vector3.up;
        Quaternion rot = Quaternion.LookRotation(normal, upRef) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
        crater.transform.SetPositionAndRotation(punto + normal * 0.007f, rot);
        crater.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.88f, 1.18f);
        crater.SetActive(true);
    }

    void EmitirParticulas(Vector3 pos, Color color, int cantidad)
    {
        if (_poolParticulas == null || _poolParticulas.Length == 0) return;

        var ps = _poolParticulas[_indiceParticula];
        _indiceParticula = (_indiceParticula + 1) % _poolParticulas.Length;
        if (!ps) return;

        ps.transform.position = pos;
        var main = ps.main;
        main.startColor = color;
        ps.Emit(cantidad);
    }

    void AlGolpearDron(DronCombate dron, float velocidad, Handedness lado)
    {
        if (!_activo) return;

        if (velocidad > _fuerzaMaxima) _fuerzaMaxima = velocidad;
        EmitirParticulas(dron.CentroImpactoMundo, new Color(0.20f, 0.90f, 1.0f, 1f), 14);

        string mano = lado == Handedness.Left ? "Izquierda" : "Derecha";
        _ultimoMensaje = $"¡Devuelto con {mano}! ({velocidad:0.0} m/s)";
        OnEstadoPvpCambiado?.Invoke();
    }

    void AlImpactarEntorno(DronCombate dron, Vector3 punto, Vector3 normal, bool esParedOMueble, int numRebote)
    {
        if (!_activo) return;

        _impactosEntorno++;
        ColocarCraterEnSuperficie(punto, normal);
        EmitirParticulas(punto + normal * 0.03f, new Color(0.22f, 0.88f, 1.0f, 1f), 16);

        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirRoturaPieza(punto);

        int bonus = esParedOMueble ? puntosImpactoParedMueble : puntosImpactoSuelo;
        _puntos += bonus;
        if (_puntos > _mejorPuntuacion) _mejorPuntuacion = _puntos;

        if (_popupsPuntos)
        {
            _popupsPuntos.ActualizarCabeza(espacio ? espacio.cabeza : null);
            string etiqueta = esParedOMueble
                ? (numRebote > 1 ? $"+{bonus} ¡DOBLE REBOTE!" : $"+{bonus} ¡IMPACTO SALA!")
                : $"+{bonus} REBOTE";
            _popupsPuntos.Mostrar(punto + normal * 0.08f, etiqueta, new Color(0.32f, 0.94f, 1.0f), escala: 0.95f, duracion: 0.85f);
        }

        _ultimoMensaje = esParedOMueble
            ? $"¡Choque contra la sala! +{bonus} pts"
            : $"Rebote en suelo +{bonus} pts";
        OnEstadoPvpCambiado?.Invoke();
    }

    void AlExplotarDron(DronCombate dron, Vector3 pos, int rebotesTotales, int rebotesParedMueble)
    {
        if (!_activo) return;

        _eliminados++;
        _racha++;
        if (_racha > _mejorRacha) _mejorRacha = _racha;

        int bonusRacha = puntosBonusRacha * Mathf.Min(_racha - 1, 5);
        int ganado = puntosPorEliminado + bonusRacha;
        _puntos += ganado;
        if (_puntos > _mejorPuntuacion) _mejorPuntuacion = _puntos;

        EmitirParticulas(pos, new Color(1.0f, 0.78f, 0.16f, 1f), 24);

        if (_popupsPuntos)
        {
            _popupsPuntos.ActualizarCabeza(espacio ? espacio.cabeza : null);
            string texto = _racha >= 2 ? $"+{ganado} ¡KO x{_racha}!" : $"+{ganado} ¡KO!";
            _popupsPuntos.Mostrar(pos + Vector3.up * 0.10f, texto, new Color(1.0f, 0.86f, 0.22f), escala: 1.15f, duracion: 1.0f);
        }

        _ultimoMensaje = rebotesParedMueble > 0
            ? $"¡Dron destruido contra la sala! (+{ganado} pts · Racha x{_racha})"
            : $"¡Dron devuelto #{_eliminados}! (+{ganado} pts · Racha x{_racha})";
        OnEstadoPvpCambiado?.Invoke();
    }

    void AlPerderDron(DronCombate dron)
    {
        if (!_activo) return;

        int antes = _eliminados;
        _eliminados = Mathf.Max(0, _eliminados - 1);
        _racha = 0;

        Vector3 posImpacto = dron ? dron.transform.position : (espacio && espacio.cabeza ? espacio.cabeza.position + espacio.cabeza.forward * 0.5f : Vector3.zero);
        EmitirParticulas(posImpacto, new Color(1.0f, 0.18f, 0.16f, 1f), 14);

        if (_popupsPuntos)
        {
            _popupsPuntos.ActualizarCabeza(espacio ? espacio.cabeza : null);
            string texto = antes > 0 ? "-1 ¡GOLPE!" : "¡GOLPE!";
            _popupsPuntos.Mostrar(posImpacto, texto, new Color(1.0f, 0.24f, 0.20f), escala: 1.05f, duracion: 0.9f);
        }

        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirPenalizacion();

        _ultimoMensaje = antes > 0
            ? $"¡Te han golpeado! -1 (Llevas {_eliminados}) · Racha a 0"
            : "¡Te han golpeado! · Racha a 0";
        OnEstadoPvpCambiado?.Invoke();
    }

    DronCombate BuscarDronEnVueloMasCercano()
    {
        Transform cam = espacio ? espacio.cabeza : null;
        DronCombate mejor = null;
        float mejorDist = float.MaxValue;

        for (int i = 0; i < _poolDrones.Count; i++)
        {
            var d = _poolDrones[i];
            if (!d || !d.EnVueloHaciaJugador) continue;

            float dist = cam ? (d.transform.position - cam.position).sqrMagnitude : (1f - d.ProgresoVuelo);
            if (dist < mejorDist)
            {
                mejorDist = dist;
                mejor = d;
            }
        }
        return mejor;
    }

#if UNITY_EDITOR
    void SimularGolpeEditor()
    {
        var dron = BuscarDronEnVueloMasCercano();
        if (!dron || !espacio || !espacio.cabeza) return;

        _alternarManoEditor = !_alternarManoEditor;
        Handedness mano = _alternarManoEditor ? Handedness.Right : Handedness.Left;

        Vector3 dir = dron.transform.position - espacio.cabeza.position;
        dir.y = 0.08f;
        if (dir.sqrMagnitude < 0.01f) dir = espacio.cabeza.forward;
        dir.Normalize();

        dron.RecibirGolpe(dron.CentroImpactoMundo, dir * 5.8f, mano);
    }
#endif
}
