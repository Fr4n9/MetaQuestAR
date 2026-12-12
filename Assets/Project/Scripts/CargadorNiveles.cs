using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Secuencia los niveles de minigolf, calcula la posición del hoyo y la salida,
/// e instancia los obstáculos disponibles dentro del espacio libre de la sala.
/// </summary>
public class CargadorNiveles : MonoBehaviour
{
    private const float CursorInicialCamino = 0.4f;
    private const float DesplazamientoLateral = 0.6f;
    private const float MargenTrasPiezaEnCamino = 0.2f;
    private const float RotacionDeTraves = 90f;

    [Header("Referencias")]
    public PlaySpace espacio;
    public Partida partida;

    [Header("Niveles")]
    public NivelMinigolf[] niveles;

    private int _indice;
    private readonly List<GameObject> _puestas = new();

#if UNITY_EDITOR
    private void Update()
    {
        if (UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.nKey.wasPressedThisFrame)
        {
            Siguiente();
        }
    }
#endif

    /// <summary>Inicia la secuencia desde el primer nivel.</summary>
    public void Empezar()
    {
        if (niveles == null || niveles.Length == 0)
            return;

        _indice = 0;
        Aplicar(esInicio: true);
    }

    /// <summary>Avanza al siguiente nivel de forma cíclica.</summary>
    public void Siguiente()
    {
        if (niveles == null || niveles.Length == 0)
            return;

        _indice = (_indice + 1) % niveles.Length;
        Aplicar(esInicio: false);
    }

    private void Aplicar(bool esInicio)
    {
        LimpiarPiezas();

        NivelMinigolf nivel = niveles[_indice];
        Pose hoyo = ResolverPoseHoyo(nivel, esInicio);

        bool haySalida = espacio.GetSpawnPose(out Pose salida, hoyo.position);
        Vector3 origen = haySalida ? salida.position : espacio.cabeza.position;
        espacio.ConstruirCamino(origen, hoyo.position);

        List<Pose> posesColocadas = ColocarPiezasNivel(nivel);
        espacio.MostrarSlots(posesColocadas);

        if (haySalida)
            partida.Colocar(salida.position, hoyo, nivel.numero);
    }

    private void LimpiarPiezas()
    {
        foreach (GameObject pieza in _puestas)
        {
            if (pieza)
                Destroy(pieza);
        }

        _puestas.Clear();
    }

    private Pose ResolverPoseHoyo(NivelMinigolf nivel, bool esInicio)
    {
        Pose anterior = espacio.TieneHoyo
            ? espacio.PoseHoyo
            : new Pose(transform.position, transform.rotation);

        bool usarHoyoAnterior = (!esInicio || nivel.recolocarHoyo) && espacio.TieneHoyo;
        Vector3 referencia = usarHoyoAnterior ? anterior.position : espacio.cabeza.position;

        if (espacio.GetHolePose(nivel.distanciaMinima, out Pose nuevo, referencia, priorizarFrente: esInicio))
            return nuevo;

        return anterior;
    }

    private List<Pose> ColocarPiezasNivel(NivelMinigolf nivel)
    {
        var ocupados = new List<Bounds>();
        var paraGizmos = new List<Pose>();
        if (nivel.piezas == null)
            return paraGizmos;

        float cursor = CursorInicialCamino;

        foreach (PiezaNivel pieza in nivel.piezas)
        {
            if (!IntentarBuscarSlot(pieza, ocupados, cursor, out Pose pose, out GameObject prefab, out Vector3 cajaPieza))
                continue;

            Quaternion giro = pose.rotation;
            if (pieza.colocacion == Colocacion.DeTraves)
                giro *= Quaternion.Euler(0f, RotacionDeTraves, 0f);

            _puestas.Add(Instantiate(prefab, pose.position, giro));
            ocupados.Add(new Bounds(pose.position + Vector3.up * (cajaPieza.y * 0.5f), cajaPieza));
            paraGizmos.Add(pose);

            if (pieza.sitio == Sitio.EnElCamino)
                cursor += Mathf.Max(cajaPieza.x, cajaPieza.z) + MargenTrasPiezaEnCamino;
        }

        return paraGizmos;
    }

    private bool IntentarBuscarSlot(
        PiezaNivel pieza,
        List<Bounds> ocupados,
        float cursor,
        out Pose pose,
        out GameObject prefab,
        out Vector3 cajaPieza)
    {
        float lado = ObtenerDesplazamientoLateral(pieza.sitio);
        Vector3 huella = CalcularHuella(pieza.tamano, pieza.colocacion);
        List<Pose> sitios = espacio.GetSlots(1, huella, ocupados, cursor, lado);

        prefab = pieza.prefab;
        cajaPieza = huella;

        if (sitios.Count == 0 && pieza.recambio)
        {
            huella = CalcularHuella(pieza.tamanoRecambio, pieza.colocacion);
            sitios = espacio.GetSlots(1, huella, ocupados, cursor, lado);
            prefab = pieza.recambio;
            cajaPieza = huella;
        }

        if (sitios.Count == 0 || !prefab)
        {
            pose = default;
            return false;
        }

        pose = sitios[0];
        return true;
    }

    private static float ObtenerDesplazamientoLateral(Sitio sitio) => sitio switch
    {
        Sitio.Izquierda => -DesplazamientoLateral,
        Sitio.Derecha => DesplazamientoLateral,
        _ => 0f
    };

    private static Vector3 CalcularHuella(Vector3 tamano, Colocacion colocacion)
    {
        if (colocacion == Colocacion.DeTraves)
            return new Vector3(tamano.z, tamano.y, tamano.x);

        return tamano;
    }
}
