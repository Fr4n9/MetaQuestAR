using Oculus.Interaction;
using Oculus.Interaction.Input;
using Oculus.Interaction.Surfaces;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class MenuJuegoUI : MonoBehaviour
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
    Button _btnPrincipal;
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
    Button _btnManoPalo;
    TextMeshProUGUI _txtManoPalo;
    Button _btnGuia;
    TextMeshProUGUI _txtGuia;
    GameObject _filaAjustesTenis;
    Button _btnCadenciaTenis;
    TextMeshProUGUI _txtCadenciaTenis;
    Button _btnManoTenis;
    TextMeshProUGUI _txtManoTenis;
    Button _btnTamanoRaqueta;
    TextMeshProUGUI _txtTamanoRaqueta;
    GameObject _filaAjustesPvp;
    Button _btnVelocidadPvp;
    TextMeshProUGUI _txtVelocidadPvp;
    TextMeshProUGUI _txtAjustesDeporteInfo;
    Button _btnRecolocar;
    TextMeshProUGUI _txtRecolocar;
    Button _btnRecalibrarManos;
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

    void CrearHud()
    {
        var go = new GameObject("HUDCanvas");
        _hudCanvas = go.AddComponent<Canvas>();
        _hudCanvas.renderMode = RenderMode.WorldSpace;
        _hudCanvas.worldCamera = ResolverCamara();

        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(520f, 150f);
        rt.localScale = Vector3.one * 0.00068f;

        var fondo = CrearPanel(rt, "Fondo", ColorFondoHud, 10f, raycastTarget: false);
        var layout = fondo.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(18, 18, 12, 12);
        layout.spacing = 4f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        _txtHudTitulo = CrearTexto(fondo, "Titulo", "MODO HISTORIA", 19, FontStyles.Bold, ColorSeccion, 24f);
        _txtHudDatos = CrearTexto(fondo, "Datos", "", 25, FontStyles.Bold, Color.white, 34f);
        _txtHudDetalle = CrearTexto(fondo, "Detalle", "", 18, FontStyles.Normal, ColorTextoSecundario, 24f);
        _txtHudAviso = CrearTexto(fondo, "Aviso", "", 18, FontStyles.Bold, new Color(1f, 0.84f, 0.35f, 1f), 26f);
    }

    void CrearMenu()
    {
        const float ancho = 760f;
        const float alto = 820f;

        var go = new GameObject("MenuJuegoCanvas");
        _menuCanvas = go.AddComponent<Canvas>();
        _menuCanvas.renderMode = RenderMode.WorldSpace;
        _menuCanvas.worldCamera = ResolverCamara();

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 2f;
        go.AddComponent<GraphicRaycaster>();

        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(ancho, alto);
        rt.localScale = Vector3.one * 0.00075f;

        ConfigurarInteraccionXR(go, _menuCanvas, ancho, alto);

        var fondo = CrearPanel(rt, "PanelPrincipal", ColorFondoPanel, 18f);
        var layout = fondo.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(26, 26, 20, 20);
        layout.spacing = 12f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        // Cabecera compacta
        CrearTexto(fondo, "Titulo", "DEPORTES MR · QUEST 3", 28, FontStyles.Bold, Color.white, 34f, TextAlignmentOptions.Center);
        _txtMenuSubtitulo = CrearTexto(fondo, "Subtitulo", "Menú Inicial", 18, FontStyles.Normal, ColorSeccion, 24f, TextAlignmentOptions.Center);

        // Barra de 3 pestañas ordenadas
        var filaTabs = CrearFilaHorizontal(fondo, "BarraPestanas", 50f, 10f);
        _btnTabJugar = CrearBoton(filaTabs, "TabJugar", "JUGAR", 19, () => SeleccionarPestana(PestanaMenu.Jugar), out _, 0f, ColorTabActiva);
        _btnTabAjustes = CrearBoton(filaTabs, "TabAjustes", "AJUSTES", 19, () => SeleccionarPestana(PestanaMenu.Ajustes), out _, 0f, ColorTabInactiva);
        _btnTabGestos = CrearBoton(filaTabs, "TabGestos", "GESTOS", 19, () => SeleccionarPestana(PestanaMenu.Gestos), out _, 0f, ColorTabInactiva);

        // Banner de aviso si falla la sala MRUK (oculto cuando la sala está bien)
        var bannerTarjeta = CrearTarjeta(fondo, "BannerErrorSala", new Color(0.45f, 0.20f, 0.10f, 0.96f), 58f);
        var bannerHl = bannerTarjeta.gameObject.AddComponent<HorizontalLayoutGroup>();
        bannerHl.padding = new RectOffset(12, 12, 8, 8);
        bannerHl.spacing = 10f;
        bannerHl.childControlWidth = true;
        bannerHl.childControlHeight = true;
        bannerHl.childForceExpandWidth = true;
        bannerHl.childForceExpandHeight = true;
        _txtBannerErrorSala = CrearTexto(bannerTarjeta, "TxtBannerSala", "Sala MRUK no detectada", 15, FontStyles.Bold, Color.white, 42f, TextAlignmentOptions.MidlineLeft);
        _txtBannerErrorSala.GetComponent<LayoutElement>().flexibleWidth = 2.4f;
        var btnRecargaRapida = CrearBoton(bannerTarjeta, "BtnRecargaRapida", "RECARGAR", 16, AlPulsarRecargarSala, out _, 0f, ColorBotonAviso);
        btnRecargaRapida.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        _bannerErrorSala = bannerTarjeta.gameObject;
        _bannerErrorSala.SetActive(false);

        CrearVistaJugar(fondo);
        CrearVistaAjustes(fondo);
        CrearVistaGestos(fondo);
    }

    void CrearVistaJugar(RectTransform padre)
    {
        var vistaRt = CrearContenedorVertical(padre, "VistaJugar", 12f);
        _vistaJugar = vistaRt.gameObject;

        // Tarjeta de resumen del estado actual
        var tarjetaInfo = CrearTarjetaVertical(vistaRt, "TarjetaResumen", ColorFondoTarjeta, 14, 10, 4f);
        _txtMenuInfo = CrearTexto(tarjetaInfo, "Info", "", 17, FontStyles.Normal, ColorTextoSecundario, 42f, TextAlignmentOptions.Center);

        // Tarjeta de Modo y Deporte
        var tarjetaModo = CrearTarjetaVertical(vistaRt, "TarjetaModo", ColorFondoTarjeta, 14, 12, 10f);
        CrearTexto(tarjetaModo, "LblExp", "MODO DE PARTIDA", 16, FontStyles.Bold, ColorSeccion, 20f);
        var filaExp = CrearFilaHorizontal(tarjetaModo, "FilaExperiencia", 54f, 10f);
        _btnExpHistoria = CrearBoton(filaExp, "BtnExpHistoria", "MODO HISTORIA\n4 Retos", 18, () => SeleccionarExperiencia(TipoExperiencia.ModoHistoria));
        _btnExpLibre = CrearBoton(filaExp, "BtnExpLibre", "JUEGO LIBRE\n4 Deportes", 18, () => SeleccionarExperiencia(TipoExperiencia.JuegoLibre));

        // Bloque Historia
        var historiaRt = CrearContenedorVertical(tarjetaModo, "GrupoHistoria", 6f);
        _grupoHistoria = historiaRt.gameObject;
        _txtHistoriaRuta = CrearTexto(historiaRt, "RutaHistoria",
            "1. Golf (≤ 3 golpes)   →   2. Tenis Breakout (2:00)\n3. Boxeo (10 golpes)   →   4. Defensa MR (10 drones)",
            17, FontStyles.Normal, new Color(0.96f, 0.92f, 0.78f, 1f), 64f, TextAlignmentOptions.Center);

        // Bloque Juego Libre (2x2 deportes)
        var libreRt = CrearContenedorVertical(tarjetaModo, "GrupoJuegoLibre", 8f);
        _grupoLibre = libreRt.gameObject;
        var filaModos1 = CrearFilaHorizontal(libreRt, "FilaModos1", 56f, 10f);
        _btnInfinito = CrearBoton(filaModos1, "BtnGolfInf", "Golf", 19, () => SeleccionarModoLibre(ModoJuego.Infinito));
        _btnTenis = CrearBoton(filaModos1, "BtnTenisInf", "Tenis Breakout", 19, () => SeleccionarModoLibre(ModoJuego.Tenis));
        var filaModos2 = CrearFilaHorizontal(libreRt, "FilaModos2", 56f, 10f);
        _btnBoxeo = CrearBoton(filaModos2, "BtnBoxeoInf", "Boxeo", 19, () => SeleccionarModoLibre(ModoJuego.Boxeo));
        _btnPvp = CrearBoton(filaModos2, "BtnPvpInf", "Defensa MR", 19, () => SeleccionarModoLibre(ModoJuego.PVP));

        // Selector rápido de palo (solo visible en Golf)
        var tarjetaPalos = CrearTarjetaVertical(vistaRt, "TarjetaPalos", ColorFondoTarjeta, 14, 10, 8f);
        _bloquePalos = tarjetaPalos.gameObject;
        CrearTexto(tarjetaPalos, "LblPalo", "PALO DE GOLF", 16, FontStyles.Bold, ColorSeccion, 20f);
        var filaPalos = CrearFilaHorizontal(tarjetaPalos, "FilaPalos", 64f, 10f);
        int numPalos = selectorPalo && selectorPalo.CantidadPalos > 0 ? selectorPalo.CantidadPalos : 3;
        _btnsPalos = new Button[numPalos];
        _txtsPalos = new TextMeshProUGUI[numPalos];
        for (int i = 0; i < numPalos; i++)
        {
            int idx = i;
            _btnsPalos[i] = CrearBoton(filaPalos, $"BtnPalo{i}", $"Palo {i + 1}", 16, () => SeleccionarPalo(idx), out _txtsPalos[i]);
        }

        // Selector rápido de tamaño de raqueta (solo visible en Tenis)
        var tarjetaRaquetas = CrearTarjetaVertical(vistaRt, "TarjetaRaquetas", ColorFondoTarjeta, 14, 10, 8f);
        _bloqueRaquetas = tarjetaRaquetas.gameObject;
        CrearTexto(tarjetaRaquetas, "LblRaqueta", "TAMAÑO DE RAQUETA (O GESTO VICTORIA EN V)", 16, FontStyles.Bold, ColorSeccion, 20f);
        var filaRaquetas = CrearFilaHorizontal(tarjetaRaquetas, "FilaRaquetas", 64f, 10f);
        _btnsRaquetas = new Button[3];
        string[] etiquetasRaq = { "Pequeña\nDifícil", "Normal\nMedia", "Grande\nFácil" };
        for (int i = 0; i < 3; i++)
        {
            TamanoRaqueta tam = (TamanoRaqueta)i;
            _btnsRaquetas[i] = CrearBoton(filaRaquetas, $"BtnRaqueta{i}", etiquetasRaq[i], 16, () => SeleccionarTamanoRaqueta(tam), out _);
        }
        _bloqueRaquetas.SetActive(false);

        // Botón principal grande
        _btnPrincipal = CrearBoton(vistaRt, "BtnPrincipal", "EMPEZAR PARTIDA", 23, AlPulsarPrincipal, out _txtPrincipal, 62f, ColorBotonPrimario);

        // Acciones rápidas de la partida en curso (1 sola fila limpia)
        var filaAccionesRt = CrearFilaHorizontal(vistaRt, "FilaAccionesPartida", 50f, 10f);
        _filaAccionesPartida = filaAccionesRt.gameObject;
        _btnReiniciar = CrearBoton(filaAccionesRt, "BtnReiniciar", "REINICIAR", 17, AlPulsarReiniciar, out _txtReiniciar, 0f, ColorBotonNormal);
        _btnRecuperar = CrearBoton(filaAccionesRt, "BtnRecuperar", "RECUPERAR (+2)", 17, AlPulsarRecuperar, out _, 0f, ColorBotonAviso);
        _btnSaltarNivel = CrearBoton(filaAccionesRt, "BtnSaltarNivel", "SALTAR", 17, AlPulsarSaltarNivel, out _txtSaltarNivel, 0f, ColorBotonHistoria);
    }

    void CrearVistaAjustes(RectTransform padre)
    {
        var vistaRt = CrearContenedorVertical(padre, "VistaAjustes", 14f);
        _vistaAjustes = vistaRt.gameObject;

        // Tarjeta 1: Ajustes del deporte actual
        var tarjetaDeporte = CrearTarjetaVertical(vistaRt, "TarjetaDeporte", ColorFondoTarjeta, 16, 14, 10f);
        _txtTituloAjustesDeporte = CrearTexto(tarjetaDeporte, "TituloDeporte", "AJUSTES DEL DEPORTE", 16, FontStyles.Bold, ColorSeccion, 22f);

        var filaGolfRt = CrearFilaHorizontal(tarjetaDeporte, "FilaAjustesGolf", 54f, 10f);
        _filaAjustesGolf = filaGolfRt.gameObject;
        _btnManoPalo = CrearBoton(filaGolfRt, "BtnManoPalo", "Mano palo: Derecha", 18, AlPulsarManoPalo, out _txtManoPalo, 0f, ColorBotonNormal);
        _btnGuia = CrearBoton(filaGolfRt, "BtnGuia", "Guía visual: ON", 18, AlPulsarGuia, out _txtGuia, 0f, ColorBotonActivo);

        var filaTenisRt = CrearFilaHorizontal(tarjetaDeporte, "FilaAjustesTenis", 54f, 10f);
        _filaAjustesTenis = filaTenisRt.gameObject;
        _btnCadenciaTenis = CrearBoton(filaTenisRt, "BtnCadenciaTenis", "Cadencia: Normal", 16, AlPulsarCadenciaTenis, out _txtCadenciaTenis, 0f, ColorBotonNormal);
        _btnManoTenis = CrearBoton(filaTenisRt, "BtnManoTenis", "Mano: Derecha", 16, AlPulsarManoTenis, out _txtManoTenis, 0f, ColorBotonNormal);
        _btnTamanoRaqueta = CrearBoton(filaTenisRt, "BtnTamanoRaqueta", "Raqueta: Normal", 16, AlPulsarSiguienteRaqueta, out _txtTamanoRaqueta, 0f, ColorBotonNormal);

        var filaPvpRt = CrearFilaHorizontal(tarjetaDeporte, "FilaAjustesPvp", 54f, 10f);
        _filaAjustesPvp = filaPvpRt.gameObject;
        _btnVelocidadPvp = CrearBoton(filaPvpRt, "BtnVelocidadPvp", "Vel. máx. drones: 2.0x", 18, AlPulsarVelocidadPvp, out _txtVelocidadPvp, 0f, ColorBotonNormal);

        _txtAjustesDeporteInfo = CrearTexto(tarjetaDeporte, "InfoDeporteAjustes",
            "Guantes activos en ambas manos automáticamente.",
            16, FontStyles.Normal, ColorTextoSecundario, 34f, TextAlignmentOptions.MidlineLeft);

        // Tarjeta 2: Posición de juego y manos
        var tarjetaZona = CrearTarjetaVertical(vistaRt, "TarjetaZona", ColorFondoTarjeta, 16, 14, 10f);
        CrearTexto(tarjetaZona, "TituloZona", "POSICIÓN Y MANOS", 16, FontStyles.Bold, ColorSeccion, 22f);
        var filaZona = CrearFilaHorizontal(tarjetaZona, "FilaZona", 54f, 10f);
        _btnRecolocar = CrearBoton(filaZona, "BtnRecolocar", "Recolocar zona", 18, AlPulsarRecolocar, out _txtRecolocar);
        _btnRecalibrarManos = CrearBoton(filaZona, "BtnRecalibrarManos", "Recalibrar manos", 18, AlPulsarRecalibrarManos, out _, 0f, ColorBotonNormal);

        // Tarjeta 3: Sala MRUK
        var tarjetaSala = CrearTarjetaVertical(vistaRt, "TarjetaSala", ColorFondoTarjeta, 16, 14, 10f);
        CrearTexto(tarjetaSala, "TituloSala", "SALA ESCANEADA (MRUK)", 16, FontStyles.Bold, ColorSeccion, 22f);
        _btnRecargarSala = CrearBoton(tarjetaSala, "BtnRecargarSala", "RECARGAR SALA MRUK", 18, AlPulsarRecargarSala, out _txtRecargarSala, 52f, ColorBotonSala);
        _txtEstadoSala = CrearTexto(tarjetaSala, "EstadoSalaMRUK", "Sala MRUK: comprobando...", 15, FontStyles.Normal, ColorEstadoOk, 48f, TextAlignmentOptions.Center);

        _vistaAjustes.SetActive(false);
    }

    void CrearVistaGestos(RectTransform padre)
    {
        var vistaRt = CrearContenedorVertical(padre, "VistaGestos", 10f);
        _vistaGestos = vistaRt.gameObject;

        _txtGestosModoActual = CrearTexto(vistaRt, "GestosModoActual", "", 17, FontStyles.Bold, new Color(0.96f, 0.88f, 0.45f, 1f), 36f, TextAlignmentOptions.Center);

        // Gesto universal (siempre activo)
        CrearTarjetaGesto(vistaRt, "GestoMenu",
            "Palma abierta a la cara  (~0.85 s)  ·  [Todos los modos]",
            "5 dedos estirados hacia arriba (sin pinza), mano alta frente a tu cara y quieta  →  Abrir / Cerrar Menú",
            74f);

        // Bloque específico de Golf (los 4 gestos extra)
        var golfRt = CrearContenedorVertical(vistaRt, "BloqueGestosGolf", 8f);
        _bloqueGestosGolf = golfRt.gameObject;

        CrearTarjetaGesto(golfRt, "GestoGuia",
            "Pulgar arriba  (~0.70 s)  ·  [Mano libre · Menú cerrado]",
            "Solo pulgar estirado hacia arriba y puño cerrado frente a ti  →  Alternar Guía Visual",
            64f);

        CrearTarjetaGesto(golfRt, "GestoPalo",
            "Victoria / Paz en V  (~0.70 s)  ·  [Mano libre · Menú cerrado]",
            "Índice y medio abiertos en V; pulgar, anular y meñique cerrados  →  Cambiar palo",
            64f);

        CrearTarjetaGesto(golfRt, "GestoBolaCaliente",
            "Rock / Cuernos  (~0.75 s)  ·  [Mano libre · Menú cerrado]",
            "Índice y meñique estirados; medio y anular cerrados  →  Bola Caliente (atraviesa muebles)",
            64f);

        CrearTarjetaGesto(golfRt, "GestoRecuperar",
            "Pulgar abajo  (~1.10 s)  ·  [Mano libre · Golpes > 0]",
            "Solo pulgar estirado hacia abajo y puño cerrado frente a ti  →  Recuperar bola (+2 golpes)",
            64f);

        // Bloque específico de Tenis Breakout
        var tenisRt = CrearContenedorVertical(vistaRt, "BloqueGestosTenis", 8f);
        _bloqueGestosTenis = tenisRt.gameObject;

        CrearTarjetaGesto(tenisRt, "GestoRaqueta",
            "Victoria / Paz en V  (~0.70 s)  ·  [Mano libre · Menú cerrado]",
            "Índice y medio abiertos en V; pulgar, anular y meñique cerrados  →  Cambiar raqueta (Pequeña / Normal / Grande)",
            76f);

        CrearTarjetaGesto(tenisRt, "InfoTenisGestos",
            "Filtros anti-falsos positivos activos",
            "Haz el gesto con la mano libre (sin raqueta), levantada frente a tu vista y quieta. También puedes cambiar la raqueta desde Jugar o Ajustes.",
            82f);

        // Bloque compacto para Boxeo / Defensa MR (evita abrumar con gestos inactivos)
        var otrosRt = CrearContenedorVertical(vistaRt, "BloqueGestosOtros", 8f);
        _bloqueGestosOtros = otrosRt.gameObject;
        CrearTarjetaGesto(otrosRt, "InfoOtrosModos",
            "Otros gestos desactivados en este deporte",
            "Para evitar falsos positivos al golpear con guantes, solo está activo el gesto de Menú (5 dedos estirados hacia arriba frente a tu cara, mano quieta).",
            92f);

        _vistaGestos.SetActive(false);
    }

    static void CrearTarjetaGesto(RectTransform padre, string nombre, string titulo, string descripcion, float alto = 70f)
    {
        var cardRt = CrearTarjetaVertical(padre, nombre, ColorFondoTarjeta, 14, 8, 2f);
        var le = cardRt.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = alto;

        CrearTexto(cardRt, "Titulo", titulo, 17, FontStyles.Bold, ColorSeccion, 22f);
        CrearTexto(cardRt, "Desc", descripcion, 15, FontStyles.Normal, ColorTextoSecundario, Mathf.Max(24f, alto - 38f));
    }

    void ConfigurarInteraccionXR(GameObject canvasGo, Canvas canvas, float ancho, float alto)
    {
        var planeSurface = canvasGo.AddComponent<PlaneSurface>();
        var clipper = canvasGo.AddComponent<BoundsClipper>();
        clipper.Position = Vector3.zero;
        clipper.Size = new Vector3(ancho, alto, 80f);

        var clipped = canvasGo.AddComponent<ClippedPlaneSurface>();
        clipped.InjectAllClippedPlaneSurface(planeSurface, new IBoundsClipper[] { clipper });

        var pointableCanvas = canvasGo.AddComponent<PointableCanvas>();
        pointableCanvas.InjectAllPointableCanvas(canvas);

        var rayInteractable = canvasGo.AddComponent<RayInteractable>();
        rayInteractable.InjectAllRayInteractable(clipped);
        rayInteractable.InjectOptionalPointableElement(pointableCanvas);

        var pokeInteractable = canvasGo.AddComponent<PokeInteractable>();
        pokeInteractable.InjectAllPokeInteractable(clipped);
        pokeInteractable.InjectOptionalPointableElement(pointableCanvas);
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

    void RefrescarTodo()
    {
        if (!_hudCanvas || !_menuCanvas) return;

        bool historiaActiva = gameManager && gameManager.ExperienciaActual == TipoExperiencia.ModoHistoria && historia && historia.Activo;
        bool historiaVictoria = historia && historia.HistoriaCompletada && _expSeleccionada == TipoExperiencia.ModoHistoria;

        ModoJuego deporteActual = _enMenuInicial
            ? (_expSeleccionada == TipoExperiencia.ModoHistoria ? ModoJuego.Infinito : _modoSeleccionado)
            : (historiaActiva ? historia.DeporteActual : (partida ? partida.ModoActual : _modoSeleccionado));

        RefrescarHud(historiaActiva, deporteActual);

        // Pestañas activas
        if (_vistaJugar) _vistaJugar.SetActive(_pestanaActual == PestanaMenu.Jugar);
        if (_vistaAjustes) _vistaAjustes.SetActive(_pestanaActual == PestanaMenu.Ajustes);
        if (_vistaGestos) _vistaGestos.SetActive(_pestanaActual == PestanaMenu.Gestos);

        ActualizarColorBoton(_btnTabJugar, _pestanaActual == PestanaMenu.Jugar ? ColorTabActiva : ColorTabInactiva);
        ActualizarColorBoton(_btnTabAjustes, _pestanaActual == PestanaMenu.Ajustes ? ColorTabActiva : ColorTabInactiva);
        ActualizarColorBoton(_btnTabGestos, _pestanaActual == PestanaMenu.Gestos ? ColorTabActiva : ColorTabInactiva);

        // Banner rápido de sala MRUK solo si hay problema real
        bool problemaSala = TieneProblemaSala();
        if (_bannerErrorSala)
        {
            bool mostrarBanner = problemaSala && _pestanaActual != PestanaMenu.Ajustes;
            _bannerErrorSala.SetActive(mostrarBanner);
            if (mostrarBanner && _txtBannerErrorSala)
                _txtBannerErrorSala.text = "Sala MRUK no detectada · Pulsa Recargar o abre Ajustes";
        }

        // Subtítulo global
        if (!string.IsNullOrEmpty(_progresoGesto))
            _txtMenuSubtitulo.text = _progresoGesto;
        else if (historiaVictoria)
            _txtMenuSubtitulo.text = "¡MODO HISTORIA COMPLETADO!";
        else if (_enMenuInicial)
            _txtMenuSubtitulo.text = "Elige modo y pulsa Empezar · Palma hacia tu cara abre el menú";
        else if (historiaActiva)
            _txtMenuSubtitulo.text = $"Historia · Reto {historia.IndiceReto}/{ModoHistoriaManager.TotalRetos}: {historia.TituloReto}";
        else
            _txtMenuSubtitulo.text = $"Juego Libre · {NombreDeporte(deporteActual)}";

        RefrescarPestanaJugar(historiaActiva, historiaVictoria, deporteActual);
        RefrescarPestanaAjustes(deporteActual, problemaSala);
        RefrescarPestanaGestos(deporteActual);
    }

    void RefrescarPestanaJugar(bool historiaActiva, bool historiaVictoria, ModoJuego deporteActual)
    {
        bool mostrarOpcionesHistoria = _expSeleccionada == TipoExperiencia.ModoHistoria;
        _grupoHistoria.SetActive(mostrarOpcionesHistoria);
        _grupoLibre.SetActive(!mostrarOpcionesHistoria);

        ActualizarColorBoton(_btnExpHistoria, mostrarOpcionesHistoria ? ColorBotonHistoria : ColorBotonNormal);
        ActualizarColorBoton(_btnExpLibre, !mostrarOpcionesHistoria ? ColorBotonActivo : ColorBotonNormal);

        ActualizarColorBoton(_btnInfinito, deporteActual == ModoJuego.Infinito ? ColorBotonActivo : ColorBotonNormal);
        ActualizarColorBoton(_btnTenis, deporteActual == ModoJuego.Tenis ? ColorBotonActivo : ColorBotonNormal);
        ActualizarColorBoton(_btnBoxeo, deporteActual == ModoJuego.Boxeo ? ColorBotonActivo : ColorBotonNormal);
        ActualizarColorBoton(_btnPvp, deporteActual == ModoJuego.PVP ? ColorBotonActivo : ColorBotonNormal);

        if (historiaVictoria)
        {
            _txtMenuInfo.text = "¡Enhorabuena! Has completado los 4 retos MR.";
            _txtHistoriaRuta.text = "✓ 1. Golf   ✓ 2. Tenis Breakout   ✓ 3. Boxeo   ✓ 4. Defensa MR";
        }
        else if (_enMenuInicial)
        {
            _txtMenuInfo.text = mostrarOpcionesHistoria
                ? "Supera los 4 deportes encadenados sobre tu sala real."
                : "Juega sin límite al deporte que elijas.";
            _txtHistoriaRuta.text = "1. Golf (≤ 3 golpes)   →   2. Tenis Breakout (2:00)\n3. Boxeo (10 golpes)   →   4. Defensa MR (10 drones)";
        }
        else if (historiaActiva)
        {
            _txtMenuInfo.text = $"{historia.ObjetivoReto}  ·  {historia.ProgresoTexto}";
            _txtHistoriaRuta.text = ConstruirRutaHistoriaTexto(historia.IndiceReto);
        }
        else
        {
            _txtMenuInfo.text = ObtenerResumenDeporteLibre(deporteActual);
        }

        // Selector rápido de palo (solo en Golf)
        bool mostrarPalos = !historiaVictoria && deporteActual == ModoJuego.Infinito && !(_enMenuInicial && mostrarOpcionesHistoria);
        if (_bloquePalos) _bloquePalos.SetActive(mostrarPalos);
        if (mostrarPalos && _btnsPalos != null && selectorPalo && selectorPalo.palos != null)
        {
            float dist = partida ? partida.DistanciaBolaHoyo : 0f;
            int idxRec = selectorPalo.ObtenerIndiceRecomendado(dist);
            for (int i = 0; i < _btnsPalos.Length && i < selectorPalo.palos.Length; i++)
            {
                var cfg = selectorPalo.palos[i];
                if (cfg == null) continue;
                bool activo = i == selectorPalo.IndiceActual;
                string tagRec = i == idxRec ? " ★" : "";
                _txtsPalos[i].text = $"{cfg.nombre}{tagRec}\n{cfg.multiplicadorFuerza:0.0#}x";
                ActualizarColorBoton(_btnsPalos[i], activo ? ColorBotonActivo : ColorBotonNormal);
            }
        }

        // Selector rápido de tamaño de raqueta (solo en Tenis)
        bool mostrarRaquetas = !historiaVictoria && deporteActual == ModoJuego.Tenis && !(_enMenuInicial && mostrarOpcionesHistoria);
        if (_bloqueRaquetas) _bloqueRaquetas.SetActive(mostrarRaquetas);
        if (mostrarRaquetas && _btnsRaquetas != null && tenis)
        {
            TamanoRaqueta actual = tenis.TamanoRaquetaActual;
            for (int i = 0; i < _btnsRaquetas.Length; i++)
            {
                bool activo = (TamanoRaqueta)i == actual;
                ActualizarColorBoton(_btnsRaquetas[i], activo ? ColorBotonActivo : ColorBotonNormal);
            }
        }

        // Botón principal y fila de acciones de partida
        if (historiaVictoria)
        {
            _txtPrincipal.text = "REPETIR MODO HISTORIA";
            _filaAccionesPartida.SetActive(true);
            _btnReiniciar.gameObject.SetActive(true);
            _txtReiniciar.text = "IR A JUEGO LIBRE";
            _btnRecuperar.gameObject.SetActive(false);
            _btnSaltarNivel.gameObject.SetActive(false);
            return;
        }

        _txtPrincipal.text = _enMenuInicial
            ? (mostrarOpcionesHistoria ? "EMPEZAR HISTORIA" : "EMPEZAR PARTIDA")
            : "REANUDAR";

        bool mostrarFilaAcciones = !_enMenuInicial;
        _filaAccionesPartida.SetActive(mostrarFilaAcciones);
        if (!mostrarFilaAcciones) return;

        _btnReiniciar.gameObject.SetActive(true);
        _txtReiniciar.text = historiaActiva ? $"REINICIAR RETO {historia.IndiceReto}" : "REINICIAR";

        bool mostrarRecuperar = deporteActual == ModoJuego.Infinito && partida != null;
        _btnRecuperar.gameObject.SetActive(mostrarRecuperar);
        if (mostrarRecuperar)
        {
            int golpes = partida.Golpes;
            int maxDesafio = partida.maxGolpesDesafio;
            bool puedeRecuperar = !partida.EnTransicion && (!partida.ModoDesafioHistoria || golpes < maxDesafio);
            _btnRecuperar.interactable = puedeRecuperar;
            ActualizarColorBoton(_btnRecuperar, puedeRecuperar ? ColorBotonAviso : ColorBotonDeshabilitado);
        }

        bool mostrarSaltarHistoria = historiaActiva && historia && historia.permitirDebugSaltarReto;
        bool mostrarSaltarGolfLibre = !historiaActiva && deporteActual == ModoJuego.Infinito && cargador != null;
        bool mostrarSaltar = mostrarSaltarHistoria || mostrarSaltarGolfLibre;
        _btnSaltarNivel.gameObject.SetActive(mostrarSaltar);
        if (mostrarSaltarHistoria)
            _txtSaltarNivel.text = historia.IndiceReto < ModoHistoriaManager.TotalRetos ? "SALTAR RETO" : "FINALIZAR";
        else if (mostrarSaltarGolfLibre)
            _txtSaltarNivel.text = "SALTAR HOYO";
    }

    void RefrescarPestanaAjustes(ModoJuego deporteActual, bool problemaSala)
    {
        bool esGolf = deporteActual == ModoJuego.Infinito;
        bool esTenis = deporteActual == ModoJuego.Tenis;
        bool esPvp = deporteActual == ModoJuego.PVP;

        if (_txtTituloAjustesDeporte)
            _txtTituloAjustesDeporte.text = $"DEPORTE ACTUAL · {NombreDeporte(deporteActual).ToUpperInvariant()}";

        if (_filaAjustesGolf) _filaAjustesGolf.SetActive(esGolf);
        if (_filaAjustesTenis) _filaAjustesTenis.SetActive(esTenis);
        if (_filaAjustesPvp) _filaAjustesPvp.SetActive(esPvp);
        if (_txtAjustesDeporteInfo) _txtAjustesDeporteInfo.gameObject.SetActive(!esGolf && !esTenis && !esPvp);

        if (esGolf)
        {
            if (!paloMano && partida) paloMano = partida.paloMano;
            if (!paloMano && selectorPalo) paloMano = selectorPalo.GetComponent<PaloMano>();
            string manoPaloTxt = paloMano && paloMano.Lado == Handedness.Left ? "Izquierda" : "Derecha";
            if (_txtManoPalo) _txtManoPalo.text = $"Mano palo: {manoPaloTxt}";

            bool guiaOn = guiaVisual && guiaVisual.enabled;
            if (_txtGuia) _txtGuia.text = guiaOn ? "Guía visual: ON" : "Guía visual: OFF";
            ActualizarColorBoton(_btnGuia, guiaOn ? ColorBotonActivo : ColorBotonNormal);
        }
        else if (esTenis && tenis)
        {
            if (_txtCadenciaTenis) _txtCadenciaTenis.text = $"Cadencia: {tenis.Cadencia}";
            string manoTxt = tenis.ManoRaqueta == Handedness.Left ? "Izq." : "Der.";
            if (_txtManoTenis) _txtManoTenis.text = $"Mano: {manoTxt}";
            if (_txtTamanoRaqueta) _txtTamanoRaqueta.text = $"Raqueta: {RaquetaMano.NombreCortoTamano(tenis.TamanoRaquetaActual)}";
        }
        else if (esPvp && pvp)
        {
            float maxVel = pvp.MultiplicadorVelocidadMax;
            if (_txtVelocidadPvp) _txtVelocidadPvp.text = $"Vel. máx. drones: {maxVel:0.0}x";
            ActualizarColorBoton(_btnVelocidadPvp, maxVel > 1.05f ? ColorBotonActivo : ColorBotonNormal);
        }

        // En Defensa MR (oleadas) se oculta el botón de relanzar oleada; solo queda Recalibrar manos
        if (_btnRecolocar)
        {
            bool mostrarRecolocar = !esPvp;
            _btnRecolocar.gameObject.SetActive(mostrarRecolocar);
            if (mostrarRecolocar)
            {
                if (_txtRecolocar)
                {
                    _txtRecolocar.text = deporteActual switch
                    {
                        ModoJuego.Tenis => "Recolocar lanzapelotas",
                        ModoJuego.Boxeo => "Recolocar saco",
                        _ => "Recolocar hoyo"
                    };
                }
                _btnRecolocar.interactable = cargador != null || gameManager != null;
            }
        }

        bool recargandoSala = gameManager && gameManager.RecargandoSala;
        if (_btnRecargarSala)
        {
            _btnRecargarSala.interactable = gameManager != null && !recargandoSala;
            ActualizarColorBoton(_btnRecargarSala, recargandoSala ? ColorBotonDeshabilitado : (problemaSala ? ColorBotonAviso : ColorBotonSala));
        }
        if (_txtRecargarSala)
            _txtRecargarSala.text = recargandoSala ? "RECARGANDO SALA..." : "RECARGAR SALA MRUK";

        if (_txtEstadoSala)
        {
            _txtEstadoSala.text = gameManager
                ? gameManager.ObtenerResumenDiagnosticoSala()
                : "Sala MRUK: sin GameManager";
            _txtEstadoSala.color = problemaSala ? ColorEstadoError : ColorEstadoOk;
        }
    }

    void RefrescarPestanaGestos(ModoJuego deporteActual)
    {
        bool esGolf = deporteActual == ModoJuego.Infinito;
        bool esTenis = deporteActual == ModoJuego.Tenis;
        if (_txtGestosModoActual)
        {
            _txtGestosModoActual.text = esGolf
                ? "Golf · Mantén la mano libre frente a tu vista y quieta"
                : (esTenis
                    ? "Tenis Breakout · Menú y cambio de raqueta con la mano libre"
                    : $"{NombreDeporte(deporteActual)} · Solo gesto de Menú activo");
        }
        if (_bloqueGestosGolf) _bloqueGestosGolf.SetActive(esGolf);
        if (_bloqueGestosTenis) _bloqueGestosTenis.SetActive(esTenis);
        if (_bloqueGestosOtros) _bloqueGestosOtros.SetActive(!esGolf && !esTenis);
    }

    static string NombreDeporte(ModoJuego deporte)
    {
        return deporte switch
        {
            ModoJuego.Tenis => "Tenis Breakout",
            ModoJuego.Boxeo => "Boxeo",
            ModoJuego.PVP => "Defensa MR",
            _ => "Golf"
        };
    }

    string ObtenerResumenDeporteLibre(ModoJuego deporte)
    {
        return deporte switch
        {
            ModoJuego.Tenis => $"Tiempo: {TenisManager.FormatearTiempo(tenis ? tenis.TiempoRestante : 120f)}  ·  Puntos: {(tenis ? tenis.Puntos : 0)}  ·  Récord: {(tenis ? tenis.MejorPuntuacion : 0)}",
            ModoJuego.Boxeo => $"Golpes: {(boxeo ? boxeo.Golpes : 0)}  ·  Combo: {(boxeo ? boxeo.ComboActual : 0)}  ·  Fuerza máx: {(boxeo ? boxeo.FuerzaMaxima : 0f):0.0} m/s",
            ModoJuego.PVP => $"Puntos: {(pvp ? pvp.Puntos : 0)}  ·  Drones: {(pvp ? pvp.Eliminados : 0)}  ·  Impactos sala: {(pvp ? pvp.ImpactosEntorno : 0)}",
            _ => $"Hoyo {(partida ? partida.NivelActual : 1)}  ·  Golpes: {(partida ? partida.Golpes : 0)}  ·  Distancia: {(partida ? partida.DistanciaBolaHoyo : 0f):0.0} m"
        };
    }

    static string ConstruirRutaHistoriaTexto(int retoActual)
    {
        string[] nombres = { "1. Golf", "2. Tenis", "3. Boxeo", "4. Defensa MR" };
        for (int i = 0; i < nombres.Length; i++)
        {
            int n = i + 1;
            if (n < retoActual) nombres[i] = $"✓ {nombres[i]}";
            else if (n == retoActual) nombres[i] = $"▶ [{nombres[i]}]";
        }
        return $"{nombres[0]}   ·   {nombres[1]}\n{nombres[2]}   ·   {nombres[3]}";
    }

    void RefrescarHud(bool historiaActiva, ModoJuego deporte)
    {
        if (espacio && !string.IsNullOrEmpty(espacio.ErrorSala))
        {
            _txtHudTitulo.text = "SALA MRUK NO DETECTADA";
            _txtHudDatos.text = "Abre el menú y pulsa Recargar sala";
            AplicarLineaOpcional(_txtHudDetalle, espacio.ErrorSala);
            AplicarLineaOpcional(_txtHudAviso, null);
            return;
        }

        if (historiaActiva && historia)
        {
            _txtHudTitulo.text = $"HISTORIA {historia.IndiceReto}/{ModoHistoriaManager.TotalRetos} · {historia.TituloReto}";
            _txtHudDatos.text = historia.ProgresoTexto;

            string detalleHist = null;
            if (deporte == ModoJuego.Infinito && selectorPalo && selectorPalo.PaloActual != null)
            {
                float dist = partida ? partida.DistanciaBolaHoyo : 0f;
                var rec = selectorPalo.ObtenerPaloRecomendado(dist);
                string extraCaliente = partida && partida.BolaCalienteActiva ? " · BOLA CALIENTE" : "";
                detalleHist = $"Palo: {selectorPalo.PaloActual.nombre} · Rec ({dist:0.0}m): {(rec != null ? rec.nombre : "-")}{extraCaliente}";
            }
            else if (deporte == ModoJuego.Tenis && tenis)
            {
                string raqTxt = $"Raqueta: {RaquetaMano.NombreCortoTamano(tenis.TamanoRaquetaActual)}";
                detalleHist = !string.IsNullOrEmpty(tenis.AvisoPuntosActivo)
                    ? $"{tenis.AvisoPuntosActivo}  ·  {raqTxt}"
                    : $"{historia.ObjetivoReto}  ·  {raqTxt}";
            }
            else
            {
                detalleHist = historia.ObjetivoReto;
            }
            AplicarLineaOpcional(_txtHudDetalle, detalleHist);

            string avisoHist = !string.IsNullOrEmpty(_progresoGesto)
                ? _progresoGesto
                : (!string.IsNullOrEmpty(historia.MensajeTransicion)
                    ? historia.MensajeTransicion
                    : (!string.IsNullOrEmpty(_avisoGesto)
                        ? _avisoGesto
                        : (partida && deporte == ModoJuego.Infinito ? partida.MensajeEstado : null)));
            AplicarLineaOpcional(_txtHudAviso, avisoHist);
            return;
        }

        switch (deporte)
        {
            case ModoJuego.Tenis:
                RefrescarHudTenis();
                break;
            case ModoJuego.Boxeo:
                RefrescarHudBoxeo();
                break;
            case ModoJuego.PVP:
                RefrescarHudPvp();
                break;
            default:
                RefrescarHudGolf();
                break;
        }
    }

    void RefrescarHudGolf()
    {
        int golpes = partida ? partida.Golpes : 0;
        int hoyoNum = partida ? partida.NivelActual : 1;
        float dist = partida ? partida.DistanciaBolaHoyo : 0f;

        ConfiguracionPalo paloActual = selectorPalo ? selectorPalo.PaloActual : null;
        ConfiguracionPalo paloRec = selectorPalo ? selectorPalo.ObtenerPaloRecomendado(dist) : null;

        _txtHudTitulo.text = $"GOLF · Hoyo {hoyoNum}";
        _txtHudDatos.text = $"Golpes: {golpes}   ·   {dist:0.0} m";

        string nombreActual = paloActual != null ? paloActual.nombre : "-";
        string nombreRec = paloRec != null ? paloRec.nombre : "-";
        string etiquetaCaliente = partida && partida.BolaCalienteActiva ? " · [BOLA CALIENTE]" : "";
        AplicarLineaOpcional(_txtHudDetalle, $"Palo: {nombreActual}  ·  Rec: {nombreRec}{etiquetaCaliente}");

        string aviso = null;
        if (!string.IsNullOrEmpty(_progresoGesto)) aviso = _progresoGesto;
        else if (!string.IsNullOrEmpty(_avisoGesto)) aviso = _avisoGesto;
        else if (partida && !string.IsNullOrEmpty(partida.MensajeEstado)) aviso = partida.MensajeEstado;
        else if (espacio && espacio.JugadorSeHaMovido) aviso = "Te has movido · Abre Ajustes para recolocar el hoyo";
        AplicarLineaOpcional(_txtHudAviso, aviso);
    }

    void RefrescarHudTenis()
    {
        string tiempoTxt = TenisManager.FormatearTiempo(tenis ? tenis.TiempoRestante : 120f);
        int puntos = tenis ? tenis.Puntos : 0;
        int record = tenis ? tenis.MejorPuntuacion : 0;
        bool terminada = tenis && tenis.RondaFinalizada;

        _txtHudTitulo.text = $"TENIS BREAKOUT · {tiempoTxt}";
        _txtHudDatos.text = $"Puntos: {puntos}   ·   Récord: {record}";

        string avisoPuntos = tenis ? tenis.AvisoPuntosActivo : null;
        string raquetaTxt = tenis ? $"Raqueta: {RaquetaMano.NombreTamano(tenis.TamanoRaquetaActual)}" : null;
        string detalleTenis = !string.IsNullOrEmpty(avisoPuntos) ? avisoPuntos : raquetaTxt;
        AplicarLineaOpcional(_txtHudDetalle, detalleTenis);

        bool ultimosSegundos = tenis && !terminada && tenis.TiempoRestante > 0f && tenis.TiempoRestante <= 10f;
        string aviso = !string.IsNullOrEmpty(_progresoGesto)
            ? _progresoGesto
            : (!string.IsNullOrEmpty(_avisoGesto)
                ? _avisoGesto
                : (terminada
                    ? $"¡TIEMPO! Final: {puntos} pts · Abre el menú para reiniciar"
                    : (ultimosSegundos ? $"¡ÚLTIMOS {Mathf.CeilToInt(tenis.TiempoRestante)} SEGUNDOS!" : null)));
        AplicarLineaOpcional(_txtHudAviso, aviso);
    }

    void RefrescarHudBoxeo()
    {
        int golpes = boxeo ? boxeo.Golpes : 0;
        float fuerzaMax = boxeo ? boxeo.FuerzaMaxima : 0f;
        int combo = boxeo ? boxeo.ComboActual : 0;

        _txtHudTitulo.text = "BOXEO";
        _txtHudDatos.text = $"Golpes: {golpes}   ·   Combo x{combo}   ·   {fuerzaMax:0.0} m/s";

        string detalle = boxeo && !string.IsNullOrEmpty(boxeo.UltimoTipoGolpe) ? boxeo.UltimoTipoGolpe : null;
        AplicarLineaOpcional(_txtHudDetalle, detalle);

        string aviso = !string.IsNullOrEmpty(_progresoGesto) ? _progresoGesto : _avisoGesto;
        AplicarLineaOpcional(_txtHudAviso, aviso);
    }

    void RefrescarHudPvp()
    {
        int pts = pvp ? pvp.Puntos : 0;
        int elim = pvp ? pvp.Eliminados : 0;
        int racha = pvp ? pvp.Racha : 0;
        float multActual = pvp ? pvp.MultiplicadorVelocidadActual : 1f;
        float multMax = pvp ? pvp.MultiplicadorVelocidadMax : 1f;

        _txtHudTitulo.text = multMax > 1.05f ? $"DEFENSA MR · Vel {multActual:0.0}x" : "DEFENSA MR";
        _txtHudDatos.text = $"Puntos: {pts}   ·   Drones: {elim}   ·   Racha x{racha}";

        string detalle = pvp && !string.IsNullOrEmpty(pvp.UltimoMensaje) ? pvp.UltimoMensaje : null;
        AplicarLineaOpcional(_txtHudDetalle, detalle);

        string aviso = !string.IsNullOrEmpty(_progresoGesto) ? _progresoGesto : _avisoGesto;
        AplicarLineaOpcional(_txtHudAviso, aviso);
    }

    static void AplicarLineaOpcional(TextMeshProUGUI texto, string valor)
    {
        if (!texto) return;
        bool visible = !string.IsNullOrEmpty(valor);
        texto.text = visible ? valor : "";
        if (texto.gameObject.activeSelf != visible)
            texto.gameObject.SetActive(visible);
    }

    void PosicionarMenuFrenteAJugador()
    {
        if (!espacio || !espacio.cabeza) return;
        Transform cam = espacio.cabeza;
        Vector3 frente = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
        frente.Normalize();

        Vector3 pos = cam.position + frente * distanciaMenu + Vector3.up * alturaRelativaMenu;
        _menuCanvas.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(frente, Vector3.up));
    }

    void ActualizarTransformHud()
    {
        Transform cam = espacio.cabeza;
        Vector3 frente = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
        frente.Normalize();

        Vector3 objetivoPos = cam.position + frente * distanciaHud + Vector3.up * alturaRelativaHud;
        Quaternion objetivoRot = Quaternion.LookRotation(objetivoPos - cam.position, Vector3.up);

        if (!_hudPosInicializada)
        {
            _hudCanvas.transform.SetPositionAndRotation(objetivoPos, objetivoRot);
            _hudPosInicializada = true;
            return;
        }

        float t = 1f - Mathf.Exp(-7f * Time.deltaTime);
        _hudCanvas.transform.position = Vector3.Lerp(_hudCanvas.transform.position, objetivoPos, t);
        _hudCanvas.transform.rotation = Quaternion.Slerp(_hudCanvas.transform.rotation, objetivoRot, t);
    }

    static RectTransform CrearContenedorVertical(RectTransform padre, string nombre, float espaciado)
    {
        var go = new GameObject(nombre);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(padre, false);

        var vl = go.AddComponent<VerticalLayoutGroup>();
        vl.spacing = espaciado;
        vl.childControlWidth = true;
        vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        return rt;
    }

    static RectTransform CrearTarjeta(RectTransform padre, string nombre, Color color, float altoPreferido)
    {
        var go = new GameObject(nombre);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(padre, false);

        if (altoPreferido > 0f)
        {
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = altoPreferido;
        }

        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    static RectTransform CrearTarjetaVertical(RectTransform padre, string nombre, Color color, int padH, int padV, float espaciado)
    {
        var rt = CrearTarjeta(padre, nombre, color, 0f);
        var vl = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.padding = new RectOffset(padH, padH, padV, padV);
        vl.spacing = espaciado;
        vl.childControlWidth = true;
        vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        return rt;
    }

    static RectTransform CrearPanel(RectTransform padre, string nombre, Color color, float margen = 0f, bool raycastTarget = true)
    {
        var go = new GameObject(nombre);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(padre, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(margen, margen);
        rt.offsetMax = new Vector2(-margen, -margen);

        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = raycastTarget;
        return rt;
    }

    static RectTransform CrearFilaHorizontal(RectTransform padre, string nombre, float alto, float espaciado)
    {
        var go = new GameObject(nombre);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(padre, false);

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = alto;

        var hl = go.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = espaciado;
        hl.childControlWidth = true;
        hl.childControlHeight = true;
        hl.childForceExpandWidth = true;
        hl.childForceExpandHeight = true;
        return rt;
    }

    static TextMeshProUGUI CrearTexto(
        RectTransform padre,
        string nombre,
        string contenido,
        float tamano,
        FontStyles estilo,
        Color color,
        float altoPreferido,
        TextAlignmentOptions alineacion = TextAlignmentOptions.MidlineLeft)
    {
        var go = new GameObject(nombre);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(padre, false);

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = altoPreferido;

        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = contenido;
        tmp.fontSize = tamano;
        tmp.fontStyle = estilo;
        tmp.color = color;
        tmp.alignment = alineacion;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        return tmp;
    }

    static Button CrearBoton(RectTransform padre, string nombre, string texto, float tamanoTexto, UnityEngine.Events.UnityAction accion)
    {
        return CrearBoton(padre, nombre, texto, tamanoTexto, accion, out _, 0f, ColorBotonNormal);
    }

    static Button CrearBoton(
        RectTransform padre,
        string nombre,
        string texto,
        float tamanoTexto,
        UnityEngine.Events.UnityAction accion,
        out TextMeshProUGUI etiqueta,
        float altoPreferido = 0f,
        Color? colorInicial = null)
    {
        var go = new GameObject(nombre);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(padre, false);

        if (altoPreferido > 0f)
        {
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = altoPreferido;
        }

        var img = go.AddComponent<Image>();
        img.color = colorInicial ?? ColorBotonNormal;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var colores = btn.colors;
        colores.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colores.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        btn.colors = colores;
        btn.onClick.AddListener(() =>
        {
            if (AudioJuego.Instancia)
                AudioJuego.Instancia.ReproducirUIClick();
            accion?.Invoke();
        });

        var txtGo = new GameObject("Texto");
        var txtRt = txtGo.AddComponent<RectTransform>();
        txtRt.SetParent(rt, false);
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(8f, 4f);
        txtRt.offsetMax = new Vector2(-8f, -4f);

        etiqueta = txtGo.AddComponent<TextMeshProUGUI>();
        etiqueta.text = texto;
        etiqueta.fontSize = tamanoTexto;
        etiqueta.fontStyle = FontStyles.Bold;
        etiqueta.color = Color.white;
        etiqueta.alignment = TextAlignmentOptions.Center;
        etiqueta.textWrappingMode = TextWrappingModes.Normal;

        return btn;
    }

    static void ActualizarColorBoton(Button boton, Color color)
    {
        if (!boton) return;
        var img = boton.targetGraphic as Image;
        if (img) img.color = color;
    }
}
