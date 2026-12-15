using Oculus.Interaction;
using Oculus.Interaction.Input;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Controla el menú 3D WorldSpace (pestañas Jugar, Ajustes y Gestos) y el HUD flotante
/// de la aplicación, gestionando eventos, pausa global e interacción con manos/mandos.
/// </summary>
public partial class MenuJuegoUI : MonoBehaviour
{
    enum PestanaMenu
    {
        Jugar,
        Ajustes,
        Gestos
    }

    [Header("Referencias")]
    public PlaySpace espacio;
    public Partida partida;
    public CargadorNiveles cargador;
    public GameManager gameManager;
    public ModoHistoriaManager historia;
    public SelectorPalo selectorPalo;
    public PaloMano paloMano;
    public GuiaVisual guiaVisual;
    public TenisManager tenis;
    public BoxeoManager boxeo;
    public PvpManager pvp;

    [Header("Configuración MR")]
    public bool mostrarMenuInicial = true;
    public float distanciaMenu = 0.62f;
    public float alturaRelativaMenu = -0.06f;
    public float distanciaHud = 0.95f;
    public float alturaRelativaHud = 0.24f;

    static readonly Color ColorFondoPanel = new Color(0.07f, 0.10f, 0.15f, 0.94f);
    static readonly Color ColorFondoTarjeta = new Color(0.11f, 0.15f, 0.22f, 0.95f);
    static readonly Color ColorFondoHud = new Color(0.06f, 0.09f, 0.14f, 0.78f);
    static readonly Color ColorSeccion = new Color(0.58f, 0.80f, 0.98f, 1f);
    static readonly Color ColorTextoSecundario = new Color(0.82f, 0.88f, 0.95f, 1f);
    static readonly Color ColorTabInactiva = new Color(0.14f, 0.19f, 0.28f, 1f);
    static readonly Color ColorTabActiva = new Color(0.16f, 0.44f, 0.68f, 1f);
    static readonly Color ColorBotonNormal = new Color(0.19f, 0.25f, 0.35f, 1f);
    static readonly Color ColorBotonActivo = new Color(0.11f, 0.55f, 0.42f, 1f);
    static readonly Color ColorBotonPrimario = new Color(0.13f, 0.64f, 0.38f, 1f);
    static readonly Color ColorBotonHistoria = new Color(0.58f, 0.38f, 0.12f, 1f);
    static readonly Color ColorBotonAviso = new Color(0.74f, 0.40f, 0.12f, 1f);
    static readonly Color ColorBotonSala = new Color(0.18f, 0.38f, 0.60f, 1f);
    static readonly Color ColorBotonDeshabilitado = new Color(0.16f, 0.18f, 0.22f, 0.65f);
    static readonly Color ColorEstadoOk = new Color(0.46f, 0.90f, 0.62f, 1f);
    static readonly Color ColorEstadoError = new Color(1.00f, 0.62f, 0.32f, 1f);

    // HUD
    Canvas _hudCanvas;
    TextMeshProUGUI _txtHudTitulo;
    TextMeshProUGUI _txtHudDatos;
    TextMeshProUGUI _txtHudDetalle;
    TextMeshProUGUI _txtHudAviso;
    bool _hudPosInicializada;

    // Menú — estructura general y pestañas
    Canvas _menuCanvas;
    TextMeshProUGUI _txtMenuSubtitulo;
    Button _btnTabJugar;
    Button _btnTabAjustes;
    Button _btnTabGestos;
    GameObject _bannerErrorSala;
    TextMeshProUGUI _txtBannerErrorSala;
    GameObject _vistaJugar;
    GameObject _vistaAjustes;
    GameObject _vistaGestos;

    // Pestaña JUGAR
    TextMeshProUGUI _txtMenuInfo;
    Button _btnExpHistoria;
    Button _btnExpLibre;
    GameObject _grupoHistoria;
    TextMeshProUGUI _txtHistoriaRuta;
    GameObject _grupoLibre;
    Button _btnInfinito;
    Button _btnTenis;
    Button _btnBoxeo;
    Button _btnPvp;
    GameObject _bloquePalos;
    Button[] _btnsPalos;
    TextMeshProUGUI[] _txtsPalos;
    GameObject _bloqueRaquetas;
    Button[] _btnsRaquetas;
    TextMeshProUGUI _txtPrincipal;
    GameObject _filaAccionesPartida;
    Button _btnReiniciar;
    TextMeshProUGUI _txtReiniciar;
    Button _btnRecuperar;
    Button _btnSaltarNivel;
    TextMeshProUGUI _txtSaltarNivel;

    // Pestaña AJUSTES
    TextMeshProUGUI _txtTituloAjustesDeporte;
    GameObject _filaAjustesGolf;
    TextMeshProUGUI _txtManoPalo;
    Button _btnGuia;
    TextMeshProUGUI _txtGuia;
    GameObject _filaAjustesTenis;
    TextMeshProUGUI _txtCadenciaTenis;
    TextMeshProUGUI _txtManoTenis;
    TextMeshProUGUI _txtTamanoRaqueta;
    GameObject _filaAjustesPvp;
    Button _btnVelocidadPvp;
    TextMeshProUGUI _txtVelocidadPvp;
    TextMeshProUGUI _txtAjustesDeporteInfo;
    Button _btnRecolocar;
    TextMeshProUGUI _txtRecolocar;
    Button _btnRecargarSala;
    TextMeshProUGUI _txtRecargarSala;
    TextMeshProUGUI _txtEstadoSala;

    // Pestaña GESTOS
    TextMeshProUGUI _txtGestosModoActual;
    GameObject _bloqueGestosGolf;
    GameObject _bloqueGestosTenis;
    GameObject _bloqueGestosOtros;

    PestanaMenu _pestanaActual = PestanaMenu.Jugar;
    TipoExperiencia _expSeleccionada = TipoExperiencia.ModoHistoria;
    ModoJuego _modoSeleccionado = ModoJuego.Infinito;
    bool _menuAbierto;
    bool _enMenuInicial;
    bool _inicioCompletado;
    bool _suscrito;
    string _progresoGesto;
    string _avisoGesto;
    float _expiraAvisoGesto;

    public bool MenuAbierto => _menuAbierto;

    public void EstablecerProgresoGesto(string texto)
    {
        if (_progresoGesto == texto) return;
        _progresoGesto = texto;
        RefrescarTodo();
    }

    public void MostrarAvisoGesto(string mensaje, float duracion = 2.2f)
    {
        _progresoGesto = null;
        _avisoGesto = mensaje;
        _expiraAvisoGesto = Time.time + duracion;
        RefrescarTodo();
    }

    void Awake()
    {
        ResolverReferencias();
        AsegurarEventSystem();
        CrearHud();
        CrearMenu();
    }

    void OnEnable()
    {
        SuscribirEventos();
    }

    void Start()
    {
        ResolverReferencias();
        SuscribirEventos();

        if (partida && partida.cartel)
            partida.cartel.gameObject.SetActive(false);

        if (partida)
            _modoSeleccionado = partida.ModoActual;

        _menuCanvas.gameObject.SetActive(false);
        _hudCanvas.gameObject.SetActive(false);
    }

    void OnDisable()
    {
        if (!_suscrito) return;
        if (partida) partida.OnEstadoCambiado -= RefrescarTodo;
        if (selectorPalo) selectorPalo.OnPaloCambiado -= AlCambiarPalo;
        if (paloMano) paloMano.OnManoCambiada -= AlCambiarManoPalo;
        if (espacio)
        {
            espacio.OnJugadorMovido -= AlMoverseJugador;
            espacio.OnErrorSala -= AlErrorSala;
        }
        if (tenis) tenis.OnEstadoTenisCambiado -= RefrescarTodo;
        if (boxeo) boxeo.OnEstadoBoxeoCambiado -= RefrescarTodo;
        if (pvp) pvp.OnEstadoPvpCambiado -= RefrescarTodo;
        if (gameManager) gameManager.OnEstadoJuegoCambiado -= RefrescarTodo;
        if (historia)
        {
            historia.OnHistoriaCambiada -= RefrescarTodo;
            historia.OnHistoriaCompletada -= AlCompletarHistoria;
        }
        _suscrito = false;
    }

    void ResolverReferencias()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (!gameManager) gameManager = GetComponent<GameManager>();
        if (!gameManager) gameManager = FindFirstObjectByType<GameManager>();
        if (!gameManager) gameManager = gameObject.AddComponent<GameManager>();
        gameManager.ResolverReferencias();

        if (!historia) historia = gameManager.historia;
        if (!guiaVisual) guiaVisual = GetComponent<GuiaVisual>();
        if (!guiaVisual) guiaVisual = FindFirstObjectByType<GuiaVisual>();
        if (!tenis) tenis = gameManager.tenis;
        if (!boxeo) boxeo = gameManager.boxeo;
        if (!pvp) pvp = gameManager.pvp;
        if (!partida) partida = gameManager.partida;
        if (!cargador) cargador = gameManager.cargador;
        if (!selectorPalo && partida) selectorPalo = partida.selectorPalo;
        if (!selectorPalo) selectorPalo = FindFirstObjectByType<SelectorPalo>();
        if (!paloMano && partida) paloMano = partida.paloMano;
        if (!paloMano && selectorPalo) paloMano = selectorPalo.GetComponent<PaloMano>();
        if (!paloMano) paloMano = FindFirstObjectByType<PaloMano>();
    }

    void SuscribirEventos()
    {
        if (_suscrito) return;
        if (partida) partida.OnEstadoCambiado += RefrescarTodo;
        if (selectorPalo) selectorPalo.OnPaloCambiado += AlCambiarPalo;
        if (paloMano) paloMano.OnManoCambiada += AlCambiarManoPalo;
        if (espacio)
        {
            espacio.OnJugadorMovido += AlMoverseJugador;
            espacio.OnErrorSala += AlErrorSala;
        }
        if (tenis) tenis.OnEstadoTenisCambiado += RefrescarTodo;
        if (boxeo) boxeo.OnEstadoBoxeoCambiado += RefrescarTodo;
        if (pvp) pvp.OnEstadoPvpCambiado += RefrescarTodo;
        if (gameManager) gameManager.OnEstadoJuegoCambiado += RefrescarTodo;
        if (historia)
        {
            historia.OnHistoriaCambiada += RefrescarTodo;
            historia.OnHistoriaCompletada += AlCompletarHistoria;
        }
        _suscrito = true;
    }

    void AlCambiarPalo(int _) => RefrescarTodo();
    void AlCambiarManoPalo(Handedness _) => RefrescarTodo();
    void AlMoverseJugador(Vector3 _) => RefrescarTodo();

    void AlErrorSala(string _)
    {
        if (!_menuAbierto)
            AbrirMenu(esInicio: !_inicioCompletado);
        else
            RefrescarTodo();
    }

    void AlCompletarHistoria()
    {
        _expSeleccionada = TipoExperiencia.ModoHistoria;
        _pestanaActual = PestanaMenu.Jugar;
        AbrirMenu(esInicio: false);
    }

    void Update()
    {
        if (!_inicioCompletado && espacio && espacio.TieneHoyo)
        {
            _inicioCompletado = true;
            if (mostrarMenuInicial && !_menuAbierto)
                AbrirMenu(esInicio: true);
            else
                RefrescarTodo();
        }
        else if (!_inicioCompletado && !_menuAbierto && Time.timeSinceLevelLoad > 4f &&
                 (!espacio || espacio.SalaActual == null))
        {
            AbrirMenu(esInicio: true);
        }

        bool pulsarMenu = false;
#if UNITY_EDITOR
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
            pulsarMenu = true;
#endif
        if (OVRInput.GetDown(OVRInput.Button.Start) || OVRInput.GetDown(OVRInput.Button.Two))
            pulsarMenu = true;

        if (pulsarMenu)
        {
            if (!_menuAbierto)
                AbrirMenu(esInicio: !_inicioCompletado);
            else if (_enMenuInicial && _inicioCompletado)
                IniciarDesdeMenu();
            else
                AlternarMenu();
        }

        if (!string.IsNullOrEmpty(_avisoGesto) && Time.time >= _expiraAvisoGesto)
        {
            _avisoGesto = null;
            RefrescarTodo();
        }
    }

    void LateUpdate()
    {
        if (!espacio || !espacio.cabeza) return;

        bool hayErrorSala = !string.IsNullOrEmpty(espacio.ErrorSala);
        bool mostrarHud = (_inicioCompletado || hayErrorSala) && !_menuAbierto;
        if (_hudCanvas.gameObject.activeSelf != mostrarHud)
            _hudCanvas.gameObject.SetActive(mostrarHud);

        if (mostrarHud)
            ActualizarTransformHud();
    }

    public void AbrirMenu(bool esInicio = false)
    {
        _enMenuInicial = esInicio;
        _menuAbierto = true;
        _pestanaActual = TieneProblemaSala() && esInicio ? PestanaMenu.Ajustes : PestanaMenu.Jugar;

        if (!esInicio && gameManager)
        {
            _expSeleccionada = gameManager.ExperienciaActual;
            _modoSeleccionado = gameManager.ModoLibreActual;
        }
        EstablecerPausaGlobal(true);

        PosicionarMenuFrenteAJugador();
        _menuCanvas.gameObject.SetActive(true);
        RefrescarTodo();
    }

    public void CerrarMenu()
    {
        if (_enMenuInicial)
        {
            IniciarDesdeMenu();
            return;
        }

        _menuAbierto = false;
        _pestanaActual = PestanaMenu.Jugar;
        _menuCanvas.gameObject.SetActive(false);
        EstablecerPausaGlobal(false);
        RefrescarTodo();
    }

    public void AlternarMenu()
    {
        if (_menuAbierto) CerrarMenu();
        else AbrirMenu(esInicio: false);
    }

    void SeleccionarPestana(PestanaMenu pestana)
    {
        if (_pestanaActual == pestana) return;
        _pestanaActual = pestana;
        RefrescarTodo();
    }

    void IniciarDesdeMenu()
    {
        _enMenuInicial = false;
        _menuAbierto = false;
        _pestanaActual = PestanaMenu.Jugar;
        _menuCanvas.gameObject.SetActive(false);

        EstablecerPausaGlobal(false);
        if (gameManager)
        {
            if (_expSeleccionada == TipoExperiencia.ModoHistoria)
                gameManager.IniciarModoHistoria();
            else
                gameManager.IniciarJuegoLibre(_modoSeleccionado);
        }
        RefrescarTodo();
    }

    void EstablecerPausaGlobal(bool pausado)
    {
        if (gameManager)
        {
            gameManager.EstablecerPausa(pausado);
            return;
        }
        if (partida) partida.EstablecerPausa(pausado);
        if (tenis) tenis.EstablecerPausa(pausado);
        if (boxeo) boxeo.EstablecerPausa(pausado);
        if (pvp) pvp.EstablecerPausa(pausado);
        if (historia) historia.EstablecerPausa(pausado);
    }

    void AsegurarEventSystem()
    {
        var es = FindFirstObjectByType<EventSystem>();
        if (!es)
        {
            var go = new GameObject("EventSystem");
            es = go.AddComponent<EventSystem>();
        }

        var pointableModule = es.GetComponent<PointableCanvasModule>();
        if (!pointableModule)
            pointableModule = es.gameObject.AddComponent<PointableCanvasModule>();
        pointableModule.ExclusiveMode = !Application.isEditor;

        if (!es.GetComponent<InputSystemUIInputModule>())
            es.gameObject.AddComponent<InputSystemUIInputModule>();
    }

    Camera ResolverCamara()
    {
        if (espacio && espacio.cabeza)
        {
            var cam = espacio.cabeza.GetComponent<Camera>();
            if (cam) return cam;
        }
        return Camera.main;
    }

    bool TieneProblemaSala()
    {
        if (espacio && !string.IsNullOrEmpty(espacio.ErrorSala)) return true;
        return espacio && espacio.SalaActual == null;
    }

    void SeleccionarExperiencia(TipoExperiencia exp)
    {
        _expSeleccionada = exp;
        if (!_enMenuInicial && gameManager)
        {
            if (exp == TipoExperiencia.ModoHistoria)
            {
                if (!historia || !historia.Activo)
                    gameManager.IniciarModoHistoria();
            }
            else
            {
                if (gameManager.ExperienciaActual != TipoExperiencia.JuegoLibre)
                    gameManager.IniciarJuegoLibre(_modoSeleccionado);
            }
        }
        RefrescarTodo();
    }

    void SeleccionarModoLibre(ModoJuego modo)
    {
        _expSeleccionada = TipoExperiencia.JuegoLibre;
        _modoSeleccionado = modo;
        if (!_enMenuInicial && gameManager)
            gameManager.IniciarJuegoLibre(modo);
        RefrescarTodo();
    }

    void SeleccionarPalo(int indice)
    {
        if (selectorPalo) selectorPalo.SeleccionarPalo(indice);
        RefrescarTodo();
    }

    void SeleccionarTamanoRaqueta(TamanoRaqueta tamano)
    {
        if (tenis) tenis.EstablecerTamanoRaqueta(tamano);
        RefrescarTodo();
    }

    void AlPulsarSiguienteRaqueta()
    {
        if (tenis) tenis.SiguienteTamanoRaqueta();
        RefrescarTodo();
    }

    void AlPulsarPrincipal()
    {
        if (historia && historia.HistoriaCompletada && _expSeleccionada == TipoExperiencia.ModoHistoria)
        {
            _enMenuInicial = false;
            _menuAbierto = false;
            _pestanaActual = PestanaMenu.Jugar;
            _menuCanvas.gameObject.SetActive(false);
            EstablecerPausaGlobal(false);
            if (gameManager) gameManager.IniciarModoHistoria();
            RefrescarTodo();
            return;
        }

        if (_enMenuInicial)
            IniciarDesdeMenu();
        else
            CerrarMenu();
    }

    void AlPulsarRecuperar()
    {
        if (_enMenuInicial || !partida) return;
        if (partida.RecuperarPosicionInicial())
            CerrarMenu();
    }

    void AlPulsarManoPalo()
    {
        if (!paloMano && partida) paloMano = partida.paloMano;
        if (!paloMano && selectorPalo) paloMano = selectorPalo.GetComponent<PaloMano>();
        if (!paloMano) paloMano = FindFirstObjectByType<PaloMano>();
        if (!paloMano) return;
        paloMano.CambiarMano();
        RefrescarTodo();
    }

    void AlPulsarRecolocar()
    {
        if (_enMenuInicial)
        {
            IniciarDesdeMenu();
            return;
        }
        if (gameManager) gameManager.RecolocarZonaActual();
        else if (cargador) cargador.RecolocarHoyo();
        CerrarMenu();
    }

    void AlPulsarGuia()
    {
        if (!guiaVisual) return;
        guiaVisual.Alternar();
        RefrescarTodo();
    }

    void AlPulsarRecalibrarManos()
    {
        if (gameManager) gameManager.RecalibrarManosActual();
        else if (tenis && tenis.Activo) tenis.RecalibrarMano();

        CerrarMenu();
        MostrarAvisoGesto("Manos recalibradas", 1.8f);
    }

    void AlPulsarRecargarSala()
    {
        if (!gameManager || gameManager.RecargandoSala) return;
        gameManager.RecargarSalaMRUK(reactivarDeporteActual: !_enMenuInicial);
        RefrescarTodo();
    }

    void AlPulsarCadenciaTenis()
    {
        if (!tenis) return;
        tenis.SiguienteCadencia();
        RefrescarTodo();
    }

    void AlPulsarManoTenis()
    {
        if (!tenis) return;
        tenis.CambiarManoRaqueta();
        RefrescarTodo();
    }

    void AlPulsarVelocidadPvp()
    {
        if (!pvp) return;
        pvp.SiguienteVelocidadMaxima();
        RefrescarTodo();
    }

    void AlPulsarReiniciar()
    {
        if (historia && historia.HistoriaCompletada)
        {
            SeleccionarExperiencia(TipoExperiencia.JuegoLibre);
            return;
        }

        _enMenuInicial = false;
        _menuAbierto = false;
        _pestanaActual = PestanaMenu.Jugar;
        _menuCanvas.gameObject.SetActive(false);
        EstablecerPausaGlobal(false);
        if (gameManager)
        {
            if (_expSeleccionada == TipoExperiencia.ModoHistoria && historia && historia.Activo)
                historia.ReiniciarRetoActual();
            else if (_expSeleccionada == TipoExperiencia.ModoHistoria)
                gameManager.IniciarModoHistoria();
            else
                gameManager.IniciarJuegoLibre(_modoSeleccionado);
        }
        RefrescarTodo();
    }

    void AlPulsarSaltarNivel()
    {
        if (_enMenuInicial) return;

        bool historiaActiva = gameManager && gameManager.ExperienciaActual == TipoExperiencia.ModoHistoria && historia && historia.Activo;
        if (historiaActiva)
        {
            if (!historia.permitirDebugSaltarReto) return;

            if (historia.IndiceReto >= ModoHistoriaManager.TotalRetos)
            {
                historia.SaltarRetoActual(instantaneo: true);
                return;
            }

            _enMenuInicial = false;
            _menuAbierto = false;
            _pestanaActual = PestanaMenu.Jugar;
            _menuCanvas.gameObject.SetActive(false);
            EstablecerPausaGlobal(false);
            historia.SaltarRetoActual(instantaneo: true);
            RefrescarTodo();
            return;
        }

        if (gameManager && gameManager.ExperienciaActual == TipoExperiencia.JuegoLibre &&
            gameManager.ModoLibreActual == ModoJuego.Infinito && cargador)
        {
            _menuAbierto = false;
            _pestanaActual = PestanaMenu.Jugar;
            _menuCanvas.gameObject.SetActive(false);
            EstablecerPausaGlobal(false);
            cargador.Siguiente();
            RefrescarTodo();
        }
    }
}
