using System;
using System.Collections;
using UnityEngine;

public class DianaTenis : MonoBehaviour
{
    [Header("Referencias Prefab")]
    public Renderer[] renderersAnillos;
    public Collider triggerCol;
    public Material materialAcertada;

    Material[] _materialesOriginales;
    bool _acertada;
    Vector3 _escalaBase = Vector3.one;

    public bool Acertada => _acertada;

    public event Action<DianaTenis> OnDianaAcertada;

    void Awake()
    {
        _escalaBase = transform.localScale;
        if (!triggerCol) triggerCol = GetComponent<Collider>();

        if (renderersAnillos != null && renderersAnillos.Length > 0)
        {
            _materialesOriginales = new Material[renderersAnillos.Length];
            for (int i = 0; i < renderersAnillos.Length; i++)
                _materialesOriginales[i] = renderersAnillos[i] ? renderersAnillos[i].sharedMaterial : null;
        }
    }

    public void Reiniciar()
    {
        StopAllCoroutines();
        _acertada = false;
        transform.localScale = _escalaBase;
        if (triggerCol) triggerCol.enabled = true;

        if (renderersAnillos != null && _materialesOriginales != null)
        {
            for (int i = 0; i < renderersAnillos.Length && i < _materialesOriginales.Length; i++)
            {
                if (renderersAnillos[i] && _materialesOriginales[i])
                    renderersAnillos[i].sharedMaterial = _materialesOriginales[i];
            }
        }

        gameObject.SetActive(true);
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

        if (materialAcertada && renderersAnillos != null)
        {
            for (int i = 0; i < renderersAnillos.Length; i++)
            {
                if (renderersAnillos[i])
                    renderersAnillos[i].sharedMaterial = materialAcertada;
            }
        }

        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirAciertoDiana(transform.position);

        OnDianaAcertada?.Invoke(this);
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
            transform.localScale = _escalaBase * pulso;
            yield return null;
        }

        gameObject.SetActive(false);
    }
}
