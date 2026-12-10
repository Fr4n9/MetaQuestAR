using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Objetivo 3D dorado colocado fuera de la sala (detrás de paredes y por encima del techo).
/// Queda oculto por OclusionPassthrough hasta que el jugador abre un hueco rompiendo piezas,
/// momento en el que se vuelve visible con paralaje 3D y accesible físicamente para la pelota.
/// </summary>
public class DianaDoradaTenis : MonoBehaviour
{
    [Header("Referencias Prefab")]
    public Transform visualRaiz;
    public SphereCollider triggerCol;

    [Header("Animación")]
    public float radioTrigger = 0.34f;
    public float amplitudFlotacion = 0.045f;
    public float velocidadRotacion = 55f;

    SphereCollider _trigger;
    Transform _visualRaiz;
    Vector3 _posBase;
    float _fase;
    bool _faseInicializada;
    bool _acertada;
    bool _disponible;

    public bool Disponible => _disponible && !_acertada && gameObject.activeInHierarchy;

    public event Action<DianaDoradaTenis> OnDianaDoradaAcertada;

    void Awake()
    {
        AsegurarReferencias();
    }

    void AsegurarReferencias()
    {
        if (!_visualRaiz) _visualRaiz = visualRaiz ? visualRaiz : transform.Find("Visual");
        if (!_trigger) _trigger = triggerCol ? triggerCol : GetComponent<SphereCollider>();
        if (!_faseInicializada)
        {
            _fase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            _faseInicializada = true;
        }
    }

    public void Inicializar(Transform visual, SphereCollider trigger)
    {
        visualRaiz = visual;
        triggerCol = trigger;
        _visualRaiz = visual;
        _trigger = trigger;
        AsegurarReferencias();
    }

    public void ColocarYActivar(Pose pose)
    {
        AsegurarReferencias();
        StopAllCoroutines();
        _posBase = pose.position;
        transform.SetPositionAndRotation(pose.position, pose.rotation);
        transform.localScale = Vector3.one;
        _acertada = false;
        _disponible = true;

        if (_visualRaiz) _visualRaiz.localRotation = Quaternion.identity;
        if (_trigger) _trigger.enabled = true;
        gameObject.SetActive(true);
    }

    public void Ocultar()
    {
        AsegurarReferencias();
        StopAllCoroutines();
        _disponible = false;
        _acertada = false;
        if (_trigger) _trigger.enabled = false;
        gameObject.SetActive(false);
    }

    public void RegistrarAciertoManual()
    {
        if (!Disponible) return;
        ProcesarAcierto();
    }

    void Update()
    {
        if (!_disponible || _acertada) return;

        float t = Time.time + _fase;
        transform.position = _posBase + Vector3.up * (Mathf.Sin(t * 2.2f) * amplitudFlotacion);
        if (_visualRaiz)
            _visualRaiz.Rotate(0f, 0f, velocidadRotacion * Time.deltaTime, Space.Self);
    }

    void OnTriggerEnter(Collider otro)
    {
        if (!Disponible) return;

        var pelota = otro.GetComponentInParent<PelotaTenis>();
        if (!pelota || !pelota.Golpeada) return;

        ProcesarAcierto();
    }

    void ProcesarAcierto()
    {
        _acertada = true;
        _disponible = false;
        if (_trigger) _trigger.enabled = false;

        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirAciertoDianaDorada(transform.position);

        OnDianaDoradaAcertada?.Invoke(this);
        StartCoroutine(AnimarAciertoCoroutine());
    }

    IEnumerator AnimarAciertoCoroutine()
    {
        float duracion = 0.32f;
        float t = 0f;
        while (t < duracion)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / duracion);
            float escala = u < 0.35f
                ? Mathf.Lerp(1f, 1.38f, u / 0.35f)
                : Mathf.Lerp(1.38f, 0.02f, (u - 0.35f) / 0.65f);
            transform.localScale = Vector3.one * escala;
            if (_visualRaiz)
                _visualRaiz.Rotate(0f, 0f, 360f * Time.deltaTime, Space.Self);
            yield return null;
        }

        gameObject.SetActive(false);
    }
}
