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
    public float tamanoVisual = 1.0f;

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

    Material _matRojo;
    Material _matNegro;
    Material _matBlanco;

    Vector3 _anteriorPos;
    Vector3 _velocidad;
    bool _tienePose;
    bool _visible = true;
    float _proximoGolpe;

    public Vector3 Velocidad => _velocidad;

    void Awake()
    {
        if (visualRaiz || transform.Find("VisualGuante"))
        {
            _visualRaiz = visualRaiz ? visualRaiz : transform.Find("VisualGuante").gameObject;
            _col = triggerCol ? triggerCol : GetComponent<SphereCollider>();
            _rb = cuerpo ? cuerpo : GetComponent<Rigidbody>();
            AjustarLadoPulgar();
            AplicarVisibilidad(false);
            return;
        }

        Construir();
    }

    void OnDestroy()
    {
        if (_matRojo) Destroy(_matRojo);
        if (_matNegro) Destroy(_matNegro);
        if (_matBlanco) Destroy(_matBlanco);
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

    void Construir()
    {
        _matRojo = CrearMaterial(new Color(0.84f, 0.12f, 0.14f, 1f), 0.58f);
        _matNegro = CrearMaterial(new Color(0.11f, 0.12f, 0.15f, 1f), 0.35f);
        _matBlanco = CrearMaterial(new Color(0.94f, 0.94f, 0.96f, 1f), 0.30f);

        _rb = gameObject.AddComponent<Rigidbody>();
        _rb.isKinematic = true;
        _rb.useGravity = false;
        _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        _col = gameObject.AddComponent<SphereCollider>();
        _col.isTrigger = true;
        _col.radius = 0.082f;
        _col.center = new Vector3(0f, 0f, 0.015f);

        _visualRaiz = new GameObject("VisualGuante");
        _visualRaiz.transform.SetParent(transform, false);
        _visualRaiz.transform.localScale = Vector3.one * tamanoVisual;

        // Cuerpo acolchado del guante (+Z apunta hacia los nudillos)
        CrearParte(PrimitiveType.Sphere, "Cuerpo", new Vector3(0f, 0.005f, 0.01f),
            Quaternion.identity, new Vector3(0.118f, 0.095f, 0.145f), _matRojo);

        // Frontal de nudillos más prominente
        CrearParte(PrimitiveType.Sphere, "Nudillos", new Vector3(0f, 0.004f, 0.048f),
            Quaternion.identity, new Vector3(0.106f, 0.082f, 0.085f), _matRojo);

        // Pulgar lateral
        CrearParte(PrimitiveType.Sphere, "Pulgar", new Vector3(-0.056f, -0.01f, 0.015f),
            Quaternion.Euler(12f, 20f, 0f), new Vector3(0.052f, 0.052f, 0.085f), _matRojo);

        // Muñequera negra y ribete blanco
        CrearParte(PrimitiveType.Cylinder, "Munequera", new Vector3(0f, 0f, -0.068f),
            Quaternion.Euler(90f, 0f, 0f), new Vector3(0.082f, 0.036f, 0.072f), _matNegro);

        CrearParte(PrimitiveType.Cylinder, "Ribete", new Vector3(0f, 0f, -0.042f),
            Quaternion.Euler(90f, 0f, 0f), new Vector3(0.087f, 0.008f, 0.077f), _matBlanco);

        AjustarLadoPulgar();
        AplicarVisibilidad(false);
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

    void CrearParte(PrimitiveType tipo, string nombre, Vector3 pos, Quaternion rot, Vector3 escala, Material mat)
    {
        var go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        go.transform.SetParent(_visualRaiz.transform, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = escala;

        var col = go.GetComponent<Collider>();
        if (col) Destroy(col);

        var mr = go.GetComponent<MeshRenderer>();
        if (mr) mr.sharedMaterial = mat;
    }

    static Material CrearMaterial(Color color, float smoothness)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        var mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        return mat;
    }
}
