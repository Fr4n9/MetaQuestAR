using System;
using System.Collections;
using Oculus.Interaction.Input;
using UnityEngine;

/// <summary>
/// Objetivo volador del modo arcade "Defensa MR":
/// - Sale desde una pared o mueble de la sala real y vuela con curva suave hacia la zona segura delante del jugador.
/// - Implementa IGolpeableBoxeo para que GuanteBoxeo lo devuelva a puñetazos con física real.
/// - Al impactar contra RoomColliders (paredes, muebles o suelo), notifica el punto y normal para dejar
///   marcas/cráteres sobre la EffectMesh, realiza 1-2 rebotes y explota.
/// </summary>
public class DronCombate : MonoBehaviour, IGolpeableBoxeo
{
    public enum EstadoDron
    {
        Inactivo,
        VolandoHaciaJugador,
        Devuelto,
        Explotando
    }

    [Header("Referencias Prefab")]
    public Transform visualRaiz;
    public Transform aroExterior;
    public Renderer rendererNucleo;
    public SphereCollider colisionador;
    public Rigidbody cuerpo;
    public Material materialNucleoAlerta;
    public Material materialNucleoDevuelto;

    [Header("Vuelo y Devolución")]
    public float velocidadMinimaDevolucion = 7.2f;
    public float velocidadMaximaDevolucion = 15.5f;
    public float gravedadLigeraFactor = 0.45f;
    public int maxRebotesEntorno = 2;
    public float tiempoMaxDevuelto = 1.75f;
    public float margenInterceptacionExtra = 0.28f;

    EstadoDron _estado = EstadoDron.Inactivo;
    RoomColliders _roomColliders;
    Transform _cabeza;

    Vector3 _posInicio;
    Vector3 _posControl;
    Vector3 _posDestino;
    Vector3 _offsetInterceptacionLocal;
    float _duracionVuelo = 1.6f;
    float _tiempoVuelo;
    float _tiempoDevuelto;
    float _proximoImpactoPermitido;
    int _rebotesEntorno;
    int _rebotesParedMueble;

    bool _enPausa;
    Vector3 _velPausa;
    Vector3 _angVelPausa;
    bool _eraDinamicoAntesPausa;

    public EstadoDron Estado => _estado;
    public bool DisponibleEnPool => _estado == EstadoDron.Inactivo && !gameObject.activeSelf;
    public bool EnVueloHaciaJugador => _estado == EstadoDron.VolandoHaciaJugador;
    public bool EstaDevuelto => _estado == EstadoDron.Devuelto;
    public Vector3 CentroImpactoMundo => transform.position;
    public float ProgresoVuelo => _duracionVuelo > 0.01f ? Mathf.Clamp01(_tiempoVuelo / _duracionVuelo) : 0f;

    public event Action<DronCombate, float, Handedness> OnGolpeado;
    public event Action<DronCombate, Vector3, Vector3, bool, int> OnImpactoEntorno;
    public event Action<DronCombate, Vector3, int, int> OnExplotado;
    public event Action<DronCombate> OnPerdido;

    void Awake()
    {
        AsegurarReferencias();
    }

    void AsegurarReferencias()
    {
        if (!visualRaiz) visualRaiz = transform.Find("Visual");
        if (!aroExterior && visualRaiz) aroExterior = visualRaiz.Find("AroExterior");
        if (!rendererNucleo && visualRaiz)
        {
            var nucleo = visualRaiz.Find("Nucleo");
            if (nucleo) rendererNucleo = nucleo.GetComponent<Renderer>();
        }
        if (!colisionador) colisionador = GetComponent<SphereCollider>();
        if (!cuerpo) cuerpo = GetComponent<Rigidbody>();
    }

    public void LanzarDesde(
        Vector3 origenSuperficie,
        Vector3 normalSuperficie,
        Transform cabeza,
        Vector3 offsetInterceptacionLocal,
        float duracionVuelo,
        RoomColliders roomColliders)
    {
        AsegurarReferencias();
        StopAllCoroutines();

        _cabeza = cabeza;
        _roomColliders = roomColliders;
        _offsetInterceptacionLocal = offsetInterceptacionLocal;
        _duracionVuelo = Mathf.Clamp(duracionVuelo, 0.85f, 3.2f);
        _tiempoVuelo = 0f;
        _tiempoDevuelto = 0f;
        _proximoImpactoPermitido = 0f;
        _rebotesEntorno = 0;
        _rebotesParedMueble = 0;
        _enPausa = false;

        Vector3 normal = normalSuperficie.sqrMagnitude > 0.001f ? normalSuperficie.normalized : Vector3.forward;
        _posInicio = origenSuperficie + normal * 0.14f;
        _posDestino = CalcularPuntoInterceptacionSeguro();

        Vector3 medio = (_posInicio + _posDestino) * 0.5f;
        Vector3 perpendicular = Vector3.Cross(Vector3.up, (_posDestino - _posInicio).normalized);
        float arcoLateral = UnityEngine.Random.Range(-0.22f, 0.22f);
        float arcoVertical = UnityEngine.Random.Range(0.10f, 0.28f);
        _posControl = medio + Vector3.up * arcoVertical + perpendicular * arcoLateral;

        transform.position = _posInicio;
        Vector3 mirar = _posDestino - _posInicio;
        if (mirar.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(mirar.normalized, Vector3.up);
        transform.localScale = Vector3.one * 0.25f;

        if (rendererNucleo && materialNucleoAlerta)
            rendererNucleo.sharedMaterial = materialNucleoAlerta;

        if (cuerpo)
        {
            cuerpo.isKinematic = true;
            cuerpo.useGravity = false;
            cuerpo.linearVelocity = Vector3.zero;
            cuerpo.angularVelocity = Vector3.zero;
        }
        if (colisionador)
        {
            colisionador.enabled = true;
            colisionador.isTrigger = true;
        }

        _estado = EstadoDron.VolandoHaciaJugador;
        gameObject.SetActive(true);
    }

    public void DesactivarInmediato()
    {
        StopAllCoroutines();
        _estado = EstadoDron.Inactivo;
        _enPausa = false;
        if (cuerpo)
        {
            if (!cuerpo.isKinematic)
            {
                cuerpo.linearVelocity = Vector3.zero;
                cuerpo.angularVelocity = Vector3.zero;
            }
            cuerpo.isKinematic = true;
            cuerpo.useGravity = false;
        }
        if (colisionador)
        {
            colisionador.isTrigger = true;
            colisionador.enabled = false;
        }
        gameObject.SetActive(false);
    }

    public void EstablecerPausa(bool pausado)
    {
        if (_enPausa == pausado) return;
        _enPausa = pausado;

        if (!cuerpo || _estado != EstadoDron.Devuelto) return;

        if (pausado)
        {
            _eraDinamicoAntesPausa = !cuerpo.isKinematic;
            if (_eraDinamicoAntesPausa)
            {
                _velPausa = cuerpo.linearVelocity;
                _angVelPausa = cuerpo.angularVelocity;
                cuerpo.isKinematic = true;
            }
        }
        else if (_eraDinamicoAntesPausa)
        {
            cuerpo.isKinematic = false;
            cuerpo.linearVelocity = _velPausa;
            cuerpo.angularVelocity = _angVelPausa;
        }
    }

    public void RecibirGolpe(Vector3 puntoMundo, Vector3 velocidadPuno, Handedness lado)
    {
        if (_enPausa || _estado != EstadoDron.VolandoHaciaJugador) return;

        AsegurarReferencias();
        _estado = EstadoDron.Devuelto;
        _tiempoDevuelto = 0f;
        _proximoImpactoPermitido = Time.time + 0.04f;
        _rebotesEntorno = 0;
        _rebotesParedMueble = 0;

        float rapidezPuno = velocidadPuno.magnitude;
        Vector3 dir = rapidezPuno > 0.25f ? velocidadPuno.normalized : Vector3.forward;

        // Asegurar empuje claro alejándose del jugador hacia las paredes/muebles
        if (_cabeza)
        {
            Vector3 desdeJugador = transform.position - _cabeza.position;
            desdeJugador.y = 0f;
            if (desdeJugador.sqrMagnitude < 0.001f)
            {
                desdeJugador = _cabeza.forward;
                desdeJugador.y = 0f;
            }
            if (desdeJugador.sqrMagnitude > 0.001f)
            {
                desdeJugador.Normalize();
                if (Vector3.Dot(dir, desdeJugador) < 0.25f)
                    dir = (dir * 0.45f + desdeJugador * 0.85f).normalized;
            }
        }

        // Ligera elevación para trayectorias limpias hacia paredes y muebles
        dir = (dir + Vector3.up * 0.14f).normalized;
        float velocidadSalida = Mathf.Clamp(Mathf.Max(rapidezPuno * 2.0f, velocidadMinimaDevolucion), velocidadMinimaDevolucion, velocidadMaximaDevolucion);

        transform.localScale = Vector3.one * 1.08f;
        if (rendererNucleo && materialNucleoDevuelto)
            rendererNucleo.sharedMaterial = materialNucleoDevuelto;

        if (colisionador)
        {
            colisionador.isTrigger = false;
            colisionador.enabled = true;
        }

        if (cuerpo)
        {
            cuerpo.isKinematic = false;
            cuerpo.useGravity = false; // Aplicamos gravedad ligera controlada en FixedUpdate
            cuerpo.linearDamping = 0.06f;
            cuerpo.angularDamping = 0.08f;
            cuerpo.linearVelocity = dir * velocidadSalida;
            cuerpo.angularVelocity = UnityEngine.Random.onUnitSphere * 11f;
        }

        if (AudioJuego.Instancia)
        {
            float intensidad = Mathf.Clamp01(rapidezPuno / 5.5f);
            AudioJuego.Instancia.ReproducirGolpeSaco(puntoMundo, Mathf.Max(0.45f, intensidad));
        }

        OnGolpeado?.Invoke(this, rapidezPuno, lado);
    }

    void Update()
    {
        if (_enPausa || _estado == EstadoDron.Inactivo || _estado == EstadoDron.Explotando)
            return;

        if (_estado == EstadoDron.VolandoHaciaJugador)
        {
            ActualizarVueloHaciaJugador(Time.deltaTime);
        }
        else if (_estado == EstadoDron.Devuelto)
        {
            _tiempoDevuelto += Time.deltaTime;
            if (aroExterior)
                aroExterior.Rotate(240f * Time.deltaTime, 380f * Time.deltaTime, 0f, Space.Self);

            if (_tiempoDevuelto >= tiempoMaxDevuelto)
                IniciarExplosion();
        }
    }

    void FixedUpdate()
    {
        if (_enPausa || _estado != EstadoDron.Devuelto || !cuerpo || cuerpo.isKinematic)
            return;

        // Gravedad ligera para que el dron cruce bien la sala y rebote contra paredes y muebles
        cuerpo.AddForce(Physics.gravity * gravedadLigeraFactor, ForceMode.Acceleration);
    }

    void ActualizarVueloHaciaJugador(float dt)
    {
        _tiempoVuelo += dt;

        // Seguimiento suave del punto seguro frente al jugador para no obligarle a estirarse hacia paredes/muebles
        Vector3 objetivoActual = CalcularPuntoInterceptacionSeguro();
        _posDestino = Vector3.Lerp(_posDestino, objetivoActual, Mathf.Clamp01(dt * 3.5f));

        float t = Mathf.Clamp01(_tiempoVuelo / _duracionVuelo);
        // Curva cuadrática Bézier con ligera aceleración natural
        float s = Mathf.SmoothStep(0f, 1f, t);
        float inv = 1f - s;
        Vector3 pos = inv * inv * _posInicio + 2f * inv * s * _posControl + s * s * _posDestino;

        // Flotación sutil cuando entra en la zona de interceptación
        if (_tiempoVuelo > _duracionVuelo)
        {
            float extra = _tiempoVuelo - _duracionVuelo;
            pos = _posDestino + Vector3.up * (Mathf.Sin(extra * 14f) * 0.025f);
        }

        transform.position = pos;

        if (_cabeza)
        {
            Vector3 mirar = _cabeza.position - pos;
            if (mirar.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(mirar.normalized, Vector3.up), dt * 8f);
        }

        // Escala de entrada suave + pulso en zona de golpeo
        float escalaEntrada = Mathf.SmoothStep(0.25f, 1.0f, Mathf.Clamp01(_tiempoVuelo / 0.24f));
        float pulso = t > 0.72f ? (1f + Mathf.Sin(_tiempoVuelo * 22f) * 0.08f) : 1f;
        transform.localScale = Vector3.one * (escalaEntrada * pulso);

        if (aroExterior)
            aroExterior.Rotate(95f * dt, 150f * dt, 45f * dt, Space.Self);

        // Si el jugador no lo golpea a tiempo, se desvanece suavemente sin necesidad de moverse
        if (_tiempoVuelo >= _duracionVuelo + margenInterceptacionExtra)
            StartCoroutine(DesvanecerPorFalloCoroutine());
    }

    Vector3 CalcularPuntoInterceptacionSeguro()
    {
        if (!_cabeza)
            return new Vector3(0f, 1.28f, 0.55f);

        Vector3 frente = Vector3.ProjectOnPlane(_cabeza.forward, Vector3.up);
        if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
        frente.Normalize();
        Vector3 derecha = Vector3.Cross(Vector3.up, frente).normalized;

        // Zona cómoda pecho-hombros (~0.48-0.62 m frente a la cabeza)
        Vector3 destino = _cabeza.position
            + frente * _offsetInterceptacionLocal.z
            + derecha * _offsetInterceptacionLocal.x
            + Vector3.up * _offsetInterceptacionLocal.y;

        return destino;
    }

    void OnCollisionEnter(Collision colision)
    {
        if (_enPausa || _estado != EstadoDron.Devuelto) return;
        if (Time.time < _proximoImpactoPermitido) return;

        var otro = colision.collider;
        if (!otro) return;
        if (otro.GetComponentInParent<GuanteBoxeo>() != null) return;
        if (otro.GetComponentInParent<DronCombate>() != null) return;

        bool esEntorno = _roomColliders == null || _roomColliders.EsColliderEntorno(otro);
        if (!esEntorno) return;

        _proximoImpactoPermitido = Time.time + 0.065f;

        Vector3 punto = transform.position;
        Vector3 normal = -colision.relativeVelocity.normalized;
        if (colision.contactCount > 0)
        {
            var c = colision.GetContact(0);
            punto = c.point;
            if (c.normal.sqrMagnitude > 0.001f)
                normal = c.normal.normalized;
        }
        if (normal.sqrMagnitude < 0.001f) normal = Vector3.up;

        bool esParedOMueble = _roomColliders == null
            || _roomColliders.EsColliderPared(otro)
            || _roomColliders.EsColliderTecho(otro)
            || _roomColliders.EsColliderMueble(otro);

        _rebotesEntorno++;
        if (esParedOMueble) _rebotesParedMueble++;

        OnImpactoEntorno?.Invoke(this, punto, normal, esParedOMueble, _rebotesEntorno);

        bool velocidadBaja = cuerpo && cuerpo.linearVelocity.magnitude < 1.8f;
        if (_rebotesEntorno >= Mathf.Max(1, maxRebotesEntorno) || velocidadBaja)
        {
            IniciarExplosion();
        }
    }

    void IniciarExplosion()
    {
        if (_estado == EstadoDron.Explotando || _estado == EstadoDron.Inactivo) return;
        _estado = EstadoDron.Explotando;

        Vector3 pos = transform.position;
        if (cuerpo)
        {
            if (!cuerpo.isKinematic)
            {
                cuerpo.linearVelocity = Vector3.zero;
                cuerpo.angularVelocity = Vector3.zero;
            }
            cuerpo.isKinematic = true;
            cuerpo.useGravity = false;
        }
        if (colisionador)
            colisionador.enabled = false;

        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirKnockoutPvp(pos);

        OnExplotado?.Invoke(this, pos, _rebotesEntorno, _rebotesParedMueble);
        StartCoroutine(AnimarExplosionCoroutine());
    }

    IEnumerator AnimarExplosionCoroutine()
    {
        float duracion = 0.18f;
        float t = 0f;
        while (t < duracion)
        {
            if (!_enPausa)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duracion);
                float escala = u < 0.4f
                    ? Mathf.Lerp(1.05f, 1.55f, u / 0.4f)
                    : Mathf.Lerp(1.55f, 0.02f, (u - 0.4f) / 0.6f);
                transform.localScale = Vector3.one * escala;
            }
            yield return null;
        }

        _estado = EstadoDron.Inactivo;
        gameObject.SetActive(false);
    }

    IEnumerator DesvanecerPorFalloCoroutine()
    {
        _estado = EstadoDron.Explotando;
        if (colisionador) colisionador.enabled = false;

        OnPerdido?.Invoke(this);

        float duracion = 0.18f;
        float t = 0f;
        while (t < duracion)
        {
            if (!_enPausa)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duracion);
                transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.02f, u);
            }
            yield return null;
        }

        _estado = EstadoDron.Inactivo;
        gameObject.SetActive(false);
    }
}
