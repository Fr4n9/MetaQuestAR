using System;
using UnityEngine;

public class BoloBolera : MonoBehaviour
{
    public const float AlturaBolo = 0.28f;

    public float anguloCaida = 38f;
    public float alturaMinimaRelativa = -0.14f;
    public float graciaInicial = 0.35f;

    Rigidbody _rb;
    float _alturaSuelo;
    float _ignorarHasta;
    float _proximoSonido;
    bool _derribado;

    public bool Derribado => _derribado;
    public Rigidbody Cuerpo => _rb;

    public event Action<BoloBolera> OnDerribado;

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        if (!_rb || GetComponentInChildren<MeshRenderer>(true) == null)
        {
            Debug.LogWarning("[BoloBolera] Faltan componentes del prefab BoloBolera. Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
        }
    }

    public void ColocarEnPie(Vector3 posicionSuelo, Quaternion rotacion, float alturaSuelo)
    {
        _derribado = false;
        _alturaSuelo = alturaSuelo;
        _ignorarHasta = Time.time + graciaInicial;

        gameObject.SetActive(true);
        transform.SetPositionAndRotation(posicionSuelo, rotacion);

        if (_rb)
        {
            _rb.isKinematic = false;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _rb.Sleep();
        }
    }

    public void OcultarSiDerribado()
    {
        if (_derribado)
            gameObject.SetActive(false);
    }

    void Update()
    {
        if (_derribado || Time.time < _ignorarHasta) return;

        float inclinacion = Vector3.Angle(transform.up, Vector3.up);
        bool fuera = transform.position.y < _alturaSuelo + alturaMinimaRelativa;
        if (inclinacion >= anguloCaida || fuera)
        {
            _derribado = true;
            OnDerribado?.Invoke(this);
        }
    }

    void OnCollisionEnter(Collision colision)
    {
        if (Time.time < _ignorarHasta || Time.time < _proximoSonido) return;
        float impacto = colision.relativeVelocity.magnitude;
        if (impacto < 0.75f) return;

        // Solo sonar ante bola o choques fuertes entre bolos (no el reposo inicial sobre el pasillo)
        bool esBolaOBolo = colision.gameObject.GetComponent<BolaBolera>() != null ||
                           colision.gameObject.GetComponent<BoloBolera>() != null;
        if (!esBolaOBolo && impacto < 1.8f) return;

        _proximoSonido = Time.time + 0.08f;
        if (AudioJuego.Instancia)
        {
            float intensidad = Mathf.InverseLerp(0.75f, 6.0f, impacto);
            AudioJuego.Instancia.ReproducirImpactoBolos(transform.position, intensidad);
        }
    }
}
