using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Máquina lanzapelotas automática para Tenis con aviso luminoso LED, cálculo de parábola
/// dirigida a la zona segura del jugador y gestión de pool de pelotas.
/// </summary>
public class LanzapelotasTenis : MonoBehaviour
{
    [Header("Prefab y referencias visuales")]
    public GameObject pelotaPrefab;
    public Transform boquilla;
    public Renderer ledRenderer;

    [Header("Configuración de disparo")]
    public float intervaloDisparo = 2.4f;
    public float tiempoAviso = 0.55f;
    public float tiempoVuelo = 0.95f;
    public float vidaPelota = 11f;
    public int maxBotesPelota = 4;
    public int maxPelotasActivas = 8;
    public float dispersionLateral = 0.25f;

    Transform _boquilla;
    Renderer _ledRenderer;
    Material _matLed;

    readonly List<PelotaTenis> _pelotas = new();
    Transform _objetivoJugador;
    bool _activo;
    float _proximoDisparo;

    public event Action OnPelotaLanzada;
    public event Action OnPelotaPerdida;

    public IReadOnlyList<PelotaTenis> PelotasActivas => _pelotas;

    void Awake()
    {
        _boquilla = boquilla ? boquilla : transform.Find("Cabezal/Boquilla");
        _ledRenderer = ledRenderer ? ledRenderer : transform.Find("Cabezal/IndicadorLED")?.GetComponent<Renderer>();

        if (_ledRenderer && _ledRenderer.sharedMaterial)
        {
            _matLed = new Material(_ledRenderer.sharedMaterial);
            _ledRenderer.sharedMaterial = _matLed;
        }

        if (!_boquilla || !pelotaPrefab)
        {
            Debug.LogWarning("[LanzapelotasTenis] Faltan referencias del prefab (boquilla o pelotaPrefab). Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
        }

        // Los colliders del cuerpo son solo visuales y expulsaban la pelota al nacer dentro del cañón.
        var cols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
            cols[i].enabled = false;
    }

    void OnDestroy()
    {
        LimpiarPelotas();
        if (_matLed) Destroy(_matLed);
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
        if (!_boquilla || !_objetivoJugador || !pelotaPrefab) return;

        if (_pelotas.Count >= maxPelotasActivas && _pelotas[0])
            RetirarPelota(_pelotas[0]);

        Vector3 origen = _boquilla.position + _boquilla.forward * 0.12f;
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

        GameObject go = Instantiate(pelotaPrefab, origen, Quaternion.identity);
        go.name = "PelotaTenis";

        Rigidbody rb = go.GetComponent<Rigidbody>();
        if (!rb) rb = go.AddComponent<Rigidbody>();
        rb.linearVelocity = velocidad;

        var pelota = go.GetComponent<PelotaTenis>();
        if (!pelota) pelota = go.AddComponent<PelotaTenis>();
        pelota.Inicializar(rb, vidaPelota, maxBotesPelota);
        pelota.OnExpirada += RetirarPelota;
        _pelotas.Add(pelota);

        var rebote = go.GetComponent<SonidoReboteBola>();
        if (!rebote) rebote = go.AddComponent<SonidoReboteBola>();
        rebote.esTenis = true;
        rebote.SilenciarBrevemente(0.15f);

        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirDisparoTenis(origen);

        OnPelotaLanzada?.Invoke();
    }

    void RetirarPelota(PelotaTenis pelota)
    {
        if (!pelota) return;
        pelota.OnExpirada -= RetirarPelota;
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
}
