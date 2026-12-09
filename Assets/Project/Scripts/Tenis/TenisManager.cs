using System;
using Oculus.Interaction;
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

    [Header("Colocación MR")]
    public float distanciaIdealLanzador = 2.5f;
    public float distanciaMinLanzador = 1.4f;
    public float distanciaMaxLanzador = 3.6f;

    GameObject _raquetaInstancia;
    GolpeRaqueta _golpeRaqueta;
    Grabbable _agarreRaqueta;
    LanzapelotasTenis _lanzador;

    bool _activo;
    bool _enPausa;
    CadenciaTenis _cadencia = CadenciaTenis.Normal;
    int _lanzadas;
    int _golpeadas;
    int _rachaActual;
    int _mejorRacha;
    float _ultimaVelocidadGolpe;

    public bool Activo => _activo;
    public CadenciaTenis Cadencia => _cadencia;
    public int Lanzadas => _lanzadas;
    public int Golpeadas => _golpeadas;
    public int RachaActual => _rachaActual;
    public int MejorRacha => _mejorRacha;
    public float UltimaVelocidadGolpe => _ultimaVelocidadGolpe;
    public Grabbable AgarreRaqueta => _agarreRaqueta;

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
        if (_raquetaInstancia) Destroy(_raquetaInstancia);
        if (_lanzador) Destroy(_lanzador.gameObject);
    }

    public void Activar()
    {
        _activo = true;
        AsegurarObjetos();
        ReiniciarEstadisticas();
        ColocarLanzador();
        ColocarRaquetaCerca(forzar: true);

        if (_raquetaInstancia) _raquetaInstancia.SetActive(true);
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
        if (_raquetaInstancia)
            _raquetaInstancia.SetActive(false);

        OnEstadoTenisCambiado?.Invoke();
    }

    public void EstablecerPausa(bool pausado)
    {
        _enPausa = pausado;
        if (_lanzador && _activo)
            _lanzador.EstablecerActivo(!_enPausa);
        OnEstadoTenisCambiado?.Invoke();
    }

    public void Reiniciar()
    {
        if (!_activo) return;
        if (_lanzador) _lanzador.LimpiarPelotas();
        ReiniciarEstadisticas();
        ColocarLanzador();
        ColocarRaquetaCerca(forzar: true);
        if (_lanzador) _lanzador.EstablecerActivo(!_enPausa);
        OnEstadoTenisCambiado?.Invoke();
    }

    public void RecolocarDelanteJugador()
    {
        if (!_activo) return;
        ColocarLanzador();
        ColocarRaquetaCerca(forzar: false);
        OnEstadoTenisCambiado?.Invoke();
    }

    public void SiguienteCadencia()
    {
        _cadencia = (CadenciaTenis)(((int)_cadencia + 1) % 3);
        AplicarCadencia();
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
        if (!_raquetaInstancia && raquetaPrefab)
        {
            _raquetaInstancia = Instantiate(raquetaPrefab);
            _raquetaInstancia.name = "RaquetaTenis";
            _agarreRaqueta = _raquetaInstancia.GetComponent<Grabbable>();
            _golpeRaqueta = _raquetaInstancia.GetComponentInChildren<GolpeRaqueta>(true);
            if (_golpeRaqueta) _golpeRaqueta.OnPelotaGolpeada += AlGolpearPelota;
        }

        if (!_lanzador)
        {
            if (lanzapelotasPrefab)
            {
                var go = Instantiate(lanzapelotasPrefab);
                go.name = "LanzapelotasTenis";
                _lanzador = go.GetComponent<LanzapelotasTenis>();
                if (!_lanzador) _lanzador = go.AddComponent<LanzapelotasTenis>();
            }
            else
            {
                var go = new GameObject("LanzapelotasTenis");
                _lanzador = go.AddComponent<LanzapelotasTenis>();
            }
            _lanzador.OnPelotaLanzada += AlLanzarPelota;
            _lanzador.OnPelotaPerdida += AlPerderPelota;
        }
    }

    void ColocarLanzador()
    {
        if (!_lanzador || !espacio || !espacio.cabeza) return;

        if (espacio.GetPoseDelanteJugador(distanciaIdealLanzador, distanciaMinLanzador, distanciaMaxLanzador,
            new Vector3(0.45f, 0.8f, 0.45f), out Pose pose))
        {
            _lanzador.transform.SetPositionAndRotation(pose.position, pose.rotation);
            return;
        }

        Vector3 frente = Vector3.ProjectOnPlane(espacio.cabeza.forward, Vector3.up);
        if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
        frente.Normalize();
        Vector3 pos = espacio.cabeza.position + frente * 2.0f;
        pos.y = espacio.cabeza.position.y - 1.4f;
        _lanzador.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-frente, Vector3.up));
    }

    void ColocarRaquetaCerca(bool forzar)
    {
        if (!_raquetaInstancia || !espacio || !espacio.cabeza) return;

        if (!forzar)
        {
            if (_agarreRaqueta && _agarreRaqueta.SelectingPointsCount > 0) return;
            Vector3 delta = _raquetaInstancia.transform.position - espacio.cabeza.position;
            delta.y = 0f;
            if (delta.magnitude <= 1.5f) return;
        }

        Transform cam = espacio.cabeza;
        Vector3 frente = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
        frente.Normalize();
        Vector3 derecha = Vector3.Cross(Vector3.up, frente).normalized;

        Vector3 destino = cam.position + frente * 0.42f + derecha * 0.28f + Vector3.up * -0.35f;
        _raquetaInstancia.transform.SetPositionAndRotation(destino, Quaternion.LookRotation(frente, Vector3.up));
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

#if UNITY_EDITOR
    void Update()
    {
        if (!_activo || _enPausa) return;
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.tKey.wasPressedThisFrame && _lanzador)
            _lanzador.LanzarPelota();
        else if (kb.rKey.wasPressedThisFrame)
            RecolocarDelanteJugador();
        else if (kb.spaceKey.wasPressedThisFrame)
            GolpearPelotaCercanaEditor();
    }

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
