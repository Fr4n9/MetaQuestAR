using Oculus.Interaction.Input;
using UnityEngine;

public enum TamanoRaqueta
{
    Pequena = 0,
    Normal = 1,
    Grande = 2
}

/// <summary>
/// Raqueta de Tenis anclada a la mano XR elegida mediante RastreadorManoXR,
/// con 3 modelos de tamaño intercambiables (Pequeña, Normal y Grande) y collider proporcional.
/// </summary>
public class RaquetaMano : MonoBehaviour
{
    public Handedness lado = Handedness.Right;
    public TamanoRaqueta tamanoActual = TamanoRaqueta.Normal;

    [Header("Referencias Prefab")]
    public GameObject visualRaiz;
    public GameObject variantePequena;
    public GameObject varianteNormal;
    public GameObject varianteGrande;
    public BoxCollider triggerCol;
    public GolpeRaqueta golpeRaqueta;

    static readonly Vector3 PosAreaPequena = new Vector3(0f, 0.214f, 0f);
    static readonly Vector3 PosAreaNormal = new Vector3(0f, 0.260f, 0f);
    static readonly Vector3 PosAreaGrande = new Vector3(0f, 0.323f, 0f);

    static readonly Vector3 TamanoAreaPequena = new Vector3(0.20f, 0.245f, 0.085f);
    static readonly Vector3 TamanoAreaNormal = new Vector3(0.28f, 0.340f, 0.090f);
    static readonly Vector3 TamanoAreaGrande = new Vector3(0.39f, 0.470f, 0.105f);

    RastreadorManoXR _rastreador;
    GameObject _visualRaiz;
    BoxCollider _col;
    GolpeRaqueta _golpe;
    bool _tienePose;
    bool _visible = true;

    public Handedness Lado => lado;
    public TamanoRaqueta TamanoActual => tamanoActual;
    public GolpeRaqueta Golpe => _golpe;
    public bool TienePose => _tienePose;

    public static string NombreTamano(TamanoRaqueta tamano) => tamano switch
    {
        TamanoRaqueta.Pequena => "Pequeña (Difícil)",
        TamanoRaqueta.Grande => "Grande (Fácil)",
        _ => "Normal (Media)"
    };

    public static string NombreCortoTamano(TamanoRaqueta tamano) => tamano switch
    {
        TamanoRaqueta.Pequena => "Pequeña",
        TamanoRaqueta.Grande => "Grande",
        _ => "Normal"
    };

    void Awake()
    {
        _visualRaiz = visualRaiz ? visualRaiz : transform.Find("VisualRaqueta")?.gameObject;
        _col = triggerCol ? triggerCol : GetComponentInChildren<BoxCollider>(true);
        _golpe = golpeRaqueta ? golpeRaqueta : GetComponentInChildren<GolpeRaqueta>(true);

        if (_visualRaiz)
        {
            if (!variantePequena) variantePequena = _visualRaiz.transform.Find("VariantePequena")?.gameObject;
            if (!varianteNormal) varianteNormal = _visualRaiz.transform.Find("VarianteNormal")?.gameObject;
            if (!varianteGrande) varianteGrande = _visualRaiz.transform.Find("VarianteGrande")?.gameObject;
        }

        if (!_visualRaiz || !_col || !_golpe)
        {
            Debug.LogWarning("[RaquetaMano] Faltan referencias del prefab RaquetaMano. Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
        }

        AsegurarRastreador();
        if (_golpe) _golpe.EstablecerLado(lado);
        AplicarTamano(tamanoActual);
        AplicarVisibilidad(false);
    }

    void AsegurarRastreador()
    {
        if (_rastreador == null)
            _rastreador = new RastreadorManoXR(lado, modoRaqueta: true);
    }

    public void Configurar(Handedness handedness, IHand mano, Transform anchorMando)
    {
        lado = handedness;
        _rastreador = new RastreadorManoXR(lado, modoRaqueta: true);
        _rastreador.ActualizarReferencias(mano, anchorMando);
        if (_golpe) _golpe.EstablecerLado(lado);
    }

    public void EstablecerTamano(TamanoRaqueta nuevoTamano)
    {
        tamanoActual = nuevoTamano;
        AplicarTamano(nuevoTamano);
    }

    void AplicarTamano(TamanoRaqueta tamano)
    {
        bool tieneVariantes = variantePequena || varianteNormal || varianteGrande;
        if (tieneVariantes)
        {
            if (variantePequena) variantePequena.SetActive(tamano == TamanoRaqueta.Pequena);
            if (varianteNormal) varianteNormal.SetActive(tamano == TamanoRaqueta.Normal);
            if (varianteGrande) varianteGrande.SetActive(tamano == TamanoRaqueta.Grande);
        }
        else if (_visualRaiz)
        {
            // Respaldo limpio si el prefab antiguo aún no se regeneró en el Editor
            float escala = tamano switch
            {
                TamanoRaqueta.Pequena => 0.78f,
                TamanoRaqueta.Grande => 1.30f,
                _ => 1.0f
            };
            _visualRaiz.transform.localScale = new Vector3(escala, escala, 1f);
        }

        if (_col)
        {
            switch (tamano)
            {
                case TamanoRaqueta.Pequena:
                    _col.transform.localPosition = PosAreaPequena;
                    _col.size = TamanoAreaPequena;
                    break;
                case TamanoRaqueta.Grande:
                    _col.transform.localPosition = PosAreaGrande;
                    _col.size = TamanoAreaGrande;
                    break;
                default:
                    _col.transform.localPosition = PosAreaNormal;
                    _col.size = TamanoAreaNormal;
                    break;
            }
        }
    }

    public void ActualizarReferencias(IHand mano, Transform anchorMando)
    {
        AsegurarRastreador();
        _rastreador.ActualizarReferencias(mano, anchorMando);
    }

    public void Recalibrar()
    {
        _rastreador = new RastreadorManoXR(lado, modoRaqueta: true);
        _rastreador.Recalibrar();
        if (_golpe) _golpe.EstablecerLado(lado);
    }

    public void EstablecerVisible(bool visible)
    {
        _visible = visible;
        AplicarVisibilidad(_visible && _tienePose);
    }

    void LateUpdate()
    {
        AsegurarRastreador();
        if (!_rastreador.IntentarObtenerPose(out Vector3 pos, out Quaternion rot))
        {
            _tienePose = false;
            AplicarVisibilidad(false);
            return;
        }

        _tienePose = true;
        transform.SetPositionAndRotation(pos, rot);
        AplicarVisibilidad(_visible);
    }

    void AplicarVisibilidad(bool mostrar)
    {
        if (_visualRaiz && _visualRaiz.activeSelf != mostrar)
            _visualRaiz.SetActive(mostrar);
        if (_col && _col.enabled != mostrar)
            _col.enabled = mostrar;
    }
}
