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
    public BoxeoManager boxeo;
    public PvpManager pvp;
    public ControladorGuantesCombate guantesCombate;
    public ModoHistoriaManager historia;
    public ModificadorMeshMRUK modificadorMesh;
    public PintorMeshMRUK pintorMesh;

    [Header("Tenis")]
    public bool dianasEnJuegoLibre = true;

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
                if (pvp) pvp.Activar();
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
}
