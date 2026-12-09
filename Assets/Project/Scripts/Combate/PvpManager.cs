using System;
using System.Collections;
using Oculus.Interaction.Input;
using UnityEngine;
using UnityEngine.InputSystem;

public class PvpManager : MonoBehaviour
{
    [Header("Referencias")]
    public PlaySpace espacio;
    public Partida partida;
    public GameObject dummyPrefab;
    public GameObject guantePrefab;

    [Header("Aparición en sala")]
    public float distanciaMinimaSpawn = 1.6f;
    public float retardoSiguienteEnemigo = 0.45f;

    DummyPvp _dummy;
    GuanteBoxeo _guanteIzq;
    GuanteBoxeo _guanteDer;

    IHand _manoIzq;
    IHand _manoDer;
    Transform _anchorIzq;
    Transform _anchorDer;

    bool _activo;
    bool _enPausa;
    bool _esperandoSpawn;
    int _eliminados;
    float _fuerzaMaxima;
    float _proximaBusquedaManos;
    float _proximoRefrescoHud;
    Vector3 _ultimaPosDummy;
    bool _tieneUltimaPos;
    string _ultimoMensaje = "";
#if UNITY_EDITOR
    bool _alternarManoEditor;
#endif

    public bool Activo => _activo;
    public int Eliminados => _eliminados;
    public float FuerzaMaxima => _fuerzaMaxima;
    public string UltimoMensaje => _ultimoMensaje;
    public float DistanciaEnemigo
    {
        get
        {
            if (!_dummy || !_dummy.gameObject.activeInHierarchy || !espacio || !espacio.cabeza)
                return 0f;
            Vector3 a = _dummy.transform.position;
            Vector3 b = espacio.cabeza.position;
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }

    public event Action OnEstadoPvpCambiado;

    void Awake()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (!partida && espacio) partida = espacio.partida;
        if (!partida) partida = FindFirstObjectByType<Partida>();
    }

    void OnDestroy()
    {
        if (_dummy)
        {
            _dummy.OnEliminado -= AlEliminarDummy;
            Destroy(_dummy.gameObject);
        }
        if (_guanteIzq) Destroy(_guanteIzq.gameObject);
        if (_guanteDer) Destroy(_guanteDer.gameObject);
    }

    public void Activar()
    {
        StopAllCoroutines();
        _activo = true;
        _esperandoSpawn = false;
        _tieneUltimaPos = false;
        BuscarManosYAnchors();
        AsegurarObjetos();
        ReiniciarEstadisticas();

        SpawnearEnemigo(priorizarFrente: true);
        ActualizarVisibilidadGuantes();
        _ultimoMensaje = "Acércate al enemigo y elimínalo de un puñetazo";
        OnEstadoPvpCambiado?.Invoke();
    }

    public void Desactivar()
    {
        StopAllCoroutines();
        _activo = false;
        _esperandoSpawn = false;

        if (_dummy) _dummy.gameObject.SetActive(false);
        if (_guanteIzq) _guanteIzq.gameObject.SetActive(false);
        if (_guanteDer) _guanteDer.gameObject.SetActive(false);
        OnEstadoPvpCambiado?.Invoke();
    }

    public void EstablecerPausa(bool pausado)
    {
        _enPausa = pausado;
        if (_dummy) _dummy.EstablecerPausa(pausado);
        ActualizarVisibilidadGuantes();
        OnEstadoPvpCambiado?.Invoke();
    }

    public void Reiniciar()
    {
        if (!_activo) return;
        StopAllCoroutines();
        _esperandoSpawn = false;
        _tieneUltimaPos = false;
        ReiniciarEstadisticas();
        SpawnearEnemigo(priorizarFrente: true);
        _ultimoMensaje = "PVP reiniciado · ¡A por el enemigo!";
        OnEstadoPvpCambiado?.Invoke();
    }

    public void RecolocarDelanteJugador()
    {
        if (!_activo) return;
        StopAllCoroutines();
        _esperandoSpawn = false;
        SpawnearEnemigo(priorizarFrente: true);
        _ultimoMensaje = "Enemigo recolocado delante de ti";
        OnEstadoPvpCambiado?.Invoke();
    }

    void ReiniciarEstadisticas()
    {
        _eliminados = 0;
        _fuerzaMaxima = 0f;
    }

    void AsegurarObjetos()
    {
        if (!_dummy)
        {
            if (dummyPrefab)
            {
                var go = Instantiate(dummyPrefab);
                go.name = "DummyPvp";
                _dummy = go.GetComponent<DummyPvp>();
                if (!_dummy) _dummy = go.AddComponent<DummyPvp>();
            }
            else
            {
                var go = new GameObject("DummyPvp");
                _dummy = go.AddComponent<DummyPvp>();
            }
            _dummy.OnEliminado += AlEliminarDummy;
        }

        if (!_guanteIzq)
        {
            if (guantePrefab)
            {
                var goIzq = Instantiate(guantePrefab);
                goIzq.name = "GuantePvpIzquierdo";
                _guanteIzq = goIzq.GetComponent<GuanteBoxeo>();
                if (!_guanteIzq) _guanteIzq = goIzq.AddComponent<GuanteBoxeo>();
            }
            else
            {
                var goIzq = new GameObject("GuantePvpIzquierdo");
                _guanteIzq = goIzq.AddComponent<GuanteBoxeo>();
            }
            _guanteIzq.Configurar(Handedness.Left, _manoIzq, _anchorIzq, _dummy);
        }

        if (!_guanteDer)
        {
            if (guantePrefab)
            {
                var goDer = Instantiate(guantePrefab);
                goDer.name = "GuantePvpDerecho";
                _guanteDer = goDer.GetComponent<GuanteBoxeo>();
                if (!_guanteDer) _guanteDer = goDer.AddComponent<GuanteBoxeo>();
            }
            else
            {
                var goDer = new GameObject("GuantePvpDerecho");
                _guanteDer = goDer.AddComponent<GuanteBoxeo>();
            }
            _guanteDer.Configurar(Handedness.Right, _manoDer, _anchorDer, _dummy);
        }
    }

    void ActualizarVisibilidadGuantes()
    {
        bool activoVisible = _activo && !_enPausa;
        if (_guanteIzq)
        {
            _guanteIzq.gameObject.SetActive(_activo);
            _guanteIzq.EstablecerVisible(activoVisible);
        }
        if (_guanteDer)
        {
            _guanteDer.gameObject.SetActive(_activo);
            _guanteDer.EstablecerVisible(activoVisible);
        }
    }

    void BuscarManosYAnchors()
    {
        var manos = FindObjectsByType<Oculus.Interaction.Input.Hand>(FindObjectsSortMode.None);
        for (int i = 0; i < manos.Length; i++)
        {
            var m = manos[i];
            if (!m || !m.gameObject.activeInHierarchy || m is SyntheticHand) continue;
            if (m.Handedness == Handedness.Left) _manoIzq = m;
            else if (m.Handedness == Handedness.Right) _manoDer = m;
        }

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

        if (_guanteIzq) _guanteIzq.ActualizarReferencias(_manoIzq, _anchorIzq, _dummy);
        if (_guanteDer) _guanteDer.ActualizarReferencias(_manoDer, _anchorDer, _dummy);
    }

    void SpawnearEnemigo(bool priorizarFrente)
    {
        if (!_dummy || !espacio || !espacio.cabeza) return;

        // Reutiliza la lógica del hoyo del golf: lejos del último punto y en zona libre de la sala
        Vector3 referencia = _tieneUltimaPos ? _ultimaPosDummy : espacio.cabeza.position;
        Pose poseSpawn;

        if (espacio.GetHolePose(distanciaMinimaSpawn, out Pose poseSala, referencia, priorizarFrente))
        {
            poseSpawn = poseSala;
        }
        else
        {
            float angulo = priorizarFrente ? 0f : UnityEngine.Random.Range(-135f, 135f);
            Vector3 frente = Vector3.ProjectOnPlane(espacio.cabeza.forward, Vector3.up);
            if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
            Vector3 dir = Quaternion.Euler(0f, angulo, 0f) * frente.normalized;
            Vector3 pos = espacio.ProyectarAlSueloPublico(espacio.cabeza.position + dir * Mathf.Max(1.3f, distanciaMinimaSpawn));
            if (Mathf.Abs(pos.y - espacio.cabeza.position.y) < 0.05f)
                pos.y -= 1.4f;
            poseSpawn = new Pose(pos, Quaternion.LookRotation(-dir, Vector3.up));
        }

        _ultimaPosDummy = poseSpawn.position;
        _tieneUltimaPos = true;

        float techoSobreSuelo = espacio.AlturaTechoPublica() - poseSpawn.position.y;
        _dummy.Configurar(espacio.cabeza, techoSobreSuelo);
        _dummy.ReiniciarEn(poseSpawn.position, poseSpawn.rotation);
        _dummy.EstablecerPausa(_enPausa);
    }

    void AlEliminarDummy(DummyPvp _, float velocidad, Handedness lado)
    {
        if (!_activo) return;

        _eliminados++;
        if (velocidad > _fuerzaMaxima) _fuerzaMaxima = velocidad;
        string mano = lado == Handedness.Left ? "Mano izquierda" : "Mano derecha";
        _ultimoMensaje = $"¡KO #{_eliminados}! {mano} ({velocidad:0.0} m/s)";
        OnEstadoPvpCambiado?.Invoke();

        StartCoroutine(SpawnearSiguienteCoroutine());
    }

    IEnumerator SpawnearSiguienteCoroutine()
    {
        _esperandoSpawn = true;
        float restante = retardoSiguienteEnemigo;
        while (restante > 0f)
        {
            if (!_enPausa)
                restante -= Time.deltaTime;
            yield return null;
        }

        _esperandoSpawn = false;
        if (_activo)
        {
            SpawnearEnemigo(priorizarFrente: false);
            OnEstadoPvpCambiado?.Invoke();
        }
    }

    void Update()
    {
        if (!_activo) return;

        if ((_manoIzq == null || _manoDer == null) && Time.time >= _proximaBusquedaManos)
        {
            _proximaBusquedaManos = Time.time + 0.5f;
            BuscarManosYAnchors();
        }

        if (!_enPausa && Time.time >= _proximoRefrescoHud)
        {
            _proximoRefrescoHud = Time.time + 0.25f;
            OnEstadoPvpCambiado?.Invoke();
        }

#if UNITY_EDITOR
        if (_enPausa || _esperandoSpawn || Keyboard.current == null) return;
        if (Keyboard.current.spaceKey.wasPressedThisFrame)
            SimularGolpeEditor();
#endif
    }

#if UNITY_EDITOR
    void SimularGolpeEditor()
    {
        if (!_dummy || !_dummy.gameObject.activeInHierarchy || _dummy.Eliminado || !espacio || !espacio.cabeza)
            return;

        _alternarManoEditor = !_alternarManoEditor;
        Handedness mano = _alternarManoEditor ? Handedness.Right : Handedness.Left;

        Vector3 dir = _dummy.transform.position - espacio.cabeza.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
        dir.Normalize();

        _dummy.RecibirGolpe(_dummy.CentroImpactoMundo, dir * 5.2f + Vector3.up * 0.4f, mano);
    }
#endif
}
