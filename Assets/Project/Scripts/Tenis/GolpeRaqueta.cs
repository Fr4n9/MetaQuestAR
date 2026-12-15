using System;
using Oculus.Interaction.Input;
using UnityEngine;

/// <summary>
/// Calcula la velocidad del swing de la raqueta de Tenis y aplica el golpe o bloqueo
/// a las pelotas entrantes con respuesta háptica y de audio.
/// </summary>
public class GolpeRaqueta : MonoBehaviour
{
    public float velocidadMinimaSwing = 0.45f;
    public float multiplicadorGolpe = 1.65f;
    public float velocidadMaximaSalida = 9.5f;
    public float elevacionMinima = 1.35f;
    public float reboteBloqueo = 0.65f;

    Handedness _ladoActivo = Handedness.Right;
    Vector3 _anterior;
    Vector3 _velocidad;

    public event Action<float> OnPelotaGolpeada;

    public void EstablecerLado(Handedness lado)
    {
        _ladoActivo = lado;
    }

    void OnEnable()
    {
        _anterior = transform.position;
        _velocidad = Vector3.zero;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0.0001f) return;

        Vector3 instantanea = (transform.position - _anterior) / dt;
        _anterior = transform.position;

        if (instantanea.magnitude > 25f)
        {
            _velocidad = Vector3.zero;
            return;
        }

        _velocidad = Vector3.Lerp(_velocidad, instantanea, 0.65f);
    }

    void OnTriggerEnter(Collider otro)
    {
        var pelota = otro.GetComponentInParent<PelotaTenis>();
        if (!pelota || !pelota.PuedeSerGolpeada()) return;

        var rb = pelota.Cuerpo;
        if (!rb) return;

        Vector3 velSwing = _velocidad;
        float rapidezSwing = velSwing.magnitude;
        Vector3 velSalida;

        if (rapidezSwing >= velocidadMinimaSwing)
        {
            velSalida = velSwing * multiplicadorGolpe;
            if (velSalida.y < elevacionMinima)
                velSalida.y = Mathf.Lerp(velSalida.y, elevacionMinima, 0.7f);
            velSalida = Vector3.ClampMagnitude(velSalida, velocidadMaximaSalida);
        }
        else
        {
            Vector3 normal = Vector3.Dot(-rb.linearVelocity, transform.forward) >= 0f
                ? transform.forward
                : -transform.forward;
            velSalida = Vector3.Reflect(rb.linearVelocity, normal) * reboteBloqueo;
            velSalida.y = Mathf.Max(velSalida.y, 1.2f);
        }

        rb.linearVelocity = velSalida;
        rb.angularVelocity = Vector3.Cross(transform.up, velSalida) * 0.4f;
        pelota.MarcarGolpeada();

        OVRInput.Controller ctrl = _ladoActivo == Handedness.Left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
        OVRInput.SetControllerVibration(0.25f, 0.45f, ctrl);

        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirGolpeRaqueta(transform.position, velSalida.magnitude / Mathf.Max(0.1f, velocidadMaximaSalida));

        OnPelotaGolpeada?.Invoke(velSalida.magnitude);
    }
}
