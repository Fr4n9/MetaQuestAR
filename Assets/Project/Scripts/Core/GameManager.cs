using System;
using UnityEngine;

public enum TipoExperiencia
{
    JuegoLibre,
    ModoHistoria
}

public class GameManager : MonoBehaviour
{
    [Header("Referencias")]
    public PlaySpace espacio;
    public Partida partida;
    public CargadorNiveles cargador;
    public TenisManager tenis;
    public BoleraManager bolera;
    public BoxeoManager boxeo;
    public PvpManager pvp;
    public ControladorGuantesCombate guantesCombate;
    public ModoHistoriaManager historia;

    public TipoExperiencia ExperienciaActual { get; private set; } = TipoExperiencia.JuegoLibre;
    public ModoJuego ModoLibreActual { get; private set; } = ModoJuego.Infinito;
    public bool EnPausa { get; private set; }

    public ModoJuego DeporteActivo =>
        ExperienciaActual == TipoExperiencia.ModoHistoria && historia
            ? historia.DeporteActual
            : ModoLibreActual;

    public event Action OnEstadoJuegoCambiado;

    void Awake()
    {
        ResolverReferencias();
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
        if (!bolera) bolera = GetComponent<BoleraManager>();
        if (!bolera) bolera = FindFirstObjectByType<BoleraManager>();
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

        if (bolera)
            bolera.ModoHistoriaActivo = ExperienciaActual == TipoExperiencia.ModoHistoria;

        if (modo != ModoJuego.Tenis && tenis) tenis.Desactivar();
        if (modo != ModoJuego.Bolera && bolera) bolera.Desactivar();
        if (modo != ModoJuego.Boxeo && boxeo) boxeo.Desactivar();
        if (modo != ModoJuego.PVP && pvp) pvp.Desactivar();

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
                if (tenis) tenis.Activar();
                break;
            case ModoJuego.Bolera:
                if (bolera) bolera.Activar();
                break;
            case ModoJuego.Boxeo:
                if (boxeo) boxeo.Activar();
                break;
            case ModoJuego.PVP:
                if (pvp) pvp.Activar();
                break;
        }
    }

    public void DesactivarTodosLosDeportes()
    {
        if (tenis) tenis.Desactivar();
        if (bolera) bolera.Desactivar();
        if (boxeo) boxeo.Desactivar();
        if (pvp) pvp.Desactivar();
        if (partida) partida.EstablecerVisibilidadGolf(false);
    }

    public void EstablecerPausa(bool pausado)
    {
        EnPausa = pausado;
        if (partida) partida.EstablecerPausa(pausado);
        if (tenis) tenis.EstablecerPausa(pausado);
        if (bolera) bolera.EstablecerPausa(pausado);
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
                if (tenis) tenis.RecolocarDelanteJugador();
                break;
            case ModoJuego.Bolera:
                if (bolera) bolera.RecolocarDelanteJugador();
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
}
