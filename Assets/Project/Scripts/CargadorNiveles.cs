using UnityEngine;

public class CargadorNiveles : MonoBehaviour
{
    public PlaySpace espacio;
    public Partida partida;
    public TenisManager tenis;
    public BoleraManager bolera;
    public TiroBolosManager tiroBolos;
    public BoxeoManager boxeo;
    public PvpManager pvp;
    public float distanciaMinima = 2f;

    int _indice = 1;

    void Awake()
    {
        if (!tenis) tenis = FindFirstObjectByType<TenisManager>();
        if (!bolera) bolera = FindFirstObjectByType<BoleraManager>();
        if (!tiroBolos) tiroBolos = FindFirstObjectByType<TiroBolosManager>();
        if (!boxeo) boxeo = FindFirstObjectByType<BoxeoManager>();
        if (!pvp) pvp = FindFirstObjectByType<PvpManager>();
    }

    public void Empezar()
    {
        if (partida && (partida.ModoActual == ModoJuego.Tenis ||
                        partida.ModoActual == ModoJuego.Bolera ||
                        partida.ModoActual == ModoJuego.TiroBolos ||
                        partida.ModoActual == ModoJuego.Boxeo ||
                        partida.ModoActual == ModoJuego.PVP))
        {
            CambiarModo(partida.ModoActual);
            return;
        }

        _indice = 1;
        if (partida) partida.ReiniciarEstadisticas();
        Aplicar(esInicio: true);
    }

    public void Siguiente()
    {
        if (partida && partida.ModoActual == ModoJuego.Tenis)
        {
            if (tenis) tenis.Reiniciar();
            return;
        }

        if (partida && partida.ModoActual == ModoJuego.Bolera)
        {
            if (bolera) bolera.Reiniciar();
            return;
        }

        if (partida && partida.ModoActual == ModoJuego.TiroBolos)
        {
            if (tiroBolos) tiroBolos.Reiniciar();
            return;
        }

        if (partida && partida.ModoActual == ModoJuego.Boxeo)
        {
            if (boxeo) boxeo.Reiniciar();
            return;
        }

        if (partida && partida.ModoActual == ModoJuego.PVP)
        {
            if (pvp) pvp.Reiniciar();
            return;
        }

        if (partida && partida.ModoActual == ModoJuego.Desafio)
        {
            Empezar();
            return;
        }

        _indice++;
        Aplicar(esInicio: false);
    }

    public void CambiarModo(ModoJuego nuevoModo)
    {
        if (!tenis) tenis = FindFirstObjectByType<TenisManager>();
        if (!bolera) bolera = FindFirstObjectByType<BoleraManager>();
        if (!tiroBolos) tiroBolos = FindFirstObjectByType<TiroBolosManager>();
        if (!boxeo) boxeo = FindFirstObjectByType<BoxeoManager>();
        if (!pvp) pvp = FindFirstObjectByType<PvpManager>();

        if (nuevoModo == ModoJuego.Tenis)
        {
            if (bolera) bolera.Desactivar();
            if (tiroBolos) tiroBolos.Desactivar();
            if (boxeo) boxeo.Desactivar();
            if (pvp) pvp.Desactivar();
            if (partida)
            {
                partida.modoActual = ModoJuego.Tenis;
                partida.EstablecerVisibilidadGolf(false);
            }
            if (tenis) tenis.Activar();
            return;
        }

        if (nuevoModo == ModoJuego.Bolera)
        {
            if (tenis) tenis.Desactivar();
            if (tiroBolos) tiroBolos.Desactivar();
            if (boxeo) boxeo.Desactivar();
            if (pvp) pvp.Desactivar();
            if (partida)
            {
                partida.modoActual = ModoJuego.Bolera;
                partida.EstablecerVisibilidadGolf(false);
            }
            if (bolera) bolera.Activar();
            return;
        }

        if (nuevoModo == ModoJuego.TiroBolos)
        {
            if (tenis) tenis.Desactivar();
            if (bolera) bolera.Desactivar();
            if (boxeo) boxeo.Desactivar();
            if (pvp) pvp.Desactivar();
            if (partida)
            {
                partida.modoActual = ModoJuego.TiroBolos;
                partida.EstablecerVisibilidadGolf(false);
            }
            if (tiroBolos) tiroBolos.Activar();
            return;
        }

        if (nuevoModo == ModoJuego.Boxeo)
        {
            if (tenis) tenis.Desactivar();
            if (bolera) bolera.Desactivar();
            if (tiroBolos) tiroBolos.Desactivar();
            if (pvp) pvp.Desactivar();
            if (partida)
            {
                partida.modoActual = ModoJuego.Boxeo;
                partida.EstablecerVisibilidadGolf(false);
            }
            if (boxeo) boxeo.Activar();
            return;
        }

        if (nuevoModo == ModoJuego.PVP)
        {
            if (tenis) tenis.Desactivar();
            if (bolera) bolera.Desactivar();
            if (tiroBolos) tiroBolos.Desactivar();
            if (boxeo) boxeo.Desactivar();
            if (partida)
            {
                partida.modoActual = ModoJuego.PVP;
                partida.EstablecerVisibilidadGolf(false);
            }
            if (pvp) pvp.Activar();
            return;
        }

        if (tenis) tenis.Desactivar();
        if (bolera) bolera.Desactivar();
        if (tiroBolos) tiroBolos.Desactivar();
        if (boxeo) boxeo.Desactivar();
        if (pvp) pvp.Desactivar();
        if (partida)
        {
            partida.EstablecerVisibilidadGolf(true);
            partida.modoActual = nuevoModo;
        }

        _indice = 1;
        if (partida) partida.ReiniciarEstadisticas();
        Aplicar(esInicio: true);
    }

    public void RecolocarHoyo()
    {
        if (partida && partida.ModoActual == ModoJuego.Tenis)
        {
            if (tenis) tenis.RecolocarDelanteJugador();
            return;
        }
        if (partida && partida.ModoActual == ModoJuego.Bolera)
        {
            if (bolera) bolera.RecolocarDelanteJugador();
            return;
        }
        if (partida && partida.ModoActual == ModoJuego.TiroBolos)
        {
            if (tiroBolos) tiroBolos.RecolocarDelanteJugador();
            return;
        }
        if (partida && partida.ModoActual == ModoJuego.Boxeo)
        {
            if (boxeo) boxeo.RecolocarDelanteJugador();
            return;
        }
        if (partida && partida.ModoActual == ModoJuego.PVP)
        {
            if (pvp) pvp.RecolocarDelanteJugador();
            return;
        }
        Aplicar(esInicio: true);
    }

#if UNITY_EDITOR
    void Update()
    {
        if (UnityEngine.InputSystem.Keyboard.current == null) return;

        if (UnityEngine.InputSystem.Keyboard.current.nKey.wasPressedThisFrame)
            Siguiente();
        else if (UnityEngine.InputSystem.Keyboard.current.rKey.wasPressedThisFrame)
            RecolocarHoyo();
        else if (UnityEngine.InputSystem.Keyboard.current.mKey.wasPressedThisFrame && partida)
        {
            ModoJuego siguiente = (ModoJuego)(((int)partida.ModoActual + 1) % 7);
            CambiarModo(siguiente);
        }
    }
#endif

    void Aplicar(bool esInicio)
    {
        if (!espacio || !espacio.cabeza || !partida) return;

        bool seMovio = espacio.JugadorSeHaMovido;
        bool usarReferenciaJugador = esInicio || seMovio || !espacio.TieneHoyo;

        Pose anterior = espacio.TieneHoyo
            ? espacio.PoseHoyo
            : new Pose(transform.position, transform.rotation);
        Vector3 referencia = usarReferenciaJugador ? espacio.cabeza.position : anterior.position;
        Pose hoyo = anterior;

        if (espacio.GetHolePose(distanciaMinima, out Pose nuevo, referencia, priorizarFrente: usarReferenciaJugador))
            hoyo = nuevo;

        if (usarReferenciaJugador)
            espacio.ColocarPaloCerca(soloSiLejos: true);

        if (espacio.GetSpawnPose(out Pose salida, hoyo.position))
            partida.Colocar(salida.position, hoyo, _indice);
    }
}