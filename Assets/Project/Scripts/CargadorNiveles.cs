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
        Aplicar();
    }

    public void Siguiente()
    {
        if (niveles == null || niveles.Length == 0) return;
        _indice = (_indice + 1) % niveles.Length;
        Aplicar();
    }

#if UNITY_EDITOR
    void Update()
    {
        if (UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.nKey.wasPressedThisFrame)
            Siguiente();
    }
#endif

    void Aplicar()
    {
        foreach (var pieza in _puestas)
            if (pieza) Destroy(pieza);
        _puestas.Clear();

        var nivel = niveles[_indice];
        Pose anterior = espacio.TieneHoyo
        ? espacio.PoseHoyo
        : new Pose(transform.position, transform.rotation);
        Pose hoyo = anterior;
        if (nivel.recolocarHoyo &&
            espacio.GetHolePose(nivel.distanciaMinima, out Pose nuevo, anterior.position))
            hoyo = nuevo;

        if (nivel.piezas != null)
        {
            foreach (var pieza in nivel.piezas)
            {
                var sitios = espacio.GetSlots(1, pieza.tamano);
                var prefab = pieza.prefab;

                if (sitios.Count == 0 && pieza.recambio)
                {
                    sitios = espacio.GetSlots(1, new Vector3(1f, 0.3f, 1f));
                    prefab = pieza.recambio;
                }

                if (sitios.Count == 0 || !prefab) continue;

                _puestas.Add(Instantiate(prefab, sitios[0].position, sitios[0].rotation));
            }
        }

        if (espacio.GetSpawnPose(out Pose salida))
            partida.Colocar(salida.position, hoyo, nivel.numero);
    }
}