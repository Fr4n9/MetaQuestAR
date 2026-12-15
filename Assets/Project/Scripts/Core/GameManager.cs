using System;
using System.Collections;
using System.Threading.Tasks;
using Meta.XR.MRUtilityKit;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

public enum TipoExperiencia
{
    JuegoLibre,
    ModoHistoria
}

/// <summary>
/// Orquestador principal de la aplicación: alterna entre Modo Historia y Juego Libre,
/// activa/desactiva los 4 deportes, coordina la pausa y recarga la sala MRUK en caliente.
/// </summary>
public class GameManager : MonoBehaviour
{
    [Header("Referencias")]
    public PlaySpace espacio;
    public Partida partida;
    public CargadorNiveles cargador;
    public TenisManager tenis;
    public BoxeoManager boxeo;
    public PvpManager pvp;
    public ControladorGuantesCombate guantesCombate;
    public ModoHistoriaManager historia;
    public ModificadorMeshMRUK modificadorMesh;
    public PintorMeshMRUK pintorMesh;
    public RoomColliders roomColliders;
    public EffectMesh effectMesh;

    public TipoExperiencia ExperienciaActual { get; private set; } = TipoExperiencia.JuegoLibre;
    public ModoJuego ModoLibreActual { get; private set; } = ModoJuego.Infinito;
    public bool EnPausa { get; private set; }
    public bool RecargandoSala { get; private set; }
    public string EstadoRecargaSala { get; private set; }

    public ModoJuego DeporteActivo =>
        ExperienciaActual == TipoExperiencia.ModoHistoria && historia
            ? historia.DeporteActual
            : ModoLibreActual;

    public event Action OnEstadoJuegoCambiado;

    string _ultimoLogMRUK;
    bool _logSucio;

    void Awake()
    {
        ResolverReferencias();
    }

    void OnEnable()
    {
        Application.logMessageReceived += AlRecibirLogUnity;
    }

    void OnDisable()
    {
        Application.logMessageReceived -= AlRecibirLogUnity;
    }

    void Update()
    {
        if (_logSucio)
        {
            _logSucio = false;
            OnEstadoJuegoCambiado?.Invoke();
        }
    }

    void AlRecibirLogUnity(string condicion, string stackTrace, LogType tipo)
    {
        if (string.IsNullOrEmpty(condicion)) return;
        if (tipo != LogType.Error && tipo != LogType.Exception && tipo != LogType.Assert && tipo != LogType.Warning)
            return;

        bool esRelevante = tipo == LogType.Error || tipo == LogType.Exception || tipo == LogType.Assert ||
                           condicion.IndexOf("MRUK", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           condicion.IndexOf("OpenXR", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           condicion.IndexOf("OVR", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           condicion.IndexOf("Scene", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           condicion.IndexOf("Discovery", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           condicion.IndexOf("Room", StringComparison.OrdinalIgnoreCase) >= 0;

        if (!esRelevante) return;

        string limpio = condicion.Replace('\n', ' ').Replace('\r', ' ').Trim();
        if (limpio.Length > 120)
            limpio = limpio.Substring(0, 117) + "...";

        _ultimoLogMRUK = $"[{tipo}] {limpio}";
        _logSucio = true;
    }

    public void ResolverReferencias()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (!partida && espacio) partida = espacio.partida;
        if (!partida) partida = FindFirstObjectByType<Partida>();
        if (!cargador && espacio) cargador = espacio.cargador;
        if (!cargador) cargador = FindFirstObjectByType<CargadorNiveles>();
        if (!tenis) tenis = GetComponent<TenisManager>();
        if (!tenis) tenis = FindFirstObjectByType<TenisManager>();
        if (!boxeo) boxeo = GetComponent<BoxeoManager>();
        if (!boxeo) boxeo = FindFirstObjectByType<BoxeoManager>();
        if (!pvp) pvp = GetComponent<PvpManager>();
        if (!pvp) pvp = FindFirstObjectByType<PvpManager>();
        if (!guantesCombate) guantesCombate = GetComponent<ControladorGuantesCombate>();
        if (!guantesCombate) guantesCombate = FindFirstObjectByType<ControladorGuantesCombate>();
        if (!guantesCombate) guantesCombate = gameObject.AddComponent<ControladorGuantesCombate>();
        if (!historia) historia = GetComponent<ModoHistoriaManager>();
        if (!historia) historia = FindFirstObjectByType<ModoHistoriaManager>();
        if (!historia) historia = gameObject.AddComponent<ModoHistoriaManager>();
        if (!modificadorMesh) modificadorMesh = GetComponent<ModificadorMeshMRUK>();
        if (!modificadorMesh) modificadorMesh = FindFirstObjectByType<ModificadorMeshMRUK>();
        if (!pintorMesh) pintorMesh = GetComponent<PintorMeshMRUK>();
        if (!pintorMesh) pintorMesh = FindFirstObjectByType<PintorMeshMRUK>();
        if (!roomColliders) roomColliders = GetComponent<RoomColliders>();
        if (!roomColliders) roomColliders = FindFirstObjectByType<RoomColliders>();
        if (!effectMesh) effectMesh = FindFirstObjectByType<EffectMesh>();
    }

    public void IniciarJuegoLibre(ModoJuego modo)
    {
        ResolverReferencias();
        if (historia) historia.Detener();

        ExperienciaActual = TipoExperiencia.JuegoLibre;
        ModoLibreActual = modo;
        ActivarDeporte(modo, esHistoriaGolf: false);
        OnEstadoJuegoCambiado?.Invoke();
    }

    public void IniciarModoHistoria()
    {
        ResolverReferencias();
        ExperienciaActual = TipoExperiencia.ModoHistoria;
        if (historia) historia.IniciarHistoria();
        OnEstadoJuegoCambiado?.Invoke();
    }

    public void ActivarDeporte(ModoJuego modo, bool esHistoriaGolf)
    {
        ResolverReferencias();

        if (modo != ModoJuego.Tenis)
        {
            if (tenis) tenis.Desactivar();
            else
            {
                var breakout = FindFirstObjectByType<BreakoutEntornoMRUK>();
                if (breakout) breakout.DesactivarBreakout();
            }
        }
        if (modo != ModoJuego.Boxeo && boxeo) boxeo.Desactivar();
        if (modo != ModoJuego.PVP && pvp) pvp.Desactivar();

        if (modificadorMesh) modificadorMesh.RestaurarTodasLasMallas();
        if (pintorMesh) pintorMesh.SincronizarMaterialesEnMallas();

        if (modo == ModoJuego.Infinito)
        {
            if (partida)
            {
                partida.modoActual = ModoJuego.Infinito;
                partida.ConfigurarDesafioHistoria(esHistoriaGolf, 3);
                partida.EstablecerVisibilidadGolf(true);
            }
            if (cargador) cargador.IniciarGolf();
            return;
        }

        if (partida)
        {
            partida.modoActual = modo;
            partida.ConfigurarDesafioHistoria(false, 3);
            partida.EstablecerVisibilidadGolf(false);
        }

        switch (modo)
        {
            case ModoJuego.Tenis:
                if (tenis)
                {
                    tenis.ModoDianasActivo = true;
                    tenis.Activar();
                }
                break;
            case ModoJuego.Boxeo:
                if (boxeo) boxeo.Activar();
                break;
            case ModoJuego.PVP:
                if (pvp)
                {
                    pvp.ConfigurarModoHistoria(
                        ExperienciaActual == TipoExperiencia.ModoHistoria,
                        historia ? historia.objetivoPvpEliminados : 10);
                    pvp.Activar();
                }
                break;
        }
    }

    public void DesactivarTodosLosDeportes()
    {
        if (tenis) tenis.Desactivar();
        else
        {
            var breakout = FindFirstObjectByType<BreakoutEntornoMRUK>();
            if (breakout) breakout.DesactivarBreakout();
        }
        if (boxeo) boxeo.Desactivar();
        if (pvp) pvp.Desactivar();
        if (partida) partida.EstablecerVisibilidadGolf(false);
        if (modificadorMesh) modificadorMesh.RestaurarTodasLasMallas();
        if (pintorMesh) pintorMesh.SincronizarMaterialesEnMallas();
    }

    public void EstablecerPausa(bool pausado)
    {
        EnPausa = pausado;
        if (partida) partida.EstablecerPausa(pausado);
        if (tenis) tenis.EstablecerPausa(pausado);
        if (boxeo) boxeo.EstablecerPausa(pausado);
        if (pvp) pvp.EstablecerPausa(pausado);
        if (historia) historia.EstablecerPausa(pausado);
    }

    public void RecolocarZonaActual()
    {
        ModoJuego activo = DeporteActivo;
        switch (activo)
        {
            case ModoJuego.Tenis:
                if (tenis) tenis.RecolocarDelanteJugador(soloLanzador: ExperienciaActual == TipoExperiencia.ModoHistoria);
                break;
            case ModoJuego.Boxeo:
                if (boxeo) boxeo.RecolocarDelanteJugador();
                break;
            case ModoJuego.PVP:
                if (pvp) pvp.RecolocarDelanteJugador();
                break;
            default:
                if (cargador) cargador.RecolocarGolf();
                break;
        }
    }

    public void RecalibrarManosActual()
    {
        if (tenis && tenis.Activo) tenis.RecalibrarMano();
        if (guantesCombate) guantesCombate.Recalibrar();
        if (partida && partida.paloMano && partida.paloMano.gameObject.activeInHierarchy)
            partida.paloMano.Recalibrar();
    }

    public void ReiniciarActividadActual()
    {
        if (ExperienciaActual == TipoExperiencia.ModoHistoria && historia)
        {
            if (historia.HistoriaCompletada)
                historia.IniciarHistoria();
            else
                historia.ReiniciarRetoActual();
            return;
        }

        IniciarJuegoLibre(ModoLibreActual);
    }

    public void RecargarSalaMRUK(bool reactivarDeporteActual = true)
    {
        if (RecargandoSala) return;
        ResolverReferencias();
        StartCoroutine(RecargarSalaMRUKCoroutine(reactivarDeporteActual));
    }

    public string ObtenerResumenDiagnosticoSala()
    {
        if (RecargandoSala && !string.IsNullOrEmpty(EstadoRecargaSala))
            return FormatearConUltimoLog(EstadoRecargaSala, incluirLogSiempre: false);

        var mruk = MRUK.Instance;
        if (!mruk)
            return FormatearConUltimoLog("Sala MRUK: componente MRUK no encontrado", incluirLogSiempre: true);

        bool ovrInit = OVRPlugin.initialized;
        bool permOk = true;
#if UNITY_ANDROID && !UNITY_EDITOR
        permOk = Permission.HasUserAuthorizedPermission(OVRPermissionsRequester.ScenePermission);
#endif

        int numSalas = mruk.Rooms != null ? mruk.Rooms.Count : 0;
        var sala = espacio ? espacio.SalaActual : (numSalas > 0 ? mruk.Rooms[0] : null);
        int numAnclas = sala != null && sala.Anchors != null ? sala.Anchors.Count : 0;
        int numMallas = effectMesh && effectMesh.EffectMeshObjects != null ? effectMesh.EffectMeshObjects.Count : 0;

        if (!permOk)
            return FormatearConUltimoLog($"Permiso USE_SCENE=NO · OVRInit={ovrInit} · Pulsa Recargar sala", incluirLogSiempre: true);

        if (!string.IsNullOrEmpty(EstadoRecargaSala) && (numSalas == 0 || numMallas == 0))
            return FormatearConUltimoLog($"{EstadoRecargaSala} (OVRInit={ovrInit} · Perm=OK)", incluirLogSiempre: true);

        if (numSalas == 0 || sala == null)
            return FormatearConUltimoLog($"Sala MRUK: 0 salas · OVRInit={ovrInit} · Perm=OK · Pulsa Recargar sala", incluirLogSiempre: true);

        string estadoMallas = numMallas > 0 ? $"{numMallas} mallas" : "0 mallas (pulsa Recargar)";
        return $"Sala MRUK: OK · {numSalas} sala(s) · {numAnclas} anclas · {estadoMallas}";
    }

    string FormatearConUltimoLog(string lineaPrincipal, bool incluirLogSiempre)
    {
        if (incluirLogSiempre && !string.IsNullOrEmpty(_ultimoLogMRUK))
            return $"{lineaPrincipal}\n{_ultimoLogMRUK}";
        return lineaPrincipal;
    }

    IEnumerator RecargarSalaMRUKCoroutine(bool reactivarDeporteActual)
    {
        RecargandoSala = true;
        EstadoRecargaSala = "Recargando sala MRUK...";
        OnEstadoJuegoCambiado?.Invoke();

        bool estabaPausado = EnPausa;
        DesactivarTodosLosDeportes();

        var mruk = MRUK.Instance;
        if (!mruk)
        {
            EstadoRecargaSala = "No se encontró MRUK.Instance en la escena";
            RecargandoSala = false;
            OnEstadoJuegoCambiado?.Invoke();
            yield break;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        if (!Permission.HasUserAuthorizedPermission(OVRPermissionsRequester.ScenePermission))
        {
            EstadoRecargaSala = "Solicitando permiso de Datos Espaciales...";
            OnEstadoJuegoCambiado?.Invoke();

            bool permisoResuelto = false;
            bool permisoConcedido = false;
            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ =>
            {
                permisoConcedido = true;
                permisoResuelto = true;
            };
            callbacks.PermissionDenied += _ =>
            {
                permisoConcedido = false;
                permisoResuelto = true;
            };

            Permission.RequestUserPermission(OVRPermissionsRequester.ScenePermission, callbacks);

            float limite = Time.realtimeSinceStartup + 15f;
            while (!permisoResuelto && Time.realtimeSinceStartup < limite)
            {
                if (Permission.HasUserAuthorizedPermission(OVRPermissionsRequester.ScenePermission))
                {
                    permisoConcedido = true;
                    break;
                }
                yield return null;
            }

            if (!permisoConcedido && !Permission.HasUserAuthorizedPermission(OVRPermissionsRequester.ScenePermission))
            {
                EstadoRecargaSala = "Permiso 'Datos espaciales' denegado · Actívalo en Ajustes de Quest";
                RecargandoSala = false;
                OnEstadoJuegoCambiado?.Invoke();
                yield break;
            }
        }
#endif

        if (effectMesh)
            effectMesh.DestroyMesh();

        mruk.ClearScene();
        yield return null;

        MRUK.LoadDeviceResult resultado = MRUK.LoadDeviceResult.Failure;
        Task<MRUK.LoadDeviceResult> tareaCarga = null;

#if UNITY_EDITOR
        if (mruk.SceneSettings.DataSource == MRUK.SceneDataSource.Prefab &&
            mruk.SceneSettings.RoomPrefabs != null &&
            mruk.SceneSettings.RoomPrefabs.Length > 0 &&
            mruk.SceneSettings.RoomPrefabs[0] != null)
        {
            int idx = Mathf.Clamp(mruk.SceneSettings.RoomIndex, 0, mruk.SceneSettings.RoomPrefabs.Length - 1);
            tareaCarga = mruk.LoadSceneFromPrefab(mruk.SceneSettings.RoomPrefabs[idx], clearSceneFirst: false);
        }
        else
        {
            tareaCarga = mruk.LoadSceneFromDevice(requestSceneCaptureIfNoDataFound: true, removeMissingRooms: true);
        }
#else
        tareaCarga = mruk.LoadSceneFromDevice(requestSceneCaptureIfNoDataFound: true, removeMissingRooms: true);
#endif

        string detalleExcepcion = null;
        if (tareaCarga != null)
        {
            while (!tareaCarga.IsCompleted)
                yield return null;

            if (tareaCarga.IsFaulted)
            {
                var ex = tareaCarga.Exception?.GetBaseException();
                detalleExcepcion = ex != null ? $"{ex.GetType().Name}: {ex.Message}" : "Task faulted";
                Debug.LogError($"[GameManager] Excepción en LoadSceneFromDevice: {detalleExcepcion}");
            }
            else if (tareaCarga.IsCanceled)
            {
                detalleExcepcion = "Task canceled";
            }
            else
            {
                resultado = tareaCarga.Result;
            }
        }

        // Dar 2 frames para que MRUK y EffectMesh creen sus objetos
        yield return null;
        yield return null;

        int numSalas = mruk.Rooms != null ? mruk.Rooms.Count : 0;
        if (numSalas > 0)
        {
            // Si EffectMesh (CurrentRoomOnly) no creó mallas porque GetCurrentRoom() falló, forzarlas para todas las salas
            if (effectMesh && (effectMesh.EffectMeshObjects == null || effectMesh.EffectMeshObjects.Count == 0))
            {
                effectMesh.CreateMesh();
                yield return null;
            }

            if (roomColliders)
                roomColliders.ReconstruirDesdeMRUK();

            if (modificadorMesh)
                modificadorMesh.SincronizarConEffectMesh();

            if (pintorMesh)
                pintorMesh.SincronizarMaterialesEnMallas();

            bool salaOk = espacio && espacio.RecargarDesdeMRUK(reiniciarCargador: false);

            var salaActual = espacio ? espacio.SalaActual : mruk.Rooms[0];
            int numAnclas = salaActual != null && salaActual.Anchors != null ? salaActual.Anchors.Count : 0;
            int numMallas = effectMesh && effectMesh.EffectMeshObjects != null ? effectMesh.EffectMeshObjects.Count : 0;
            EstadoRecargaSala = $"Sala recargada ({numAnclas} anclas · {numMallas} mallas)";

            if (salaOk && reactivarDeporteActual)
            {
                if (ExperienciaActual == TipoExperiencia.ModoHistoria && historia && historia.Activo)
                    historia.ReiniciarRetoActual();
                else
                    ActivarDeporte(DeporteActivo, esHistoriaGolf: false);

                if (estabaPausado)
                    EstablecerPausa(true);
            }
            else if (salaOk && cargador)
            {
                cargador.IniciarGolf();
                if (estabaPausado)
                    EstablecerPausa(true);
            }
        }
        else
        {
            if (espacio)
                espacio.RecargarDesdeMRUK(reiniciarCargador: false);

            EstadoRecargaSala = !string.IsNullOrEmpty(detalleExcepcion)
                ? $"Error MRUK: {detalleExcepcion}"
                : (resultado == MRUK.LoadDeviceResult.NoScenePermission
                    ? "Sin permiso 'Datos espaciales' · Actívalo en Ajustes de Quest"
                    : $"No se encontró sala ({resultado})");
        }

        RecargandoSala = false;
        OnEstadoJuegoCambiado?.Invoke();
    }
}
