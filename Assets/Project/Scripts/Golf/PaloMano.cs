using System;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using Oculus.Interaction.Input;
using UnityEngine;

/// <summary>
/// Convierte el palo de golf en una extensión directa de la mano elegida (derecha o izquierda),
/// análogo a RaquetaMano en Tenis, usando RastreadorManoXR y compensando el pivote del grip.
/// </summary>
public class PaloMano : MonoBehaviour
{
    [Header("Mano del palo")]
    public Handedness lado = Handedness.Right;

    [Header("Ajuste de agarre (espacio local del prefab Palo)")]
    public Vector3 puntoGripLocal = new Vector3(-0.322f, 0.855f, -0.563f);
    public Vector3 offsetPosicionMano = Vector3.zero;
    public Vector3 offsetRotacionDerecha = new Vector3(90f, 0f, 180f);
    public Vector3 offsetRotacionIzquierda = new Vector3(90f, 0f, 180f);

    [Header("Referencias")]
    public SelectorPalo selectorPalo;
    public GolpePalo golpePalo;
    public Collider colliderCabeza;

    RastreadorManoXR _rastreador;
    bool _tienePose;
    bool _visible = true;
    bool _mostrandoActualmente = true;

    public Handedness Lado => lado;
    public bool TienePose => _tienePose;

    public event Action<Handedness> OnManoCambiada;

    void Awake()
    {
        if (!selectorPalo) selectorPalo = GetComponent<SelectorPalo>();
        if (!golpePalo) golpePalo = GetComponentInChildren<GolpePalo>(true);
        if (!colliderCabeza && golpePalo) colliderCabeza = golpePalo.GetComponent<Collider>();

        DesactivarSistemaAgarreAntiguo();
        AsegurarRastreador();

        if (golpePalo)
            golpePalo.controladoExternamente = true;

        AplicarVisibilidad(false, forzar: true);
    }

    void OnEnable()
    {
        if (selectorPalo)
            selectorPalo.OnPaloCambiado += AlCambiarPalo;

        _tienePose = false;
        if (golpePalo)
        {
            golpePalo.controladoExternamente = true;
            golpePalo.ReiniciarVelocidad();
        }
        AplicarVisibilidad(false, forzar: true);
    }

    void OnDisable()
    {
        if (selectorPalo)
            selectorPalo.OnPaloCambiado -= AlCambiarPalo;

        _tienePose = false;
        if (golpePalo)
            golpePalo.ReiniciarVelocidad();
    }

    void DesactivarSistemaAgarreAntiguo()
    {
        var grabbable = GetComponent<Grabbable>();
        if (grabbable) grabbable.enabled = false;

        var handGrab = GetComponent<HandGrabInteractable>();
        if (handGrab) handGrab.enabled = false;

        var grab = GetComponent<GrabInteractable>();
        if (grab) grab.enabled = false;

        // Desactivar únicamente el BoxCollider de agarre en la raíz (no el trigger de Cabeza)
        var boxRaiz = GetComponent<BoxCollider>();
        if (boxRaiz) boxRaiz.enabled = false;

        var rb = GetComponent<Rigidbody>();
        if (rb)
        {
            rb.useGravity = false;
            rb.isKinematic = true;
        }
    }

    void AsegurarRastreador()
    {
        if (_rastreador == null)
            _rastreador = new RastreadorManoXR(lado, RastreadorManoXR.ModoAnclaje.PaloGolf);
    }

    void AlCambiarPalo(int _)
    {
        AplicarVisibilidad(_visible && _tienePose, forzar: true);
    }

    public void EstablecerMano(Handedness nuevaMano)
    {
        if (lado == nuevaMano && _rastreador != null) return;
        lado = nuevaMano;
        _rastreador = new RastreadorManoXR(lado, RastreadorManoXR.ModoAnclaje.PaloGolf);
        _tienePose = false;
        if (golpePalo) golpePalo.ReiniciarVelocidad();
        OnManoCambiada?.Invoke(lado);
    }

    public void CambiarMano()
    {
        EstablecerMano(lado == Handedness.Right ? Handedness.Left : Handedness.Right);
    }

    public void Recalibrar()
    {
        _rastreador = new RastreadorManoXR(lado, RastreadorManoXR.ModoAnclaje.PaloGolf);
        _rastreador.Recalibrar();
        _tienePose = false;
        if (golpePalo) golpePalo.ReiniciarVelocidad();
    }

    public void EstablecerVisible(bool visible)
    {
        _visible = visible;
        bool mostrar = _visible && _tienePose;
        AplicarVisibilidad(mostrar, forzar: false);
        if (!mostrar && golpePalo)
            golpePalo.ReiniciarVelocidad();
    }

    void LateUpdate()
    {
        AsegurarRastreador();
        if (!_rastreador.IntentarObtenerPose(out Vector3 posMano, out Quaternion rotMano))
        {
            if (_tienePose)
            {
                _tienePose = false;
                if (golpePalo) golpePalo.ReiniciarVelocidad();
            }
            AplicarVisibilidad(false, forzar: false);
            return;
        }

        Vector3 eulerOffset = lado == Handedness.Left ? offsetRotacionIzquierda : offsetRotacionDerecha;
        Quaternion rotPalo = rotMano * Quaternion.Euler(eulerOffset);
        Vector3 posManoAjustada = posMano + (rotMano * offsetPosicionMano);
        Vector3 gripEscalado = Vector3.Scale(puntoGripLocal, transform.localScale);
        Vector3 posPalo = posManoAjustada - (rotPalo * gripEscalado);

        bool acabaDeAparecer = !_tienePose;
        _tienePose = true;
        transform.SetPositionAndRotation(posPalo, rotPalo);
        AplicarVisibilidad(_visible, forzar: false);

        if (golpePalo)
        {
            if (acabaDeAparecer || !_visible)
                golpePalo.ReiniciarVelocidad();
            else
                golpePalo.ActualizarVelocidadManual();
        }
    }

    void AplicarVisibilidad(bool mostrar, bool forzar)
    {
        if (!forzar && _mostrandoActualmente == mostrar)
            return;

        _mostrandoActualmente = mostrar;

        var renderers = GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i])
                renderers[i].enabled = mostrar;
        }

        if (colliderCabeza)
            colliderCabeza.enabled = mostrar;
    }
}
