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

    public void RecolocarHoyo()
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