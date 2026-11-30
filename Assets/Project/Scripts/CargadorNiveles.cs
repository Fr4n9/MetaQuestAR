using UnityEngine;

public class CargadorNiveles : MonoBehaviour
{
    public PlaySpace espacio;
    public Partida partida;
    public float distanciaMinima = 2f;

    int _indice = 1;

    public void Empezar()
    {
        _indice = 1;
        Aplicar(esInicio: true);
    }

    public void Siguiente()
    {
        _indice++;
        Aplicar(esInicio: false);
    }

#if UNITY_EDITOR
    void Update()
    {
        if (UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.nKey.wasPressedThisFrame)
            Siguiente();
    }
#endif

    void Aplicar(bool esInicio)
    {
        if (!espacio || !espacio.cabeza || !partida) return;

        Pose anterior = espacio.TieneHoyo
            ? espacio.PoseHoyo
            : new Pose(transform.position, transform.rotation);
        bool usarHoyoAnterior = !esInicio && espacio.TieneHoyo;
        Vector3 referencia = usarHoyoAnterior ? anterior.position : espacio.cabeza.position;
        Pose hoyo = anterior;

        if (espacio.GetHolePose(distanciaMinima, out Pose nuevo, referencia, priorizarFrente: esInicio))
            hoyo = nuevo;

        if (espacio.GetSpawnPose(out Pose salida, hoyo.position))
            partida.Colocar(salida.position, hoyo, _indice);
    }
}