using UnityEngine;

/// <summary>
/// Detecta el impacto de la cabeza del palo contra la bola y le transfiere la velocidad del swing.
/// </summary>
public class GolpePalo : MonoBehaviour
{
    private const string TagBola = "Ball";
    private const float DeltaTiempoMinimo = 0.0001f;
    private const float VelocidadMaximaValidaTracking = 20f;
    private const float FactorSuavizadoVelocidad = 0.6f;

    [Header("Referencias")]
    public Partida partida;

    [Header("Parámetros del golpe")]
    public float velocidadMinima = 0.4f;
    public float velocidadMaxima = 3f;
    public float enfriamiento = 0.2f;

    private Vector3 _anterior;
    private Vector3 _velocidad;
    private float _proxima;

    private void OnEnable()
    {
        _anterior = transform.position;
        _velocidad = Vector3.zero;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= DeltaTiempoMinimo)
            return;

        Vector3 instantanea = (transform.position - _anterior) / dt;
        _anterior = transform.position;

        // Descarta saltos bruscos de tracking o teletransportes del palo.
        if (instantanea.magnitude > VelocidadMaximaValidaTracking)
        {
            _velocidad = Vector3.zero;
            return;
        }

        _velocidad = Vector3.Lerp(_velocidad, instantanea, FactorSuavizadoVelocidad);
    }

    private void OnTriggerEnter(Collider otro)
    {
        if (!otro.CompareTag(TagBola))
            return;
        if (Time.time < _proxima)
            return;

        Rigidbody cuerpo = otro.attachedRigidbody;
        if (!cuerpo)
            return;

        Vector3 velocidad = _velocidad;
        if (velocidad.magnitude < velocidadMinima)
            return;

        velocidad = Vector3.ClampMagnitude(velocidad, velocidadMaxima);
        cuerpo.AddForce(velocidad, ForceMode.VelocityChange);
        _proxima = Time.time + enfriamiento;

        if (partida)
            partida.SumarGolpe();
    }
}
