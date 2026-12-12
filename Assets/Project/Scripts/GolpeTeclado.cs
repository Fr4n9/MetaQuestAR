using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Utilidad de pruebas con teclado para golpear la bola sin usar las gafas VR.
/// </summary>
public class GolpeTeclado : MonoBehaviour
{
    private const float UmbralDireccionCuadrado = 0.001f;

    [Header("Referencias")]
    public Rigidbody bola;
    public Transform cabeza;
    public Partida partida;

    [Header("Parámetros del golpe")]
    public float velocidad = 2f;
    public float velocidadMaxima = 3f;

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.spaceKey.wasPressedThisFrame)
            return;
        if (!bola || !cabeza)
            return;

        Vector3 direccion = cabeza.forward;
        direccion.y = 0f;
        if (direccion.sqrMagnitude < UmbralDireccionCuadrado)
            direccion = Vector3.forward;

        Vector3 golpe = Vector3.ClampMagnitude(direccion.normalized * velocidad, velocidadMaxima);
        bola.linearVelocity = Vector3.zero;
        bola.AddForce(golpe, ForceMode.VelocityChange);

        if (partida)
            partida.SumarGolpe();
    }
}
