using System;
using System.Collections.Generic;
using Oculus.Interaction;
using UnityEngine;

public class BolaBolera : MonoBehaviour
{
    public enum EstadoBola
    {
        EnSoporte,
        Agarrada,
        Lanzada,
        Caida
    }

    [Header("Lanzamiento")]
    public float velocidadMinimaLanzamiento = 0.55f;
    public float multiplicadorLanzamiento = 1.35f;
    public float velocidadMaxima = 9.5f;
    public float asistenciaDireccion = 0.20f;
    public float ventanaMuestreo = 0.11f;

    struct MuestraPose
    {
        public Vector3 posicion;
        public float tiempo;
    }

    readonly List<MuestraPose> _muestras = new();
    Rigidbody _rb;
    Grabbable _agarre;
    Material _matBola;
    Material _matAgujeros;
    PhysicsMaterial _matFisico;

    EstadoBola _estado = EstadoBola.EnSoporte;
    Vector3 _dirPasillo = Vector3.forward;
    float _instanteCambioEstado;

    public EstadoBola Estado => _estado;
    public float TiempoEnEstado => Time.time - _instanteCambioEstado;
    public Grabbable Agarre => _agarre;
    public Rigidbody Cuerpo => _rb;

    public event Action OnLanzada;
    public event Action<Collision> OnColisionFisica;

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _agarre = GetComponent<Grabbable>();
        ConstruirVisualYMaterial();
    }

    void OnDestroy()
    {
        if (_matBola) Destroy(_matBola);
        if (_matAgujeros) Destroy(_matAgujeros);
        if (_matFisico) Destroy(_matFisico);
    }

    void ConstruirVisualYMaterial()
    {
        _matBola = CrearMaterial(new Color(0.08f, 0.28f, 0.62f, 1f), 0.85f, 0.15f);
        _matAgujeros = CrearMaterial(new Color(0.03f, 0.05f, 0.09f, 1f), 0.25f, 0f);
        _matFisico = new PhysicsMaterial("FisicaBolaBolera")
        {
            bounciness = 0.22f,
            dynamicFriction = 0.04f,
            staticFriction = 0.04f,
            bounceCombine = PhysicsMaterialCombine.Minimum,
            frictionCombine = PhysicsMaterialCombine.Minimum
        };

        var mr = GetComponent<MeshRenderer>();
        if (mr) mr.sharedMaterial = _matBola;

        var col = GetComponent<SphereCollider>();
        if (col) col.sharedMaterial = _matFisico;

        // Tres agujeros decorativos para distinguir la bola de bolos (sin colliders)
        if (!transform.Find("AgujerosBola"))
        {
            var grupo = new GameObject("AgujerosBola");
            grupo.transform.SetParent(transform, false);

            var temp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Mesh mallaCilindro = temp.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(temp);

            CrearAgujero(grupo.transform, "AgujeroPulgar", new Vector3(0f, 0.455f, -0.14f), 0.11f, mallaCilindro);
            CrearAgujero(grupo.transform, "AgujeroIndice", new Vector3(-0.11f, 0.445f, 0.12f), 0.085f, mallaCilindro);
            CrearAgujero(grupo.transform, "AgujeroMedio", new Vector3(0.11f, 0.445f, 0.12f), 0.085f, mallaCilindro);
        }
    }

    void CrearAgujero(Transform padre, string nombre, Vector3 posLocal, float diametro, Mesh malla)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        go.transform.localPosition = posLocal;
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, posLocal.normalized);
        go.transform.localScale = new Vector3(diametro, 0.04f, diametro);
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        go.AddComponent<MeshRenderer>().sharedMaterial = _matAgujeros;
    }

    public void EstablecerDireccionPasillo(Vector3 dirHorizontal)
    {
        dirHorizontal.y = 0f;
        if (dirHorizontal.sqrMagnitude > 0.001f)
            _dirPasillo = dirHorizontal.normalized;
    }

    public void ColocarEnSoporte(Vector3 posicion, Quaternion rotacion)
    {
        _muestras.Clear();
        CambiarEstado(EstadoBola.EnSoporte);

        var sonidoRebote = GetComponent<SonidoReboteBola>();
        if (sonidoRebote) sonidoRebote.SilenciarBrevemente(0.25f);

        transform.SetPositionAndRotation(posicion, rotacion);
        if (_rb)
        {
            _rb.isKinematic = false;
            _rb.useGravity = false;
            _rb.constraints = RigidbodyConstraints.FreezeAll;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
        }
    }

    public void ImpulsarDesdeCodigo(Vector3 velocidad)
    {
        _muestras.Clear();
        CambiarEstado(EstadoBola.Lanzada);

        if (_rb)
        {
            _rb.constraints = RigidbodyConstraints.None;
            _rb.isKinematic = false;
            _rb.useGravity = true;
            _rb.linearVelocity = Vector3.ClampMagnitude(velocidad, velocidadMaxima);
            Vector3 ejeGiro = Vector3.Cross(Vector3.up, velocidad.normalized);
            _rb.angularVelocity = ejeGiro * (velocidad.magnitude / 0.095f);
        }

        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirLanzamientoBola(transform.position);

        OnLanzada?.Invoke();
    }

    void LateUpdate()
    {
        if (!_agarre) return;

        bool agarrada = _agarre.SelectingPointsCount > 0;
        if (agarrada)
        {
            if (_estado != EstadoBola.Agarrada)
            {
                _muestras.Clear();
                CambiarEstado(EstadoBola.Agarrada);
                if (_rb)
                {
                    _rb.constraints = RigidbodyConstraints.None;
                    _rb.useGravity = true;
                }
            }

            RegistrarMuestra();
            return;
        }

        if (_estado == EstadoBola.Agarrada)
            ProcesarSoltado();
    }

    void RegistrarMuestra()
    {
        float ahora = Time.time;
        _muestras.Add(new MuestraPose { posicion = transform.position, tiempo = ahora });

        while (_muestras.Count > 2 && ahora - _muestras[0].tiempo > ventanaMuestreo)
            _muestras.RemoveAt(0);
    }

    void ProcesarSoltado()
    {
        Vector3 vel = CalcularVelocidadSuavizada();
        _muestras.Clear();

        if (_rb)
        {
            _rb.constraints = RigidbodyConstraints.None;
            _rb.isKinematic = false;
            _rb.useGravity = true;
        }

        float rapidez = vel.magnitude;
        if (rapidez < velocidadMinimaLanzamiento)
        {
            if (_rb) _rb.linearVelocity = vel;
            CambiarEstado(EstadoBola.Caida);
            return;
        }

        Vector3 velSalida = vel * multiplicadorLanzamiento;
        Vector3 horiz = new Vector3(velSalida.x, 0f, velSalida.z);
        if (horiz.sqrMagnitude > 0.04f && _dirPasillo.sqrMagnitude > 0.5f)
        {
            Vector3 horizNorm = horiz.normalized;
            if (Vector3.Dot(horizNorm, _dirPasillo) > 0.55f)
            {
                Vector3 asistida = Vector3.Slerp(horizNorm, _dirPasillo, asistenciaDireccion);
                horiz = asistida * horiz.magnitude;
                velSalida.x = horiz.x;
                velSalida.z = horiz.z;
            }
        }

        velSalida.y = Mathf.Clamp(velSalida.y, -2.5f, 2.2f);
        velSalida = Vector3.ClampMagnitude(velSalida, velocidadMaxima);

        if (_rb)
        {
            _rb.linearVelocity = velSalida;
            Vector3 dirHoriz = new Vector3(velSalida.x, 0f, velSalida.z);
            if (dirHoriz.sqrMagnitude > 0.01f)
            {
                Vector3 eje = Vector3.Cross(Vector3.up, dirHoriz.normalized);
                _rb.angularVelocity = eje * (dirHoriz.magnitude / 0.095f);
            }
        }

        CambiarEstado(EstadoBola.Lanzada);

        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirLanzamientoBola(transform.position);

        OnLanzada?.Invoke();
    }

    Vector3 CalcularVelocidadSuavizada()
    {
        if (_muestras.Count < 2) return Vector3.zero;

        Vector3 sumaVel = Vector3.zero;
        float pesoTotal = 0f;

        for (int i = 1; i < _muestras.Count; i++)
        {
            float dt = _muestras[i].tiempo - _muestras[i - 1].tiempo;
            if (dt <= 0.0005f) continue;

            Vector3 v = (_muestras[i].posicion - _muestras[i - 1].posicion) / dt;
            if (v.magnitude > 16f) continue;

            float peso = i;
            sumaVel += v * peso;
            pesoTotal += peso;
        }

        return pesoTotal > 0f ? sumaVel / pesoTotal : Vector3.zero;
    }

    void OnCollisionEnter(Collision colision)
    {
        if (_estado == EstadoBola.Lanzada)
            OnColisionFisica?.Invoke(colision);
    }

    void CambiarEstado(EstadoBola nuevo)
    {
        _estado = nuevo;
        _instanteCambioEstado = Time.time;
    }

    static Material CrearMaterial(Color color, float smoothness, float metallic)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        var mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        return mat;
    }
}
