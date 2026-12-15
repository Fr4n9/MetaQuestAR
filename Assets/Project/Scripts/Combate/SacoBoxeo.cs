using System;
using Oculus.Interaction.Input;
using UnityEngine;

/// <summary>
/// Saco pesado de boxeo con simulación física de péndulo, clasificación de golpe
/// (Jab, Directo, Gancho, Uppercut) y ajuste automático a la altura del techo MRUK.
/// </summary>
public class SacoBoxeo : MonoBehaviour, IGolpeableBoxeo
{
    [Header("Dimensiones")]
    public float radioSaco = 0.165f;
    public float alturaSaco = 0.86f;
    public float largoCadena = 0.34f;

    [Header("Física de péndulo")]
    public float sensibilidadGolpe = 1.15f;
    public float anguloMaximo = 58f;
    public float rigidezRestauracion = 16f;
    public float amortiguacion = 2.6f;

    [Header("Referencias Prefab")]
    public Transform soporteRaiz;
    public Transform pivoteCadena;
    public Transform cuerpoSaco;
    public Transform posteVertical;
    public Transform brazoSuperior;
    public Transform cadenaVisual;

    Transform _pivoteCadena;
    Transform _cuerpoSaco;

    Vector2 _angulo;      // x = pitch (alrededor de X), y = roll (alrededor de Z) en radianes
    Vector2 _velAngular;
    float _giroY;
    float _velGiroY;
    float _compresion;
    float _alturaCentroObjetivo = 1.25f;
    float _alturaTechoMax = 2.2f;
    bool _enPausa;

    public Vector3 CentroSacoMundo => _cuerpoSaco ? _cuerpoSaco.position : transform.position;
    public float RadioSaco => radioSaco;

    public event Action<float, string, Handedness> OnSacoGolpeado;

    void Awake()
    {
        _pivoteCadena = pivoteCadena ? pivoteCadena : transform.Find("SoporteYSaco/PivoteCadena");
        _cuerpoSaco = cuerpoSaco ? cuerpoSaco : _pivoteCadena?.Find("CuerpoSaco");

        if (!soporteRaiz || !_pivoteCadena || !_cuerpoSaco)
        {
            Debug.LogWarning("[SacoBoxeo] Faltan referencias del prefab SacoBoxeo. Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
        }

        ReiniciarMovimiento();
    }

    public void EstablecerPausa(bool pausado)
    {
        _enPausa = pausado;
    }

    public void ConfigurarAltura(float alturaCentroSuelo, float alturaTechoSobreSuelo)
    {
        _alturaCentroObjetivo = Mathf.Clamp(alturaCentroSuelo, 0.90f, 1.48f);
        _alturaTechoMax = Mathf.Clamp(alturaTechoSobreSuelo, 1.65f, 2.5f);

        float altoPivoteDeseado = _alturaCentroObjetivo + alturaSaco * 0.5f + largoCadena;
        float altoEstructura = Mathf.Min(_alturaTechoMax - 0.05f, Mathf.Max(1.65f, altoPivoteDeseado));
        float cadenaReal = Mathf.Clamp(altoEstructura - (_alturaCentroObjetivo + alturaSaco * 0.5f), 0.16f, 0.48f);

        if (posteVertical)
        {
            posteVertical.localPosition = new Vector3(0f, altoEstructura * 0.5f, -0.56f);
            Vector3 s = posteVertical.localScale;
            posteVertical.localScale = new Vector3(s.x, altoEstructura * 0.5f, s.z);
        }
        if (brazoSuperior)
            brazoSuperior.localPosition = new Vector3(0f, altoEstructura, -0.28f);
        if (_pivoteCadena)
            _pivoteCadena.localPosition = new Vector3(0f, altoEstructura - 0.03f, 0f);
        if (cadenaVisual)
        {
            cadenaVisual.localPosition = new Vector3(0f, -cadenaReal * 0.5f, 0f);
            Vector3 s = cadenaVisual.localScale;
            cadenaVisual.localScale = new Vector3(s.x, cadenaReal * 0.5f, s.z);
        }
        if (_cuerpoSaco)
            _cuerpoSaco.localPosition = new Vector3(0f, -(cadenaReal + alturaSaco * 0.5f), 0f);

        ReiniciarMovimiento();
    }

    public void ReiniciarMovimiento()
    {
        _angulo = Vector2.zero;
        _velAngular = Vector2.zero;
        _giroY = 0f;
        _velGiroY = 0f;
        _compresion = 0f;
        AplicarTransformPendulo();
    }

    public void RecibirGolpe(Vector3 puntoMundo, Vector3 velocidadPuno, Handedness lado)
    {
        if (_enPausa || !_pivoteCadena || !_cuerpoSaco) return;

        Vector3 velLocal = transform.InverseTransformDirection(velocidadPuno);
        float rapidez = velLocal.magnitude;
        if (rapidez < 0.4f) return;

        Vector3 puntoLocalCentro = _cuerpoSaco.InverseTransformPoint(puntoMundo);
        float distanciaPivote = Mathf.Max(0.45f, largoCadena + alturaSaco * 0.5f);
        float factorAltura = Mathf.Clamp(1.0f - (puntoLocalCentro.y / (alturaSaco * 0.5f)) * 0.30f, 0.65f, 1.35f);

        // En el sistema izquierdo de Unity:
        // rotar +X mueve (0, -1, 0) hacia -Z; rotar +Z mueve (0, -1, 0) hacia +X
        float impulsoPitch = (-velLocal.z * sensibilidadGolpe * factorAltura) / distanciaPivote;
        float impulsoRoll = (velLocal.x * sensibilidadGolpe * factorAltura) / distanciaPivote;

        _velAngular.x += impulsoPitch;
        _velAngular.y += impulsoRoll;
        _velAngular = Vector2.ClampMagnitude(_velAngular, 9.5f);

        // Golpes laterales/ganchos añaden torsión sobre el eje del saco
        float torqueTwist = (puntoLocalCentro.x * velLocal.z - puntoLocalCentro.z * velLocal.x) * 4.5f;
        _velGiroY = Mathf.Clamp(_velGiroY + torqueTwist, -12f, 12f);

        _compresion = Mathf.Clamp01(_compresion + Mathf.Clamp01(rapidez / 6.5f) * 0.85f);

        float intensidad = Mathf.Clamp01((rapidez - 0.6f) / 6.0f);
        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirGolpeSaco(puntoMundo, intensidad);

        string tipo = ClasificarGolpe(velLocal, rapidez, lado);
        OnSacoGolpeado?.Invoke(rapidez, tipo, lado);
    }

    static string ClasificarGolpe(Vector3 velLocal, float rapidez, Handedness lado)
    {
        string mano = lado == Handedness.Left ? "Izquierda" : "Derecha";
        if (velLocal.y > Mathf.Abs(velLocal.z) * 0.9f && velLocal.y > 1.2f)
            return $"Uppercut ({mano})";
        if (Mathf.Abs(velLocal.x) > Mathf.Abs(velLocal.z) * 0.85f)
            return $"Gancho ({mano})";
        return rapidez >= 4.2f ? $"Directo fuerte ({mano})" : $"Jab ({mano})";
    }

    void Update()
    {
        if (_enPausa) return;

        float dt = Mathf.Min(Time.deltaTime, 0.04f);
        if (dt <= 0f) return;

        // Dinámica de péndulo amortiguado alrededor del pivote superior
        Vector2 aceleracion = -rigidezRestauracion * _angulo - amortiguacion * _velAngular;
        _velAngular += aceleracion * dt;
        _angulo += _velAngular * dt;

        float maxRad = anguloMaximo * Mathf.Deg2Rad;
        float mag = _angulo.magnitude;
        if (mag > maxRad)
        {
            Vector2 normal = _angulo / mag;
            _angulo = normal * maxRad;
            float velSaliente = Vector2.Dot(_velAngular, normal);
            if (velSaliente > 0f)
                _velAngular -= normal * (velSaliente * 1.45f);
        }

        // Torsión elástica sobre el mosquetón superior
        float acelTwist = -14f * _giroY - 3.2f * _velGiroY;
        _velGiroY += acelTwist * dt;
        _giroY = Mathf.Clamp(_giroY + _velGiroY * dt, -0.9f, 0.9f);

        _compresion = Mathf.MoveTowards(_compresion, 0f, dt * 5.5f);

        AplicarTransformPendulo();
    }

    void AplicarTransformPendulo()
    {
        if (!_pivoteCadena || !_cuerpoSaco) return;

        _pivoteCadena.localRotation = Quaternion.Euler(
            _angulo.x * Mathf.Rad2Deg,
            _giroY * Mathf.Rad2Deg,
            _angulo.y * Mathf.Rad2Deg);

        float squashXZ = 1f + _compresion * 0.06f;
        float squashY = 1f - _compresion * 0.04f;
        _cuerpoSaco.localScale = new Vector3(squashXZ, squashY, squashXZ);
    }
}
