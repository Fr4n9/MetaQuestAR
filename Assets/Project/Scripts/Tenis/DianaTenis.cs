using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Trigger lógico de cada diana de Tenis colocada sobre paredes, techo o muebles MRUK;
/// su representación visual se pinta directamente sobre la EffectMesh vía PintorMeshMRUK.
/// </summary>
public class DianaTenis : MonoBehaviour
{
    [Header("Referencias Prefab")]
    public Collider triggerCol;

    [Header("Visual en Mesh MRUK")]
    public float radioVisual = 0.22f;

    bool _acertada;
    Vector3 _escalaBase = Vector3.one;
    float _escalaAnimacion = 1f;

    public float Radio => radioVisual * Mathf.Max(_escalaBase.x, 0.01f);
    public float EscalaAnimacion => _escalaAnimacion;
    public bool Acertada => _acertada;
    public bool VisibleEnMesh => gameObject.activeInHierarchy && _escalaAnimacion > 0.001f;
    public Vector3 PosicionSuperficie => transform.position;
    public Vector3 NormalSuperficie => transform.forward;

    public event Action<DianaTenis> OnDianaAcertada;
    public event Action<DianaTenis> OnEstadoVisualCambiado;

    void Awake()
    {
        _escalaBase = transform.localScale.sqrMagnitude > 1e-5f ? transform.localScale : Vector3.one;
        if (!triggerCol) triggerCol = GetComponent<Collider>();
    }

    public void Reiniciar()
    {
        StopAllCoroutines();
        _acertada = false;
        _escalaAnimacion = 1f;
        transform.localScale = _escalaBase;
        if (triggerCol) triggerCol.enabled = true;

        gameObject.SetActive(true);
        OnEstadoVisualCambiado?.Invoke(this);
    }

    public void RegistrarAciertoManual()
    {
        if (_acertada) return;
        ProcesarAcierto();
    }

    void OnTriggerEnter(Collider otro)
    {
        if (_acertada) return;

        var pelota = otro.GetComponentInParent<PelotaTenis>();
        if (!pelota || !pelota.Golpeada) return;

        ProcesarAcierto();
    }

    void ProcesarAcierto()
    {
        _acertada = true;
        if (triggerCol) triggerCol.enabled = false;

        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirAciertoDiana(transform.position);

        OnDianaAcertada?.Invoke(this);
        OnEstadoVisualCambiado?.Invoke(this);
        StartCoroutine(AnimarAciertoCoroutine());
    }

    IEnumerator AnimarAciertoCoroutine()
    {
        float duracion = 0.35f;
        float t = 0f;
        while (t < duracion)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / duracion);
            float pulso = u < 0.35f
                ? Mathf.Lerp(1f, 1.24f, u / 0.35f)
                : Mathf.Lerp(1.24f, 0.05f, (u - 0.35f) / 0.65f);
            _escalaAnimacion = pulso;
            transform.localScale = _escalaBase * pulso;
            OnEstadoVisualCambiado?.Invoke(this);
            yield return null;
        }

        _escalaAnimacion = 0f;
        OnEstadoVisualCambiado?.Invoke(this);
        gameObject.SetActive(false);
    }
}
