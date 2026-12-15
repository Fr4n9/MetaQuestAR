using UnityEngine;

/// <summary>
/// Gestiona la secuencia infinita de hoyos de Golf y su recolocación dentro del espacio libre
/// de la sala MRUK, además de atajos de depuración en Editor.
/// </summary>
public class CargadorNiveles : MonoBehaviour
{
    public PlaySpace espacio;
    public Partida partida;
    public GameManager gameManager;
    public float distanciaMinima = 2f;

    int _indice = 1;

    void Awake()
    {
        if (!gameManager) gameManager = FindFirstObjectByType<GameManager>();
    }

    public void Empezar()
    {
        if (!gameManager) gameManager = FindFirstObjectByType<GameManager>();

        if (gameManager && gameManager.ExperienciaActual == TipoExperiencia.ModoHistoria)
        {
            gameManager.IniciarModoHistoria();
            return;
        }

        if (partida && partida.ModoActual != ModoJuego.Infinito)
        {
            CambiarModo(partida.ModoActual);
            return;
        }

        IniciarGolf();
    }

    public void IniciarGolf()
    {
        _indice = 1;
        if (partida) partida.ReiniciarEstadisticas();
        Aplicar(esInicio: true);
    }

    public void Siguiente()
    {
        if (partida && partida.ModoActual != ModoJuego.Infinito)
        {
            if (gameManager) gameManager.ReiniciarActividadActual();
            return;
        }

        if (partida && partida.ModoDesafioHistoria)
        {
            IniciarGolf();
            return;
        }

        _indice++;
        Aplicar(esInicio: false);
    }

    public void CambiarModo(ModoJuego nuevoModo)
    {
        if (!gameManager) gameManager = FindFirstObjectByType<GameManager>();
        if (gameManager)
        {
            gameManager.IniciarJuegoLibre(nuevoModo);
            return;
        }

        if (partida)
        {
            partida.EstablecerVisibilidadGolf(nuevoModo == ModoJuego.Infinito);
            partida.modoActual = nuevoModo;
        }
        if (nuevoModo == ModoJuego.Infinito)
            IniciarGolf();
    }

    public void RecolocarHoyo()
    {
        if (!gameManager) gameManager = FindFirstObjectByType<GameManager>();
        if (gameManager)
        {
            gameManager.RecolocarZonaActual();
            return;
        }
        RecolocarGolf();
    }

    public void RecolocarGolf()
    {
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
            if (gameManager && gameManager.ExperienciaActual == TipoExperiencia.ModoHistoria &&
                gameManager.historia && gameManager.historia.Activo)
            {
                gameManager.historia.SaltarRetoActual(instantaneo: true);
            }
            else
            {
                ModoJuego siguiente = (ModoJuego)(((int)partida.ModoActual + 1) % 4);
                CambiarModo(siguiente);
            }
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
