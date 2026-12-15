using UnityEngine;

/// <summary>
/// Reproduce el sonido de rebote físico para la bola de Golf o la pelota de Tenis
/// respetando velocidad mínima de impacto y enfriamiento.
/// </summary>
public class SonidoReboteBola : MonoBehaviour
{
    public bool esTenis;
    public float velocidadMinima = 0.75f;
    public float enfriamiento = 0.09f;

    float _proximoSonido;
    float _ignorarHasta;

    void OnEnable()
    {
        SilenciarBrevemente();
    }

    public void SilenciarBrevemente(float segundos = 0.2f)
    {
        _ignorarHasta = Time.time + segundos;
    }

    void OnCollisionEnter(Collision colision)
    {
        if (Time.time < _ignorarHasta || Time.time < _proximoSonido) return;

        float impacto = colision.relativeVelocity.magnitude;
        if (impacto < velocidadMinima) return;

        _proximoSonido = Time.time + enfriamiento;
        float intensidad = Mathf.InverseLerp(velocidadMinima, 6f, impacto);
        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirRebote(transform.position, intensidad, esTenis);
    }
}
