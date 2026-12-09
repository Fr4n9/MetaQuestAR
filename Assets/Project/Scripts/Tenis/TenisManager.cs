using System;
using Oculus.Interaction.Input;
using UnityEngine;
using UnityEngine.InputSystem;

public class TenisManager : MonoBehaviour
{
    public enum CadenciaTenis
    {
        Lenta,
        Normal,
        Rapida
    }

    [Header("Referencias")]
    public PlaySpace espacio;
    public Partida partida;
    public GameObject raquetaPrefab;
    public GameObject lanzapelotasPrefab;

    [Header("Mano de la raqueta")]
    public Handedness manoRaqueta = Handedness.Right;

    [Header("Colocación MR")]
    public float distanciaIdealLanzador = 2.5f;
    public float distanciaMinLanzador = 1.4f;
    public float distanciaMaxLanzador = 3.6f;

    RaquetaMano _raquetaMano;
    GolpeRaqueta _golpeRaqueta;
    LanzapelotasTenis _lanzador;

    IHand _manoIzq;
    IHand _manoDer;
    Transform _anchorIzq;
    Transform _anchorDer;

    bool _activo;
    bool _enPausa;
    CadenciaTenis _cadencia = CadenciaTenis.Normal;
    int _lanzadas;
    int _golpeadas;
    int _rachaActual;
    int _mejorRacha;
    float _ultimaVelocidadGolpe;
    float _proximaBusquedaManos;

    public bool Activo => _activo;
    public CadenciaTenis Cadencia => _cadencia;
    public Handedness ManoRaqueta => manoRaqueta;
    public int Lanzadas => _lanzadas;
    public int Golpeadas => _golpeadas;
    public int RachaActual => _rachaActual;
    public int MejorRacha => _mejorRacha;
    public float UltimaVelocidadGolpe => _ultimaVelocidadGolpe;

    public event Action OnEstadoTenisCambiado;

    void Awake()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (!partida && espacio) partida = espacio.partida;
        if (!partida) partida = FindFirstObjectByType<Partida>();
    }

    void OnDestroy()
    {
        if (_golpeRaqueta) _golpeRaqueta.OnPelotaGolpeada -= AlGolpearPelota;
        if (_lanzador)
        {
            _lanzador.OnPelotaLanzada -= AlLanzarPelota;
            _lanzador.OnPelotaPerdida -= AlPerderPelota;
        }
        if (_raquetaMano) Destroy(_raquetaMano.gameObject);
        if (_lanzador) Destroy(_lanzador.gameObject);
    }

    public void Activar()
    {
        _activo = true;
        BuscarManosYAnchors();
        AsegurarObjetos();
        ReiniciarEstadisticas();
        ColocarLanzador();

        ActualizarVisibilidadRaqueta();
        if (_lanzador)
        {
            _lanzador.gameObject.SetActive(true);
            AplicarCadencia();
            _lanzador.Configurar(espacio ? espacio.cabeza : null, !_enPausa);
        }

        OnEstadoTenisCambiado?.Invoke();
    }

    public void Desactivar()
    {
        _activo = false;
        if (_lanzador)
        {
            _lanzador.EstablecerActivo(false);
            _lanzador.LimpiarPelotas();
            _lanzador.gameObject.SetActive(false);
        }
        ActualizarVisibilidadRaqueta();

        OnEstadoTenisCambiado?.Invoke();
    }

    public void EstablecerPausa(bool pausado)
    {
        _enPausa = pausado;
        if (_lanzador && _activo)
            _lanzador.EstablecerActivo(!_enPausa);
        ActualizarVisibilidadRaqueta();
        OnEstadoTenisCambiado?.Invoke();
    }

    public void Reiniciar()
    {
        if (!_activo) return;
        if (_lanzador) _lanzador.LimpiarPelotas();
        ReiniciarEstadisticas();
        ColocarLanzador();
        if (_lanzador) _lanzador.EstablecerActivo(!_enPausa);
        ActualizarVisibilidadRaqueta();
        OnEstadoTenisCambiado?.Invoke();
    }

    public void RecolocarDelanteJugador()
    {
        if (!_activo) return;
        ColocarLanzador();
        OnEstadoTenisCambiado?.Invoke();
    }

    public void SiguienteCadencia()
    {
        _cadencia = (CadenciaTenis)(((int)_cadencia + 1) % 3);
        AplicarCadencia();
        OnEstadoTenisCambiado?.Invoke();
    }

    public void CambiarManoRaqueta()
    {
        EstablecerManoRaqueta(manoRaqueta == Handedness.Right ? Handedness.Left : Handedness.Right);
    }

    public void EstablecerManoRaqueta(Handedness nuevaMano)
    {
        manoRaqueta = nuevaMano;
        BuscarManosYAnchors();
        AplicarConfiguracionRaqueta();
        OnEstadoTenisCambiado?.Invoke();
    }

    void AplicarCadencia()
    {
        if (!_lanzador) return;
        _lanzador.intervaloDisparo = _cadencia switch
        {
            CadenciaTenis.Lenta => 3.2f,
            CadenciaTenis.Rapida => 1.5f,
            _ => 2.3f
        };
    }

    void ReiniciarEstadisticas()
    {
        _lanzadas = 0;
        _golpeadas = 0;
        _rachaActual = 0;
        _ultimaVelocidadGolpe = 0f;
    }

    void AsegurarObjetos()
    {
        if (!_raquetaMano)
        {
            if (raquetaPrefab)
            {
                var go = Instantiate(raquetaPrefab);
                go.name = "RaquetaMano";
                _raquetaMano = go.GetComponent<RaquetaMano>();
                if (!_raquetaMano) _raquetaMano = go.AddComponent<RaquetaMano>();

                _golpeRaqueta = _raquetaMano.Golpe ? _raquetaMano.Golpe : go.GetComponentInChildren<GolpeRaqueta>(true);
                if (_golpeRaqueta) _golpeRaqueta.OnPelotaGolpeada += AlGolpearPelota;
                AplicarConfiguracionRaqueta();
            }
            else
            {
                Debug.LogWarning("[TenisManager] Falta raquetaPrefab. Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
            }
        }

        if (!_lanzador)
        {
            if (lanzapelotasPrefab)
            {
                var go = Instantiate(lanzapelotasPrefab);
                go.name = "LanzapelotasTenis";
                _lanzador = go.GetComponent<LanzapelotasTenis>();
                if (!_lanzador) _lanzador = go.AddComponent<LanzapelotasTenis>();

                _lanzador.OnPelotaLanzada += AlLanzarPelota;
                _lanzador.OnPelotaPerdida += AlPerderPelota;
            }
            else
            {
                Debug.LogWarning("[TenisManager] Falta lanzapelotasPrefab. Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
            }
        }
    }

    void AplicarConfiguracionRaqueta()
    {
        if (!_raquetaMano) return;
        IHand mano = manoRaqueta == Handedness.Left ? _manoIzq : _manoDer;
        Transform anchor = manoRaqueta == Handedness.Left ? _anchorIzq : _anchorDer;
        _raquetaMano.Configurar(manoRaqueta, mano, anchor);
    }

    void ActualizarVisibilidadRaqueta()
    {
        if (!_raquetaMano) return;
        _raquetaMano.gameObject.SetActive(_activo);
        _raquetaMano.EstablecerVisible(_activo && !_enPausa);
    }

    static bool ManoUsable(IHand mano)
    {
        return mano != null && mano.IsConnected && mano.IsTrackedDataValid;
    }

    void BuscarManosYAnchors()
    {
        var manos = FindObjectsByType<Oculus.Interaction.Input.Hand>(FindObjectsSortMode.None);
        IHand mejorIzq = null;
        IHand mejorDer = null;
        for (int i = 0; i < manos.Length; i++)
        {
            var m = manos[i];
            if (!m || !m.gameObject.activeInHierarchy || m is SyntheticHand) continue;
            if (m.Handedness == Handedness.Left)
            {
                if (mejorIzq == null || (!ManoUsable(mejorIzq) && ManoUsable(m)))
                    mejorIzq = m;
            }
            else if (m.Handedness == Handedness.Right)
            {
                if (mejorDer == null || (!ManoUsable(mejorDer) && ManoUsable(m)))
                    mejorDer = m;
            }
        }

        if (mejorIzq != null) _manoIzq = mejorIzq;
        if (mejorDer != null) _manoDer = mejorDer;

        if (!_anchorIzq)
        {
            var izq = GameObject.Find("LeftHandAnchor");
            if (izq) _anchorIzq = izq.transform;
        }
        if (!_anchorDer)
        {
            var der = GameObject.Find("RightHandAnchor");
            if (der) _anchorDer = der.transform;
        }

        if (_raquetaMano)
        {
            IHand mano = manoRaqueta == Handedness.Left ? _manoIzq : _manoDer;
            Transform anchor = manoRaqueta == Handedness.Left ? _anchorIzq : _anchorDer;
            _raquetaMano.ActualizarReferencias(mano, anchor);
        }
    }

    void ColocarLanzador()
    {
        if (!_lanzador || !espacio || !espacio.cabeza) return;

        if (espacio.GetPoseDelanteJugador(distanciaIdealLanzador, distanciaMinLanzador, distanciaMaxLanzador,
            new Vector3(0.45f, 0.8f, 0.45f), out Pose pose))
        {
            pose.position = espacio.ColocarSobreSuelo(pose.position);
            _lanzador.transform.SetPositionAndRotation(pose.position, pose.rotation);
            return;
        }

        Vector3 frente = Vector3.ProjectOnPlane(espacio.cabeza.forward, Vector3.up);
        if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
        frente.Normalize();
        Vector3 pos = espacio.ColocarSobreSuelo(espacio.cabeza.position + frente * 2.0f);
        _lanzador.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-frente, Vector3.up));
    }

    void AlLanzarPelota()
    {
        _lanzadas++;
        OnEstadoTenisCambiado?.Invoke();
    }

    void AlGolpearPelota(float velocidad)
    {
        _golpeadas++;
        _rachaActual++;
        if (_rachaActual > _mejorRacha) _mejorRacha = _rachaActual;
        _ultimaVelocidadGolpe = velocidad;
        OnEstadoTenisCambiado?.Invoke();
    }

    void AlPerderPelota()
    {
        _rachaActual = 0;
        OnEstadoTenisCambiado?.Invoke();
    }

    void Update()
    {
        if (!_activo) return;

        IHand manoActiva = manoRaqueta == Handedness.Left ? _manoIzq : _manoDer;
        if (!ManoUsable(manoActiva) && Time.time >= _proximaBusquedaManos)
        {
            _proximaBusquedaManos = Time.time + 0.4f;
            BuscarManosYAnchors();
        }

#if UNITY_EDITOR
        if (_enPausa) return;
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.tKey.wasPressedThisFrame && _lanzador)
            _lanzador.LanzarPelota();
        else if (kb.rKey.wasPressedThisFrame)
            RecolocarDelanteJugador();
        else if (kb.spaceKey.wasPressedThisFrame)
            GolpearPelotaCercanaEditor();
#endif
    }

#if UNITY_EDITOR
    void GolpearPelotaCercanaEditor()
    {
        if (!_lanzador || !espacio || !espacio.cabeza) return;
        PelotaTenis masCercana = null;
        float mejorDist = 1.6f;

        foreach (var p in _lanzador.PelotasActivas)
        {
            if (!p || !p.PuedeSerGolpeada()) continue;
            float d = Vector3.Distance(p.transform.position, espacio.cabeza.position);
            if (d < mejorDist)
            {
                mejorDist = d;
                masCercana = p;
            }
        }

        if (!masCercana || !masCercana.Cuerpo) return;

        Vector3 dir = (_lanzador.transform.position + Vector3.up * 0.7f - masCercana.transform.position).normalized;
        Vector3 vel = dir * 6.5f + Vector3.up * 1.8f;
        masCercana.Cuerpo.linearVelocity = vel;
        masCercana.MarcarGolpeada();
        AlGolpearPelota(vel.magnitude);
    }
#endif
}
