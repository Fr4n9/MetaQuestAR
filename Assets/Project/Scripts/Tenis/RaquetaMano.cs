using Oculus.Interaction.Input;
using UnityEngine;

public class RaquetaMano : MonoBehaviour
{
    public Handedness lado = Handedness.Right;

    [Header("Referencias Prefab")]
    public GameObject visualRaiz;
    public Collider triggerCol;
    public GolpeRaqueta golpeRaqueta;

    IHand _mano;
    Transform _anchorMando;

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

        if (_golpe) _golpe.EstablecerLado(lado);
        AplicarVisibilidad(false);
    }

    public void Configurar(Handedness handedness, IHand mano, Transform anchorMando)
    {
        lado = handedness;
        _mano = mano;
        _anchorMando = anchorMando;
        if (_golpe) _golpe.EstablecerLado(lado);
    }

    public void ActualizarReferencias(IHand mano, Transform anchorMando)
    {
        if (mano != null) _mano = mano;
        if (anchorMando) _anchorMando = anchorMando;
    }

    public void EstablecerVisible(bool visible)
    {
        _visible = visible;
        AplicarVisibilidad(_visible && _tienePose);
    }

    void LateUpdate()
    {
        if (!IntentarObtenerPoseMano(out Vector3 pos, out Quaternion rot))
        {
            _tienePose = false;
            AplicarVisibilidad(false);
            return;
        }

        _tienePose = true;
        transform.SetPositionAndRotation(pos, rot);
        AplicarVisibilidad(_visible);
    }

    bool IntentarObtenerPoseMano(out Vector3 pos, out Quaternion rot)
    {
        if (_mano != null && _mano.IsConnected && _mano.IsTrackedDataValid &&
            _mano.GetJointPose(HandJointId.HandWristRoot, out Pose wrist) &&
            _mano.GetJointPose(HandJointId.HandMiddle1, out Pose middle1))
        {
            Vector3 dirDedos = middle1.position - wrist.position;
            if (dirDedos.sqrMagnitude > 0.0004f)
            {
                dirDedos.Normalize();
                Vector3 normalPalma = wrist.rotation * Vector3.up;

                if (_mano.GetJointPose(HandJointId.HandIndex1, out Pose index1) &&
                    _mano.GetJointPose(HandJointId.HandPinky1, out Pose pinky1))
                {
                    Vector3 lat = index1.position - pinky1.position;
                    Vector3 normal = Vector3.Cross(dirDedos, lat);
                    if (lado == Handedness.Left) normal = -normal;
                    if (normal.sqrMagnitude > 0.0001f) normalPalma = normal.normalized;
                }

                // Alinea el mango (+Y) con los dedos y la cara de las cuerdas (+Z) con la palma
                pos = Vector3.Lerp(wrist.position, middle1.position, 0.65f);
                rot = Quaternion.LookRotation(normalPalma, dirDedos);
                return true;
            }
        }

        // Respaldo con mando Touch cuando no hay Hand Tracking activo
        OVRInput.Controller ctrl = lado == Handedness.Left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
        if (_anchorMando && OVRInput.IsControllerConnected(ctrl))
        {
            pos = _anchorMando.position + _anchorMando.forward * 0.03f;
            rot = _anchorMando.rotation * Quaternion.Euler(45f, 0f, 0f);
            return true;
        }

#if UNITY_EDITOR
        if (!UnityEngine.XR.XRSettings.isDeviceActive)
        {
            var cam = Camera.main;
            if (cam)
            {
                float ladoSigno = lado == Handedness.Left ? -1f : 1f;
                pos = cam.transform.position + cam.transform.forward * 0.45f + cam.transform.right * (0.22f * ladoSigno);
                rot = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
                return true;
            }
        }
#endif

        pos = Vector3.zero;
        rot = Quaternion.identity;
        return false;
    }

    void AplicarVisibilidad(bool mostrar)
    {
        if (_visualRaiz && _visualRaiz.activeSelf != mostrar)
            _visualRaiz.SetActive(mostrar);
        if (_col && _col.enabled != mostrar)
            _col.enabled = mostrar;
    }
}
