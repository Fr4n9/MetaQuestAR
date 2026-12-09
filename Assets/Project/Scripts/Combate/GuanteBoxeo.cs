using Oculus.Interaction.Input;
using UnityEngine;

public interface IGolpeableBoxeo
{
    void RecibirGolpe(Vector3 puntoMundo, Vector3 velocidadPuno, Handedness lado);
}

public class GuanteBoxeo : MonoBehaviour
{
    public Handedness lado = Handedness.Right;
    public float velocidadMinimaGolpe = 0.70f;
    public float enfriamientoGolpe = 0.16f;

    [Header("Referencias Prefab")]
    public GameObject visualRaiz;
    public SphereCollider triggerCol;
    public Rigidbody cuerpo;

    IHand _mano;
    Transform _anchorMando;
    MonoBehaviour _objetivoFallback;

    GameObject _visualRaiz;
    SphereCollider _col;
    Rigidbody _rb;

    Vector3 _anteriorPos;
    Vector3 _velocidad;
    bool _tienePose;
    bool _visible = true;
    float _proximoGolpe;

    public Vector3 Velocidad => _velocidad;

    void Awake()
    {
        _visualRaiz = visualRaiz ? visualRaiz : transform.Find("VisualGuante")?.gameObject;
        _col = triggerCol ? triggerCol : GetComponent<SphereCollider>();
        _rb = cuerpo ? cuerpo : GetComponent<Rigidbody>();

        if (!_visualRaiz || !_col || !_rb)
        {
            Debug.LogWarning("[GuanteBoxeo] Faltan referencias del prefab GuanteBoxeo. Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
        }

        AjustarLadoPulgar();
        AplicarVisibilidad(false);
    }

    public void Configurar(Handedness handedness, IHand mano, Transform anchorMando, MonoBehaviour objetivo = null)
    {
        lado = handedness;
        _mano = mano;
        _anchorMando = anchorMando;
        _objetivoFallback = objetivo;
        AjustarLadoPulgar();
    }

    public void ActualizarReferencias(IHand mano, Transform anchorMando, MonoBehaviour objetivo = null)
    {
        if (mano != null) _mano = mano;
        if (anchorMando) _anchorMando = anchorMando;
        if (objetivo) _objetivoFallback = objetivo;
    }

    public void EstablecerVisible(bool visible)
    {
        _visible = visible;
        AplicarVisibilidad(_visible && _tienePose);
    }

    void AjustarLadoPulgar()
    {
        if (!_visualRaiz) return;
        var pulgar = _visualRaiz.transform.Find("Pulgar");
        if (!pulgar) return;

        float signo = lado == Handedness.Right ? -1f : 1f;
        pulgar.localPosition = new Vector3(0.056f * signo, -0.01f, 0.015f);
        pulgar.localRotation = Quaternion.Euler(12f, -20f * signo, 0f);
    }

    void LateUpdate()
    {
        if (!IntentarObtenerPoseMano(out Vector3 pos, out Quaternion rot))
        {
            _tienePose = false;
            _velocidad = Vector3.zero;
            AplicarVisibilidad(false);
            return;
        }

        if (!_tienePose)
        {
            _anteriorPos = pos;
            _velocidad = Vector3.zero;
            _tienePose = true;
        }
        else
        {
            float dt = Time.deltaTime;
            if (dt > 0.0001f)
            {
                Vector3 inst = (pos - _anteriorPos) / dt;
                _anteriorPos = pos;
                if (inst.magnitude <= 18f)
                    _velocidad = Vector3.Lerp(_velocidad, inst, 0.7f);
                else
                    _velocidad = Vector3.zero;
            }
        }

        transform.SetPositionAndRotation(pos, rot);
        AplicarVisibilidad(_visible);
    }

    bool IntentarObtenerPoseMano(out Vector3 pos, out Quaternion rot)
    {
        if (_mano != null && _mano.IsConnected && _mano.IsTrackedDataValid &&
            _mano.GetJointPose(HandJointId.HandWristRoot, out Pose wrist) &&
            _mano.GetJointPose(HandJointId.HandMiddle1, out Pose middle1))
        {
            Vector3 dir = middle1.position - wrist.position;
            if (dir.sqrMagnitude > 0.0004f)
            {
                dir.Normalize();
                Vector3 centro = Vector3.Lerp(wrist.position, middle1.position, 0.78f);

                Vector3 up = wrist.rotation * Vector3.up;
                if (_mano.GetJointPose(HandJointId.HandIndex1, out Pose index1) &&
                    _mano.GetJointPose(HandJointId.HandPinky1, out Pose pinky1))
                {
                    Vector3 lat = index1.position - pinky1.position;
                    Vector3 normal = Vector3.Cross(dir, lat);
                    if (lado == Handedness.Left) normal = -normal;
                    if (normal.sqrMagnitude > 0.0001f) up = normal.normalized;
                }

                pos = centro + dir * 0.015f;
                rot = Quaternion.LookRotation(dir, up);
                return true;
            }
        }

        // Respaldo con mando Touch cuando no hay Hand Tracking activo
        OVRInput.Controller ctrl = lado == Handedness.Left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
        if (_anchorMando && OVRInput.IsControllerConnected(ctrl))
        {
            pos = _anchorMando.position + _anchorMando.forward * 0.03f;
            rot = _anchorMando.rotation;
            return true;
        }

        pos = Vector3.zero;
        rot = Quaternion.identity;
        return false;
    }

    void OnTriggerEnter(Collider otro)
    {
        if (!_visible || !_tienePose || Time.time < _proximoGolpe) return;
        if (_velocidad.magnitude < velocidadMinimaGolpe) return;

        var objetivo = otro.GetComponentInParent<IGolpeableBoxeo>();
        if (objetivo == null && _objetivoFallback is IGolpeableBoxeo fallback &&
            otro.transform.IsChildOf(_objetivoFallback.transform))
        {
            objetivo = fallback;
        }
        if (objetivo == null) return;

        _proximoGolpe = Time.time + enfriamientoGolpe;
        Vector3 punto = otro.ClosestPoint(transform.position);
        objetivo.RecibirGolpe(punto, _velocidad, lado);

        OVRInput.Controller ctrl = lado == Handedness.Left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
        float intensidad = Mathf.Clamp01(_velocidad.magnitude / 6.5f);
        OVRInput.SetControllerVibration(Mathf.Lerp(0.15f, 0.45f, intensidad), Mathf.Lerp(0.3f, 0.9f, intensidad), ctrl);
    }

    void AplicarVisibilidad(bool mostrar)
    {
        if (_visualRaiz && _visualRaiz.activeSelf != mostrar)
            _visualRaiz.SetActive(mostrar);
        if (_col && _col.enabled != mostrar)
            _col.enabled = mostrar;
    }
}
