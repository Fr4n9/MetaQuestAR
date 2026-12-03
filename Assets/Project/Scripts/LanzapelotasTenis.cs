using System;
using System.Collections.Generic;
using UnityEngine;

public class PelotaTenis : MonoBehaviour
{
    public Rigidbody Cuerpo { get; private set; }
    public bool Golpeada { get; private set; }

    float _proximaPermitida;
    float _expira;
    float _instanteGolpe;
    Collider _ultimoColSuperficie;
    float _proximoMismoCol;

    public event Action<PelotaTenis> OnExpirada;
    public event Action<PelotaTenis, Collider, Vector3> OnImpactoCollider;

    public void Inicializar(Rigidbody rb, float vidaSegundos)
    {
        Cuerpo = rb;
        Golpeada = false;
        _proximaPermitida = 0f;
        _instanteGolpe = 0f;
        _ultimoColSuperficie = null;
        _proximoMismoCol = 0f;
        _expira = Time.time + vidaSegundos;
    }

    public bool PuedeSerGolpeada()
    {
        return Time.time >= _proximaPermitida;
    }

    public void MarcarGolpeada(float enfriamiento = 0.22f)
    {
        Golpeada = true;
        _instanteGolpe = Time.time;
        _ultimoColSuperficie = null;
        _proximoMismoCol = 0f;
        _proximaPermitida = Time.time + enfriamiento;
    }

    public bool PuedeContarImpacto(Collider col)
    {
        if (!Golpeada || !col) return false;
        if (Time.time < _instanteGolpe + 0.05f) return false;
        if (col == _ultimoColSuperficie && Time.time < _proximoMismoCol) return false;

        _ultimoColSuperficie = col;
        _proximoMismoCol = Time.time + 0.45f;
        return true;
    }

    void OnCollisionEnter(Collision colision)
    {
        if (!Golpeada || colision.collider == null) return;
        Vector3 punto = colision.contactCount > 0 ? colision.GetContact(0).point : transform.position;
        OnImpactoCollider?.Invoke(this, colision.collider, punto);
    }

    void Update()
    {
        if (Time.time >= _expira)
            OnExpirada?.Invoke(this);
    }
}

public class LanzapelotasTenis : MonoBehaviour
{
    [Header("Configuración de disparo")]
    public float intervaloDisparo = 2.4f;
    public float tiempoAviso = 0.55f;
    public float tiempoVuelo = 0.95f;
    public float radioPelota = 0.038f;
    public float vidaPelota = 7f;
    public int maxPelotasActivas = 8;
    public float dispersionLateral = 0.25f;

    Transform _boquilla;
    Renderer _ledRenderer;
    Material _matCuerpo;
    Material _matAcento;
    Material _matLed;
    Material _matPelota;
    PhysicsMaterial _matFisicoPelota;

    readonly List<PelotaTenis> _pelotas = new();
    Transform _objetivoJugador;
    bool _activo;
    float _proximoDisparo;

    public event Action OnPelotaLanzada;
    public event Action OnPelotaPerdida;
    public event Action<PelotaTenis, Collider, Vector3> OnPelotaImpactoCollider;

    public IReadOnlyList<PelotaTenis> PelotasActivas => _pelotas;

    void Awake()
    {
        ConstruirVisual();
    }

    void OnDestroy()
    {
        LimpiarPelotas();
        if (_matCuerpo) Destroy(_matCuerpo);
        if (_matAcento) Destroy(_matAcento);
        if (_matLed) Destroy(_matLed);
        if (_matPelota) Destroy(_matPelota);
        if (_matFisicoPelota) Destroy(_matFisicoPelota);
    }

    public void Configurar(Transform objetivoJugador, bool activo)
    {
        _objetivoJugador = objetivoJugador;
        EstablecerActivo(activo);
    }

    public void EstablecerActivo(bool activo)
    {
        _activo = activo;
        if (_activo)
            _proximoDisparo = Time.time + 1.2f;
        ActualizarColorLed(false);
    }

    public void LimpiarPelotas()
    {
        for (int i = _pelotas.Count - 1; i >= 0; i--)
        {
            if (_pelotas[i])
                Destroy(_pelotas[i].gameObject);
        }
        _pelotas.Clear();
    }

    void Update()
    {
        if (!_activo || !_objetivoJugador) return;

        float restante = _proximoDisparo - Time.time;
        ActualizarColorLed(restante <= tiempoAviso);

        if (Time.time >= _proximoDisparo)
        {
            LanzarPelota();
            _proximoDisparo = Time.time + intervaloDisparo;
        }
    }

    public void LanzarPelota()
    {
        if (!_boquilla || !_objetivoJugador) return;

        if (_pelotas.Count >= maxPelotasActivas && _pelotas[0])
            RetirarPelota(_pelotas[0]);

        Vector3 origen = _boquilla.position;
        Vector3 frenteHaciaJugador = Vector3.ProjectOnPlane(_objetivoJugador.position - origen, Vector3.up);
        if (frenteHaciaJugador.sqrMagnitude < 0.01f) frenteHaciaJugador = Vector3.forward;
        frenteHaciaJugador.Normalize();
        Vector3 lateral = Vector3.Cross(Vector3.up, frenteHaciaJugador).normalized;

        // Apunta justo delante de la cintura/pecho del jugador para un golpe natural con la raqueta
        float desvioLateral = UnityEngine.Random.Range(-dispersionLateral, dispersionLateral);
        float alturaObjetivo = Mathf.Max(origen.y + 0.05f, _objetivoJugador.position.y - 0.35f);
        Vector3 destino = _objetivoJugador.position - frenteHaciaJugador * 0.45f + lateral * desvioLateral;
        destino.y = alturaObjetivo;

        Vector3 velocidad = CalcularVelocidadBalistica(origen, destino, tiempoVuelo);

        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "PelotaTenis";
        go.transform.position = origen;
        go.transform.localScale = Vector3.one * (radioPelota * 2f);

        var mr = go.GetComponent<MeshRenderer>();
        if (mr) mr.sharedMaterial = _matPelota;

        var col = go.GetComponent<SphereCollider>();
        if (col) col.material = _matFisicoPelota;

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.058f;
        rb.linearDamping = 0.06f;
        rb.angularDamping = 0.1f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearVelocity = velocidad;

        var pelota = go.AddComponent<PelotaTenis>();
        pelota.Inicializar(rb, vidaPelota);
        pelota.OnExpirada += RetirarPelota;
        pelota.OnImpactoCollider += AlImpactarPelota;
        _pelotas.Add(pelota);

        var rebote = go.AddComponent<SonidoReboteBola>();
        rebote.esTenis = true;
        rebote.SilenciarBrevemente(0.15f);

        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirDisparoTenis(origen);

        OnPelotaLanzada?.Invoke();
    }

    void AlImpactarPelota(PelotaTenis pelota, Collider col, Vector3 punto)
    {
        OnPelotaImpactoCollider?.Invoke(pelota, col, punto);
    }

    void RetirarPelota(PelotaTenis pelota)
    {
        if (!pelota) return;
        pelota.OnExpirada -= RetirarPelota;
        pelota.OnImpactoCollider -= AlImpactarPelota;
        _pelotas.Remove(pelota);
        if (!pelota.Golpeada)
            OnPelotaPerdida?.Invoke();
        Destroy(pelota.gameObject);
    }

    static Vector3 CalcularVelocidadBalistica(Vector3 origen, Vector3 destino, float t)
    {
        t = Mathf.Max(0.35f, t);
        Vector3 delta = destino - origen;
        return (delta - 0.5f * Physics.gravity * (t * t)) / t;
    }

    void ActualizarColorLed(bool preparando)
    {
        if (!_matLed) return;
        Color c = !_activo
            ? new Color(0.25f, 0.25f, 0.28f, 1f)
            : (preparando ? new Color(1f, 0.72f, 0.12f, 1f) : new Color(0.18f, 0.90f, 0.42f, 1f));
        _matLed.color = c;
        if (_matLed.HasProperty("_BaseColor")) _matLed.SetColor("_BaseColor", c);
        if (_matLed.HasProperty("_EmissionColor")) _matLed.SetColor("_EmissionColor", c * 1.4f);
    }

    void ConstruirVisual()
    {
        _matCuerpo = CrearMaterial(new Color(0.16f, 0.19f, 0.24f, 1f), 0.35f);
        _matAcento = CrearMaterial(new Color(0.92f, 0.42f, 0.12f, 1f), 0.45f);
        _matLed = CrearMaterial(new Color(0.18f, 0.90f, 0.42f, 1f), 0.6f);
        _matLed.EnableKeyword("_EMISSION");

        _matPelota = CrearMaterial(new Color(0.82f, 0.98f, 0.12f, 1f), 0.2f);
        _matFisicoPelota = new PhysicsMaterial("FisicaPelotaTenis")
        {
            bounciness = 0.78f,
            dynamicFriction = 0.35f,
            staticFriction = 0.35f,
            bounceCombine = PhysicsMaterialCombine.Maximum
        };

        // Base
        CrearParte(PrimitiveType.Cylinder, "Base", new Vector3(0f, 0.03f, 0f),
            Quaternion.identity, new Vector3(0.42f, 0.03f, 0.42f), _matCuerpo);

        // Mástil
        CrearParte(PrimitiveType.Cylinder, "Mastil", new Vector3(0f, 0.32f, 0f),
            Quaternion.identity, new Vector3(0.08f, 0.28f, 0.08f), _matCuerpo);

        // Cabezal lanzador inclinado ligeramente hacia arriba (+Z apunta al jugador por MirarEnPlanta)
        var cabezal = new GameObject("Cabezal");
        cabezal.transform.SetParent(transform, false);
        cabezal.transform.localPosition = new Vector3(0f, 0.62f, 0f);
        cabezal.transform.localRotation = Quaternion.Euler(-16f, 0f, 0f);

        CrearParte(PrimitiveType.Cube, "Caja", Vector3.zero,
            Quaternion.identity, new Vector3(0.24f, 0.22f, 0.34f), _matAcento, cabezal.transform);

        CrearParte(PrimitiveType.Cylinder, "Canon", new Vector3(0f, 0f, 0.19f),
            Quaternion.Euler(90f, 0f, 0f), new Vector3(0.11f, 0.08f, 0.11f), _matCuerpo, cabezal.transform);

        var led = CrearParte(PrimitiveType.Sphere, "IndicadorLED", new Vector3(0f, 0.13f, 0.12f),
            Quaternion.identity, new Vector3(0.055f, 0.055f, 0.055f), _matLed, cabezal.transform);
        _ledRenderer = led.GetComponent<MeshRenderer>();

        var boca = new GameObject("Boquilla");
        boca.transform.SetParent(cabezal.transform, false);
        boca.transform.localPosition = new Vector3(0f, 0f, 0.34f);
        _boquilla = boca.transform;
    }

    GameObject CrearParte(PrimitiveType tipo, string nombre, Vector3 pos, Quaternion rot, Vector3 escala, Material mat, Transform padre = null)
    {
        var go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        go.transform.SetParent(padre ? padre : transform, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = escala;

        var mr = go.GetComponent<MeshRenderer>();
        if (mr) mr.sharedMaterial = mat;
        return go;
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
