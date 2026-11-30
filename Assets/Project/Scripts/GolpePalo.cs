using UnityEngine;

public class GolpePalo : MonoBehaviour
{
    public Partida partida;
    public float velocidadMinima = 0.4f;
    public float velocidadMaxima = 3f;
    public float enfriamiento = 0.2f;

    Vector3 _anterior;
    Vector3 _velocidad;
    float _proxima;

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

        if (instantanea.magnitude > 20f)
        {
            _velocidad = Vector3.zero;
            return;
        }

        _velocidad = Vector3.Lerp(_velocidad, instantanea, 0.6f);
    }

    void OnTriggerEnter(Collider otro)
    {
        if (!otro.CompareTag("Ball")) return;
        if (partida && !partida.PuedeGolpear) return;
        if (Time.time < _proxima) return;

        var cuerpo = otro.attachedRigidbody;
        if (!cuerpo) return;

        Vector3 velocidad = _velocidad;
        if (velocidad.magnitude < velocidadMinima) return;

        velocidad = Vector3.ClampMagnitude(velocidad, velocidadMaxima);
        cuerpo.AddForce(velocidad, ForceMode.VelocityChange);
        _proxima = Time.time + enfriamiento;
        if (partida) partida.SumarGolpe();
    }
}