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

    Material _matBase;
    Material _matCuerpo;
    Material _matCabeza;
    Material _matDetalle;

    bool _eliminado;
    bool _enPausa;

    public bool Eliminado => _eliminado;
    public Vector3 CentroImpactoMundo => transform.position + Vector3.up * (alturaBase * 0.65f);

    public event Action<DummyPvp, float, Handedness> OnEliminado;

    void Awake()
    {
        if (pivoteCuerpo)
        {
            _pivoteCuerpo = pivoteCuerpo;
            _col = colisionador ? colisionador : GetComponent<CapsuleCollider>();
            if (renderersCuerpo != null && renderersCuerpo.Length > 0 && renderersCuerpo[0] && renderersCuerpo[0].sharedMaterial)
            {
                _matCuerpo = new Material(renderersCuerpo[0].sharedMaterial);
                for (int i = 0; i < renderersCuerpo.Length; i++)
                {
                    if (renderersCuerpo[i]) renderersCuerpo[i].sharedMaterial = _matCuerpo;
                }
            }
            return;
        }

        ConstruirVisual();
    }

    void OnDestroy()
    {
        if (_matBase) Destroy(_matBase);
        if (_matCuerpo) Destroy(_matCuerpo);
        if (_matCabeza) Destroy(_matCabeza);
        if (_matDetalle) Destroy(_matDetalle);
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

    void ConstruirVisual()
    {
        _matBase = CrearMaterial(new Color(0.16f, 0.18f, 0.23f, 1f), 0.35f);
        _matCuerpo = CrearMaterial(new Color(0.86f, 0.25f, 0.14f, 1f), 0.50f);
        _matCabeza = CrearMaterial(new Color(0.95f, 0.78f, 0.20f, 1f), 0.58f);
        _matDetalle = CrearMaterial(new Color(0.08f, 0.09f, 0.12f, 1f), 0.45f);

        // Collider amplio alrededor del torso y cabeza para facilitar golpes de boxeo
        _col = gameObject.AddComponent<CapsuleCollider>();
        _col.isTrigger = false;
        _col.radius = 0.25f;
        _col.height = 1.35f;
        _col.center = new Vector3(0f, 0.90f, 0f);
        _col.direction = 1;

        // Base circular fija en el suelo
        CrearParte(transform, PrimitiveType.Cylinder, "BaseSuelo",
            new Vector3(0f, 0.025f, 0f), Quaternion.identity,
            new Vector3(0.46f, 0.025f, 0.46f), _matBase);

        // Pivote para tumbar el dummy al golpearlo
        var pivote = new GameObject("PivoteCuerpo");
        pivote.transform.SetParent(transform, false);
        _pivoteCuerpo = pivote.transform;

        // Mástil / columna
        CrearParte(_pivoteCuerpo, PrimitiveType.Cylinder, "Poste",
            new Vector3(0f, 0.38f, 0f), Quaternion.identity,
            new Vector3(0.09f, 0.36f, 0.09f), _matDetalle);

        // Torso acolchado
        CrearParte(_pivoteCuerpo, PrimitiveType.Capsule, "Torso",
            new Vector3(0f, 0.90f, 0f), Quaternion.identity,
            new Vector3(0.36f, 0.32f, 0.26f), _matCuerpo);

        // Cinturón
        CrearParte(_pivoteCuerpo, PrimitiveType.Cylinder, "Cinturon",
            new Vector3(0f, 0.64f, 0f), Quaternion.identity,
            new Vector3(0.35f, 0.045f, 0.25f), _matDetalle);

        // Brazos en guardia
        CrearParte(_pivoteCuerpo, PrimitiveType.Capsule, "BrazoIzq",
            new Vector3(-0.22f, 0.96f, 0.11f), Quaternion.Euler(48f, -15f, 18f),
            new Vector3(0.11f, 0.20f, 0.11f), _matCuerpo);
        CrearParte(_pivoteCuerpo, PrimitiveType.Capsule, "BrazoDer",
            new Vector3(0.22f, 0.96f, 0.11f), Quaternion.Euler(48f, 15f, -18f),
            new Vector3(0.11f, 0.20f, 0.11f), _matCuerpo);

        // Guantes del dummy en guardia
        CrearParte(_pivoteCuerpo, PrimitiveType.Sphere, "GuardiaIzq",
            new Vector3(-0.15f, 1.12f, 0.24f), Quaternion.identity,
            new Vector3(0.12f, 0.12f, 0.12f), _matDetalle);
        CrearParte(_pivoteCuerpo, PrimitiveType.Sphere, "GuardiaDer",
            new Vector3(0.15f, 1.12f, 0.24f), Quaternion.identity,
            new Vector3(0.12f, 0.12f, 0.12f), _matDetalle);

        // Cabeza + visor frontal (+Z mira al jugador)
        CrearParte(_pivoteCuerpo, PrimitiveType.Sphere, "Cabeza",
            new Vector3(0f, 1.35f, 0f), Quaternion.identity,
            new Vector3(0.24f, 0.26f, 0.24f), _matCabeza);
        CrearParte(_pivoteCuerpo, PrimitiveType.Cube, "Visor",
            new Vector3(0f, 1.37f, 0.105f), Quaternion.identity,
            new Vector3(0.16f, 0.06f, 0.06f), _matDetalle);
    }

    void ActualizarColorCuerpo(Color color)
    {
        if (!_matCuerpo) return;
        _matCuerpo.color = color;
        if (_matCuerpo.HasProperty("_BaseColor")) _matCuerpo.SetColor("_BaseColor", color);
    }

    static void CrearParte(Transform padre, PrimitiveType tipo, string nombre, Vector3 pos, Quaternion rot, Vector3 escala, Material mat)
    {
        var go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = escala;

        var col = go.GetComponent<Collider>();
        if (col) Destroy(col);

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
