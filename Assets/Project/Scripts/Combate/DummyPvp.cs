using System;
using System.Collections;
using Oculus.Interaction.Input;
using UnityEngine;

public class DummyPvp : MonoBehaviour, IGolpeableBoxeo
{
    public float duracionCaida = 0.38f;
    public float alturaBase = 1.48f;

    [Header("Referencias Prefab")]
    public Transform pivoteCuerpo;
    public CapsuleCollider colisionador;
    public Renderer[] renderersCuerpo;

    Transform _pivoteCuerpo;
    Transform _jugadorCabeza;
    CapsuleCollider _col;
    Material _matCuerpo;

    bool _eliminado;
    bool _enPausa;

    public bool Eliminado => _eliminado;
    public Vector3 CentroImpactoMundo => transform.position + Vector3.up * (alturaBase * 0.65f);

    public event Action<DummyPvp, float, Handedness> OnEliminado;

    void Awake()
    {
        _pivoteCuerpo = pivoteCuerpo ? pivoteCuerpo : transform.Find("PivoteCuerpo");
        _col = colisionador ? colisionador : GetComponent<CapsuleCollider>();

        if (!_pivoteCuerpo || !_col)
        {
            Debug.LogWarning("[DummyPvp] Faltan referencias del prefab DummyPvp. Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
        }

        if (renderersCuerpo != null && renderersCuerpo.Length > 0 && renderersCuerpo[0] && renderersCuerpo[0].sharedMaterial)
        {
            _matCuerpo = new Material(renderersCuerpo[0].sharedMaterial);
            for (int i = 0; i < renderersCuerpo.Length; i++)
            {
                if (renderersCuerpo[i]) renderersCuerpo[i].sharedMaterial = _matCuerpo;
            }
        }
    }

    void OnDestroy()
    {
        if (_matCuerpo) Destroy(_matCuerpo);
    }

    public void Configurar(Transform cabezaJugador, float alturaTechoSobreSuelo)
    {
        _jugadorCabeza = cabezaJugador;
        float escala = Mathf.Clamp((alturaTechoSobreSuelo - 0.15f) / 1.58f, 0.72f, 1.0f);
        transform.localScale = Vector3.one * escala;
    }

    public void EstablecerPausa(bool pausado)
    {
        _enPausa = pausado;
    }

    public void ReiniciarEn(Vector3 posicionSuelo, Quaternion rotacion)
    {
        StopAllCoroutines();
        _eliminado = false;
        if (_col) _col.enabled = true;

        if (_pivoteCuerpo)
        {
            _pivoteCuerpo.localRotation = Quaternion.identity;
            _pivoteCuerpo.localPosition = Vector3.zero;
            _pivoteCuerpo.localScale = Vector3.one;
        }

        ActualizarColorCuerpo(new Color(0.86f, 0.25f, 0.14f, 1f));
        transform.SetPositionAndRotation(posicionSuelo, rotacion);
        gameObject.SetActive(true);
    }

    void Update()
    {
        if (_eliminado || _enPausa || !_jugadorCabeza) return;

        // Girar suavemente hacia el jugador para que el dummy siempre dé la cara
        Vector3 hacia = Vector3.ProjectOnPlane(_jugadorCabeza.position - transform.position, Vector3.up);
        if (hacia.sqrMagnitude > 0.01f)
        {
            Quaternion objetivo = Quaternion.LookRotation(hacia.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, objetivo, 1f - Mathf.Exp(-6f * Time.deltaTime));
        }
    }

    public void RecibirGolpe(Vector3 puntoMundo, Vector3 velocidadPuno, Handedness lado)
    {
        if (_eliminado || _enPausa) return;

        float rapidez = velocidadPuno.magnitude;
        if (rapidez < 0.45f) return;

        _eliminado = true;
        if (_col) _col.enabled = false;

        float intensidad = Mathf.Clamp01((rapidez - 0.5f) / 5.5f);
        if (AudioJuego.Instancia)
        {
            AudioJuego.Instancia.ReproducirGolpeSaco(puntoMundo, intensidad);
            AudioJuego.Instancia.ReproducirKnockoutPvp(puntoMundo);
        }

        Vector3 dirHoriz = new Vector3(velocidadPuno.x, 0f, velocidadPuno.z);
        if (dirHoriz.sqrMagnitude < 0.01f)
            dirHoriz = -transform.forward;
        dirHoriz.Normalize();

        StartCoroutine(AnimarEliminacion(dirHoriz, rapidez, lado));
    }

    IEnumerator AnimarEliminacion(Vector3 dirCaidaMundo, float rapidez, Handedness lado)
    {
        ActualizarColorCuerpo(new Color(1f, 0.78f, 0.18f, 1f));

        Vector3 dirLocal = transform.InverseTransformDirection(dirCaidaMundo);
        Vector3 ejeCaida = Vector3.Cross(Vector3.up, dirLocal).normalized;
        if (ejeCaida.sqrMagnitude < 0.01f) ejeCaida = Vector3.right;

        float t = 0f;
        while (t < duracionCaida)
        {
            if (!_enPausa)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duracionCaida);
                float curva = 1f - Mathf.Pow(1f - u, 2.2f);

                if (_pivoteCuerpo)
                {
                    _pivoteCuerpo.localRotation = Quaternion.AngleAxis(88f * curva, ejeCaida);
                    _pivoteCuerpo.localPosition = dirLocal * (0.28f * curva);
                    float escala = u > 0.65f ? Mathf.Lerp(1f, 0.05f, (u - 0.65f) / 0.35f) : 1f;
                    _pivoteCuerpo.localScale = Vector3.one * escala;
                }
            }
            yield return null;
        }

        gameObject.SetActive(false);
        OnEliminado?.Invoke(this, rapidez, lado);
    }

    void ActualizarColorCuerpo(Color color)
    {
        if (!_matCuerpo) return;
        _matCuerpo.color = color;
        if (_matCuerpo.HasProperty("_BaseColor")) _matCuerpo.SetColor("_BaseColor", color);
    }
}
