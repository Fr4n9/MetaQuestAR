using System.Collections.Generic;
using UnityEngine;

public class CargadorNiveles : MonoBehaviour
{
    public PlaySpace espacio;
    public Partida partida;
    public NivelMinigolf[] niveles;

    int _indice;
    readonly List<GameObject> _puestas = new();

    public void Empezar()
    {
        _indice = 0;
        Aplicar(esInicio: true);
    }

    public void Siguiente()
    {
        if (niveles == null || niveles.Length == 0) return;
        _indice = (_indice + 1) % niveles.Length;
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

    static Vector3 Huella(Vector3 tamano, Colocacion colocacion)
    {
        if (colocacion == Colocacion.DeTraves)
            return new Vector3(tamano.z, tamano.y, tamano.x);
        return tamano;
    }

    void Aplicar(bool esInicio)
    {
        foreach (var pieza in _puestas)
            if (pieza) Destroy(pieza);
        _puestas.Clear();

        var nivel = niveles[_indice];
        Pose anterior = espacio.TieneHoyo
            ? espacio.PoseHoyo
            : new Pose(transform.position, transform.rotation);
        bool usarHoyoAnterior = (!esInicio || nivel.recolocarHoyo) && espacio.TieneHoyo;
        Vector3 referencia = usarHoyoAnterior ? anterior.position : espacio.cabeza.position;
        Pose hoyo = anterior;

        if (espacio.GetHolePose(nivel.distanciaMinima, out Pose nuevo, referencia, priorizarFrente: esInicio))
            hoyo = nuevo;

        bool haySalida = espacio.GetSpawnPose(out Pose salida, hoyo.position);
        Vector3 origen = haySalida ? salida.position : espacio.cabeza.position;
        espacio.ConstruirCamino(origen, hoyo.position);

        var ocupados = new List<Bounds>();
        var paraGizmos = new List<Pose>();
        float cursor = 0.4f;

        if (nivel.piezas != null)
        {
            foreach (var pieza in nivel.piezas)
            {
                float lado = pieza.sitio == Sitio.Izquierda ? -0.6f : pieza.sitio == Sitio.Derecha ? 0.6f : 0f;
                Vector3 huella = Huella(pieza.tamano, pieza.colocacion);
                var sitios = espacio.GetSlots(1, huella, ocupados, cursor, lado);
                var prefab = pieza.prefab;
                var cajaPieza = huella;

                if (sitios.Count == 0 && pieza.recambio)
                {
                    huella = Huella(pieza.tamanoRecambio, pieza.colocacion);
                    sitios = espacio.GetSlots(1, huella, ocupados, cursor, lado);
                    prefab = pieza.recambio;
                    cajaPieza = huella;
                }

                if (sitios.Count == 0 || !prefab) continue;

                var pose = sitios[0];
                Quaternion giro = pose.rotation;
                if (pieza.colocacion == Colocacion.DeTraves)
                    giro *= Quaternion.Euler(0f, 90f, 0f);

                _puestas.Add(Instantiate(prefab, pose.position, giro));
                ocupados.Add(new Bounds(
                    pose.position + Vector3.up * (cajaPieza.y * 0.5f),
                    cajaPieza));
                paraGizmos.Add(pose);

                if (pieza.sitio == Sitio.EnElCamino)
                    cursor += Mathf.Max(cajaPieza.x, cajaPieza.z) + 0.2f;
            }
        }

        espacio.MostrarSlots(paraGizmos);

        if (haySalida)
            partida.Colocar(salida.position, hoyo, nivel.numero);
    }
}