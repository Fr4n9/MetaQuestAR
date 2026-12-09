using System;
using UnityEngine;

public enum TipoPalo
{
    Precision,
    Medio,
    Potencia
}

[Serializable]
public class ConfiguracionPalo
{
    public TipoPalo tipo;
    public string nombre;
    public GameObject prefabVisual;
    public float multiplicadorFuerza = 1f;
    public float velocidadMaxima = 3.2f;
    public float velocidadMinima = 0.4f;
    public float distanciaMaximaRecomendada = 3f;
}

public class SelectorPalo : MonoBehaviour
{
    public GolpePalo golpePalo;
    public int indiceInicial = 1;
    public ConfiguracionPalo[] palos =
    {
        new ConfiguracionPalo
        {
            tipo = TipoPalo.Precision,
            nombre = "Azul (Precisión)",
            multiplicadorFuerza = 0.75f,
            velocidadMaxima = 2.2f,
            velocidadMinima = 0.4f,
            distanciaMaximaRecomendada = 1.5f
        },
        new ConfiguracionPalo
        {
            tipo = TipoPalo.Medio,
            nombre = "Verde (Medio)",
            multiplicadorFuerza = 1.0f,
            velocidadMaxima = 3.2f,
            velocidadMinima = 0.4f,
            distanciaMaximaRecomendada = 3.0f
        },
        new ConfiguracionPalo
        {
            tipo = TipoPalo.Potencia,
            nombre = "Rojo (Potencia)",
            multiplicadorFuerza = 1.45f,
            velocidadMaxima = 4.8f,
            velocidadMinima = 0.4f,
            distanciaMaximaRecomendada = 999f
        }
    };

    GameObject[] _instanciasVisuales;
    int _indiceActual;
    bool _inicializado;

    public int IndiceActual => _indiceActual;
    public ConfiguracionPalo PaloActual =>
        palos != null && _indiceActual >= 0 && _indiceActual < palos.Length ? palos[_indiceActual] : null;
    public int CantidadPalos => palos != null ? palos.Length : 0;

    public event Action<int> OnPaloCambiado;

    void Awake()
    {
        if (!golpePalo)
            golpePalo = GetComponentInChildren<GolpePalo>(true);

        PrepararVisuales();
        SeleccionarPalo(indiceInicial);
        _inicializado = true;
    }

    void PrepararVisuales()
    {
        if (palos == null || palos.Length == 0) return;

        Transform referencia = BuscarVisualBase();
        Transform contenedor = referencia && referencia.parent ? referencia.parent : transform;
        Vector3 posLocal = referencia ? referencia.localPosition : Vector3.zero;
        Quaternion rotLocal = referencia ? referencia.localRotation : Quaternion.identity;
        Vector3 escalaLocal = referencia ? referencia.localScale : Vector3.one;

        _instanciasVisuales = new GameObject[palos.Length];

        for (int i = 0; i < palos.Length; i++)
        {
            var cfg = palos[i];
            if (cfg == null) continue;

            GameObject encontrado = null;
            if (cfg.prefabVisual)
            {
                var hijo = contenedor.Find(cfg.prefabVisual.name);
                if (hijo) encontrado = hijo.gameObject;
            }
            else if (i == 0 && referencia)
            {
                encontrado = referencia.gameObject;
            }

            if (!encontrado && cfg.prefabVisual)
            {
                encontrado = Instantiate(cfg.prefabVisual, contenedor);
                encontrado.name = cfg.prefabVisual.name;
                encontrado.transform.localPosition = posLocal;
                encontrado.transform.localRotation = rotLocal;
                encontrado.transform.localScale = escalaLocal;
            }

            if (encontrado)
            {
                encontrado.SetActive(false);
                _instanciasVisuales[i] = encontrado;
            }
        }
    }

    Transform BuscarVisualBase()
    {
        var clubVisual = transform.Find("VisualPalo/club-blue") ?? transform.Find("club-blue");
        if (clubVisual) return clubVisual;

        var renderer = GetComponentInChildren<MeshRenderer>(true);
        if (renderer && renderer.transform != transform)
        {
            Transform t = renderer.transform;
            Transform contenedor = transform.Find("VisualPalo") ?? transform;
            while (t.parent && t.parent != contenedor && t.parent != transform)
                t = t.parent;
            return t;
        }
        return null;
    }

    public void SeleccionarPalo(int indice)
    {
        if (palos == null || palos.Length == 0) return;

        _indiceActual = Mathf.Clamp(indice, 0, palos.Length - 1);

        if (_instanciasVisuales != null)
        {
            for (int i = 0; i < _instanciasVisuales.Length; i++)
            {
                if (_instanciasVisuales[i])
                    _instanciasVisuales[i].SetActive(i == _indiceActual);
            }
        }

        var paloMano = GetComponent<PaloMano>();
        if (paloMano) paloMano.RefrescarVisibilidad();

        var actual = PaloActual;
        if (golpePalo && actual != null)
            golpePalo.ConfigurarFuerza(actual.multiplicadorFuerza, actual.velocidadMaxima, actual.velocidadMinima);

        if (_inicializado && AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirCambioPalo();

        OnPaloCambiado?.Invoke(_indiceActual);
    }

    public void SeleccionarPalo(TipoPalo tipo)
    {
        if (palos == null) return;
        for (int i = 0; i < palos.Length; i++)
        {
            if (palos[i] != null && palos[i].tipo == tipo)
            {
                SeleccionarPalo(i);
                return;
            }
        }
    }

    public void SiguientePalo()
    {
        if (palos == null || palos.Length == 0) return;
        SeleccionarPalo((_indiceActual + 1) % palos.Length);
    }

    public int ObtenerIndiceRecomendado(float distanciaHorizontal)
    {
        if (palos == null || palos.Length == 0) return 0;

        for (int i = 0; i < palos.Length; i++)
        {
            if (palos[i] != null && distanciaHorizontal <= palos[i].distanciaMaximaRecomendada)
                return i;
        }
        return palos.Length - 1;
    }

    public ConfiguracionPalo ObtenerPaloRecomendado(float distanciaHorizontal)
    {
        int idx = ObtenerIndiceRecomendado(distanciaHorizontal);
        return palos != null && idx >= 0 && idx < palos.Length ? palos[idx] : null;
    }

#if UNITY_EDITOR
    void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return;

        if (kb.cKey.wasPressedThisFrame) SiguientePalo();
        else if (kb.digit1Key.wasPressedThisFrame) SeleccionarPalo(0);
        else if (kb.digit2Key.wasPressedThisFrame) SeleccionarPalo(1);
        else if (kb.digit3Key.wasPressedThisFrame) SeleccionarPalo(2);
    }
#endif
}
