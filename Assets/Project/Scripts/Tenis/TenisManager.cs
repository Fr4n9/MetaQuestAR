using System;
using System.Collections;
using System.Collections.Generic;
using Oculus.Interaction.Input;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Gestiona el modo Tenis Breakout contrarreloj: lanzapelotas, mano y tamaño de raqueta,
/// dianas pintadas sobre la sala MRUK, rotura de muros/techo y puntuación.
/// </summary>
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
    public PintorMeshMRUK pintorMesh;
    public BreakoutEntornoMRUK breakoutEntorno;
    [Tooltip("Prefab SalaEntrenamientoTenis.prefab (o GameObject de escena) usado como escenario detrás de paredes y techo.")]
    public GameObject escenarioExteriorPersonalizado;
    public GameObject raquetaPrefab;
    public GameObject lanzapelotasPrefab;
    public GameObject dianaPrefab;
    public GameObject dianaDoradaPrefab;

    [Header("Mano y tamaño de la raqueta")]
    public Handedness manoRaqueta = Handedness.Right;
    public TamanoRaqueta tamanoRaqueta = TamanoRaqueta.Normal;

    [Header("Dianas MR y Breakout Contrarreloj")]
    public int cantidadDianasSala = 14;
    public float separacionMinimaDianas = 0.70f;
    public float duracionRonda = 120f;
    public int puntosPorPieza = 25;
    public int puntosDianaNormal = 100;
    public int puntosDianaDorada = 350;
    public float tiempoRespawnDianaNormal = 2.5f;

    [Header("Colocación MR")]
    public float distanciaIdealLanzador = 2.5f;
    public float distanciaMinLanzador = 1.4f;
    public float distanciaMaxLanzador = 3.6f;

    RaquetaMano _raquetaMano;
    GolpeRaqueta _golpeRaqueta;
    LanzapelotasTenis _lanzador;
    PopupPuntos3D _popupsPuntos;

    readonly List<DianaTenis> _dianas = new();
    readonly List<Pose> _posesDianasTemp = new();
    readonly List<Pose> _posesRespawnCache = new();
    readonly Vector4[] _bufferPosRadio = new Vector4[PintorMeshMRUK.MaxDianas];
    readonly Vector4[] _bufferNormalEstado = new Vector4[PintorMeshMRUK.MaxDianas];
    bool _dianasSucias;

    IHand _manoIzq;
    IHand _manoDer;
    Transform _anchorIzq;
    Transform _anchorDer;

    bool _activo;
    bool _enPausa;
    bool _modoDianasActivo = true;
    bool _rondaFinalizada;
    CadenciaTenis _cadencia = CadenciaTenis.Normal;
    int _lanzadas;
    int _golpeadas;
    int _rachaActual;
    int _mejorRacha;
    int _dianasAcertadas;
    int _piezasRotas;
    int _dianasDoradasAcertadas;
    int _puntos;
    int _mejorPuntuacion;
    float _tiempoRestante;
    int _ultimoSegundoNotificado = -1;
    string _ultimoEventoPuntos;
    float _expiraEventoPuntos;
    float _ultimaVelocidadGolpe;
    float _proximaBusquedaManos;

    public bool Activo => _activo;
    public bool ModoDianasActivo
    {
        get => _modoDianasActivo;
        set => _modoDianasActivo = value;
    }
    public CadenciaTenis Cadencia => _cadencia;
    public Handedness ManoRaqueta => manoRaqueta;
    public TamanoRaqueta TamanoRaquetaActual => tamanoRaqueta;
    public int Lanzadas => _lanzadas;
    public int Golpeadas => _golpeadas;
    public int RachaActual => _rachaActual;
    public int MejorRacha => _mejorRacha;
    public int DianasAcertadas => _dianasAcertadas;
    public int PiezasRotas => _piezasRotas;
    public int DianasDoradasAcertadas => _dianasDoradasAcertadas;
    public int Puntos => _puntos;
    public int MejorPuntuacion => _mejorPuntuacion;
    public float TiempoRestante => _tiempoRestante;
    public bool RondaFinalizada => _rondaFinalizada;
    public string UltimoEventoPuntos => _ultimoEventoPuntos;
    public string AvisoPuntosActivo => Time.time <= _expiraEventoPuntos ? _ultimoEventoPuntos : null;
    public int DianasTotalesSpawn => _dianas.Count;
    public float UltimaVelocidadGolpe => _ultimaVelocidadGolpe;

    public event Action OnEstadoTenisCambiado;
    public event Action<int> OnRondaFinalizada;

    public static string FormatearTiempo(float segundos)
    {
        int total = Mathf.Max(0, Mathf.CeilToInt(segundos));
        int min = total / 60;
        int seg = total % 60;
        return $"{min:00}:{seg:00}";
    }

    void Awake()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (!partida && espacio) partida = espacio.partida;
        if (!partida) partida = FindFirstObjectByType<Partida>();
        if (!pintorMesh) pintorMesh = GetComponent<PintorMeshMRUK>();
        if (!pintorMesh) pintorMesh = FindFirstObjectByType<PintorMeshMRUK>();
        AsegurarBreakout();
    }

    void AsegurarBreakout()
    {
        if (!breakoutEntorno) breakoutEntorno = GetComponent<BreakoutEntornoMRUK>();
        if (!breakoutEntorno) breakoutEntorno = FindFirstObjectByType<BreakoutEntornoMRUK>();
        if (!breakoutEntorno) breakoutEntorno = gameObject.AddComponent<BreakoutEntornoMRUK>();

        if (breakoutEntorno)
        {
            if (dianaDoradaPrefab && !breakoutEntorno.dianaDoradaPrefab)
                breakoutEntorno.dianaDoradaPrefab = dianaDoradaPrefab;
            if (escenarioExteriorPersonalizado && !breakoutEntorno.escenarioExteriorPersonalizado)
                breakoutEntorno.escenarioExteriorPersonalizado = escenarioExteriorPersonalizado;

            breakoutEntorno.OnZonaRota -= AlRomperseZonaBreakout;
            breakoutEntorno.OnZonaRota += AlRomperseZonaBreakout;
            breakoutEntorno.OnDianaDoradaAcertada -= AlAcertarDianaDorada;
            breakoutEntorno.OnDianaDoradaAcertada += AlAcertarDianaDorada;
        }

        if (!_popupsPuntos) _popupsPuntos = GetComponent<PopupPuntos3D>();
        if (!_popupsPuntos) _popupsPuntos = gameObject.AddComponent<PopupPuntos3D>();
        _popupsPuntos.Inicializar(espacio ? espacio.cabeza : null);
    }

    void OnDestroy()
    {
        StopAllCoroutines();
        if (breakoutEntorno)
        {
            breakoutEntorno.OnZonaRota -= AlRomperseZonaBreakout;
            breakoutEntorno.OnDianaDoradaAcertada -= AlAcertarDianaDorada;
            breakoutEntorno.DesactivarBreakout();
        }
        if (_golpeRaqueta) _golpeRaqueta.OnPelotaGolpeada -= AlGolpearPelota;
        if (_lanzador)
        {
            _lanzador.OnPelotaLanzada -= AlLanzarPelota;
            _lanzador.OnPelotaPerdida -= AlPerderPelota;
        }
        if (_raquetaMano) Destroy(_raquetaMano.gameObject);
        if (_lanzador) Destroy(_lanzador.gameObject);
        LimpiarDianas();
    }

    public void Activar()
    {
        StopAllCoroutines();
        _activo = true;
        _rondaFinalizada = false;
        _modoDianasActivo = true;
        AsegurarBreakout();
        BuscarManosYAnchors();
        AsegurarObjetos();
        ReiniciarEstadisticas();
        ColocarLanzador();

        if (breakoutEntorno)
            breakoutEntorno.ActivarBreakout();

        if (_modoDianasActivo)
            ColocarDianasEnSala();
        else
            OcultarDianas();

        ActualizarVisibilidadRaqueta();
        if (_lanzador)
        {
            _lanzador.gameObject.SetActive(true);
            AplicarCadencia();
            _lanzador.Configurar(espacio ? espacio.cabeza : null, !_enPausa && !_rondaFinalizada);
        }

        OnEstadoTenisCambiado?.Invoke();
    }

    public void Desactivar()
    {
        StopAllCoroutines();
        _activo = false;
        _rondaFinalizada = false;
        if (_lanzador)
        {
            _lanzador.EstablecerActivo(false);
            _lanzador.LimpiarPelotas();
            _lanzador.gameObject.SetActive(false);
        }
        if (breakoutEntorno)
            breakoutEntorno.DesactivarBreakout();
        if (_popupsPuntos)
            _popupsPuntos.OcultarTodos();
        OcultarDianas();
        ActualizarVisibilidadRaqueta();

        OnEstadoTenisCambiado?.Invoke();
    }

    public void EstablecerPausa(bool pausado)
    {
        _enPausa = pausado;
        if (_lanzador && _activo)
            _lanzador.EstablecerActivo(!_enPausa && !_rondaFinalizada);
        ActualizarVisibilidadRaqueta();
        OnEstadoTenisCambiado?.Invoke();
    }

    public void Reiniciar()
    {
        if (!_activo) return;
        StopAllCoroutines();
        _rondaFinalizada = false;
        if (_lanzador) _lanzador.LimpiarPelotas();
        if (_popupsPuntos) _popupsPuntos.OcultarTodos();
        ReiniciarEstadisticas();
        ColocarLanzador();
        if (breakoutEntorno)
            breakoutEntorno.RestaurarPiezasYObjetivos();
        if (_modoDianasActivo)
            ColocarDianasEnSala();
        else
            OcultarDianas();
        if (_lanzador) _lanzador.EstablecerActivo(!_enPausa && !_rondaFinalizada);
        ActualizarVisibilidadRaqueta();
        OnEstadoTenisCambiado?.Invoke();
    }

    public void RecolocarDelanteJugador(bool soloLanzador = false)
    {
        if (!_activo) return;
        if (soloLanzador)
        {
            ColocarLanzador();
            OnEstadoTenisCambiado?.Invoke();
            return;
        }

        StopAllCoroutines();
        _rondaFinalizada = false;
        if (_lanzador) _lanzador.LimpiarPelotas();
        if (_popupsPuntos) _popupsPuntos.OcultarTodos();
        ReiniciarEstadisticas();
        ColocarLanzador();
        if (breakoutEntorno)
            breakoutEntorno.RestaurarPiezasYObjetivos();
        if (_modoDianasActivo)
            ColocarDianasEnSala();
        if (_lanzador) _lanzador.EstablecerActivo(!_enPausa && !_rondaFinalizada);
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
        _manoIzq = null;
        _manoDer = null;
        BuscarManosYAnchors();
        AplicarConfiguracionRaqueta();
        OnEstadoTenisCambiado?.Invoke();
    }

    public void SiguienteTamanoRaqueta()
    {
        TamanoRaqueta siguiente = (TamanoRaqueta)(((int)tamanoRaqueta + 1) % 3);
        EstablecerTamanoRaqueta(siguiente);
    }

    public void EstablecerTamanoRaqueta(TamanoRaqueta nuevoTamano)
    {
        bool cambio = tamanoRaqueta != nuevoTamano;
        tamanoRaqueta = nuevoTamano;
        if (_raquetaMano)
            _raquetaMano.EstablecerTamano(tamanoRaqueta);

        if (cambio && AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirCambioPalo();

        OnEstadoTenisCambiado?.Invoke();
    }

    public void RecalibrarMano()
    {
        _manoIzq = null;
        _manoDer = null;
        _anchorIzq = null;
        _anchorDer = null;
        BuscarManosYAnchors();
        if (_raquetaMano)
        {
            _raquetaMano.Recalibrar();
            IHand mano = manoRaqueta == Handedness.Left ? _manoIzq : _manoDer;
            Transform anchor = manoRaqueta == Handedness.Left ? _anchorIzq : _anchorDer;
            _raquetaMano.ActualizarReferencias(mano, anchor);
        }
        ActualizarVisibilidadRaqueta();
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
        _dianasAcertadas = 0;
        _piezasRotas = 0;
        _dianasDoradasAcertadas = 0;
        _puntos = 0;
        _tiempoRestante = Mathf.Max(10f, duracionRonda);
        _ultimoSegundoNotificado = Mathf.CeilToInt(_tiempoRestante);
        _ultimoEventoPuntos = null;
        _expiraEventoPuntos = 0f;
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
        _raquetaMano.EstablecerTamano(tamanoRaqueta);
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
            if (!ManoUsable(m)) continue;
            if (m.Handedness == Handedness.Left && mejorIzq == null)
                mejorIzq = m;
            else if (m.Handedness == Handedness.Right && mejorDer == null)
                mejorDer = m;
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

    void ColocarDianasEnSala()
    {
        if (!dianaPrefab)
        {
            Debug.LogWarning("[TenisManager] Falta dianaPrefab. Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
            return;
        }

        if (!espacio) return;
        int cantidadDeseada = Mathf.Min(cantidadDianasSala, PintorMeshMRUK.MaxDianas);
        espacio.ObtenerPosesDianasSala(cantidadDeseada, separacionMinimaDianas, _posesDianasTemp);
        // Precalcular y cachear candidatos de respawn para evitar escanear toda la sala al romper paredes
        espacio.ObtenerPosesDianasSala(PintorMeshMRUK.MaxDianas, separacionMinimaDianas * 0.85f, _posesRespawnCache);

        while (_dianas.Count < _posesDianasTemp.Count)
        {
            var go = Instantiate(dianaPrefab);
            go.name = $"DianaTenis_{_dianas.Count + 1}";
            var diana = go.GetComponent<DianaTenis>();
            if (!diana) diana = go.AddComponent<DianaTenis>();
            diana.OnDianaAcertada += AlAcertarDiana;
            diana.OnEstadoVisualCambiado += AlCambiarEstadoVisualDiana;
            _dianas.Add(diana);
        }

        for (int i = 0; i < _dianas.Count; i++)
        {
            if (i < _posesDianasTemp.Count)
            {
                _dianas[i].transform.SetPositionAndRotation(_posesDianasTemp[i].position, _posesDianasTemp[i].rotation);
                _dianas[i].Reiniciar();
            }
            else if (_dianas[i])
            {
                _dianas[i].gameObject.SetActive(false);
            }
        }

        SincronizarDianasEnMesh();
    }

    void OcultarDianas()
    {
        for (int i = 0; i < _dianas.Count; i++)
        {
            if (_dianas[i]) _dianas[i].gameObject.SetActive(false);
        }
        SincronizarDianasEnMesh();
    }

    void LimpiarDianas()
    {
        for (int i = 0; i < _dianas.Count; i++)
        {
            if (_dianas[i])
            {
                _dianas[i].OnDianaAcertada -= AlAcertarDiana;
                _dianas[i].OnEstadoVisualCambiado -= AlCambiarEstadoVisualDiana;
                Destroy(_dianas[i].gameObject);
            }
        }
        _dianas.Clear();
        SincronizarDianasEnMesh();
    }

    void AlCambiarEstadoVisualDiana(DianaTenis _)
    {
        _dianasSucias = true;
    }

    void SincronizarDianasEnMesh()
    {
        _dianasSucias = false;
        if (!pintorMesh) pintorMesh = GetComponent<PintorMeshMRUK>();
        if (!pintorMesh) pintorMesh = FindFirstObjectByType<PintorMeshMRUK>();
        if (!pintorMesh) return;

        if (!_activo || !_modoDianasActivo)
        {
            pintorMesh.ActualizarDianasTenis(null, null, 0, false);
            return;
        }

        int count = 0;
        for (int i = 0; i < _dianas.Count && count < PintorMeshMRUK.MaxDianas; i++)
        {
            var d = _dianas[i];
            if (!d || !d.VisibleEnMesh) continue;

            Vector3 pos = d.PosicionSuperficie;
            Vector3 normal = d.NormalSuperficie;
            if (normal.sqrMagnitude > 1e-6f) normal.Normalize();
            else normal = Vector3.forward;
            float escala = Mathf.Max(0.01f, d.EscalaAnimacion);
            float estado = d.Acertada ? -escala : escala;

            _bufferPosRadio[count] = new Vector4(pos.x, pos.y, pos.z, d.Radio);
            _bufferNormalEstado[count] = new Vector4(normal.x, normal.y, normal.z, estado);
            count++;
        }

        pintorMesh.ActualizarDianasTenis(_bufferPosRadio, _bufferNormalEstado, count, count > 0);
    }

    void AlAcertarDiana(DianaTenis diana)
    {
        if (!_activo || !_modoDianasActivo || _rondaFinalizada) return;
        _dianasAcertadas++;
        SumarPuntos(puntosDianaNormal, $"+{puntosDianaNormal} pts · ¡DIANA!");
        if (_popupsPuntos && diana)
        {
            _popupsPuntos.ActualizarCabeza(espacio ? espacio.cabeza : null);
            _popupsPuntos.Mostrar(diana.PosicionSuperficie, $"+{puntosDianaNormal}", new Color(0.42f, 1f, 0.45f, 1f), escala: 1.25f, duracion: 1.0f);
        }
        if (diana)
            StartCoroutine(RespawnDianaNormalCoroutine(diana));
    }

    void AlRomperseZonaBreakout(Vector3 puntoImpacto, float radioAfectado, bool esTecho)
    {
        if (!_activo || _rondaFinalizada) return;
        _piezasRotas++;
        string origen = esTecho ? "TECHO ROTO" : "MURO ROTO";
        SumarPuntos(puntosPorPieza, $"+{puntosPorPieza} pts · {origen}");
        if (_popupsPuntos)
        {
            _popupsPuntos.ActualizarCabeza(espacio ? espacio.cabeza : null);
            _popupsPuntos.Mostrar(puntoImpacto, $"+{puntosPorPieza}", new Color(0.32f, 0.95f, 1f, 1f), escala: 0.95f, duracion: 0.85f);
        }
        ReubicarDianasEnZonaRota(puntoImpacto, radioAfectado);
    }

    void AlAcertarDianaDorada(DianaDoradaTenis diana)
    {
        if (!_activo || _rondaFinalizada) return;
        _dianasDoradasAcertadas++;
        SumarPuntos(puntosDianaDorada, $"+{puntosDianaDorada} pts · ¡DIANA DORADA!");
        if (_popupsPuntos && diana)
        {
            _popupsPuntos.ActualizarCabeza(espacio ? espacio.cabeza : null);
            _popupsPuntos.Mostrar(diana.transform.position, $"+{puntosDianaDorada}\n¡DORADA!", new Color(1f, 0.86f, 0.16f, 1f), escala: 1.55f, duracion: 1.25f);
        }
    }

    void SumarPuntos(int delta, string etiqueta)
    {
        _puntos += delta;
        if (_puntos > _mejorPuntuacion)
            _mejorPuntuacion = _puntos;
        _ultimoEventoPuntos = etiqueta;
        _expiraEventoPuntos = Time.time + 1.8f;
        OnEstadoTenisCambiado?.Invoke();
    }

    IEnumerator RespawnDianaNormalCoroutine(DianaTenis diana)
    {
        float espera = Mathf.Max(0.6f, tiempoRespawnDianaNormal);
        float t = 0f;
        while (t < espera)
        {
            if (!_activo || _rondaFinalizada) yield break;
            if (!_enPausa) t += Time.deltaTime;
            yield return null;
        }

        if (!_activo || _rondaFinalizada || !diana) yield break;
        ReubicarDianaNormal(diana);
    }

    void ReubicarDianasEnZonaRota(Vector3 centroRoto, float radioRoto)
    {
        float radioAfectado = radioRoto + 0.24f;
        float radio2 = radioAfectado * radioAfectado;

        for (int i = 0; i < _dianas.Count; i++)
        {
            var d = _dianas[i];
            if (!d || !d.gameObject.activeInHierarchy || d.Acertada) continue;
            if ((d.PosicionSuperficie - centroRoto).sqrMagnitude <= radio2)
                ReubicarDianaNormal(d);
        }
    }

    void ReubicarDianaNormal(DianaTenis diana)
    {
        if (!diana || !espacio) return;

        if (_posesRespawnCache.Count == 0)
            espacio.ObtenerPosesDianasSala(PintorMeshMRUK.MaxDianas, separacionMinimaDianas * 0.85f, _posesRespawnCache);
        if (_posesRespawnCache.Count == 0)
        {
            diana.gameObject.SetActive(false);
            _dianasSucias = true;
            return;
        }

        float sep2 = separacionMinimaDianas * separacionMinimaDianas;
        int totalCand = _posesRespawnCache.Count;
        int inicio = UnityEngine.Random.Range(0, totalCand);

        for (int k = 0; k < totalCand; k++)
        {
            Pose cand = _posesRespawnCache[(inicio + k) % totalCand];
            if (breakoutEntorno && breakoutEntorno.EstaSuperficieRotaEn(cand.position, 0.22f))
                continue;

            bool ocupada = false;
            for (int j = 0; j < _dianas.Count; j++)
            {
                var otra = _dianas[j];
                if (!otra || otra == diana || !otra.gameObject.activeInHierarchy) continue;
                if ((otra.PosicionSuperficie - cand.position).sqrMagnitude < sep2)
                {
                    ocupada = true;
                    break;
                }
            }

            if (!ocupada)
            {
                diana.transform.SetPositionAndRotation(cand.position, cand.rotation);
                diana.Reiniciar();
                _dianasSucias = true;
                return;
            }
        }

        // Si no queda ninguna superficie intacta libre, limpiarla de la mesh
        diana.gameObject.SetActive(false);
        _dianasSucias = true;
    }

    void FinalizarRonda()
    {
        _rondaFinalizada = true;
        _tiempoRestante = 0f;
        _ultimoSegundoNotificado = 0;
        if (_puntos > _mejorPuntuacion)
            _mejorPuntuacion = _puntos;

        if (_lanzador)
            _lanzador.EstablecerActivo(false);

        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirFinRondaTenis();

        _ultimoEventoPuntos = $"¡TIEMPO! Puntuación final: {_puntos} pts";
        OnEstadoTenisCambiado?.Invoke();
        OnRondaFinalizada?.Invoke(_puntos);
    }

    void Update()
    {
        if (!_activo) return;

        if (!_enPausa && !_rondaFinalizada)
        {
            _tiempoRestante = Mathf.Max(0f, _tiempoRestante - Time.deltaTime);
            if (_tiempoRestante <= 0f)
            {
                FinalizarRonda();
            }
            else
            {
                int segActual = Mathf.CeilToInt(_tiempoRestante);
                if (segActual != _ultimoSegundoNotificado)
                {
                    _ultimoSegundoNotificado = segActual;
                    OnEstadoTenisCambiado?.Invoke();
                }
            }
        }

        IHand manoActiva = manoRaqueta == Handedness.Left ? _manoIzq : _manoDer;
        bool sinPoseRaqueta = !_raquetaMano || !_raquetaMano.TienePose;
        if ((!ManoUsable(manoActiva) || sinPoseRaqueta) && Time.time >= _proximaBusquedaManos)
        {
            _proximaBusquedaManos = Time.time + 0.4f;
            BuscarManosYAnchors();
        }

#if UNITY_EDITOR
        if (_enPausa || _rondaFinalizada) return;
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.tKey.wasPressedThisFrame && _lanzador)
            _lanzador.LanzarPelota();
        else if (kb.cKey.wasPressedThisFrame)
            SiguienteTamanoRaqueta();
        else if (kb.rKey.wasPressedThisFrame)
            RecolocarDelanteJugador();
        else if (kb.spaceKey.wasPressedThisFrame)
            GolpearPelotaCercanaEditor();
#endif
    }

    void LateUpdate()
    {
        if (_dianasSucias)
            SincronizarDianasEnMesh();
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

        Vector3 objetivoPos = _lanzador.transform.position + Vector3.up * 0.7f;
        if (_modoDianasActivo)
        {
            DianaTenis dianaObj = BuscarDianaActivaCercana(masCercana.transform.position);
            if (dianaObj)
                objetivoPos = dianaObj.transform.position;
        }

        Vector3 dir = (objetivoPos - masCercana.transform.position).normalized;
        Vector3 vel = dir * 7.5f + Vector3.up * 1.4f;
        masCercana.Cuerpo.linearVelocity = vel;
        masCercana.MarcarGolpeada();
        AlGolpearPelota(vel.magnitude);
    }

    DianaTenis BuscarDianaActivaCercana(Vector3 desde)
    {
        DianaTenis mejor = null;
        float mejorDist = float.MaxValue;
        for (int i = 0; i < _dianas.Count; i++)
        {
            var d = _dianas[i];
            if (!d || !d.gameObject.activeInHierarchy || d.Acertada) continue;
            float dist = (d.transform.position - desde).sqrMagnitude;
            if (dist < mejorDist)
            {
                mejorDist = dist;
                mejor = d;
            }
        }
        return mejor;
    }
#endif
}
