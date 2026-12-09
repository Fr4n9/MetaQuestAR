using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class ModoHistoriaManager : MonoBehaviour
{
    public const int TotalRetos = 5;

    [Header("Objetivos de los 5 retos")]
    public int objetivoGolfMaxGolpes = 3;
    public int objetivoTenisGolpes = 10;
    public int objetivoBoxeoGolpes = 10;
    public int objetivoPvpEliminados = 3;
    public float duracionCelebracion = 2.0f;

    [Header("Referencias")]
    public GameManager gameManager;
    public Partida partida;
    public TenisManager tenis;
    public BoleraManager bolera;
    public BoxeoManager boxeo;
    public PvpManager pvp;

    bool _activo;
    bool _enPausa;
    bool _enTransicion;
    bool _historiaCompletada;
    int _indiceReto = 1; // 1..5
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
        3 => ModoJuego.Bolera,
        4 => ModoJuego.Boxeo,
        5 => ModoJuego.PVP,
        _ => ModoJuego.Infinito
    };

    public string TituloReto => _indiceReto switch
    {
        1 => "Golf",
        2 => "Tenis",
        3 => "Bolera",
        4 => "Boxeo",
        5 => "Combate PVP",
        _ => "-"
    };

    public string ObjetivoReto => _indiceReto switch
    {
        1 => $"Mete la bola en ≤ {objetivoGolfMaxGolpes} golpes",
        2 => $"Golpea {objetivoTenisGolpes} pelotas con la raqueta",
        3 => "Consigue Strike o Spare (10 bolos en 1 frame)",
        4 => $"Da {objetivoBoxeoGolpes} golpes al saco",
        5 => $"Elimina {objetivoPvpEliminados} enemigos",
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
                    int gTenis = tenis ? tenis.Golpeadas : 0;
                    return $"Golpeadas: {gTenis} / {objetivoTenisGolpes}";
                case 3:
                    int caidos = bolera ? bolera.BolosDerribadosRonda : 0;
                    int tiro = bolera ? bolera.Tiro : 1;
                    return $"Bolos: {caidos}/10 · Tiro {tiro}/2";
                case 4:
                    int gBox = boxeo ? boxeo.Golpes : 0;
                    return $"Golpes al saco: {gBox} / {objetivoBoxeoGolpes}";
                case 5:
                    int elim = pvp ? pvp.Eliminados : 0;
                    return $"Dummys KO: {elim} / {objetivoPvpEliminados}";
                default:
                    return "";
            }
        }
    }

    public string PistaReto => _indiceReto switch
    {
        1 => "Golpea con suavidad hacia el hoyo · Pulsa Ayuda o 1 dedo para guía",
        2 => "Usa tu mano abierta como raqueta (no hace falta racha seguida)",
        3 => "Tienes 2 tiros por frame para tirar los 10 bolos",
        4 => "Golpea el saco con jabs, directos o ganchos",
        5 => "Acércate a cada dummy y elimínalo de un puñetazo",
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
        if (!bolera) bolera = gameManager && gameManager.bolera ? gameManager.bolera : FindFirstObjectByType<BoleraManager>();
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
        if (tenis) tenis.OnEstadoTenisCambiado += AlCambiarTenis;
        if (bolera)
        {
            bolera.OnRondaCompletada += AlCompletarRondaBolera;
            bolera.OnEstadoBoleraCambiado += NotificarCambio;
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
        if (tenis) tenis.OnEstadoTenisCambiado -= AlCambiarTenis;
        if (bolera)
        {
            bolera.OnRondaCompletada -= AlCompletarRondaBolera;
            bolera.OnEstadoBoleraCambiado -= NotificarCambio;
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
        if (bolera) bolera.ModoHistoriaActivo = false;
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
        if (!_enTransicion && _indiceReto == 2 && tenis && tenis.Golpeadas >= objetivoTenisGolpes)
            AvanzarOSuperarHistoria($"¡{objetivoTenisGolpes} pelotas golpeadas!");
    }

    void AlCompletarRondaBolera(bool logrado, int derribados, bool esStrike)
    {
        if (!_activo || _enTransicion || _indiceReto != 3) return;
        if (logrado)
        {
            string tipo = esStrike ? "¡STRIKE!" : "¡SPARE!";
            AvanzarOSuperarHistoria($"{tipo} Todos los bolos derribados");
        }
        else
        {
            _intentosReto++;
            _mensajeTransicion = $"Solo {derribados}/10 bolos · Nuevo frame...";
            OnHistoriaCambiada?.Invoke();
        }
    }

    void AlCambiarBoxeo()
    {
        if (!_activo) return;
        OnHistoriaCambiada?.Invoke();
        if (!_enTransicion && _indiceReto == 4 && boxeo && boxeo.Golpes >= objetivoBoxeoGolpes)
            AvanzarOSuperarHistoria($"¡{objetivoBoxeoGolpes} golpes al saco!");
    }

    void AlCambiarPvp()
    {
        if (!_activo) return;
        OnHistoriaCambiada?.Invoke();
        if (!_enTransicion && _indiceReto == 5 && pvp && pvp.Eliminados >= objetivoPvpEliminados)
            AvanzarOSuperarHistoria($"¡{objetivoPvpEliminados} enemigos derrotados!");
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
        if (!_activo || _enPausa || _enTransicion) return;
        var kb = Keyboard.current;
        if (kb != null && kb.kKey.wasPressedThisFrame)
            AvanzarOSuperarHistoria($"Reto {_indiceReto} completado (Editor)");
    }
#endif
}
