using System.Collections.Generic;
using Oculus.Interaction.Input;
using UnityEngine;

/// <summary>
/// Rastreador robusto para manos (IHand / OVRHand / mando Touch) con lista completa
/// de candidatos por lado, recuperación inmediata tras perder tracking (p. ej. detrás de
/// la espalda) y periodo de gracia breve anti-parpadeo.
/// Compartido por RaquetaMano (Tenis), GuanteBoxeo (Boxeo / PVP) y PaloMano (Golf).
/// </summary>
public class RastreadorManoXR
{
    public enum ModoAnclaje
    {
        Raqueta,
        Guante,
        PaloGolf
    }

    const float PeriodoGraciaPose = 0.35f;

    readonly Handedness _lado;
    readonly ModoAnclaje _modo;

    readonly List<IHand> _manos = new();
    IHand _ultimaManoActiva;
    Transform _anchorMando;
    Transform _trackingSpace;
    OVRPlugin.HandState _ovrHandState;

    Vector3 _ultimaPos;
    Quaternion _ultimaRot = Quaternion.identity;
    float _ultimoTiempoPose = -999f;
    float _proximaBusqueda;
    bool _busquedaInicialHecha;

    public bool TienePoseReciente => (Time.time - _ultimoTiempoPose) <= PeriodoGraciaPose;

    public RastreadorManoXR(Handedness lado, bool modoRaqueta)
        : this(lado, modoRaqueta ? ModoAnclaje.Raqueta : ModoAnclaje.Guante)
    {
    }

    public RastreadorManoXR(Handedness lado, ModoAnclaje modo)
    {
        _lado = lado;
        _modo = modo;
    }

    public void ActualizarReferencias(IHand mano, Transform anchorMando)
    {
        if (mano != null && mano.Handedness == _lado && !(mano is SyntheticHand))
            AgregarCandidataMano(mano, alPrincipio: false);
        if (anchorMando)
            _anchorMando = anchorMando;
    }

    public void Recalibrar()
    {
        _manos.Clear();
        _ultimaManoActiva = null;
        _anchorMando = null;
        _trackingSpace = null;
        _ultimoTiempoPose = -999f;
        _proximaBusqueda = 0f;
        _busquedaInicialHecha = false;
        BuscarFuentes(forzar: true);
    }

    public bool IntentarObtenerPose(out Vector3 pos, out Quaternion rot)
    {
        if (!_busquedaInicialHecha)
        {
            _busquedaInicialHecha = true;
            BuscarFuentes(forzar: true);
        }

        // 1. Probar todas las fuentes activas de hand tracking (IHand y lectura directa de OVRPlugin)
        if (IntentarDesdeFuentesCacheadas(out pos, out rot))
        {
            RegistrarPose(pos, rot);
            return true;
        }

        // 2. Si ninguna fuente cacheada da pose ahora, re-escanear la escena periódicamente
        if (Time.time >= _proximaBusqueda)
        {
            _proximaBusqueda = Time.time + 0.35f;
            BuscarFuentes(forzar: false);

            if (IntentarDesdeFuentesCacheadas(out pos, out rot))
            {
                RegistrarPose(pos, rot);
                return true;
            }
        }

        // 3. Respaldo con mando Touch únicamente si el controlador está activo y con posición trackeada
        if (IntentarPoseMandoTouch(out pos, out rot))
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
                if (_modo == ModoAnclaje.PaloGolf)
                {
                    Vector3 frente = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                    if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
                    frente.Normalize();
                    Vector3 der = Vector3.Cross(Vector3.up, frente).normalized;
                    pos = cam.transform.position + frente * 0.48f + der * (0.20f * signo) + Vector3.down * 0.45f;
                    rot = Quaternion.LookRotation(frente, Vector3.up);
                }
                else
                {
                    pos = cam.transform.position + cam.transform.forward * 0.45f + cam.transform.right * (0.22f * signo);
                    rot = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
                }
                RegistrarPose(pos, rot);
                return true;
            }
        }
#endif

        // 4. Periodo de gracia breve para evitar parpadeos si el tracking duda unos milisegundos
        if (_ultimoTiempoPose > 0f && (Time.time - _ultimoTiempoPose) <= PeriodoGraciaPose)
        {
            pos = _ultimaPos;
            rot = _ultimaRot;
            return true;
        }

        pos = Vector3.zero;
        rot = Quaternion.identity;
        return false;
    }

    bool IntentarDesdeFuentesCacheadas(out Vector3 pos, out Quaternion rot)
    {
        if (_ultimaManoActiva != null && IntentarPoseIHand(_ultimaManoActiva, out pos, out rot))
            return true;

        for (int i = 0; i < _manos.Count; i++)
        {
            var m = _manos[i];
            if (m == null || ReferenceEquals(m, _ultimaManoActiva)) continue;
            if (IntentarPoseIHand(m, out pos, out rot))
            {
                _ultimaManoActiva = m;
                return true;
            }
        }

        if (IntentarPoseOVRPlugin(out pos, out rot))
            return true;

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

    void AgregarCandidataMano(IHand mano, bool alPrincipio)
    {
        if (mano == null) return;
        for (int i = 0; i < _manos.Count; i++)
        {
            if (ReferenceEquals(_manos[i], mano))
                return;
        }

        if (alPrincipio) _manos.Insert(0, mano);
        else _manos.Add(mano);
    }

    static bool EsProbableManoDeMando(Component comp)
    {
        Transform t = comp ? comp.transform : null;
        while (t)
        {
            string n = t.name;
            if (n.IndexOf("Controller", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Synthetic", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            t = t.parent;
        }
        return false;
    }

    void BuscarFuentes(bool forzar)
    {
        // 1. Recolectar TODOS los Oculus.Interaction.Input.Hand activos no sintéticos de este lado,
        //    priorizando los de hand tracking real por delante de los derivados de mando.
        if (forzar)
            _manos.Clear();
        else
            _manos.RemoveAll(m => m == null || (m is Object o && !o));

        var manos = Object.FindObjectsByType<Hand>(FindObjectsSortMode.None);
        for (int i = 0; i < manos.Length; i++)
        {
            var m = manos[i];
            if (!m || !m.gameObject.activeInHierarchy || m is SyntheticHand) continue;
            if (m.Handedness != _lado) continue;
            if (!EsProbableManoDeMando(m))
                AgregarCandidataMano(m, alPrincipio: true);
        }
        for (int i = 0; i < manos.Length; i++)
        {
            var m = manos[i];
            if (!m || !m.gameObject.activeInHierarchy || m is SyntheticHand) continue;
            if (m.Handedness != _lado) continue;
            if (EsProbableManoDeMando(m))
                AgregarCandidataMano(m, alPrincipio: false);
        }

        // 2. Anchor del OVRCameraRig (solo para mandos Touch reales) y trackingSpace
        if (!_anchorMando || forzar)
        {
            string nombreAnchor = _lado == Handedness.Left ? "LeftHandAnchor" : "RightHandAnchor";
            var go = GameObject.Find(nombreAnchor);
            if (go) _anchorMando = go.transform;
        }

        if (!_trackingSpace || forzar)
        {
            var rig = Object.FindFirstObjectByType<OVRCameraRig>();
            if (rig && rig.trackingSpace) _trackingSpace = rig.trackingSpace;
            else if (_anchorMando && _anchorMando.parent) _trackingSpace = _anchorMando.parent;
        }
    }

    bool IntentarPoseIHand(IHand mano, out Vector3 pos, out Quaternion rot)
    {
        if (mano is Behaviour beh && (!beh || !beh.isActiveAndEnabled))
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            return false;
        }

        if (mano != null && mano.IsConnected && mano.IsTrackedDataValid)
        {
            // Nivel 1: articulaciones de muñeca y palma (precisión máxima)
            if (mano.GetJointPose(HandJointId.HandWristRoot, out Pose wrist) &&
                mano.GetJointPose(HandJointId.HandMiddle1, out Pose middle1))
            {
                Vector3 dir = middle1.position - wrist.position;
                if (dir.sqrMagnitude > 0.0004f)
                {
                    dir.Normalize();
                    Vector3 palmNormal = wrist.rotation * Vector3.up;

                    if (mano.GetJointPose(HandJointId.HandIndex1, out Pose index1) &&
                        mano.GetJointPose(HandJointId.HandPinky1, out Pose pinky1))
                    {
                        Vector3 lat = index1.position - pinky1.position;
                        Vector3 normal = Vector3.Cross(dir, lat);
                        if (_lado == Handedness.Left) normal = -normal;
                        if (normal.sqrMagnitude > 0.0001f) palmNormal = normal.normalized;
                    }

                    CalcularPoseDesdeArticulaciones(wrist.position, middle1.position, dir, palmNormal, out pos, out rot);
                    return true;
                }
            }

            // Nivel 2: si las articulaciones aún no están listas pero la raíz de la mano sí tiene pose válida
            if (mano.GetRootPose(out Pose rootPose))
            {
                AplicarOffsetDesdeRoot(rootPose.position, rootPose.rotation, out pos, out rot);
                return true;
            }
        }

        pos = Vector3.zero;
        rot = Quaternion.identity;
        return false;
    }

    void CalcularPoseDesdeArticulaciones(
        Vector3 wristPos,
        Vector3 middlePos,
        Vector3 dir,
        Vector3 palmNormal,
        out Vector3 pos,
        out Quaternion rot)
    {
        switch (_modo)
        {
            case ModoAnclaje.Raqueta:
                pos = Vector3.Lerp(wristPos, middlePos, 0.65f);
                rot = Quaternion.LookRotation(palmNormal, dir);
                break;

            case ModoAnclaje.PaloGolf:
            {
                // En postura de agarre natural (palma hacia el interior, pulgar arriba):
                // +Z = dirección dedos (dir), +Y = lado del pulgar (thumbUp) para ambas manos.
                Vector3 thumbUp = _lado == Handedness.Right
                    ? Vector3.Cross(palmNormal, dir)
                    : Vector3.Cross(dir, palmNormal);
                if (thumbUp.sqrMagnitude < 0.0001f) thumbUp = Vector3.up;
                thumbUp.Normalize();

                pos = Vector3.Lerp(wristPos, middlePos, 0.70f);
                rot = Quaternion.LookRotation(dir, thumbUp);
                break;
            }

            default:
            {
                Vector3 centro = Vector3.Lerp(wristPos, middlePos, 0.78f);
                pos = centro + dir * 0.015f;
                rot = Quaternion.LookRotation(dir, palmNormal);
                break;
            }
        }
    }

    bool IntentarPoseOVRPlugin(out Vector3 pos, out Quaternion rot)
    {
        OVRPlugin.Hand handType = _lado == Handedness.Left ? OVRPlugin.Hand.HandLeft : OVRPlugin.Hand.HandRight;
        if (OVRPlugin.GetHandState(OVRPlugin.Step.Render, handType, ref _ovrHandState) &&
            (_ovrHandState.Status & OVRPlugin.HandStatus.HandTracked) != 0)
        {
            if (!_trackingSpace)
            {
                var rig = Object.FindFirstObjectByType<OVRCameraRig>();
                if (rig && rig.trackingSpace) _trackingSpace = rig.trackingSpace;
                else if (_anchorMando && _anchorMando.parent) _trackingSpace = _anchorMando.parent;
            }
            Transform ts = _trackingSpace;

            // OpenXR hand skeleton: posiciones directas de articulaciones en TrackingSpace
            var bonePos = _ovrHandState.BonePositions;
            if (OVRPlugin.HandSkeletonVersion == OVRHandSkeletonVersion.OpenXR &&
                bonePos != null && bonePos.Length >= (int)OVRPlugin.BoneId.XRHand_Max)
            {
                Vector3 wrist = bonePos[(int)OVRPlugin.BoneId.XRHand_Wrist].FromFlippedZVector3f();
                Vector3 index1 = bonePos[(int)OVRPlugin.BoneId.XRHand_IndexProximal].FromFlippedZVector3f();
                Vector3 middle1 = bonePos[(int)OVRPlugin.BoneId.XRHand_MiddleProximal].FromFlippedZVector3f();
                Vector3 pinky1 = bonePos[(int)OVRPlugin.BoneId.XRHand_LittleProximal].FromFlippedZVector3f();

                if (ts)
                {
                    wrist = ts.TransformPoint(wrist);
                    index1 = ts.TransformPoint(index1);
                    middle1 = ts.TransformPoint(middle1);
                    pinky1 = ts.TransformPoint(pinky1);
                }

                Vector3 dir = middle1 - wrist;
                if (dir.sqrMagnitude > 0.0004f)
                {
                    dir.Normalize();
                    Vector3 lat = index1 - pinky1;
                    Vector3 normal = Vector3.Cross(dir, lat);
                    if (_lado == Handedness.Left) normal = -normal;
                    Vector3 palmNormal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;

                    CalcularPoseDesdeArticulaciones(wrist, middle1, dir, palmNormal, out pos, out rot);
                    return true;
                }
            }

            // Respaldo con RootPose directo de OVRPlugin convertido a espacio de mundo
            Vector3 rootPos = _ovrHandState.RootPose.Position.FromFlippedZVector3f();
            Quaternion rootRot = _ovrHandState.RootPose.Orientation.FromFlippedZQuatf();
            if (ts)
            {
                rootPos = ts.TransformPoint(rootPos);
                rootRot = ts.rotation * rootRot;
            }

            if (rootPos.sqrMagnitude > 1e-6f)
            {
                AplicarOffsetDesdeRoot(rootPos, rootRot, out pos, out rot);
                return true;
            }
        }

        pos = Vector3.zero;
        rot = Quaternion.identity;
        return false;
    }

    bool IntentarPoseMandoTouch(out Vector3 pos, out Quaternion rot)
    {
        if (!_anchorMando)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            return false;
        }

        OVRInput.Controller ctrl = _lado == Handedness.Left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
        bool mandoConectado = OVRInput.IsControllerConnected(ctrl);
        bool mandoTrackeado = mandoConectado && OVRInput.GetControllerPositionTracked(ctrl);
        bool mandoActivo = (OVRInput.GetActiveController() & ctrl) != 0 || !OVRPlugin.GetHandTrackingEnabled();

        if (mandoTrackeado && mandoActivo)
        {
            switch (_modo)
            {
                case ModoAnclaje.Raqueta:
                    pos = _anchorMando.position + _anchorMando.forward * 0.03f;
                    rot = _anchorMando.rotation * Quaternion.Euler(45f, 0f, 0f);
                    break;
                case ModoAnclaje.PaloGolf:
                    pos = _anchorMando.position;
                    rot = _anchorMando.rotation;
                    break;
                default:
                    pos = _anchorMando.position + _anchorMando.forward * 0.03f;
                    rot = _anchorMando.rotation;
                    break;
            }
            return true;
        }

        pos = Vector3.zero;
        rot = Quaternion.identity;
        return false;
    }

    void AplicarOffsetDesdeRoot(Vector3 basePos, Quaternion baseRot, out Vector3 pos, out Quaternion rot)
    {
        switch (_modo)
        {
            case ModoAnclaje.Raqueta:
                pos = basePos + (baseRot * Vector3.forward) * 0.04f;
                rot = baseRot * Quaternion.Euler(65f, 0f, 0f);
                break;
            case ModoAnclaje.PaloGolf:
                pos = basePos + (baseRot * Vector3.forward) * 0.05f;
                rot = baseRot;
                break;
            default:
                pos = basePos + (baseRot * Vector3.forward) * 0.06f;
                rot = baseRot;
                break;
        }
    }
}
