using TMPro;
using UnityEngine;

public class Partida : MonoBehaviour
{
    public Rigidbody bola;
    public TextMeshPro cartel;

    Vector3 _salida;
    int _golpes;
    int _nivel = 1;
    bool _reset;

    public CargadorNiveles cargador;

    public void Colocar(Vector3 salida, Pose hoyo, int nivel)
    {
        _salida = salida;
        _nivel = nivel;
        _golpes = 0;
        transform.SetPositionAndRotation(hoyo.position + Vector3.up * 0.02f, hoyo.rotation);
        _reset = true;
        Refrescar();
    }


    public void SumarGolpe()
    {
        _golpes++;
        Refrescar();
    }

  
    void OnTriggerEnter(Collider otro)
    {
        if (!otro.CompareTag("Ball")) return;
        if (cargador) cargador.Siguiente();
    }

    void FixedUpdate()
    {
        if (!_reset || !bola) return;
        _reset = false;
        bola.linearVelocity = Vector3.zero;
        bola.angularVelocity = Vector3.zero;
        bola.MovePosition(_salida);
    }

    void Refrescar()
    {
        if (cartel) cartel.text = $"Golpes: {_golpes}\nNivel: {_nivel}";
    }
}