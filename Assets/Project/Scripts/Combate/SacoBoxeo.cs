using System;
using Oculus.Interaction.Input;
using UnityEngine;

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

    Transform _soporteRaiz;
    Transform _pivoteCadena;
    Transform _cuerpoSaco;

    Material _matCuero;
    Material _matNegro;
    Material _matMetal;
    bool _usaPrefab;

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
        if (soporteRaiz && pivoteCadena && cuerpoSaco)
        {
            _usaPrefab = true;
            _soporteRaiz = soporteRaiz;
            _pivoteCadena = pivoteCadena;
            _cuerpoSaco = cuerpoSaco;
            ReiniciarMovimiento();
            return;
        }

        ConstruirRecursos();
        ConstruirEstructura();
    }

    void OnDestroy()
    {
        if (_matCuero) Destroy(_matCuero);
        if (_matNegro) Destroy(_matNegro);
        if (_matMetal) Destroy(_matMetal);
    }

    public void EstablecerPausa(bool pausado)
    {
        _enPausa = pausado;
    }

    public void ConfigurarAltura(float alturaCentroSuelo, float alturaTechoSobreSuelo)
    {
        _alturaCentroObjetivo = Mathf.Clamp(alturaCentroSuelo, 0.90f, 1.48f);
        _alturaTechoMax = Mathf.Clamp(alturaTechoSobreSuelo, 1.65f, 2.5f);

        if (_usaPrefab)
        {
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
            return;
        }

        ReconstruirEstructura();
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

    void ConstruirRecursos()
    {
        _matCuero = CrearMaterial(new Color(0.76f, 0.11f, 0.13f, 1f), 0.52f);
        _matNegro = CrearMaterial(new Color(0.11f, 0.12f, 0.15f, 1f), 0.35f);
        _matMetal = CrearMaterial(new Color(0.32f, 0.35f, 0.40f, 1f), 0.72f);
    }

    void ReconstruirEstructura()
    {
        if (_soporteRaiz) Destroy(_soporteRaiz.gameObject);
        ConstruirEstructura();
    }

    void ConstruirEstructura()
    {
        var raiz = new GameObject("SoporteYSaco");
        raiz.transform.SetParent(transform, false);
        _soporteRaiz = raiz.transform;

        float altoPivoteDeseado = _alturaCentroObjetivo + alturaSaco * 0.5f + largoCadena;
        float altoEstructura = Mathf.Min(_alturaTechoMax - 0.05f, Mathf.Max(1.65f, altoPivoteDeseado));
        float cadenaReal = Mathf.Clamp(altoEstructura - (_alturaCentroObjetivo + alturaSaco * 0.5f), 0.16f, 0.48f);

        // El poste va en -Z respecto al saco (lado opuesto al jugador, ya que +Z apunta al jugador)
        float zPoste = -0.56f;

        // Base metálica en T estable sobre el suelo
        CrearParte(_soporteRaiz, PrimitiveType.Cube, "BaseCentral",
            new Vector3(0f, 0.02f, zPoste * 0.65f), Quaternion.identity,
            new Vector3(0.08f, 0.04f, Mathf.Abs(zPoste) + 0.32f), _matNegro, conCollider: false);
        CrearParte(_soporteRaiz, PrimitiveType.Cube, "BaseTransversal",
            new Vector3(0f, 0.02f, zPoste), Quaternion.identity,
            new Vector3(0.68f, 0.04f, 0.08f), _matNegro, conCollider: false);
        CrearParte(_soporteRaiz, PrimitiveType.Cube, "BaseFrontal",
            new Vector3(0f, 0.015f, 0.05f), Quaternion.identity,
            new Vector3(0.46f, 0.03f, 0.07f), _matNegro, conCollider: false);

        // Poste vertical trasero y brazo superior voladizo
        CrearParte(_soporteRaiz, PrimitiveType.Cylinder, "PosteVertical",
            new Vector3(0f, altoEstructura * 0.5f, zPoste), Quaternion.identity,
            new Vector3(0.065f, altoEstructura * 0.5f, 0.065f), _matNegro, conCollider: false);
        CrearParte(_soporteRaiz, PrimitiveType.Cube, "BrazoSuperior",
            new Vector3(0f, altoEstructura, zPoste * 0.5f), Quaternion.identity,
            new Vector3(0.065f, 0.065f, Mathf.Abs(zPoste) + 0.08f), _matNegro, conCollider: false);

        // Pivote de giro bajo la punta del brazo superior
        var pivoteGo = new GameObject("PivoteCadena");
        pivoteGo.transform.SetParent(_soporteRaiz, false);
        pivoteGo.transform.localPosition = new Vector3(0f, altoEstructura - 0.03f, 0f);
        _pivoteCadena = pivoteGo.transform;

        // Argolla y cadena metálica superior
        CrearParte(_pivoteCadena, PrimitiveType.Cylinder, "Mosqueton",
            new Vector3(0f, -0.02f, 0f), Quaternion.identity,
            new Vector3(0.038f, 0.022f, 0.038f), _matMetal, conCollider: false);
        CrearParte(_pivoteCadena, PrimitiveType.Cylinder, "Cadena",
            new Vector3(0f, -cadenaReal * 0.5f, 0f), Quaternion.identity,
            new Vector3(0.022f, cadenaReal * 0.5f, 0.022f), _matMetal, conCollider: false);

        // Cuerpo del saco colgando desde la cadena
        var sacoGo = new GameObject("CuerpoSaco");
        sacoGo.transform.SetParent(_pivoteCadena, false);
        sacoGo.transform.localPosition = new Vector3(0f, -(cadenaReal + alturaSaco * 0.5f), 0f);
        _cuerpoSaco = sacoGo.transform;

        var cap = sacoGo.AddComponent<CapsuleCollider>();
        cap.isTrigger = false;
        cap.radius = radioSaco;
        cap.height = alturaSaco;
        cap.direction = 1;

        float semiAltoCilindro = Mathf.Max(0.1f, (alturaSaco - radioSaco * 1.1f) * 0.5f);
        CrearParte(_cuerpoSaco, PrimitiveType.Cylinder, "CilindroCuero",
            Vector3.zero, Quaternion.identity,
            new Vector3(radioSaco * 2f, semiAltoCilindro, radioSaco * 2f), _matCuero, conCollider: false);

        CrearParte(_cuerpoSaco, PrimitiveType.Sphere, "TapaSuperior",
            new Vector3(0f, semiAltoCilindro, 0f), Quaternion.identity,
            new Vector3(radioSaco * 2f, radioSaco * 1.1f, radioSaco * 2f), _matNegro, conCollider: false);

        CrearParte(_cuerpoSaco, PrimitiveType.Sphere, "TapaInferior",
            new Vector3(0f, -semiAltoCilindro, 0f), Quaternion.identity,
            new Vector3(radioSaco * 2f, radioSaco * 1.1f, radioSaco * 2f), _matNegro, conCollider: false);

        // Cinchas negras superior e inferior
        CrearParte(_cuerpoSaco, PrimitiveType.Cylinder, "BandaSuperior",
            new Vector3(0f, semiAltoCilindro - 0.05f, 0f), Quaternion.identity,
            new Vector3(radioSaco * 2.04f, 0.032f, radioSaco * 2.04f), _matNegro, conCollider: false);
        CrearParte(_cuerpoSaco, PrimitiveType.Cylinder, "BandaInferior",
            new Vector3(0f, -semiAltoCilindro + 0.05f, 0f), Quaternion.identity,
            new Vector3(radioSaco * 2.04f, 0.032f, radioSaco * 2.04f), _matNegro, conCollider: false);

        // 4 correas inclinadas hacia la cadena
        for (int i = 0; i < 4; i++)
        {
            float ang = i * 90f * Mathf.Deg2Rad;
            Vector3 bordeTop = new Vector3(Mathf.Cos(ang) * radioSaco * 0.78f, semiAltoCilindro + 0.02f, Mathf.Sin(ang) * radioSaco * 0.78f);
            Vector3 topeCadena = new Vector3(0f, alturaSaco * 0.5f + 0.02f, 0f);
            Vector3 delta = topeCadena - bordeTop;
            Quaternion rotCorrea = Quaternion.FromToRotation(Vector3.up, delta.normalized);

            CrearParte(_cuerpoSaco, PrimitiveType.Cube, $"Correa_{i}",
                (bordeTop + topeCadena) * 0.5f, rotCorrea,
                new Vector3(0.022f, delta.magnitude, 0.008f), _matNegro, conCollider: false);
        }

        ReiniciarMovimiento();
    }

    static void CrearParte(Transform padre, PrimitiveType tipo, string nombre, Vector3 pos, Quaternion rot, Vector3 escala, Material mat, bool conCollider)
    {
        var go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = escala;

        if (!conCollider)
        {
            var col = go.GetComponent<Collider>();
            if (col) Destroy(col);
        }

        var mr = go.GetComponent<MeshRenderer>();
        if (mr) mr.sharedMaterial = mat;
    }

    static Material CrearMaterial(Color color, float smoothness)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        var mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        return mat;
    }
}
