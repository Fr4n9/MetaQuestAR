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
    public float alturaRelativaMenu = -0.10f;
    public float distanciaHud = 0.95f;
    public float alturaRelativaHud = 0.24f;

    static readonly Color ColorFondoPanel = new Color(0.08f, 0.11f, 0.16f, 0.92f);
    static readonly Color ColorFondoHud = new Color(0.07f, 0.10f, 0.15f, 0.82f);
    static readonly Color ColorSeccion = new Color(0.65f, 0.82f, 0.98f, 1f);
    static readonly Color ColorBotonNormal = new Color(0.19f, 0.25f, 0.35f, 1f);
    static readonly Color ColorBotonActivo = new Color(0.11f, 0.55f, 0.42f, 1f);
    static readonly Color ColorBotonPrimario = new Color(0.14f, 0.62f, 0.38f, 1f);
    static readonly Color ColorBotonHistoria = new Color(0.58f, 0.38f, 0.12f, 1f);
    static readonly Color ColorBotonAviso = new Color(0.74f, 0.42f, 0.12f, 1f);
    static readonly Color ColorBotonGestos = new Color(0.18f, 0.36f, 0.58f, 1f);
    static readonly Color ColorTarjetaGesto = new Color(0.12f, 0.17f, 0.25f, 0.95f);
    static readonly Color ColorBotonDeshabilitado = new Color(0.16f, 0.18f, 0.22f, 0.7f);

    Canvas _hudCanvas;
    TextMeshProUGUI _txtHudTitulo;
    TextMeshProUGUI _txtHudDatos;
    TextMeshProUGUI _txtHudPalo;
    TextMeshProUGUI _txtHudAviso;
    bool _hudPosInicializada;

    Canvas _menuCanvas;
    TextMeshProUGUI _txtMenuSubtitulo;
    TextMeshProUGUI _txtMenuInfo;
    GameObject _vistaPrincipal;
    GameObject _vistaGestos;
    TextMeshProUGUI _txtGestosModoActual;

    Button _btnExpHistoria;
    Button _btnExpLibre;

    GameObject _grupoLibre;
    Button _btnInfinito;
    Button _btnTenis;
    Button _btnBoxeo;
    Button _btnPvp;

    GameObject _grupoHistoria;
    TextMeshProUGUI _txtHistoriaRuta;

    GameObject _lblPalo;
    GameObject _filaPalos;
    Button[] _btnsPalos;
    TextMeshProUGUI[] _txtsPalos;

    Button _btnPrincipal;
    TextMeshProUGUI _txtPrincipal;
    Button _btnGestos;
    TextMeshProUGUI _txtGestos;
    GameObject _filaGolf;
    Button _btnRecuperar;
    Button _btnManoPalo;
    TextMeshProUGUI _txtManoPalo;
    GameObject _filaTenis;
    Button _btnCadenciaTenis;
    TextMeshProUGUI _txtCadenciaTenis;
    Button _btnManoTenis;
    TextMeshProUGUI _txtManoTenis;
    GameObject _filaUtil;
    Button _btnRecolocar;
    TextMeshProUGUI _txtRecolocar;
    Button _btnGuia;
    TextMeshProUGUI _txtGuia;
    Button _btnRecalibrarManos;
    GameObject _filaReiniciar;
    Button _btnReiniciar;
    TextMeshProUGUI _txtReiniciar;
    Button _btnSaltarNivel;
    TextMeshProUGUI _txtSaltarNivel;
    GameObject _filaSala;
    Button _btnRecargarSala;
    TextMeshProUGUI _txtRecargarSala;
    TextMeshProUGUI _txtEstadoSala;

    TipoExperiencia _expSeleccionada = TipoExperiencia.ModoHistoria;
    ModoJuego _modoSeleccionado = ModoJuego.Infinito;
    bool _menuAbierto;
    bool _enMenuInicial;
    bool _vistaGestosAbierta;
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
            // Si MRUK no cargó ninguna sala tras 4 s (p. ej. fallo de permiso o Space Setup),
            // abrir el menú automáticamente para permitir pulsar "Recargar sala".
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
        _vistaGestosAbierta = false;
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
        _vistaGestosAbierta = false;
        _menuCanvas.gameObject.SetActive(false);
        EstablecerPausaGlobal(false);
        RefrescarTodo();
    }

    public void AlternarMenu()
    {
        if (_menuAbierto) CerrarMenu();
        else AbrirMenu(esInicio: false);
    }

    void IniciarDesdeMenu()
    {
        _enMenuInicial = false;
        _menuAbierto = false;
        _vistaGestosAbierta = false;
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
        rt.sizeDelta = new Vector2(560f, 185f);
        rt.localScale = Vector3.one * 0.0007f;

        var fondo = CrearPanel(rt, "Fondo", ColorFondoHud, 16f, raycastTarget: false);
        var layout = fondo.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(20, 20, 14, 14);
        layout.spacing = 4f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        _txtHudTitulo = CrearTexto(fondo, "Titulo", "MODO HISTORIA", 22, FontStyles.Bold, ColorSeccion, 30f);
        _txtHudDatos = CrearTexto(fondo, "Datos", "", 24, FontStyles.Bold, Color.white, 34f);
        _txtHudPalo = CrearTexto(fondo, "Palo", "", 19, FontStyles.Normal, new Color(0.86f, 0.93f, 1f, 1f), 28f);
        _txtHudAviso = CrearTexto(fondo, "Aviso", "", 18, FontStyles.Bold, new Color(1f, 0.82f, 0.35f, 1f), 32f);
    }

    void CrearMenu()
    {
        const float ancho = 780f;
        const float alto = 1015f;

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

        var fondo = CrearPanel(rt, "PanelPrincipal", ColorFondoPanel, 24f);
        var layout = fondo.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(28, 28, 22, 22);
        layout.spacing = 10f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        CrearTexto(fondo, "Titulo", "DEPORTES MR · QUEST 3", 30, FontStyles.Bold, Color.white, 40f, TextAlignmentOptions.Center);
        _txtMenuSubtitulo = CrearTexto(fondo, "Subtitulo", "Menú Inicial", 20, FontStyles.Normal, ColorSeccion, 28f, TextAlignmentOptions.Center);

        var vistaPrincipalGo = new GameObject("VistaPrincipal");
        var vistaPrincipalRt = vistaPrincipalGo.AddComponent<RectTransform>();
        vistaPrincipalRt.SetParent(fondo, false);
        var vpVl = vistaPrincipalGo.AddComponent<VerticalLayoutGroup>();
        vpVl.spacing = 10f;
        vpVl.childControlWidth = true;
        vpVl.childControlHeight = true;
        vpVl.childForceExpandWidth = true;
        vpVl.childForceExpandHeight = false;
        _vistaPrincipal = vistaPrincipalGo;

        _txtMenuInfo = CrearTexto(vistaPrincipalRt, "Info", "", 18, FontStyles.Normal, new Color(0.88f, 0.92f, 0.97f, 1f), 50f, TextAlignmentOptions.Center);

        CrearTexto(vistaPrincipalRt, "LblExperiencia", "TIPO DE PARTIDA", 17, FontStyles.Bold, ColorSeccion, 22f);
        var filaExp = CrearFilaHorizontal(vistaPrincipalRt, "FilaExperiencia", 56f, 12f);
        _btnExpHistoria = CrearBoton(filaExp, "BtnExpHistoria", "MODO HISTORIA\n(4 Retos encadenados)", 18, () => SeleccionarExperiencia(TipoExperiencia.ModoHistoria));
        _btnExpLibre = CrearBoton(filaExp, "BtnExpLibre", "JUEGO LIBRE\n(4 Deportes infinitos)", 18, () => SeleccionarExperiencia(TipoExperiencia.JuegoLibre));

        // Grupo Modo Historia
        var historiaGo = new GameObject("GrupoHistoria");
        var historiaRt = historiaGo.AddComponent<RectTransform>();
        historiaRt.SetParent(vistaPrincipalRt, false);
        var histLe = historiaGo.AddComponent<LayoutElement>();
        histLe.preferredHeight = 115f;
        var histVl = historiaGo.AddComponent<VerticalLayoutGroup>();
        histVl.spacing = 6f;
        histVl.childControlWidth = true;
        histVl.childControlHeight = true;
        histVl.childForceExpandWidth = true;
        histVl.childForceExpandHeight = false;
        _grupoHistoria = historiaGo;

        CrearTexto(historiaRt, "LblHistoria", "RUTA DE RETOS", 17, FontStyles.Bold, ColorSeccion, 22f);
        _txtHistoriaRuta = CrearTexto(historiaRt, "RutaHistoria",
            "1. Golf (≤ 3 golpes)   →   2. Tenis Breakout (2:00)\n3. Boxeo (10 golpes saco)   →   4. Defensa MR (10 drones · -1 si te dan)",
            17, FontStyles.Normal, new Color(0.95f, 0.93f, 0.82f, 1f), 84f, TextAlignmentOptions.Center);

        // Grupo Juego Libre (4 deportes infinitos)
        var libreGo = new GameObject("GrupoJuegoLibre");
        var libreRt = libreGo.AddComponent<RectTransform>();
        libreRt.SetParent(vistaPrincipalRt, false);
        var libreLe = libreGo.AddComponent<LayoutElement>();
        libreLe.preferredHeight = 152f;
        var libreVl = libreGo.AddComponent<VerticalLayoutGroup>();
        libreVl.spacing = 8f;
        libreVl.childControlWidth = true;
        libreVl.childControlHeight = true;
        libreVl.childForceExpandWidth = true;
        libreVl.childForceExpandHeight = false;
        _grupoLibre = libreGo;

        CrearTexto(libreRt, "LblModo", "DEPORTE (INFINITO)", 17, FontStyles.Bold, ColorSeccion, 22f);
        var filaModos1 = CrearFilaHorizontal(libreRt, "FilaModos1", 56f, 10f);
        _btnInfinito = CrearBoton(filaModos1, "BtnGolfInf", "Golf\nInfinito", 17, () => SeleccionarModoLibre(ModoJuego.Infinito));
        _btnTenis = CrearBoton(filaModos1, "BtnTenisInf", "Tenis Breakout\n(2:00 pts)", 17, () => SeleccionarModoLibre(ModoJuego.Tenis));

        var filaModos2 = CrearFilaHorizontal(libreRt, "FilaModos2", 56f, 10f);
        _btnBoxeo = CrearBoton(filaModos2, "BtnBoxeoInf", "Boxeo\nInfinito", 17, () => SeleccionarModoLibre(ModoJuego.Boxeo));
        _btnPvp = CrearBoton(filaModos2, "BtnPvpInf", "Defensa MR\nArcade", 17, () => SeleccionarModoLibre(ModoJuego.PVP));

        var txtLblPalo = CrearTexto(vistaPrincipalRt, "LblPalo", "SELECCIONAR PALO", 17, FontStyles.Bold, ColorSeccion, 22f);
        _lblPalo = txtLblPalo.gameObject;
        var filaPalos = CrearFilaHorizontal(vistaPrincipalRt, "FilaPalos", 74f, 10f);
        _filaPalos = filaPalos.gameObject;
        int numPalos = selectorPalo && selectorPalo.CantidadPalos > 0 ? selectorPalo.CantidadPalos : 3;
        _btnsPalos = new Button[numPalos];
        _txtsPalos = new TextMeshProUGUI[numPalos];
        for (int i = 0; i < numPalos; i++)
        {
            int idx = i;
            _btnsPalos[i] = CrearBoton(filaPalos, $"BtnPalo{i}", $"Palo {i + 1}", 17, () => SeleccionarPalo(idx), out _txtsPalos[i]);
        }

        CrearTexto(vistaPrincipalRt, "LblAcciones", "ACCIONES", 17, FontStyles.Bold, ColorSeccion, 22f);
        var filaPrincipalRt = CrearFilaHorizontal(vistaPrincipalRt, "FilaPrincipal", 62f, 12f);
        _btnPrincipal = CrearBoton(filaPrincipalRt, "BtnPrincipal", "EMPEZAR PARTIDA", 23, AlPulsarPrincipal, out _txtPrincipal, 0f, ColorBotonPrimario);
        _btnPrincipal.gameObject.AddComponent<LayoutElement>().flexibleWidth = 2.4f;
        _btnGestos = CrearBoton(filaPrincipalRt, "BtnGestos", "GESTOS", 19, AlPulsarGestos, out _txtGestos, 0f, ColorBotonGestos);
        _btnGestos.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1.0f;

        var filaGolfRt = CrearFilaHorizontal(vistaPrincipalRt, "FilaGolf", 52f, 12f);
        _filaGolf = filaGolfRt.gameObject;
        _btnRecuperar = CrearBoton(filaGolfRt, "BtnRecuperar", "RECUPERAR BOLA (+2)", 18, AlPulsarRecuperar, out _, 0f, ColorBotonAviso);
        _btnManoPalo = CrearBoton(filaGolfRt, "BtnManoPalo", "Mano palo: Derecha", 18, AlPulsarManoPalo, out _txtManoPalo, 0f, ColorBotonNormal);

        var filaTenisRt = CrearFilaHorizontal(vistaPrincipalRt, "FilaTenis", 52f, 12f);
        _filaTenis = filaTenisRt.gameObject;
        _btnCadenciaTenis = CrearBoton(filaTenisRt, "BtnCadenciaTenis", "Cadencia: Normal", 18, AlPulsarCadenciaTenis, out _txtCadenciaTenis, 0f, ColorBotonNormal);
        _btnManoTenis = CrearBoton(filaTenisRt, "BtnManoTenis", "Mano raqueta: Derecha", 18, AlPulsarManoTenis, out _txtManoTenis, 0f, ColorBotonNormal);

        var filaUtilRt = CrearFilaHorizontal(vistaPrincipalRt, "FilaUtilidades", 52f, 12f);
        _filaUtil = filaUtilRt.gameObject;
        _btnRecolocar = CrearBoton(filaUtilRt, "BtnRecolocar", "Recolocar zona", 18, AlPulsarRecolocar, out _txtRecolocar);
        _btnGuia = CrearBoton(filaUtilRt, "BtnGuia", "Guía visual: ON", 18, AlPulsarGuia, out _txtGuia);
        _btnRecalibrarManos = CrearBoton(filaUtilRt, "BtnRecalibrarManos", "Recalibrar manos", 18, AlPulsarRecalibrarManos, out _, 0f, ColorBotonNormal);

        var filaReiniciarRt = CrearFilaHorizontal(vistaPrincipalRt, "FilaReiniciarSaltar", 52f, 12f);
        _filaReiniciar = filaReiniciarRt.gameObject;
        _btnReiniciar = CrearBoton(filaReiniciarRt, "BtnReiniciar", "REINICIAR", 18, AlPulsarReiniciar, out _txtReiniciar, 0f, ColorBotonNormal);
        _btnSaltarNivel = CrearBoton(filaReiniciarRt, "BtnSaltarNivel", "SALTAR NIVEL", 18, AlPulsarSaltarNivel, out _txtSaltarNivel, 0f, ColorBotonHistoria);

        var filaSalaRt = CrearFilaHorizontal(vistaPrincipalRt, "FilaSalaMRUK", 48f, 12f);
        _filaSala = filaSalaRt.gameObject;
        _btnRecargarSala = CrearBoton(filaSalaRt, "BtnRecargarSala", "RECARGAR SALA MRUK", 18, AlPulsarRecargarSala, out _txtRecargarSala, 0f, ColorBotonGestos);
        _txtEstadoSala = CrearTexto(vistaPrincipalRt, "EstadoSalaMRUK", "Sala MRUK: comprobando...", 14, FontStyles.Normal, ColorSeccion, 54f, TextAlignmentOptions.Center);

        CrearVistaGestos(fondo);
    }

    void CrearVistaGestos(RectTransform padre)
    {
        var vistaGo = new GameObject("VistaGestos");
        var vistaRt = vistaGo.AddComponent<RectTransform>();
        vistaRt.SetParent(padre, false);

        var vl = vistaGo.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 8f;
        vl.childControlWidth = true;
        vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;

        _txtGestosModoActual = CrearTexto(vistaRt, "GestosModoActual", "", 17, FontStyles.Bold, new Color(0.95f, 0.88f, 0.45f, 1f), 44f, TextAlignmentOptions.Center);

        CrearTarjetaGesto(vistaRt, "GestoMenu",
            "1. Palma hacia la cara  ·  [Todos los modos]  (~0.55 s)",
            "4 dedos extendidos, palma mirando a tu cabeza, mano quieta  →  Abrir / Cerrar Menú");

        CrearTarjetaGesto(vistaRt, "GestoGuia",
            "2. 1 dedo (Índice)  ·  [Solo Golf · Menú cerrado]  (~0.55 s)",
            "Solo índice extendido, resto doblados  →  Alternar Guía Visual");

        CrearTarjetaGesto(vistaRt, "GestoPalo",
            "3. 2 dedos (Victoria / Paz)  ·  [Solo Golf]  (~0.55 s)",
            "Índice + medio extendidos, anular y meñique doblados  →  Cambiar Palo");

        CrearTarjetaGesto(vistaRt, "GestoBolaCaliente",
            "4. 3 dedos  ·  [Solo Golf · Menú cerrado]  (~0.55 s)",
            "Índice + medio + anular extendidos, meñique doblado  →  Activar / Desactivar Bola Caliente");

        CrearTarjetaGesto(vistaRt, "GestoRecuperar",
            "5. Puño cerrado  ·  [Solo Golf · Menú cerrado · Golpes > 0]  (~1.1 s)",
            "Todos los dedos doblados (puño cerrado)  →  Recuperar bola (+2 golpes)");

        CrearTarjetaGesto(vistaRt, "ReglasModos",
            "REGLAS POR MODO (SIN FALSOS POSITIVOS)",
            "• Golf: la mano del palo queda bloqueada; haz los gestos con tu mano libre y quieta.\n" +
            "• Tenis: mano de la raqueta bloqueada; en la mano libre solo está activo el gesto de Menú.\n" +
            "• Boxeo y Defensa MR: solo gesto de Menú (cero gestos de dedos o puños al boxear).\n" +
            "• Saltar nivel: disponible únicamente desde el botón del menú.",
            122f);

        CrearBoton(vistaRt, "BtnVolverDeGestos", "← VOLVER AL MENÚ", 21, AlPulsarGestos, out _, 56f, ColorBotonPrimario);

        _vistaGestos = vistaGo;
        _vistaGestos.SetActive(false);
    }

    static void CrearTarjetaGesto(RectTransform padre, string nombre, string titulo, string descripcion, float alto = 74f)
    {
        var cardGo = new GameObject(nombre);
        var cardRt = cardGo.AddComponent<RectTransform>();
        cardRt.SetParent(padre, false);

        var le = cardGo.AddComponent<LayoutElement>();
        le.preferredHeight = alto;

        var img = cardGo.AddComponent<Image>();
        img.color = ColorTarjetaGesto;
        img.raycastTarget = false;

        var vl = cardGo.AddComponent<VerticalLayoutGroup>();
        vl.padding = new RectOffset(14, 14, 7, 7);
        vl.spacing = 2f;
        vl.childControlWidth = true;
        vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;

        CrearTexto(cardRt, "Titulo", titulo, 17, FontStyles.Bold, ColorSeccion, 22f);
        CrearTexto(cardRt, "Desc", descripcion, 15, FontStyles.Normal, new Color(0.92f, 0.95f, 0.99f, 1f), Mathf.Max(26f, alto - 38f));
    }

    void AlPulsarGestos()
    {
        _vistaGestosAbierta = !_vistaGestosAbierta;
        RefrescarTodo();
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

    void AlPulsarPrincipal()
    {
        if (historia && historia.HistoriaCompletada && _expSeleccionada == TipoExperiencia.ModoHistoria)
        {
            _enMenuInicial = false;
            _menuAbierto = false;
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

    void AlPulsarReiniciar()
    {
        if (historia && historia.HistoriaCompletada)
        {
            SeleccionarExperiencia(TipoExperiencia.JuegoLibre);
            return;
        }

        _enMenuInicial = false;
        _menuAbierto = false;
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

        bool mostrarOpcionesHistoria = _expSeleccionada == TipoExperiencia.ModoHistoria;
        _grupoHistoria.SetActive(mostrarOpcionesHistoria);
        _grupoLibre.SetActive(!mostrarOpcionesHistoria);

        ActualizarColorBoton(_btnExpHistoria, mostrarOpcionesHistoria ? ColorBotonHistoria : ColorBotonNormal);
        ActualizarColorBoton(_btnExpLibre, !mostrarOpcionesHistoria ? ColorBotonActivo : ColorBotonNormal);

        if (_vistaPrincipal) _vistaPrincipal.SetActive(!_vistaGestosAbierta);
        if (_vistaGestos) _vistaGestos.SetActive(_vistaGestosAbierta);
        if (_txtGestosModoActual) _txtGestosModoActual.text = ObtenerResumenGestosModo(deporteActual);
        if (_txtGestos) _txtGestos.text = _vistaGestosAbierta ? "VOLVER" : "GESTOS";

        bool recargandoSala = gameManager && gameManager.RecargandoSala;
        if (_filaSala) _filaSala.SetActive(true);
        if (_btnRecargarSala)
        {
            _btnRecargarSala.interactable = gameManager != null && !recargandoSala;
            ActualizarColorBoton(_btnRecargarSala, recargandoSala ? ColorBotonDeshabilitado : ColorBotonGestos);
        }
        if (_txtRecargarSala)
            _txtRecargarSala.text = recargandoSala ? "RECARGANDO SALA..." : "RECARGAR SALA MRUK";
        if (_txtEstadoSala)
        {
            _txtEstadoSala.text = gameManager
                ? gameManager.ObtenerResumenDiagnosticoSala()
                : "Sala MRUK: sin GameManager";
        }

        if (historiaVictoria)
        {
            _txtMenuSubtitulo.text = _vistaGestosAbierta
                ? "Guía de Gestos · Mano Libre y Quieta"
                : "¡MODO HISTORIA COMPLETADO!";
            _txtMenuInfo.text = "¡Enhorabuena! Has superado los 4 retos MR: Golf, Tenis Breakout, Boxeo y Defensa MR.";
            _txtHistoriaRuta.text = "✓ 1. Golf   ✓ 2. Tenis Breakout   ✓ 3. Boxeo   ✓ 4. Defensa MR";
        }
        else if (!string.IsNullOrEmpty(_progresoGesto))
        {
            _txtMenuSubtitulo.text = _progresoGesto;
            _txtMenuInfo.text = "Mantén el gesto un instante...";
        }
        else if (_vistaGestosAbierta)
        {
            _txtMenuSubtitulo.text = "Guía de Gestos · Mano Libre y Quieta";
        }
        else if (_enMenuInicial)
        {
            _txtMenuSubtitulo.text = mostrarOpcionesHistoria
                ? "Menú Inicial · Modo Historia (4 Retos)"
                : "Menú Inicial · Juego Libre (Infinito)";
            _txtMenuInfo.text = "Palma abierta hacia tu cara: abrir/cerrar menú.\nToca los botones con el dedo o usa rayo + pellizco.";
            _txtHistoriaRuta.text = "1. Golf (≤ 3 golpes)   →   2. Tenis Breakout (2:00)\n3. Boxeo (10 golpes saco)   →   4. Defensa MR (10 drones · -1 si te dan)";
        }
        else if (historiaActiva)
        {
            _txtMenuSubtitulo.text = $"Modo Historia · Reto {historia.IndiceReto}/{ModoHistoriaManager.TotalRetos}: {historia.TituloReto}";
            _txtMenuInfo.text = $"{historia.ObjetivoReto}\n{historia.ProgresoTexto}";
            _txtHistoriaRuta.text = ConstruirRutaHistoriaTexto(historia.IndiceReto);
        }
        else
        {
            _txtMenuSubtitulo.text = deporteActual switch
            {
                ModoJuego.Tenis => "Juego Libre · Tenis Breakout (2:00)",
                ModoJuego.Boxeo => "Juego Libre · Boxeo Infinito",
                ModoJuego.PVP => "Juego Libre · Defensa MR Arcade",
                _ => "Juego Libre · Golf Infinito"
            };
            _txtMenuInfo.text = ObtenerResumenDeporteLibre(deporteActual);
        }

        ActualizarColorBoton(_btnInfinito, deporteActual == ModoJuego.Infinito ? ColorBotonActivo : ColorBotonNormal);
        ActualizarColorBoton(_btnTenis, deporteActual == ModoJuego.Tenis ? ColorBotonActivo : ColorBotonNormal);
        ActualizarColorBoton(_btnBoxeo, deporteActual == ModoJuego.Boxeo ? ColorBotonActivo : ColorBotonNormal);
        ActualizarColorBoton(_btnPvp, deporteActual == ModoJuego.PVP ? ColorBotonActivo : ColorBotonNormal);

        bool mostrarControlesGolf = !historiaVictoria && deporteActual == ModoJuego.Infinito && !(_enMenuInicial && mostrarOpcionesHistoria);
        bool mostrarControlesTenis = !historiaVictoria && deporteActual == ModoJuego.Tenis;
        bool mostrarRecalibrarManos = !_enMenuInicial && !historiaVictoria;

        if (_lblPalo) _lblPalo.SetActive(mostrarControlesGolf);
        if (_filaPalos) _filaPalos.SetActive(mostrarControlesGolf);
        if (_filaGolf) _filaGolf.SetActive(mostrarControlesGolf);
        _btnRecuperar.gameObject.SetActive(mostrarControlesGolf && !_enMenuInicial);
        if (_btnManoPalo) _btnManoPalo.gameObject.SetActive(mostrarControlesGolf);
        _btnGuia.gameObject.SetActive(mostrarControlesGolf);
        if (_btnRecalibrarManos) _btnRecalibrarManos.gameObject.SetActive(mostrarRecalibrarManos);

        _filaTenis.SetActive(mostrarControlesTenis);
        _btnCadenciaTenis.gameObject.SetActive(mostrarControlesTenis && !_enMenuInicial);
        _btnManoTenis.gameObject.SetActive(mostrarControlesTenis);

        if (mostrarControlesGolf && _btnsPalos != null && selectorPalo && selectorPalo.palos != null)
        {
            float dist = partida ? partida.DistanciaBolaHoyo : 0f;
            int idxRec = selectorPalo.ObtenerIndiceRecomendado(dist);
            for (int i = 0; i < _btnsPalos.Length && i < selectorPalo.palos.Length; i++)
            {
                var cfg = selectorPalo.palos[i];
                if (cfg == null) continue;
                bool activo = i == selectorPalo.IndiceActual;
                bool rec = i == idxRec;
                string etiquetaRec = rec ? "\n[RECOMENDADO]" : "";
                _txtsPalos[i].text = $"{cfg.nombre}\n{cfg.multiplicadorFuerza:0.0#}x{etiquetaRec}";
                ActualizarColorBoton(_btnsPalos[i], activo ? ColorBotonActivo : ColorBotonNormal);
            }
        }

        if (historiaVictoria)
        {
            _txtPrincipal.text = "REPETIR MODO HISTORIA";
            _filaUtil.SetActive(false);
            _filaReiniciar.SetActive(true);
            _btnReiniciar.gameObject.SetActive(true);
            _btnSaltarNivel.gameObject.SetActive(false);
            _txtReiniciar.text = "VOLVER A JUEGO LIBRE";
            return;
        }

        _filaUtil.SetActive(true);
        _txtPrincipal.text = _enMenuInicial
            ? (mostrarOpcionesHistoria ? "EMPEZAR HISTORIA" : "EMPEZAR JUEGO LIBRE")
            : "REANUDAR";

        if (mostrarControlesGolf)
        {
            int golpes = partida ? partida.Golpes : 0;
            int maxDesafio = partida ? partida.maxGolpesDesafio : 3;
            bool puedeRecuperar = !_enMenuInicial && partida && !partida.EnTransicion &&
                                  (!partida.ModoDesafioHistoria || golpes < maxDesafio);
            _btnRecuperar.interactable = puedeRecuperar;
            ActualizarColorBoton(_btnRecuperar, puedeRecuperar ? ColorBotonAviso : ColorBotonDeshabilitado);

            bool guiaOn = guiaVisual && guiaVisual.enabled;
            _txtGuia.text = guiaOn ? "Guía visual: ON" : "Guía visual: OFF";
            ActualizarColorBoton(_btnGuia, guiaOn ? ColorBotonActivo : ColorBotonNormal);

            if (!paloMano && partida) paloMano = partida.paloMano;
            if (!paloMano && selectorPalo) paloMano = selectorPalo.GetComponent<PaloMano>();
            string manoPaloTxt = paloMano && paloMano.Lado == Handedness.Left ? "Izquierda" : "Derecha";
            if (_txtManoPalo) _txtManoPalo.text = $"Mano palo: {manoPaloTxt}";
        }

        if (mostrarControlesTenis && tenis)
        {
            _txtCadenciaTenis.text = $"Cadencia: {tenis.Cadencia}";
            string manoTxt = tenis.ManoRaqueta == Handedness.Left ? "Izquierda" : "Derecha";
            _txtManoTenis.text = $"Mano raqueta: {manoTxt}";
        }

        _txtRecolocar.text = deporteActual switch
        {
            ModoJuego.Tenis => "Recolocar lanzapelotas",
            ModoJuego.Boxeo => "Recolocar saco",
            ModoJuego.PVP => "Relanzar oleada",
            _ => "Recolocar hoyo aquí"
        };
        _btnRecolocar.interactable = cargador != null || gameManager != null;

        _txtReiniciar.text = historiaActiva
            ? $"REINICIAR RETO {historia.IndiceReto}"
            : (deporteActual switch
            {
                ModoJuego.Tenis => "REINICIAR TENIS",
                ModoJuego.Boxeo => "REINICIAR BOXEO",
                ModoJuego.PVP => "REINICIAR DEFENSA",
                _ => "REINICIAR GOLF"
            });

        bool mostrarSaltarHistoria = !_enMenuInicial && historiaActiva && historia && historia.permitirDebugSaltarReto;
        bool mostrarSaltarGolfLibre = !_enMenuInicial && !historiaActiva && deporteActual == ModoJuego.Infinito && cargador != null;
        bool mostrarSaltar = mostrarSaltarHistoria || mostrarSaltarGolfLibre;

        _filaReiniciar.SetActive(!_enMenuInicial);
        _btnReiniciar.gameObject.SetActive(!_enMenuInicial);
        _btnSaltarNivel.gameObject.SetActive(mostrarSaltar);
        if (mostrarSaltarHistoria)
        {
            _txtSaltarNivel.text = historia.IndiceReto < ModoHistoriaManager.TotalRetos
                ? $"SALTAR NIVEL → {historia.NombreSiguienteReto}"
                : "SALTAR NIVEL (Final)";
        }
        else if (mostrarSaltarGolfLibre)
        {
            _txtSaltarNivel.text = "SALTAR HOYO";
        }
    }

    static string ObtenerResumenGestosModo(ModoJuego deporte)
    {
        return deporte switch
        {
            ModoJuego.Tenis => "Modo actual: Tenis — Mano de raqueta bloqueada; en mano libre solo Menú.",
            ModoJuego.Boxeo => "Modo actual: Boxeo — Solo gesto de Menú activo (palma hacia la cara).",
            ModoJuego.PVP => "Modo actual: Defensa MR — Solo gesto de Menú activo (palma hacia la cara).",
            _ => "Modo actual: Golf — Activos los 5 gestos en la mano libre y quieta (menú cerrado)."
        };
    }

    string ObtenerResumenDeporteLibre(ModoJuego deporte)
    {
        return deporte switch
        {
            ModoJuego.Tenis => $"Tenis Breakout · Tiempo: {TenisManager.FormatearTiempo(tenis ? tenis.TiempoRestante : 120f)} · Puntos: {(tenis ? tenis.Puntos : 0)} (Récord: {(tenis ? tenis.MejorPuntuacion : 0)})",
            ModoJuego.Boxeo => $"Boxeo · Golpes: {(boxeo ? boxeo.Golpes : 0)} · Fuerza máx: {(boxeo ? boxeo.FuerzaMaxima : 0f):0.0} m/s · Combo: {(boxeo ? boxeo.ComboActual : 0)}",
            ModoJuego.PVP => $"Defensa MR · Puntos: {(pvp ? pvp.Puntos : 0)} · Drones: {(pvp ? pvp.Eliminados : 0)} · Impactos sala: {(pvp ? pvp.ImpactosEntorno : 0)} · Racha: {(pvp ? pvp.Racha : 0)}",
            _ => $"Golf Infinito · Hoyo {(partida ? partida.NivelActual : 1)} · Golpes: {(partida ? partida.Golpes : 0)} (Total: {(partida ? partida.GolpesTotales : 0)}) · Dist: {(partida ? partida.DistanciaBolaHoyo : 0f):0.0} m"
        };
    }

    static string ConstruirRutaHistoriaTexto(int retoActual)
    {
        string[] nombres = { "1. Golf", "2. Tenis Breakout", "3. Boxeo", "4. Defensa MR" };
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
            _txtHudDatos.text = espacio.ErrorSala;
            _txtHudPalo.text = "Abre el menú (palma o botón) y pulsa Recargar sala";
            _txtHudAviso.text = "";
            _txtHudAviso.gameObject.SetActive(false);
            return;
        }

        if (historiaActiva && historia)
        {
            _txtHudTitulo.text = $"HISTORIA · Reto {historia.IndiceReto}/{ModoHistoriaManager.TotalRetos} — {historia.TituloReto}";
            _txtHudDatos.text = $"{historia.ObjetivoReto}  ·  {historia.ProgresoTexto}";

            if (deporte == ModoJuego.Infinito && selectorPalo && selectorPalo.PaloActual != null)
            {
                float dist = partida ? partida.DistanciaBolaHoyo : 0f;
                var rec = selectorPalo.ObtenerPaloRecomendado(dist);
                string extraCaliente = partida && partida.BolaCalienteActiva ? "  |  [BOLA CALIENTE]" : "";
                _txtHudPalo.text = $"Palo: {selectorPalo.PaloActual.nombre}  |  Rec ({dist:0.0}m): {(rec != null ? rec.nombre : "-")}{extraCaliente}";
            }
            else if (deporte == ModoJuego.Tenis && tenis)
            {
                string mano = tenis.ManoRaqueta == Handedness.Left ? "Izquierda" : "Derecha";
                string detalle = !string.IsNullOrEmpty(tenis.UltimoEventoPuntos) ? tenis.UltimoEventoPuntos : historia.PistaReto;
                _txtHudPalo.text = $"Mano: {mano} · {detalle}";
            }
            else
            {
                _txtHudPalo.text = historia.PistaReto;
            }

            string avisoHist = !string.IsNullOrEmpty(_progresoGesto)
                ? _progresoGesto
                : (!string.IsNullOrEmpty(historia.MensajeTransicion)
                    ? historia.MensajeTransicion
                    : (!string.IsNullOrEmpty(_avisoGesto)
                        ? _avisoGesto
                        : (deporte == ModoJuego.Tenis && tenis && !string.IsNullOrEmpty(tenis.AvisoPuntosActivo)
                            ? tenis.AvisoPuntosActivo
                            : (partida && deporte == ModoJuego.Infinito ? partida.MensajeEstado : ""))));
            _txtHudAviso.text = avisoHist ?? "";
            _txtHudAviso.gameObject.SetActive(!string.IsNullOrEmpty(avisoHist));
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
        int total = partida ? partida.GolpesTotales : 0;
        int hoyoNum = partida ? partida.NivelActual : 1;
        int completados = partida ? partida.HoyosCompletados : 0;
        float dist = partida ? partida.DistanciaBolaHoyo : 0f;

        ConfiguracionPalo paloActual = selectorPalo ? selectorPalo.PaloActual : null;
        ConfiguracionPalo paloRec = selectorPalo ? selectorPalo.ObtenerPaloRecomendado(dist) : null;

        _txtHudTitulo.text = $"JUEGO LIBRE · GOLF INFINITO · Hoyo {hoyoNum} (Completados: {completados})";
        _txtHudDatos.text = $"Golpes: {golpes} (Total: {total})   ·   Distancia: {dist:0.0} m";

        string nombreActual = paloActual != null ? paloActual.nombre : "-";
        string nombreRec = paloRec != null ? paloRec.nombre : "-";
        string etiquetaCaliente = partida && partida.BolaCalienteActiva ? "   |   [BOLA CALIENTE]" : "";
        _txtHudPalo.text = $"Palo: {nombreActual}   |   Rec: {nombreRec}{etiquetaCaliente}";

        string aviso = "";
        if (!string.IsNullOrEmpty(_progresoGesto))
            aviso = _progresoGesto;
        else if (!string.IsNullOrEmpty(_avisoGesto))
            aviso = _avisoGesto;
        else if (partida && partida.BolaCalienteActiva)
            aviso = "BOLA CALIENTE ACTIVA · Atraviesa muebles (3 dedos para desactivar)";
        else if (partida && !string.IsNullOrEmpty(partida.MensajeEstado))
            aviso = partida.MensajeEstado;
        else if (espacio && espacio.JugadorSeHaMovido)
            aviso = "Te has desplazado · Abre el menú para recolocar el hoyo";

        _txtHudAviso.text = aviso;
        _txtHudAviso.gameObject.SetActive(!string.IsNullOrEmpty(aviso));
    }

    void RefrescarHudTenis()
    {
        string tiempoTxt = TenisManager.FormatearTiempo(tenis ? tenis.TiempoRestante : 120f);
        int puntos = tenis ? tenis.Puntos : 0;
        int record = tenis ? tenis.MejorPuntuacion : 0;
        int bloques = tenis ? tenis.PiezasRotas : 0;
        int dianas = tenis ? tenis.DianasAcertadas : 0;
        int doradas = tenis ? tenis.DianasDoradasAcertadas : 0;
        bool terminada = tenis && tenis.RondaFinalizada;

        string manoTxt = tenis && tenis.ManoRaqueta == Handedness.Left ? "Izquierda" : "Derecha";
        _txtHudTitulo.text = $"TENIS BREAKOUT · Tiempo: {tiempoTxt} · Mano: {manoTxt}";
        _txtHudDatos.text = $"Puntos: {puntos} (Récord: {record})   ·   Bloques: {bloques} · Dianas: {dianas} · Doradas: {doradas}";
        _txtHudPalo.text = tenis && !string.IsNullOrEmpty(tenis.UltimoEventoPuntos)
            ? tenis.UltimoEventoPuntos
            : "Rompe paredes y techo para abrir paso a las dianas doradas (+350 pts)";

        string avisoPuntos = tenis ? tenis.AvisoPuntosActivo : null;
        bool ultimosSegundos = tenis && !terminada && tenis.TiempoRestante > 0f && tenis.TiempoRestante <= 10f;
        string aviso = !string.IsNullOrEmpty(_progresoGesto)
            ? _progresoGesto
            : (!string.IsNullOrEmpty(_avisoGesto)
                ? _avisoGesto
                : (terminada
                    ? $"¡TIEMPO! Puntuación final: {puntos} pts · Abre el menú para reiniciar"
                    : (!string.IsNullOrEmpty(avisoPuntos)
                        ? avisoPuntos
                        : (ultimosSegundos ? $"¡ÚLTIMOS {Mathf.CeilToInt(tenis.TiempoRestante)} SEGUNDOS!" : ""))));
        _txtHudAviso.text = aviso;
        _txtHudAviso.gameObject.SetActive(!string.IsNullOrEmpty(aviso));
    }

    void RefrescarHudBoxeo()
    {
        int golpes = boxeo ? boxeo.Golpes : 0;
        float fuerzaMax = boxeo ? boxeo.FuerzaMaxima : 0f;
        int combo = boxeo ? boxeo.ComboActual : 0;
        int mejorCombo = boxeo ? boxeo.MejorCombo : 0;

        _txtHudTitulo.text = "JUEGO LIBRE · BOXEO INFINITO · Saco pesado";
        _txtHudDatos.text = $"Golpes: {golpes}   ·   Fuerza máx: {fuerzaMax:0.0} m/s   ·   Combo: {combo} (Mejor: {mejorCombo})";
        _txtHudPalo.text = boxeo && !string.IsNullOrEmpty(boxeo.UltimoTipoGolpe)
            ? $"Último golpe: {boxeo.UltimoTipoGolpe}"
            : "Golpea el saco frente a ti con tus guantes de boxeo";

        string aviso = !string.IsNullOrEmpty(_progresoGesto)
            ? _progresoGesto
            : (!string.IsNullOrEmpty(_avisoGesto) ? _avisoGesto : "");
        _txtHudAviso.text = aviso;
        _txtHudAviso.gameObject.SetActive(!string.IsNullOrEmpty(aviso));
    }

    void RefrescarHudPvp()
    {
        int pts = pvp ? pvp.Puntos : 0;
        int elim = pvp ? pvp.Eliminados : 0;
        int impactos = pvp ? pvp.ImpactosEntorno : 0;
        int racha = pvp ? pvp.Racha : 0;
        float fuerzaMax = pvp ? pvp.FuerzaMaxima : 0f;

        _txtHudTitulo.text = "JUEGO LIBRE · DEFENSA MR ARCADE";
        _txtHudDatos.text = $"Puntos: {pts}   ·   Drones: {elim}   ·   Sala: {impactos}   ·   Racha: x{racha}   ·   Fuerza: {fuerzaMax:0.0} m/s";
        _txtHudPalo.text = pvp && !string.IsNullOrEmpty(pvp.UltimoMensaje)
            ? pvp.UltimoMensaje
            : "Quédate en tu zona segura y devuelve los drones a puñetazos contra la sala";

        string aviso = !string.IsNullOrEmpty(_progresoGesto)
            ? _progresoGesto
            : (!string.IsNullOrEmpty(_avisoGesto) ? _avisoGesto : "");
        _txtHudAviso.text = aviso;
        _txtHudAviso.gameObject.SetActive(!string.IsNullOrEmpty(aviso));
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
