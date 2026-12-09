using Oculus.Interaction.Input;
using UnityEngine;

public class RaquetaMano : MonoBehaviour
{
    public Handedness lado = Handedness.Right;

    [Header("Referencias Prefab")]
    public GameObject visualRaiz;
    public Collider triggerCol;
    public GolpeRaqueta golpeRaqueta;

    RastreadorManoXR _rastreador;
    GameObject _visualRaiz;
    Collider _col;
    GolpeRaqueta _golpe;
    bool _tienePose;
    bool _visible = true;

    public Handedness Lado => lado;
    public GolpeRaqueta Golpe => _golpe;
    public bool TienePose => _tienePose;

    void Awake()
    {
        _visualRaiz = visualRaiz ? visualRaiz : transform.Find("VisualRaqueta")?.gameObject;
        _col = triggerCol ? triggerCol : GetComponentInChildren<Collider>(true);
        _golpe = golpeRaqueta ? golpeRaqueta : GetComponentInChildren<GolpeRaqueta>(true);

        if (!_visualRaiz || !_col || !_golpe)
        {
            Debug.LogWarning("[RaquetaMano] Faltan referencias del prefab RaquetaMano. Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
        }

        AsegurarRastreador();
        if (_golpe) _golpe.EstablecerLado(lado);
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
