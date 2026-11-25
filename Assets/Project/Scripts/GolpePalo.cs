using UnityEngine;

public class GolpePalo : MonoBehaviour
{
    public Partida partida;
    public float velocidadMinima = 0.4f;
    public float velocidadMaxima = 3f;
    public float enfriamiento = 0.2f;

    Vector3 _anterior;
    float _proxima;

    void Start()
    {
        _anterior = transform.position;
    }

    void Update()
    {
        _anterior = transform.position;
    }

    void OnTriggerEnter(Collider otro)
    {
        if (!otro.CompareTag("Ball")) return;
        if (Time.time < _proxima) return;

        var cuerpo = otro.attachedRigidbody;
        if (!cuerpo) return;

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 velocidad = (transform.position - _anterior) / dt;
        if (velocidad.magnitude < velocidadMinima) return;

        velocidad = Vector3.ClampMagnitude(velocidad, velocidadMaxima);
        cuerpo.AddForce(velocidad, ForceMode.VelocityChange);
        _proxima = Time.time + enfriamiento;
        if (partida) partida.SumarGolpe();
    }
}