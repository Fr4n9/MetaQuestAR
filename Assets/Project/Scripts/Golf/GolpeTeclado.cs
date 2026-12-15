using UnityEngine;
using UnityEngine.InputSystem;


/// <summary>
/// Utilidad de pruebas en Unity Editor que permite golpear la bola de Golf con la tecla Espacio
/// cuando no se dispone de visor Meta Quest conectado.
/// </summary>
public class GolpeTeclado : MonoBehaviour
{
    public Rigidbody bola;
    public Transform cabeza;
    public Partida partida;
    public SelectorPalo selectorPalo;
    public float velocidad = 2f;
    public float velocidadMaxima = 3f;

    void Awake()
    {
#if UNITY_EDITOR
        if (!selectorPalo) selectorPalo = FindFirstObjectByType<SelectorPalo>();
#endif
    }

    void Update()
    {
#if UNITY_EDITOR
        if (Keyboard.current == null || !Keyboard.current.spaceKey.wasPressedThisFrame) return;
        if (partida && !partida.PuedeGolpear) return;
        if (!bola || !cabeza) return;

        Vector3 direccion = cabeza.forward;
        direccion.y = 0f;
        if (direccion.sqrMagnitude < 0.001f) direccion = Vector3.forward;

        float mult = 1f;
        float maxVel = velocidadMaxima;
        if (selectorPalo && selectorPalo.PaloActual != null)
        {
            mult = selectorPalo.PaloActual.multiplicadorFuerza;
            maxVel = selectorPalo.PaloActual.velocidadMaxima;
        }

        Vector3 golpe = Vector3.ClampMagnitude(direccion.normalized * (velocidad * mult), maxVel);
        bola.linearVelocity = Vector3.zero;
        bola.AddForce(golpe, ForceMode.VelocityChange);
        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirGolpeGolf(bola.position, golpe.magnitude / Mathf.Max(0.1f, maxVel));
        if (partida) partida.SumarGolpe();
#endif
    }
}