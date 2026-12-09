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

    EstadoBola _estado = EstadoBola.EnSoporte;
    Vector3 _dirPasillo = Vector3.forward;
    float _instanteCambioEstado;

    public EstadoBola Estado => _estado;
    public float TiempoEnEstado => Time.time - _instanteCambioEstado;
    public Grabbable Agarre => _agarre;
    public Rigidbody Cuerpo => _rb;

    public event Action OnLanzada;

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _agarre = GetComponent<Grabbable>();
        if (transform.Find("Modelo") == null)
        {
            Debug.LogWarning("[BolaBolera] Falta el modelo visual en BolaBolera.prefab. Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
        }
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
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _rb.useGravity = false;
            _rb.constraints = RigidbodyConstraints.FreezeAll;
            _rb.isKinematic = true;
        }
    }

    public void ImpulsarDesdeCodigo(Vector3 velocidad)
    {
        _muestras.Clear();
        CambiarEstado(EstadoBola.Lanzada);

        if (_rb)
        {
            _rb.isKinematic = false;
            _rb.constraints = RigidbodyConstraints.None;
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
                    _rb.isKinematic = false;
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

    void CambiarEstado(EstadoBola nuevo)
    {
        _estado = nuevo;
        _instanteCambioEstado = Time.time;
    }
}
