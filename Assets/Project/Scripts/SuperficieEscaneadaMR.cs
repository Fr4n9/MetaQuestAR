using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

public enum ModoVisualMeshMR
{
    Oclusion,
    Rejilla,
    Neon,
    Solido
}

public enum ModoFisicoMeshMR
{
    Normal,
    Rebote,
    Hielo,
    Frenado,
    Fantasma
}

public class SuperficieEscaneadaMR : MonoBehaviour
{
    public MRUKAnchor Ancla { get; private set; }
    public MRUKAnchor.SceneLabels Etiqueta => Ancla ? Ancla.Label : 0;

    public ModoVisualMeshMR ModoVisual { get; private set; } = ModoVisualMeshMR.Oclusion;
    public ModoFisicoMeshMR ModoFisico { get; private set; } = ModoFisicoMeshMR.Normal;
    public float OpacidadPersonalizada { get; private set; } = -1f;
    public bool EstaPintada { get; private set; }
    public Color ColorPintura { get; private set; }
    public int ConteoImpactos { get; private set; }

    readonly List<MeshRenderer> _renderers = new();
    readonly List<Material> _materialesOriginales = new();
    readonly List<Collider> _colliders = new();
    readonly List<PhysicsMaterial> _fisicasOriginales = new();

    Material _materialDinamico;
    PhysicsMaterial _fisicaDinamica;
    Shader _shaderAR;

    bool _tieneColorCustom;
    Color _colorCustom;
    float _pulsoActual;
    Color _colorPulso = new Color(0.4f, 0.95f, 1f, 1f);
    bool _seleccionada;

    static readonly int PropColor = Shader.PropertyToID("_Color");
    static readonly int PropGlow = Shader.PropertyToID("_GlowColor");
    static readonly int PropGridScale = Shader.PropertyToID("_GridScale");
    static readonly int PropGridStrength = Shader.PropertyToID("_GridStrength");
    static readonly int PropPulse = Shader.PropertyToID("_Pulse");

    public IReadOnlyList<Collider> Colliders => _colliders;
    public IReadOnlyList<MeshRenderer> Renderers => _renderers;

    public void Inicializar(MRUKAnchor ancla, Shader shaderAR)
    {
        Ancla = ancla;
        _shaderAR = shaderAR;
        RecopilarComponentes();
    }

    public void RecopilarComponentes()
    {
        _renderers.Clear();
        _materialesOriginales.Clear();
        _colliders.Clear();
        _fisicasOriginales.Clear();

        if (!Ancla) Ancla = GetComponent<MRUKAnchor>();

        var mrs = GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < mrs.Length; i++)
        {
            _renderers.Add(mrs[i]);
            _materialesOriginales.Add(mrs[i].sharedMaterial);
        }

        var cols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            _colliders.Add(cols[i]);
            _fisicasOriginales.Add(cols[i].sharedMaterial);
        }
    }

    void OnDestroy()
    {
        if (_materialDinamico) Destroy(_materialDinamico);
        if (_fisicaDinamica) Destroy(_fisicaDinamica);
    }

    void Update()
    {
        if (_pulsoActual <= 0f) return;

        _pulsoActual = Mathf.MoveTowards(_pulsoActual, 0f, Time.deltaTime * 2.4f);
        ActualizarVisual();
    }

    public void EstablecerSeleccionada(bool seleccionada)
    {
        if (_seleccionada == seleccionada) return;
        _seleccionada = seleccionada;
        ActualizarVisual();
    }

    public void EstablecerModoVisual(ModoVisualMeshMR modo)
    {
        ModoVisual = modo;
        ActualizarVisual();
    }

    public void EstablecerOpacidad(float opacidad01)
    {
        OpacidadPersonalizada = Mathf.Clamp(opacidad01, 0f, 0.9f);
        if (OpacidadPersonalizada > 0.01f && ModoVisual == ModoVisualMeshMR.Oclusion)
            ModoVisual = ModoVisualMeshMR.Rejilla;
        ActualizarVisual();
    }

    public void EstablecerColorBase(Color color)
    {
        _tieneColorCustom = true;
        _colorCustom = color;
        if (ModoVisual == ModoVisualMeshMR.Oclusion)
            ModoVisual = ModoVisualMeshMR.Neon;
        ActualizarVisual();
    }

    public void EstablecerModoFisico(ModoFisicoMeshMR modo)
    {
        ModoFisico = modo;
        AplicarFisica();
        ActualizarVisual();
    }

    public void PintarSuperficie(Color color, float intensidadPulso = 1f)
    {
        EstaPintada = true;
        ColorPintura = color;
        ConteoImpactos++;
        LanzarPulso(color, intensidadPulso);
    }

    public void LanzarPulso(Color color, float intensidad = 1f)
    {
        _colorPulso = color;
        _pulsoActual = Mathf.Max(_pulsoActual, Mathf.Clamp01(intensidad));
        ActualizarVisual();
    }

    public void LimpiarPintura()
    {
        EstaPintada = false;
        ConteoImpactos = 0;
        _pulsoActual = 0f;
        ActualizarVisual();
    }

    public void RestaurarOriginal()
    {
        ModoVisual = ModoVisualMeshMR.Oclusion;
        ModoFisico = ModoFisicoMeshMR.Normal;
        OpacidadPersonalizada = -1f;
        _tieneColorCustom = false;
        EstaPintada = false;
        ConteoImpactos = 0;
        _pulsoActual = 0f;
        _seleccionada = false;

        AplicarFisica();
        ActualizarVisual();
    }

    public Vector3 ObtenerNormalPrincipalMundo()
    {
        if (!Ancla) return transform.forward;
        if (Tiene(MRUKAnchor.SceneLabels.FLOOR)) return Vector3.up;
        if (Tiene(MRUKAnchor.SceneLabels.CEILING)) return Vector3.down;
        return Ancla.transform.forward;
    }

    public bool Tiene(MRUKAnchor.SceneLabels etiqueta)
    {
        return Ancla && (Ancla.Label & etiqueta) != 0;
    }

    void AplicarFisica()
    {
        if (ModoFisico == ModoFisicoMeshMR.Normal)
        {
            for (int i = 0; i < _colliders.Count; i++)
            {
                if (!_colliders[i]) continue;
                _colliders[i].enabled = true;
                _colliders[i].sharedMaterial = i < _fisicasOriginales.Count ? _fisicasOriginales[i] : null;
            }
            return;
        }

        if (ModoFisico == ModoFisicoMeshMR.Fantasma)
        {
            for (int i = 0; i < _colliders.Count; i++)
            {
                if (_colliders[i]) _colliders[i].enabled = false;
            }
            return;
        }

        if (!_fisicaDinamica)
            _fisicaDinamica = new PhysicsMaterial($"Fisica_{name}");

        switch (ModoFisico)
        {
            case ModoFisicoMeshMR.Rebote:
                _fisicaDinamica.bounciness = 0.92f;
                _fisicaDinamica.dynamicFriction = 0.08f;
                _fisicaDinamica.staticFriction = 0.08f;
                _fisicaDinamica.bounceCombine = PhysicsMaterialCombine.Maximum;
                _fisicaDinamica.frictionCombine = PhysicsMaterialCombine.Minimum;
                break;

            case ModoFisicoMeshMR.Hielo:
                _fisicaDinamica.bounciness = 0.12f;
                _fisicaDinamica.dynamicFriction = 0.01f;
                _fisicaDinamica.staticFriction = 0.01f;
                _fisicaDinamica.bounceCombine = PhysicsMaterialCombine.Minimum;
                _fisicaDinamica.frictionCombine = PhysicsMaterialCombine.Minimum;
                break;

            case ModoFisicoMeshMR.Frenado:
                _fisicaDinamica.bounciness = 0.02f;
                _fisicaDinamica.dynamicFriction = 0.96f;
                _fisicaDinamica.staticFriction = 0.96f;
                _fisicaDinamica.bounceCombine = PhysicsMaterialCombine.Minimum;
                _fisicaDinamica.frictionCombine = PhysicsMaterialCombine.Maximum;
                break;
        }

        for (int i = 0; i < _colliders.Count; i++)
        {
            if (!_colliders[i]) continue;
            _colliders[i].enabled = true;
            _colliders[i].sharedMaterial = _fisicaDinamica;
        }
    }

    void ActualizarVisual()
    {
        if (_renderers.Count == 0) return;

        bool necesitaOverlay = ModoVisual != ModoVisualMeshMR.Oclusion ||
                               ModoFisico != ModoFisicoMeshMR.Normal ||
                               EstaPintada ||
                               _pulsoActual > 0.001f ||
                               _seleccionada ||
                               OpacidadPersonalizada > 0.01f;

        if (!necesitaOverlay)
        {
            for (int i = 0; i < _renderers.Count; i++)
            {
                if (_renderers[i] && i < _materialesOriginales.Count)
                    _renderers[i].sharedMaterial = _materialesOriginales[i];
            }
            return;
        }

        AsegurarMaterialDinamico();

        Color colorBase = DeterminarColorBase();
        float alpha = DeterminarOpacidad();
        float rejilla = DeterminarIntensidadRejilla();
        float escalaRejilla = ModoVisual == ModoVisualMeshMR.Rejilla ? 3.5f : 2.5f;

        colorBase.a = alpha;
        Color glow = _pulsoActual > 0.01f ? _colorPulso : (_seleccionada ? Color.white : colorBase);

        _materialDinamico.SetColor(PropColor, colorBase);
        _materialDinamico.SetColor(PropGlow, glow);
        _materialDinamico.SetFloat(PropGridScale, escalaRejilla);
        _materialDinamico.SetFloat(PropGridStrength, rejilla);
        _materialDinamico.SetFloat(PropPulse, _pulsoActual);

        for (int i = 0; i < _renderers.Count; i++)
        {
            if (_renderers[i])
                _renderers[i].sharedMaterial = _materialDinamico;
        }
    }

    Color DeterminarColorBase()
    {
        if (EstaPintada) return ColorPintura;
        if (_tieneColorCustom) return _colorCustom;

        return ModoFisico switch
        {
            ModoFisicoMeshMR.Rebote => new Color(1.0f, 0.48f, 0.10f, 1f),
            ModoFisicoMeshMR.Hielo => new Color(0.22f, 0.86f, 1.0f, 1f),
            ModoFisicoMeshMR.Frenado => new Color(0.18f, 0.82f, 0.34f, 1f),
            ModoFisicoMeshMR.Fantasma => new Color(0.70f, 0.32f, 0.96f, 1f),
            _ => ColorPorEtiqueta()
        };
    }

    Color ColorPorEtiqueta()
    {
        if (Tiene(MRUKAnchor.SceneLabels.FLOOR)) return new Color(0.16f, 0.72f, 0.88f, 1f);
        if (Tiene(MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE))
            return new Color(0.24f, 0.62f, 0.98f, 1f);
        if (Tiene(MRUKAnchor.SceneLabels.CEILING)) return new Color(0.45f, 0.55f, 0.95f, 1f);
        return new Color(0.95f, 0.68f, 0.22f, 1f);
    }

    float DeterminarOpacidad()
    {
        if (OpacidadPersonalizada >= 0f)
            return _seleccionada ? Mathf.Max(OpacidadPersonalizada, 0.28f) : OpacidadPersonalizada;

        float baseAlpha = ModoVisual switch
        {
            ModoVisualMeshMR.Rejilla => 0.10f,
            ModoVisualMeshMR.Neon => 0.28f,
            ModoVisualMeshMR.Solido => 0.62f,
            _ => EstaPintada ? 0.34f : (ModoFisico != ModoFisicoMeshMR.Normal ? 0.24f : 0.04f)
        };

        if (EstaPintada) baseAlpha = Mathf.Max(baseAlpha, 0.34f);
        if (_seleccionada) baseAlpha = Mathf.Max(baseAlpha, 0.28f);
        return baseAlpha;
    }

    float DeterminarIntensidadRejilla()
    {
        if (ModoVisual == ModoVisualMeshMR.Rejilla) return 0.95f;
        if (ModoVisual == ModoVisualMeshMR.Solido) return 0.25f;
        if (_seleccionada || ModoFisico == ModoFisicoMeshMR.Fantasma) return 0.85f;
        return 0.58f;
    }

    void AsegurarMaterialDinamico()
    {
        if (_materialDinamico) return;
        if (!_shaderAR) _shaderAR = Shader.Find("Project/SuperficieAR");
        if (!_shaderAR) _shaderAR = Shader.Find("Universal Render Pipeline/Lit");
        _materialDinamico = new Material(_shaderAR);
    }

    public string DescripcionCorta()
    {
        string nombre = Etiqueta != 0 ? Etiqueta.ToString() : name;
        string op = OpacidadPersonalizada >= 0f ? $"{Mathf.RoundToInt(OpacidadPersonalizada * 100f)}%" : "Auto";
        return $"{nombre} · {ModoVisual} · {ModoFisico} · Op:{op}";
    }
}
