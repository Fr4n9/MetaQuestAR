using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEngine;

public class PaloMano : MonoBehaviour
{
    public Handedness lado = Handedness.Right;

    IHand _mano;
    Transform _anchorMando;

    bool _activo = true;
    bool _visible = true;
    bool _tienePose;
    float _proximaBusqueda;

    public Handedness Lado => lado;
    public bool Activo => _activo;
    public bool TienePose => _tienePose;

    void Awake()
    {
        var agarre = GetComponent<Grabbable>();
        if (agarre) agarre.enabled = false;

        var colRaiz = GetComponent<BoxCollider>();
        if (colRaiz) colRaiz.enabled = false;

        var rb = GetComponent<Rigidbody>();
        if (rb)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        BuscarManos(force: true);
        AplicarVisibilidad(false);
    }

    void OnEnable()
    {
        BuscarManos(force: true);
    }

    public void EstablecerActivo(bool activo)
    {
        _activo = activo;
        if (activo)
        {
            BuscarManos(force: true);
        }
        else
        {
            _tienePose = false;
            AplicarVisibilidad(false);
        }
    }

    public void EstablecerVisible(bool visible)
    {
        _visible = visible;
        AplicarVisibilidad(_visible && _activo && _tienePose);
    }

    public void RefrescarVisibilidad()
    {
        AplicarVisibilidad(_visible && _activo && _tienePose);
    }

    public void CambiarMano()
    {
        EstablecerMano(lado == Handedness.Right ? Handedness.Left : Handedness.Right);
    }

    public void EstablecerMano(Handedness nueva)
    {
        lado = nueva;
        _mano = null;
        _anchorMando = null;
        _tienePose = false;
        BuscarManos(force: true);
    }

    void Update()
    {
        if (!_activo || (ManoUsable(_mano) && _mano.Handedness == lado)) return;
        if (Time.time < _proximaBusqueda) return;
        _proximaBusqueda = Time.time + 0.35f;
        BuscarManos(force: false);
    }

    void LateUpdate()
    {
        if (!_activo) return;

        if (!IntentarObtenerPose(out Vector3 pos, out Quaternion rot))
        {
            _tienePose = false;
            AplicarVisibilidad(false);
            return;
        }

        _tienePose = true;
        transform.SetPositionAndRotation(pos, rot);
        AplicarVisibilidad(_visible);
    }

    void BuscarManos(bool force)
    {
        if (!force && ManoUsable(_mano) && _mano.Handedness == lado && _anchorMando) return;

        var manos = FindObjectsByType<Hand>(FindObjectsSortMode.None);
        IHand mejor = (!force && _mano != null && _mano.Handedness == lado) ? _mano : null;
        for (int i = 0; i < manos.Length; i++)
        {
            var m = manos[i];
            if (!m || !m.gameObject.activeInHierarchy || m is SyntheticHand) continue;
            if (m.Handedness != lado) continue;
            if (mejor == null || (!ManoUsable(mejor) && ManoUsable(m)))
                mejor = m;
        }
        _mano = mejor;

        string anchorNombre = lado == Handedness.Left ? "LeftHandAnchor" : "RightHandAnchor";
        if (!_anchorMando || force)
        {
            var anchor = GameObject.Find(anchorNombre);
            _anchorMando = anchor ? anchor.transform : null;
        }
    }

    static bool ManoUsable(IHand mano)
    {
        return mano != null && mano.IsConnected && mano.IsTrackedDataValid;
    }

    bool IntentarObtenerPose(out Vector3 pos, out Quaternion rot)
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

                // Igual que RaquetaMano: el palo sale recto como prolongación de los dedos (+Y)
                pos = Vector3.Lerp(wrist.position, middle1.position, 0.65f);
                rot = Quaternion.LookRotation(normalPalma, dirDedos);
                return true;
            }
        }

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
                float signo = lado == Handedness.Left ? -1f : 1f;
                pos = cam.transform.position + cam.transform.forward * 0.45f + cam.transform.right * (0.22f * signo);
                rot = Quaternion.LookRotation(cam.transform.forward, Vector3.up) * Quaternion.Euler(115f, 0f, 0f);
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
        var renderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (!renderers[i] || !renderers[i].gameObject.activeInHierarchy) continue;
            if (renderers[i].enabled != mostrar)
                renderers[i].enabled = mostrar;
        }

        var cols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            if (!cols[i] || !cols[i].isTrigger || !cols[i].gameObject.activeInHierarchy) continue;
            if (cols[i].enabled != mostrar)
                cols[i].enabled = mostrar;
        }
    }
}
