using UnityEngine;

/// <summary>
/// Detecta el contacto entre la cabeza del palo de golf y la bola, aplicando el impulso
/// escalado según la velocidad del swing y la configuración del palo activo.
/// </summary>
public class GolpePalo : MonoBehaviour
{
    public Partida partida;
    public float velocidadMinima = 0.4f;
    public float velocidadMaxima = 3f;
    public float multiplicadorFuerza = 1f;
    public float enfriamiento = 0.2f;

    public void ConfigurarFuerza(float nuevoMultiplicador, float nuevaVelocidadMaxima, float nuevaVelocidadMinima = -1f)
    {
        multiplicadorFuerza = Mathf.Max(0.1f, nuevoMultiplicador);
        velocidadMaxima = Mathf.Max(0.1f, nuevaVelocidadMaxima);
        if (nuevaVelocidadMinima > 0f)
            velocidadMinima = nuevaVelocidadMinima;
    }

    [HideInInspector] public bool controladoExternamente;

    Vector3 _anterior;
    Vector3 _velocidad;
    float _proxima;

    void OnEnable()
    {
        ReiniciarVelocidad();
    }

    public void ReiniciarVelocidad()
    {
        _anterior = transform.position;
        _velocidad = Vector3.zero;
    }

    public void ActualizarVelocidadManual()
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

    void LateUpdate()
    {
        if (controladoExternamente) return;
        ActualizarVelocidadManual();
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

        velocidad = Vector3.ClampMagnitude(velocidad * multiplicadorFuerza, velocidadMaxima);
        cuerpo.AddForce(velocidad, ForceMode.VelocityChange);
        _proxima = Time.time + enfriamiento;
        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirGolpeGolf(transform.position, velocidad.magnitude / Mathf.Max(0.1f, velocidadMaxima));
        if (partida) partida.SumarGolpe();
    }
}