using Oculus.Interaction.Input;
using UnityEngine;

/// <summary>
/// Rastreador robusto para manos (IHand / OVRHand / Touch / HandAnchor) con
/// búsqueda automática, fallbacks por confianza media y periodo de gracia anti-parpadeo.
/// Compartido por RaquetaMano (Tenis) y GuanteBoxeo (Boxeo / PVP).
/// </summary>
public class RastreadorManoXR
{
    readonly Handedness _lado;
    readonly bool _modoRaqueta;

    IHand _mano;
    OVRHand _ovrHand;
    Transform _anchorMando;

    Vector3 _ultimaPos;
    Quaternion _ultimaRot = Quaternion.identity;
    float _ultimoTiempoPose = -999f;
    float _proximaBusqueda;

    public bool TienePoseReciente => (Time.time - _ultimoTiempoPose) <= 0.45f;

    public RastreadorManoXR(Handedness lado, bool modoRaqueta)
    {
        _lado = lado;
        _modoRaqueta = modoRaqueta;
    }

    public void ActualizarReferencias(IHand mano, Transform anchorMando)
    {
        if (mano != null && mano.Handedness == _lado)
            _mano = mano;
        if (anchorMando)
            _anchorMando = anchorMando;
    }

    public void Recalibrar()
    {
        _mano = null;
        _ovrHand = null;
        _anchorMando = null;
        _proximaBusqueda = 0f;
        BuscarFuentes(forzar: true);
    }

    public bool IntentarObtenerPose(out Vector3 pos, out Quaternion rot)
    {
        if (IntentarPoseIHand(_mano, out pos, out rot) ||
            IntentarPoseOVRHand(_ovrHand, out pos, out rot))
        {
            RegistrarPose(pos, rot);
            return true;
        }

        // Si las referencias actuales no están dando pose, re-escanear todas las manos de la escena
        if (Time.time >= _proximaBusqueda)
        {
            _proximaBusqueda = Time.time + 0.35f;
            BuscarFuentes(forzar: false);

            if (IntentarPoseIHand(_mano, out pos, out rot) ||
                IntentarPoseOVRHand(_ovrHand, out pos, out rot))
            {
                RegistrarPose(pos, rot);
                return true;
            }
        }

        // Respaldo con mando Touch o HandAnchor cuando OVR tiene hand tracking/mando activo
        if (IntentarPoseAnchorOMando(out pos, out rot))
        {
            RegistrarPose(pos, rot);
            return true;
        }

#if UNITY_EDITOR
        if (!UnityEngine.XR.XRSettings.isDeviceActive)
        {
            var cam = Camera.main;
            if (cam)
            {
                float signo = _lado == Handedness.Left ? -1f : 1f;
                pos = cam.transform.position + cam.transform.forward * 0.45f + cam.transform.right * (0.22f * signo);
                rot = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
                RegistrarPose(pos, rot);
                return true;
            }
        }
#endif

        // Periodo de gracia breve (~0.45 s) para evitar parpadeos si el tracking duda un instante
        if (_ultimoTiempoPose > 0f && (Time.time - _ultimoTiempoPose) <= 0.45f)
        {
            pos = _ultimaPos;
            rot = _ultimaRot;
            return true;
        }

        pos = Vector3.zero;
        rot = Quaternion.identity;
        return false;
    }

    void RegistrarPose(Vector3 pos, Quaternion rot)
    {
        _ultimaPos = pos;
        _ultimaRot = rot;
        _ultimoTiempoPose = Time.time;
    }

    void BuscarFuentes(bool forzar)
    {
        // 1. Buscar todos los Oculus.Interaction.Input.Hand y quedarse con el que realmente entregue pose válida
        var manos = Object.FindObjectsByType<Hand>(FindObjectsSortMode.None);
        IHand candidataPose = null;
        IHand candidataConectada = null;

        for (int i = 0; i < manos.Length; i++)
        {
            var m = manos[i];
            if (!m || !m.gameObject.activeInHierarchy || m is SyntheticHand) continue;
            if (m.Handedness != _lado) continue;

            if (IntentarPoseIHand(m, out _, out _))
            {
                candidataPose = m;
                break;
            }
            if (candidataConectada == null && m.IsConnected)
                candidataConectada = m;
            if (forzar && _mano == null)
                _mano = m;
        }

        if (candidataPose != null) _mano = candidataPose;
        else if (candidataConectada != null) _mano = candidataConectada;

        // 2. Buscar OVRHand (Meta XR SDK) como respaldo directo ante confianza media/baja
        var ovrHands = Object.FindObjectsByType<OVRHand>(FindObjectsSortMode.None);
        OVRHand mejorOvr = null;
        for (int i = 0; i < ovrHands.Length; i++)
        {
            var oh = ovrHands[i];
            if (!oh || !oh.gameObject.activeInHierarchy) continue;

            var skelType = ((OVRSkeleton.IOVRSkeletonDataProvider)oh).GetSkeletonType();
            bool esIzq = skelType == OVRSkeleton.SkeletonType.HandLeft ||
                         skelType == OVRSkeleton.SkeletonType.XRHandLeft ||
                         oh.name.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool esDer = skelType == OVRSkeleton.SkeletonType.HandRight ||
                         skelType == OVRSkeleton.SkeletonType.XRHandRight ||
                         oh.name.IndexOf("Right", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool coincide = _lado == Handedness.Left ? esIzq : esDer;
            if (!coincide) continue;

            if (oh.IsTracked)
            {
                mejorOvr = oh;
                break;
            }
            if (mejorOvr == null)
                mejorOvr = oh;
        }
        if (mejorOvr != null) _ovrHand = mejorOvr;

        // 3. Anchor del OVRCameraRig (RightHandAnchor / LeftHandAnchor)
        if (!_anchorMando || forzar)
        {
            string nombreAnchor = _lado == Handedness.Left ? "LeftHandAnchor" : "RightHandAnchor";
            var go = GameObject.Find(nombreAnchor);
            if (go) _anchorMando = go.transform;
        }
    }

    bool IntentarPoseIHand(IHand mano, out Vector3 pos, out Quaternion rot)
    {
        if (mano != null && mano.IsConnected)
        {
            // Nivel 1: articulaciones de muñeca y palma (precisión máxima, incluso si IsTrackedDataValid parpadea)
            if (mano.GetJointPose(HandJointId.HandWristRoot, out Pose wrist) &&
                mano.GetJointPose(HandJointId.HandMiddle1, out Pose middle1))
            {
                Vector3 dir = middle1.position - wrist.position;
                if (dir.sqrMagnitude > 0.0004f)
                {
                    dir.Normalize();
                    Vector3 up = wrist.rotation * Vector3.up;

                    if (mano.GetJointPose(HandJointId.HandIndex1, out Pose index1) &&
                        mano.GetJointPose(HandJointId.HandPinky1, out Pose pinky1))
                    {
                        Vector3 lat = index1.position - pinky1.position;
                        Vector3 normal = Vector3.Cross(dir, lat);
                        if (_lado == Handedness.Left) normal = -normal;
                        if (normal.sqrMagnitude > 0.0001f) up = normal.normalized;
                    }

                    if (_modoRaqueta)
                    {
                        pos = Vector3.Lerp(wrist.position, middle1.position, 0.65f);
                        rot = Quaternion.LookRotation(up, dir);
                    }
                    else
                    {
                        Vector3 centro = Vector3.Lerp(wrist.position, middle1.position, 0.78f);
                        pos = centro + dir * 0.015f;
                        rot = Quaternion.LookRotation(dir, up);
                    }
                    return true;
                }
            }

            // Nivel 2: si las articulaciones aún no están listas pero la raíz de la mano sí tiene pose válida
            if (mano.IsTrackedDataValid && mano.GetRootPose(out Pose rootPose))
            {
                AplicarOffsetDesdeRoot(rootPose.position, rootPose.rotation, out pos, out rot);
                return true;
            }
        }

        pos = Vector3.zero;
        rot = Quaternion.identity;
        return false;
    }

    bool IntentarPoseOVRHand(OVRHand ovrHand, out Vector3 pos, out Quaternion rot)
    {
        if (ovrHand && ovrHand.IsTracked && ovrHand.IsDataValid)
        {
            Transform t = ovrHand.PointerPose ? ovrHand.PointerPose : ovrHand.transform;
            if (t)
            {
                AplicarOffsetDesdeRoot(ovrHand.transform.position, ovrHand.transform.rotation, out pos, out rot);
                return true;
            }
        }

        pos = Vector3.zero;
        rot = Quaternion.identity;
        return false;
    }

    bool IntentarPoseAnchorOMando(out Vector3 pos, out Quaternion rot)
    {
        if (!_anchorMando)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            return false;
        }

        OVRInput.Controller ctrl = _lado == Handedness.Left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
        bool mandoConectado = OVRInput.IsControllerConnected(ctrl);
        bool handTrackingActivo = OVRPlugin.GetHandTrackingEnabled() &&
                                  (_anchorMando.localPosition.sqrMagnitude > 0.0001f);

        if (mandoConectado || handTrackingActivo)
        {
            if (_modoRaqueta)
            {
                pos = _anchorMando.position + _anchorMando.forward * 0.03f;
                rot = _anchorMando.rotation * Quaternion.Euler(45f, 0f, 0f);
            }
            else
            {
                pos = _anchorMando.position + _anchorMando.forward * 0.03f;
                rot = _anchorMando.rotation;
            }
            return true;
        }

        pos = Vector3.zero;
        rot = Quaternion.identity;
        return false;
    }

    void AplicarOffsetDesdeRoot(Vector3 basePos, Quaternion baseRot, out Vector3 pos, out Quaternion rot)
    {
        if (_modoRaqueta)
        {
            pos = basePos + (baseRot * Vector3.forward) * 0.04f;
            rot = baseRot * Quaternion.Euler(65f, 0f, 0f);
        }
        else
        {
            pos = basePos + (baseRot * Vector3.forward) * 0.06f;
            rot = baseRot;
        }
    }
}
