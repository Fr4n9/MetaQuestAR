using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Controla la progresión encadenada del Modo Historia a través de los 4 retos
/// (Golf, Tenis Breakout, Boxeo y Defensa MR), transiciones y pantalla de victoria.
/// </summary>
public class ModoHistoriaManager : MonoBehaviour
{
    public const int TotalRetos = 4;

    [Header("Objetivos de los 4 retos")]
    public int objetivoGolfMaxGolpes = 3;
    public int objetivoBoxeoGolpes = 10;
    public int objetivoPvpEliminados = 10;
    public float duracionCelebracion = 2.0f;

    [Header("Debug")]
    public bool permitirDebugSaltarReto = true;

    [Header("Referencias")]
    public GameManager gameManager;
    public Partida partida;
    public TenisManager tenis;
    public BoxeoManager boxeo;
    public PvpManager pvp;

    bool _activo;
    bool _enPausa;
    bool _enTransicion;
    bool _historiaCompletada;
    int _indiceReto = 1; // 1..4
    int _intentosReto = 1;
    string _mensajeTransicion;

    public bool Activo => _activo;
    public bool EnTransicion => _enTransicion;
    public bool HistoriaCompletada => _historiaCompletada;
    public int IndiceReto => _indiceReto;
    public int IntentosReto => _intentosReto;
    public string MensajeTransicion => _mensajeTransicion;

    public ModoJuego DeporteActual => _indiceReto switch
    {
        1 => ModoJuego.Infinito,
        2 => ModoJuego.Tenis,
        3 => ModoJuego.Boxeo,
        4 => ModoJuego.PVP,
        _ => ModoJuego.Infinito
    };

    public string TituloReto => ObtenerTituloReto(_indiceReto);
    public string NombreSiguienteReto => _indiceReto < TotalRetos ? ObtenerTituloReto(_indiceReto + 1) : "Final";

    public static string ObtenerTituloReto(int indice) => indice switch
    {
        1 => "Golf",
        2 => "Tenis Breakout",
        3 => "Boxeo",
        4 => "Defensa MR",
        _ => "-"
    };

    public string ObjetivoReto => _indiceReto switch
    {
        1 => $"Mete la bola en ≤ {objetivoGolfMaxGolpes} golpes",
        2 => $"Consigue el máximo de puntos en {TenisManager.FormatearTiempo(tenis ? tenis.duracionRonda : 120f)}",
        3 => $"Da {objetivoBoxeoGolpes} golpes al saco",
        4 => $"Golpea {objetivoPvpEliminados} drones (-1 si te alcanzan)",
        _ => ""
    };

    public string ProgresoTexto
    {
        get
        {
            switch (_indiceReto)
            {
                case 1:
                    int golpes = partida ? partida.Golpes : 0;
                    return $"Golpes: {golpes} / {objetivoGolfMaxGolpes} (Intento {_intentosReto})";
                case 2:
                    string tiempo = TenisManager.FormatearTiempo(tenis ? tenis.TiempoRestante : 120f);
                    int pts = tenis ? tenis.Puntos : 0;
                    int doradas = tenis ? tenis.DianasDoradasAcertadas : 0;
                    int bloques = tenis ? tenis.PiezasRotas : 0;
                    return $"Tiempo: {tiempo} · Puntos: {pts} (Doradas: {doradas} · Bloques: {bloques})";
                case 3:
                    int gBox = boxeo ? boxeo.Golpes : 0;
                    return $"Golpes al saco: {gBox} / {objetivoBoxeoGolpes}";
                case 4:
                    int elim = pvp ? pvp.Eliminados : 0;
                    int ptsDef = pvp ? pvp.Puntos : 0;
                    int imp = pvp ? pvp.ImpactosEntorno : 0;
                    return $"Drones: {elim} / {objetivoPvpEliminados} · Puntos: {ptsDef} · Impactos sala: {imp}";
                default:
                    return "";
            }
        }
    }

    public string PistaReto => _indiceReto switch
    {
        1 => "Usa el palo en tu mano y golpea con suavidad hacia el hoyo",
        2 => "Rompe paredes y techo para revelar dianas doradas detrás (+350 pts)",
        3 => "Golpea el saco con jabs, directos o ganchos",
        4 => "Devuelve los drones a puñetazos contra la sala · Si te alcanzan, pierdes 1 del contador",
        _ => ""
    };

    public event Action OnHistoriaCambiada;
    public event Action OnHistoriaCompletada;

    void Awake()
    {
        ResolverReferencias();
    }

    void OnEnable()
    {
        SuscribirEventos();
    }

    void OnDisable()
    {
        DesuscribirEventos();
    }

    void ResolverReferencias()
    {
        if (!gameManager) gameManager = GetComponent<GameManager>();
        if (!gameManager) gameManager = FindFirstObjectByType<GameManager>();
        if (!partida) partida = gameManager && gameManager.partida ? gameManager.partida : FindFirstObjectByType<Partida>();
        if (!tenis) tenis = gameManager && gameManager.tenis ? gameManager.tenis : FindFirstObjectByType<TenisManager>();
        if (!boxeo) boxeo = gameManager && gameManager.boxeo ? gameManager.boxeo : FindFirstObjectByType<BoxeoManager>();
        if (!pvp) pvp = gameManager && gameManager.pvp ? gameManager.pvp : FindFirstObjectByType<PvpManager>();
    }

    void SuscribirEventos()
    {
        ResolverReferencias();
        if (partida)
        {
            partida.OnHoyoCompletado += AlCompletarHoyoGolf;
            partida.OnHoyoFallado += AlFallarHoyoGolf;
            partida.OnEstadoCambiado += NotificarCambio;
        }
        if (tenis)
        {
            tenis.OnEstadoTenisCambiado += AlCambiarTenis;
            tenis.OnRondaFinalizada += AlFinalizarRondaTenis;
        }
        if (boxeo) boxeo.OnEstadoBoxeoCambiado += AlCambiarBoxeo;
        if (pvp) pvp.OnEstadoPvpCambiado += AlCambiarPvp;
    }

    void DesuscribirEventos()
    {
        if (partida)
        {
            partida.OnHoyoCompletado -= AlCompletarHoyoGolf;
            partida.OnHoyoFallado -= AlFallarHoyoGolf;
            partida.OnEstadoCambiado -= NotificarCambio;
        }
        if (tenis)
        {
            tenis.OnEstadoTenisCambiado -= AlCambiarTenis;
            tenis.OnRondaFinalizada -= AlFinalizarRondaTenis;
        }
        if (boxeo) boxeo.OnEstadoBoxeoCambiado -= AlCambiarBoxeo;
        if (pvp) pvp.OnEstadoPvpCambiado -= AlCambiarPvp;
    }

    public void IniciarHistoria()
    {
        StopAllCoroutines();
        ResolverReferencias();
        _activo = true;
        _enTransicion = false;
        _historiaCompletada = false;
        _indiceReto = 1;
        _intentosReto = 1;
        _mensajeTransicion = null;

        ActivarRetoActual();
    }

    public void Detener()
    {
        StopAllCoroutines();
        _activo = false;
        _enTransicion = false;
        _historiaCompletada = false;
        _mensajeTransicion = null;
        if (tenis) tenis.ModoDianasActivo = false;
        if (partida) partida.ConfigurarDesafioHistoria(false, objetivoGolfMaxGolpes);
        OnHistoriaCambiada?.Invoke();
    }

    public void ReiniciarRetoActual()
    {
        if (!_activo) return;
        StopAllCoroutines();
        _enTransicion = false;
        _mensajeTransicion = null;
        ActivarRetoActual();
    }

    public void SaltarRetoActual(bool instantaneo = true)
    {
        if (!permitirDebugSaltarReto) return;
        ResolverReferencias();

        if (!_activo)
        {
            if (gameManager && gameManager.ExperienciaActual == TipoExperiencia.ModoHistoria)
                IniciarHistoria();
            return;
        }

        if (!instantaneo)
        {
            if (_enTransicion) return;
            AvanzarOSuperarHistoria($"Reto {_indiceReto} saltado");
            return;
        }

        StopAllCoroutines();
        _enTransicion = false;
        _mensajeTransicion = null;

        if (_indiceReto >= TotalRetos)
        {
            CompletarHistoriaInmediato();
            return;
        }

        _indiceReto++;
        _intentosReto = 1;
        ActivarRetoActual();
    }

    public void RetoAnterior()
    {
        if (!permitirDebugSaltarReto || !_activo) return;
        IrAReto(Mathf.Max(1, _indiceReto - 1));
    }

    public void IrAReto(int indiceReto)
    {
        if (!permitirDebugSaltarReto) return;
        ResolverReferencias();

        int destino = Mathf.Clamp(indiceReto, 1, TotalRetos);
        StopAllCoroutines();
        _activo = true;
        _enTransicion = false;
        _historiaCompletada = false;
        _indiceReto = destino;
        _intentosReto = 1;
        _mensajeTransicion = null;

        ActivarRetoActual();
    }

    void CompletarHistoriaInmediato()
    {
        if (AudioJuego.Instancia) AudioJuego.Instancia.ReproducirVictoria();
        _activo = false;
        _enTransicion = false;
        _historiaCompletada = true;
        _mensajeTransicion = null;

        if (gameManager) gameManager.DesactivarTodosLosDeportes();
        OnHistoriaCambiada?.Invoke();
        OnHistoriaCompletada?.Invoke();
    }

    public void EstablecerPausa(bool pausado)
    {
        _enPausa = pausado;
    }

    void ActivarRetoActual()
    {
        if (!gameManager) return;
        gameManager.ActivarDeporte(DeporteActual, esHistoriaGolf: _indiceReto == 1);
        if (partida && _indiceReto == 1)
            partida.ConfigurarDesafioHistoria(true, objetivoGolfMaxGolpes);
        if (_enPausa)
            gameManager.EstablecerPausa(true);
        OnHistoriaCambiada?.Invoke();
    }

    void NotificarCambio()
    {
        if (_activo)
            OnHistoriaCambiada?.Invoke();
    }

    void AlCompletarHoyoGolf(int golpes)
    {
        if (!_activo || _enTransicion || _indiceReto != 1) return;
        AvanzarOSuperarHistoria($"¡Hoyo completado en {golpes} {(golpes == 1 ? "golpe" : "golpes")}!");
    }

    void AlFallarHoyoGolf()
    {
        if (!_activo || _enTransicion || _indiceReto != 1) return;
        StartCoroutine(ReintentarGolfCoroutine());
    }

    IEnumerator ReintentarGolfCoroutine()
    {
        _enTransicion = true;
        _mensajeTransicion = "Sin golpes · Repitiendo reto de Golf...";
        OnHistoriaCambiada?.Invoke();

        yield return EsperarSinPausa(1.8f);

        if (!_activo) yield break;
        _enTransicion = false;
        _intentosReto++;
        _mensajeTransicion = null;
        ActivarRetoActual();
    }

    void AlCambiarTenis()
    {
        if (!_activo) return;
        OnHistoriaCambiada?.Invoke();
    }

    void AlFinalizarRondaTenis(int puntosFinales)
    {
        if (!_activo || _enTransicion || _indiceReto != 2) return;
        AvanzarOSuperarHistoria($"¡2:00 completados con {puntosFinales} puntos!");
    }

    void AlCambiarBoxeo()
    {
        if (!_activo) return;
        OnHistoriaCambiada?.Invoke();
        if (!_enTransicion && _indiceReto == 3 && boxeo && boxeo.Golpes >= objetivoBoxeoGolpes)
            AvanzarOSuperarHistoria($"¡{objetivoBoxeoGolpes} golpes al saco!");
    }

    void AlCambiarPvp()
    {
        if (!_activo) return;
        OnHistoriaCambiada?.Invoke();
        if (!_enTransicion && _indiceReto == 4 && pvp && pvp.Eliminados >= objetivoPvpEliminados)
            AvanzarOSuperarHistoria($"¡{objetivoPvpEliminados} drones devueltos contra la sala!");
    }

    void AvanzarOSuperarHistoria(string detalleLogro)
    {
        if (_indiceReto >= TotalRetos)
        {
            StartCoroutine(FinalizarHistoriaCoroutine(detalleLogro));
            return;
        }

        StartCoroutine(PasarSiguienteRetoCoroutine(detalleLogro));
    }

    IEnumerator PasarSiguienteRetoCoroutine(string detalleLogro)
    {
        _enTransicion = true;
        int completado = _indiceReto;
        if (AudioJuego.Instancia) AudioJuego.Instancia.ReproducirVictoria();

        _indiceReto++;
        _intentosReto = 1;
        string siguiente = TituloReto;
        _mensajeTransicion = $"¡RETO {completado}/{TotalRetos} COMPLETADO!\n{detalleLogro} → Siguiente: {siguiente}";
        OnHistoriaCambiada?.Invoke();

        yield return EsperarSinPausa(duracionCelebracion);

        if (!_activo) yield break;
        _enTransicion = false;
        _mensajeTransicion = null;
        ActivarRetoActual();
    }

    IEnumerator FinalizarHistoriaCoroutine(string detalleLogro)
    {
        _enTransicion = true;
        if (AudioJuego.Instancia) AudioJuego.Instancia.ReproducirVictoria();
        _mensajeTransicion = $"¡RETO {TotalRetos}/{TotalRetos} COMPLETADO!\n{detalleLogro}";
        OnHistoriaCambiada?.Invoke();

        yield return EsperarSinPausa(1.6f);

        if (!_activo) yield break;
        _activo = false;
        _enTransicion = false;
        _historiaCompletada = true;
        _mensajeTransicion = null;

        if (gameManager) gameManager.DesactivarTodosLosDeportes();
        OnHistoriaCambiada?.Invoke();
        OnHistoriaCompletada?.Invoke();
    }

    IEnumerator EsperarSinPausa(float segundos)
    {
        float acumulado = 0f;
        while (acumulado < segundos)
        {
            if (!_enPausa)
                acumulado += Time.deltaTime;
            yield return null;
        }
    }

#if UNITY_EDITOR
    void Update()
    {
        if (!permitirDebugSaltarReto || !_activo) return;
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.kKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
            SaltarRetoActual(instantaneo: true);
        else if (kb.jKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
            RetoAnterior();
        else if (kb.f1Key.wasPressedThisFrame) IrAReto(1);
        else if (kb.f2Key.wasPressedThisFrame) IrAReto(2);
        else if (kb.f3Key.wasPressedThisFrame) IrAReto(3);
        else if (kb.f4Key.wasPressedThisFrame) IrAReto(4);
    }
#endif
}
