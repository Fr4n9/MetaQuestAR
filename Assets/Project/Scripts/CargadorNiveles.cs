using UnityEngine;

public class CargadorNiveles : MonoBehaviour
{
    public PlaySpace espacio;
    public Partida partida;
    public TenisManager tenis;
    public float distanciaMinima = 2f;

    int _indice = 1;

    void Awake()
    {
        if (!tenis) tenis = FindFirstObjectByType<TenisManager>();
    }

    public void Empezar()
    {
        if (partida && partida.ModoActual == ModoJuego.Tenis)
        {
            CambiarModo(ModoJuego.Tenis);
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

        if (nuevoModo == ModoJuego.Tenis)
        {
            if (partida)
            {
                partida.modoActual = ModoJuego.Tenis;
                partida.EstablecerVisibilidadGolf(false);
            }
            if (tenis) tenis.Activar();
            return;
        }

        if (tenis) tenis.Desactivar();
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
            ModoJuego siguiente = (ModoJuego)(((int)partida.ModoActual + 1) % 3);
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