using UnityEngine;
using UnityEngine.InputSystem;


//SCRIPT DE PRUEBA PARA CUANDO NO TENEMOS GAFAS 
public class GolpeTeclado : MonoBehaviour
{
    public Rigidbody bola;
    public Transform cabeza;
    public Partida partida;
    public float velocidad = 2f;
    public float velocidadMaxima = 3f;

    void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.spaceKey.wasPressedThisFrame) return;
        if (partida && !partida.PuedeGolpear) return;
        if (!bola || !cabeza) return;

        Vector3 direccion = cabeza.forward;
        direccion.y = 0f;
        if (direccion.sqrMagnitude < 0.001f) direccion = Vector3.forward;

        Vector3 golpe = Vector3.ClampMagnitude(direccion.normalized * velocidad, velocidadMaxima);
        bola.linearVelocity = Vector3.zero;
        bola.AddForce(golpe, ForceMode.VelocityChange);
        if (partida) partida.SumarGolpe();
    }
}